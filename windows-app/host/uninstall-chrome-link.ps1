# =====================================================================
#  유튜브 도파민 지킴이 — 크롬/엣지 연결 해제
#
#  크롬연결-설치.bat 이 등록한 내용을 되돌립니다.
#  (크롬 확장은 chrome://extensions 에서 직접 삭제하세요.)
# =====================================================================

$ErrorActionPreference = 'Continue'

$Here     = Split-Path -Parent $MyInvocation.MyCommand.Path
$HostName = 'com.youtubemask.launcher'

Write-Host ''
Write-Host '  유튜브 도파민 지킴이 — 크롬 연결 해제' -ForegroundColor Cyan
Write-Host '  --------------------------------'

$keys = @(
    "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$HostName",
    "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$HostName",
    'HKCU:\Software\Classes\ytmask'
)

foreach ($k in $keys) {
    if (Test-Path $k) {
        Remove-Item -Path $k -Recurse -Force
        Write-Host "  삭제함 : $k"
    } else {
        Write-Host "  없음   : $k"
    }
}

$manifest = Join-Path $Here "$HostName.json"
if (Test-Path $manifest) {
    Remove-Item $manifest -Force
    Write-Host "  삭제함 : $manifest"
}

Write-Host ''
Write-Host '  해제 끝. 크롬 확장(유튜브 도파민 지킴이 연결기)은' -ForegroundColor Green
Write-Host '  chrome://extensions 에서 직접 삭제해 주세요.'
Write-Host ''
