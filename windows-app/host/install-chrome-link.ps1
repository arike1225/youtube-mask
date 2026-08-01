# =====================================================================
#  유튜브 도파민 지킴이 — 크롬/엣지 연결 설치
#
#  이 스크립트는 관리자 권한 없이, 내 계정에만 등록합니다.
#  하는 일:
#   1) 크롬·엣지가 앱을 실행할 수 있도록 '네이티브 메시징 호스트' 등록
#   2) 예비 수단으로 ytmask:// 주소 등록
#
#  실행: 같은 폴더의  크롬연결-설치.bat  을 더블클릭하세요.
#        (.bat 가 이 파일을 대신 실행해 줍니다)
# =====================================================================

$ErrorActionPreference = 'Stop'

$Here    = Split-Path -Parent $MyInvocation.MyCommand.Path
$HostExe = Join-Path $Here 'YoutubeMaskHost.exe'
$AppExe  = Join-Path $Here '유튜브Curtain.exe'

$HostName = 'com.youtubemask.launcher'
$ExtId    = 'jfakaplakipeboobjkgnbkgkfbjhlcio'   # chrome-redirect/manifest.json 의 key 로 고정된 값

Write-Host ''
Write-Host '  유튜브 도파민 지킴이 — 크롬 연결 설치' -ForegroundColor Cyan
Write-Host '  --------------------------------'

if (-not (Test-Path $HostExe)) { throw "YoutubeMaskHost.exe 가 없습니다: $HostExe" }
if (-not (Test-Path $AppExe))  { throw "유튜브Curtain.exe 가 없습니다: $AppExe" }

# ------------------------------------------------ 1. 네이티브 호스트 매니페스트
$ManifestPath = Join-Path $Here "$HostName.json"
$escaped = $HostExe.Replace('\', '\\')

$manifest = @"
{
  "name": "$HostName",
  "description": "유튜브 도파민 지킴이 실행기",
  "path": "$escaped",
  "type": "stdio",
  "allowed_origins": [
    "chrome-extension://$ExtId/"
  ]
}
"@

# 크롬은 BOM 없는 UTF-8 을 요구합니다.
[System.IO.File]::WriteAllText($ManifestPath, $manifest, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "  [1] 매니페스트 작성      : $ManifestPath"

# ------------------------------------------------------ 2. 브라우저에 등록
$targets = @(
    @{ Name = '크롬'; Key = "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$HostName" },
    @{ Name = '엣지'; Key = "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$HostName" }
)

foreach ($t in $targets) {
    New-Item -Path $t.Key -Force | Out-Null
    Set-ItemProperty -Path $t.Key -Name '(default)' -Value $ManifestPath
    Write-Host "  [2] $($t.Name) 등록          : $($t.Key)"
}

# ------------------------------------------- 3. 예비 수단: ytmask:// 주소 등록
$proto = 'HKCU:\Software\Classes\ytmask'
New-Item -Path $proto -Force | Out-Null
Set-ItemProperty -Path $proto -Name '(default)' -Value 'URL:유튜브 도파민 지킴이'
Set-ItemProperty -Path $proto -Name 'URL Protocol' -Value ''

$cmdKey = "$proto\shell\open\command"
New-Item -Path $cmdKey -Force | Out-Null
Set-ItemProperty -Path $cmdKey -Name '(default)' -Value ('"' + $HostExe + '" "%1"')
Write-Host "  [3] ytmask:// 주소 등록  : $cmdKey"

# ----------------------------------------------------------------- 안내
$ExtDir = Resolve-Path (Join-Path $Here '..\chrome-redirect') -ErrorAction SilentlyContinue
if (-not $ExtDir) { $ExtDir = Join-Path (Split-Path -Parent $Here) 'chrome-redirect' }

# 폴더 경로를 클립보드에 넣어 둡니다 — 폴더 선택 창에서 바로 붙여넣기(Ctrl+V) 하면 됩니다.
$copied = $false
try { Set-Clipboard -Value "$ExtDir"; $copied = $true } catch { }

Write-Host ''
Write-Host '  ================================================================' -ForegroundColor Yellow
Write-Host '   여기까지는 자동으로 됐습니다. 마지막 한 단계는 직접 눌러주세요.' -ForegroundColor Yellow
Write-Host '   (크롬은 보안상 확장을 프로그램이 대신 넣어줄 수 없습니다)' -ForegroundColor DarkGray
Write-Host '  ================================================================' -ForegroundColor Yellow
Write-Host ''
Write-Host '   1) 열리는 확장 프로그램 화면에서 오른쪽 위 [개발자 모드] 를 켭니다'
Write-Host '   2) 왼쪽 위 [압축해제된 확장 프로그램을 로드] 를 누릅니다'
Write-Host '   3) 폴더 선택 창의 주소칸에 아래 경로를 붙여넣고(Ctrl+V) [폴더 선택]'
Write-Host ''
Write-Host "        $ExtDir" -ForegroundColor White
if ($copied) { Write-Host '        (이 경로는 클립보드에 복사해 두었습니다)' -ForegroundColor DarkGray }
Write-Host ''
Write-Host "   4) 추가된 확장의 ID 가  $ExtId  인지 확인"
Write-Host ''
Write-Host '   ※ 크롬 프로필이 여러 개면, 평소 쓰는 프로필에서 넣어야 합니다.' -ForegroundColor DarkGray
Write-Host '   ※ 엣지도 쓰신다면 edge://extensions 에서 한 번 더 넣으면 됩니다.' -ForegroundColor DarkGray
Write-Host ''

$answer = Read-Host '   지금 크롬 확장 화면을 열까요? (Y/N)'
if ($answer -match '^[Yy]') {
    $chrome = @(
        (Join-Path $env:ProgramFiles 'Google\Chrome\Application\chrome.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Google\Chrome\Application\chrome.exe'),
        (Join-Path $env:LOCALAPPDATA 'Google\Chrome\Application\chrome.exe')
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1

    if ($chrome) {
        Start-Process $chrome 'chrome://extensions'
        Write-Host '   확장 프로그램 화면을 열었습니다.' -ForegroundColor Green
    } else {
        Write-Host '   크롬을 찾지 못했습니다. 직접 chrome://extensions 로 들어가세요.' -ForegroundColor Red
    }
}

Write-Host ''
Write-Host '   다 하신 뒤 크롬연결-확인.bat 을 실행하면 제대로 됐는지 알려줍니다.' -ForegroundColor Cyan
Write-Host '   확인 방법: 크롬에서 youtube.com 에 들어가 탭이 닫히고 앱이 열리면 성공입니다.'
Write-Host ''
