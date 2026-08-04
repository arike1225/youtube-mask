/* 유튜브 추천목록 Curtain (Windows) — 콘텐츠 스크립트
   ● 영상 시청(/watch) 페이지에서 오른쪽 추천 목록이 있을 때만 동작합니다.
   ● 쇼츠(/shorts) 시청 중에는 위/아래로 넘겨 다음 영상 보는 것을 막습니다.
   ● 홈·검색·구독 등 그 외 화면에서는 아무것도 하지 않습니다.
   ● 잠금(locked)이 켜져 있으면 Curtain이 강제로 유지됩니다. */

const DEFAULTS = {
  hideSidebar: true,
  expandPlayer: true,
  hideEndscreen: true,
  hidePause: true,
  blockShortsScroll: true,
  // 잠금
  locked: false,
  pinHash: ''
};

// 시청(/watch) 페이지에서만 쓰는 클래스
const CLASS_MAP = {
  hideSidebar: 'ysc-hide-sidebar',
  expandPlayer: 'ysc-expand',
  hideEndscreen: 'ysc-hide-endscreen',
  hidePause: 'ysc-hide-pause'
};

const SHORTS_CLASS = 'ysc-shorts-lock';

// 영상 시청 페이지인지 판별합니다. (youtube.com/watch?...)
function isWatchPage() {
  return location.pathname === '/watch';
}

// 쇼츠를 보고 있는지 판별합니다. (youtube.com/shorts/...)
// 홈·검색 결과에 섞여 나오는 쇼츠 목록은 주소가 바뀌지 않으므로 해당되지 않습니다.
function isShortsPage() {
  return location.pathname.indexOf('/shorts') === 0;
}

// 잠금 시에는 이 값들을 강제로 켭니다(자녀가 우회하지 못하도록).
function effective(settings) {
  const s = { ...settings };
  if (s.locked) {
    s.hideSidebar = true;
    s.hideEndscreen = true;
    s.hidePause = true;
    s.blockShortsScroll = true;
  }
  return s;
}

function apply(rawSettings) {
  const root = document.documentElement;
  if (!root) return;

  const settings = effective(rawSettings);
  const watch = isWatchPage();
  const shorts = isShortsPage();

  // 시청 페이지가 아니면(홈/검색/구독 등) 앱이 동작하지 않습니다.
  Object.keys(CLASS_MAP).forEach((key) => {
    const on = settings[key] !== undefined ? settings[key] : DEFAULTS[key];
    root.classList.toggle(CLASS_MAP[key], watch && !!on);
  });

  root.classList.toggle(SHORTS_CLASS, shorts && !!settings.blockShortsScroll);
  root.classList.toggle('ysc-locked', (watch || shorts) && !!settings.locked);

  if (!root.classList.contains('ysc-hide-sidebar')) {
    root.classList.remove('ysc-expand');
  }
  if (!watch && !shorts) {
    root.classList.remove('ysc-panel-open');
    return;
  }

  window.dispatchEvent(new Event('resize'));
}

function refresh() {
  chrome.storage.sync.get(DEFAULTS, apply);
}

// 첫 화면 깜빡임 방지: 저장값을 읽기 전에 (시청 페이지라면) 기본값을 미리 적용.
apply(DEFAULTS);
refresh();

chrome.storage.onChanged.addListener((changes, area) => {
  if (area === 'sync') refresh();
});

// 유튜브는 새로고침 없이 페이지를 이동하므로, 이동할 때마다 다시 판단합니다.
window.addEventListener('yt-navigate-finish', refresh);

/* ============================================================
   쇼츠 연속 시청 막기
   위 CSS 는 넘기기 버튼과 스크롤을 잠그고, 여기서는 휠·키보드·스와이프로
   다음 쇼츠로 넘어가는 것을 막습니다.
   ============================================================ */

const SHORTS_KEYS = ['ArrowDown', 'ArrowUp', 'PageDown', 'PageUp', 'Home', 'End'];

// 쇼츠 화면을 넘기는 컨테이너들 — 여기서 일어난 스크롤은 막습니다.
const REEL_TAGS = ['YTD-SHORTS', 'YTD-REEL-VIDEO-RENDERER', 'YTM-SHORTS-CONTAINER'];
const REEL_IDS = ['shorts-container', 'shorts-inner-container'];

function shortsLockOn() {
  return isShortsPage() && document.documentElement.classList.contains(SHORTS_CLASS);
}

// 글자를 입력하는 중이면(검색창·댓글 등) 키를 가로채지 않습니다.
function isTyping(el) {
  if (!el || el.nodeType !== 1) return false;
  const tag = el.tagName;
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || el.isContentEditable === true;
}

// 댓글처럼 '스스로 스크롤되는' 영역 안에서는 휠을 살려둡니다.
// 단, 쇼츠를 넘기는 컨테이너를 먼저 만나면 막습니다.
function allowsOwnScroll(target) {
  let el = target;
  let depth = 0;
  while (el && el.nodeType === 1 && depth++ < 20) {
    if (REEL_TAGS.indexOf(el.tagName) !== -1) return false;
    if (el.id && REEL_IDS.indexOf(el.id) !== -1) return false;
    try {
      const style = getComputedStyle(el);
      const oy = style.overflowY;
      if ((oy === 'auto' || oy === 'scroll') && el.scrollHeight > el.clientHeight + 4) return true;
    } catch (e) { /* 무시 */ }
    el = el.parentElement || (el.parentNode && el.parentNode.host) || null;
  }
  return false;
}

function block(e) {
  // 아래쪽(유튜브 자신)으로 이벤트가 내려가지 않게 캡처 단계에서 끊습니다.
  e.stopImmediatePropagation();
  e.stopPropagation();
  if (e.cancelable) e.preventDefault();
}

function onScrollGesture(e) {
  if (!shortsLockOn()) return;
  if (allowsOwnScroll(e.target)) return;
  block(e);
}

function onKey(e) {
  if (!shortsLockOn()) return;
  if (isTyping(e.target) || isTyping(document.activeElement)) return;
  if (SHORTS_KEYS.indexOf(e.key) === -1) return;
  block(e);
}

const CAPTURE = { capture: true, passive: false };
window.addEventListener('wheel', onScrollGesture, CAPTURE);
window.addEventListener('mousewheel', onScrollGesture, CAPTURE);
window.addEventListener('touchmove', onScrollGesture, CAPTURE);
window.addEventListener('keydown', onKey, true);
window.addEventListener('keyup', onKey, true);

// 채팅·자막·Gemini(Ask) 패널이 열리면 사이드바 자리를 잠시 되살립니다.
// 패널이 #secondary 밖(1열 레이아웃 등)에 붙는 경우도 있으므로 페이지 전체에서 찾습니다.
// 자리가 되살아나도 추천 목록 자체는 hide.css 가 계속 가리므로 잠금 중에도 안전합니다.
const PANEL_SELECTOR =
  'ytd-live-chat-frame:not([collapsed]), ytd-engagement-panel-section-list-renderer[visibility="ENGAGEMENT_PANEL_VISIBILITY_EXPANDED"]';

function syncPanelState() {
  const root = document.documentElement;
  if (!root || !isWatchPage()) return;
  const hasPanel = !!document.querySelector(PANEL_SELECTOR);
  if (root.classList.contains('ysc-panel-open') === hasPanel) return;
  root.classList.toggle('ysc-panel-open', hasPanel);
  // 패널이 열리고 닫힐 때 영상 확대가 켜졌다 꺼지므로, 바뀐 크기에 맞춰
  // 유튜브가 패널 높이를 다시 계산하도록 알려 줍니다(잘림 방지).
  window.dispatchEvent(new Event('resize'));
}

function watchPanels() {
  syncPanelState();
  const observer = new MutationObserver(syncPanelState);
  observer.observe(document.body, {
    childList: true,
    subtree: true,
    attributes: true,
    attributeFilter: ['visibility', 'collapsed', 'hidden']
  });
}

if (document.body) {
  watchPanels();
} else {
  document.addEventListener('DOMContentLoaded', watchPanels, { once: true });
}
