# =====================================================================
#  유튜브 도파민 지킴이 — Windows 실행파일 빌드 스크립트
#
#  필요한 것:  Windows 10/11 (그 안에 들어있는 .NET Framework 컴파일러), Python 3
#  결과물   :  ..\dist\유튜브Curtain.exe   (단일 파일, 설치 불필요)
#
#  실행:  powershell -ExecutionPolicy Bypass -File build.ps1
# =====================================================================

$ErrorActionPreference = 'Stop'

$Root      = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot  = Split-Path -Parent $Root
$Lib       = Join-Path $Root 'lib'
$Assets    = Join-Path $Root 'assets'
$Obj       = Join-Path $Root 'obj'
$Dist      = Join-Path $RepoRoot 'dist'
$ExtDir    = Join-Path $RepoRoot 'youtube-mask'      # hide.css 원본 (확장프로그램과 공유)

$Sdk       = '1.0.4078.44'                            # Microsoft.Web.WebView2 NuGet 버전

New-Item -ItemType Directory -Force -Path $Lib, $Obj, $Dist | Out-Null

# ---------------------------------------------------------------- 1. 컴파일러
$Csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $Csc)) {
    $Csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $Csc)) {
    throw '.NET Framework C# 컴파일러(csc.exe)를 찾지 못했습니다.'
}
Write-Host "[1/5] 컴파일러 : $Csc"

# ------------------------------------------------------- 2. WebView2 SDK 준비
$CoreDll   = Join-Path $Lib 'Microsoft.Web.WebView2.Core.dll'
$FormsDll  = Join-Path $Lib 'Microsoft.Web.WebView2.WinForms.dll'
$LoaderDll = Join-Path $Lib 'WebView2Loader.dll'

if (-not (Test-Path $CoreDll) -or -not (Test-Path $FormsDll) -or -not (Test-Path $LoaderDll)) {
    Write-Host "[2/5] WebView2 SDK $Sdk 내려받는 중..."
    $tmp = Join-Path $env:TEMP ("wv2-" + $Sdk)
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null
    $nupkg = Join-Path $tmp 'wv2.zip'
    $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$Sdk/microsoft.web.webview2.$Sdk.nupkg"
    Invoke-WebRequest -Uri $url -OutFile $nupkg -UseBasicParsing
    Expand-Archive -Path $nupkg -DestinationPath (Join-Path $tmp 'x') -Force

    Copy-Item (Join-Path $tmp 'x\lib\net462\Microsoft.Web.WebView2.Core.dll')     $CoreDll   -Force
    Copy-Item (Join-Path $tmp 'x\lib\net462\Microsoft.Web.WebView2.WinForms.dll') $FormsDll  -Force
    Copy-Item (Join-Path $tmp 'x\runtimes\win-x64\native\WebView2Loader.dll')     $LoaderDll -Force
} else {
    Write-Host "[2/5] WebView2 SDK : lib\ 에 이미 있음"
}

# ----------------------------------------------------------------- 3. 아이콘
$Ico = Join-Path $Obj 'app.ico'
$IconDir = Join-Path $ExtDir 'icons'
$python = (Get-Command python -ErrorAction SilentlyContinue)
if ($python -and (Test-Path $IconDir)) {
    $pngs = @('icon16.png','icon48.png','icon128.png') |
            ForEach-Object { Join-Path $IconDir $_ } |
            Where-Object { Test-Path $_ }
    & $python.Source (Join-Path $Root 'tools\make_ico.py') $Ico @pngs
    if ($LASTEXITCODE -ne 0) { throw '아이콘 생성 실패' }
} else {
    Write-Host '[3/5] 아이콘 : Python 또는 아이콘 원본이 없어 건너뜁니다'
}

# ------------------------------------------------------------------ 4. 컴파일
$HideCss  = Join-Path $ExtDir 'hide.css'
$InjectJs = Join-Path $Assets 'inject.js'
if (-not (Test-Path $HideCss))  { throw "hide.css 를 찾지 못했습니다: $HideCss" }
if (-not (Test-Path $InjectJs)) { throw "inject.js 를 찾지 못했습니다: $InjectJs" }

$OutExe = Join-Path $Obj 'YoutubeMask.exe'

$cscArgs = @(
    '/nologo'
    '/target:winexe'
    '/platform:x64'
    '/optimize+'
    '/codepage:65001'          # 소스가 UTF-8 이라는 것을 알려줍니다(한글 깨짐 방지)
    "/out:$OutExe"
    "/win32manifest:$(Join-Path $Assets 'app.manifest')"
    '/reference:System.dll'
    '/reference:System.Core.dll'
    '/reference:System.Drawing.dll'
    '/reference:System.Windows.Forms.dll'
    "/reference:$CoreDll"
    "/reference:$FormsDll"
    # exe 하나로 배포하기 위해 자원으로 심습니다.
    "/resource:$CoreDll,YoutubeMask.Microsoft.Web.WebView2.Core.dll"
    "/resource:$FormsDll,YoutubeMask.Microsoft.Web.WebView2.WinForms.dll"
    "/resource:$LoaderDll,YoutubeMask.WebView2Loader.dll"
    "/resource:$HideCss,YoutubeMask.hide.css"
    "/resource:$InjectJs,YoutubeMask.inject.js"
)
if (Test-Path $Ico) { $cscArgs += "/win32icon:$Ico" }
$cscArgs += (Get-ChildItem (Join-Path $Root 'src') -Filter *.cs | ForEach-Object { $_.FullName })

Write-Host '[4/5] 컴파일 중...'
& $Csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "컴파일 실패 (exit $LASTEXITCODE)" }

# --------------------------------------- 4-2. 크롬 연결용 네이티브 호스트
# 크롬이 실행해서 앱을 띄워주는 작은 프로그램입니다.
$HostSrc = Join-Path $Root 'host\NativeHost.cs'
$HostExe = Join-Path $Obj 'YoutubeMaskHost.exe'
if (Test-Path $HostSrc) {
    Write-Host '      크롬 연결기(네이티브 호스트) 컴파일 중...'
    & $Csc '/nologo' '/target:winexe' '/platform:x64' '/optimize+' '/codepage:65001' `
           "/out:$HostExe" '/reference:System.dll' $HostSrc
    if ($LASTEXITCODE -ne 0) { throw "네이티브 호스트 컴파일 실패 (exit $LASTEXITCODE)" }
}

# ------------------------------------------------------------------ 5. 배포
# 앱이 켜져 있으면 exe 를 덮어쓸 수 없습니다(파일 잠김). 알아보기 쉽게 알려줍니다.
if (Get-Process -Name '유튜브Curtain', 'YoutubeMask' -ErrorAction SilentlyContinue) {
    throw '앱이 실행 중이라 exe 를 바꿀 수 없습니다. 앱을 닫고 다시 실행하세요.'
}

$Final = Join-Path $Dist '유튜브Curtain.exe'
Copy-Item $OutExe $Final -Force
Copy-Item $OutExe (Join-Path $Dist 'YoutubeMask.exe') -Force
if (Test-Path $HostExe) { Copy-Item $HostExe (Join-Path $Dist 'YoutubeMaskHost.exe') -Force }

# 크롬 연결 설치/확인/해제 스크립트도 exe 옆에 놓습니다(같은 폴더에 있어야 동작).
# .bat 는 더블클릭용 실행기이고, 실제 내용은 같은 이름의 .ps1 에 있습니다.
Get-ChildItem (Join-Path $Root 'host') -Include '*.ps1', '*.bat' -File -Recurse | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $Dist $_.Name) -Force
}

# 예전 이름의 파일이 남아 있으면 지웁니다(헷갈리지 않게).
foreach ($old in '설치-크롬연결.ps1', '설치해제-크롬연결.ps1', '확인-크롬연결.ps1', '유튜브가리개.exe') {
    $p = Join-Path $Dist $old
    if (Test-Path $p) { Remove-Item $p -Force }
}

$size = [Math]::Round((Get-Item $Final).Length / 1MB, 2)
Write-Host ''
Write-Host "[5/5] 완료 → $Final  ($size MB)" -ForegroundColor Green
