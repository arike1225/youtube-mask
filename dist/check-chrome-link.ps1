# =====================================================================
#  유튜브 도파민 지킴이 — 크롬 연결 점검
#
#  무엇이 되어 있고 무엇이 빠졌는지 알려줍니다.
#  실행: 같은 폴더의  크롬연결-확인.bat  을 더블클릭하세요.
# =====================================================================

$ErrorActionPreference = 'Continue'

$Here     = Split-Path -Parent $MyInvocation.MyCommand.Path
$HostName = 'com.youtubemask.launcher'
$ExtId    = 'jfakaplakipeboobjkgnbkgkfbjhlcio'

$ok = '  [O] '
$no = '  [X] '
$problems = 0

function Bad($text) { $script:problems++; Write-Host ($no + $text) -ForegroundColor Red }
function Good($text) { Write-Host ($ok + $text) -ForegroundColor Green }

Write-Host ''
Write-Host '  크롬 연결 점검' -ForegroundColor Cyan
Write-Host '  ----------------'

# ------------------------------------------------------------ 1. 파일
$hostExe = Join-Path $Here 'YoutubeMaskHost.exe'
$appExe = Join-Path $Here '유튜브Curtain.exe'
if (Test-Path $hostExe) { Good "중계 프로그램 있음" } else { Bad "YoutubeMaskHost.exe 없음 → build.ps1 을 실행하세요" }
if (Test-Path $appExe) { Good "앱 있음" } else { Bad "유튜브Curtain.exe 없음 → build.ps1 을 실행하세요" }

# ------------------------------------------------------- 2. 매니페스트
$manifest = Join-Path $Here "$HostName.json"
if (Test-Path $manifest) {
    try {
        $j = Get-Content $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($j.path -eq $hostExe) { Good "매니페스트 정상" }
        else { Bad "매니페스트의 경로가 다릅니다 → 크롬연결-설치.bat 을 다시 실행하세요" }
        if ($j.allowed_origins -contains "chrome-extension://$ExtId/") { Good "허용된 확장 ID 등록됨" }
        else { Bad "매니페스트에 확장 ID 가 없습니다" }
    } catch { Bad "매니페스트를 읽을 수 없습니다: $($_.Exception.Message)" }
} else {
    Bad "매니페스트 없음 → 크롬연결-설치.bat 을 실행하세요"
}

# -------------------------------------------------------- 3. 레지스트리
$regs = @(
    @{ N = '크롬 등록'; K = "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$HostName" },
    @{ N = '엣지 등록'; K = "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$HostName" },
    @{ N = 'ytmask 주소'; K = 'HKCU:\Software\Classes\ytmask\shell\open\command' }
)
foreach ($r in $regs) {
    if (Test-Path $r.K) { Good "$($r.N) 됨" } else { Bad "$($r.N) 안 됨 → 크롬연결-설치.bat 을 실행하세요" }
}

# ------------------------------------------------- 4. 확장 설치 여부
Write-Host ''
Write-Host '  브라우저에 확장이 들어갔는지' -ForegroundColor Cyan
Write-Host '  ----------------------------'

$browsers = @(
    @{ N = '크롬'; P = (Join-Path $env:LOCALAPPDATA 'Google\Chrome\User Data') },
    @{ N = '엣지'; P = (Join-Path $env:LOCALAPPDATA 'Microsoft\Edge\User Data') }
)

$foundAnywhere = $false
foreach ($b in $browsers) {
    if (-not (Test-Path $b.P)) { continue }

    $profiles = Get-ChildItem $b.P -Directory -ErrorAction SilentlyContinue |
                Where-Object { $_.Name -eq 'Default' -or $_.Name -like 'Profile *' }

    foreach ($prof in $profiles) {
        $label = "$($b.N) / $($prof.Name)"
        $found = $false
        $otherId = $null

        foreach ($file in @('Preferences', 'Secure Preferences')) {
            $path = Join-Path $prof.FullName $file
            if (-not (Test-Path $path)) { continue }
            $txt = Get-Content $path -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
            if (-not $txt) { continue }

            if ($txt.Contains($ExtId)) { $found = $true }
            elseif ($txt -match '"path":"([^"]*chrome.redirect[^"]*)"') {
                # 폴더는 등록됐는데 ID 가 다른 경우(= manifest 의 key 가 빠진 경우)
                $otherId = '(ID 불일치)'
            }
        }

        if ($found) { Good "$label 에 확장 있음"; $foundAnywhere = $true }
        elseif ($otherId) { Bad "$label 에 확장이 있으나 ID 가 다릅니다 — chrome-redirect 폴더를 그대로 다시 로드하세요" }
        else { Write-Host "  [ ] $label 에 확장 없음" -ForegroundColor DarkGray }
    }
}

Write-Host ''
if ($foundAnywhere -and $problems -eq 0) {
    Write-Host '  모두 정상입니다. 크롬에서 youtube.com 에 들어가 보세요.' -ForegroundColor Green
    Write-Host '  탭이 닫히고 앱이 열리면 성공입니다.'
} elseif (-not $foundAnywhere) {
    Write-Host '  ▶ 확장이 아직 설치되지 않았습니다. 이것만 하면 됩니다:' -ForegroundColor Yellow
    Write-Host ''
    Write-Host '     1) 크롬 주소창에  chrome://extensions'
    Write-Host '     2) 오른쪽 위 [개발자 모드] 켜기'
    Write-Host '     3) [압축해제된 확장 프로그램을 로드] 클릭'
    Write-Host '     4) 아래 폴더를 선택 (주소창에 붙여넣기 하면 편합니다)'
    $extDir = (Resolve-Path (Join-Path $Here '..\chrome-redirect') -ErrorAction SilentlyContinue)
    if ($extDir) { Write-Host "        $extDir" -ForegroundColor White }
    Write-Host ''
    Write-Host '     ※ 크롬 프로필이 여러 개면, 실제로 쓰는 프로필에서 넣어야 합니다.'
}
Write-Host ''
