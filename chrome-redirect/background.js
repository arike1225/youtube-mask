/* 유튜브 도파민 지킴이 연결기
   크롬에서 유튜브 주소로 들어가면
     1) '유튜브 도파민 지킴이' 앱을 띄우고 (네이티브 메시징)
     2) 그 탭을 닫습니다.
   → 유튜브는 앱에서만 볼 수 있게 됩니다.

   네이티브 연결이 없으면 ytmask:// 주소로 앱을 여는 방법으로 한 번 더 시도합니다.
   (둘 다 설치-크롬연결.ps1 이 등록합니다.) */

const NATIVE_HOST = 'com.youtubemask.launcher';

// www.youtube.com / m.youtube.com / music.youtube.com / youtu.be
const YOUTUBE = /^https?:\/\/([a-z0-9-]+\.)*(youtube\.com|youtu\.be)(\/|\?|$)/i;

// 같은 탭을 여러 번 처리하지 않도록 잠깐 기억해 둡니다.
const handling = new Set();

function isYouTube(url) {
  return typeof url === 'string' && YOUTUBE.test(url);
}

async function closeTab(tabId) {
  try { await chrome.tabs.remove(tabId); } catch (e) { /* 이미 닫혔으면 무시 */ }
}

async function openInApp(tabId, url) {
  if (handling.has(tabId)) return;
  handling.add(tabId);
  setTimeout(() => handling.delete(tabId), 4000);

  try {
    // 1순위: 네이티브 메시징으로 앱 실행 (창이 뜨지 않고 조용히 실행됩니다)
    const reply = await chrome.runtime.sendNativeMessage(NATIVE_HOST, { url: url });

    // 관리자 모드에서 앱을 꺼 두었으면 탭을 그대로 둡니다(브라우저에서 그냥 봅니다).
    if (reply && reply.appOff) return;

    await closeTab(tabId);
    return;
  } catch (e) {
    console.warn('네이티브 실행 실패, ytmask:// 로 다시 시도합니다:', e && e.message);
  }

  // 2순위: 사용자 지정 주소(ytmask://)로 앱 실행
  try {
    await chrome.tabs.update(tabId, { url: 'ytmask://open?u=' + encodeURIComponent(url) });
    // 프로토콜 실행이 끝날 시간을 준 뒤 탭을 닫습니다.
    setTimeout(() => closeTab(tabId), 2000);
  } catch (e) {
    await closeTab(tabId);
  }
}

// 주소가 정해지는 순간(로딩 시작 전)에 가로챕니다.
chrome.tabs.onUpdated.addListener((tabId, info, tab) => {
  const url = info.url || (tab && tab.url);
  if (isYouTube(url)) openInApp(tabId, url);
});

// 새 탭/새 창으로 유튜브를 여는 경우
chrome.tabs.onCreated.addListener((tab) => {
  const url = tab.pendingUrl || tab.url;
  if (isYouTube(url)) openInApp(tab.id, url);
});

// 크롬을 켤 때 이미 유튜브 탭이 떠 있는 경우
chrome.runtime.onStartup.addListener(async () => {
  try {
    const tabs = await chrome.tabs.query({});
    for (const t of tabs) {
      if (isYouTube(t.url || t.pendingUrl)) openInApp(t.id, t.url || t.pendingUrl);
    }
  } catch (e) { /* 무시 */ }
});
