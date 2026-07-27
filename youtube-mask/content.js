/* 유튜브 추천목록 가리개 (Windows) — 콘텐츠 스크립트
   ● 영상 시청(/watch) 페이지에서 오른쪽 추천 목록이 있을 때만 동작합니다.
   ● 홈·검색·구독 등 그 외 화면에서는 아무것도 하지 않습니다.
   ● 부모 잠금(locked)이 켜져 있으면 가리기가 강제로 유지됩니다. */

const DEFAULTS = {
  hideSidebar: true,
  expandPlayer: true,
  hideEndscreen: true,
  hidePause: true,
  // 부모 잠금
  locked: false,
  pinHash: ''
};

const CLASS_MAP = {
  hideSidebar: 'ysc-hide-sidebar',
  expandPlayer: 'ysc-expand',
  hideEndscreen: 'ysc-hide-endscreen',
  hidePause: 'ysc-hide-pause'
};

// 영상 시청 페이지인지 판별합니다. (youtube.com/watch?...)
function isWatchPage() {
  return location.pathname === '/watch';
}

// 잠금 시에는 이 값들을 강제로 켭니다(자녀가 우회하지 못하도록).
function effective(settings) {
  const s = { ...settings };
  if (s.locked) {
    s.hideSidebar = true;
    s.hideEndscreen = true;
    s.hidePause = true;
  }
  return s;
}

function clearAll(root) {
  Object.values(CLASS_MAP).forEach((c) => root.classList.remove(c));
  root.classList.remove('ysc-locked');
}

function apply(rawSettings) {
  const root = document.documentElement;
  if (!root) return;

  // 시청 페이지가 아니면(홈/검색/구독 등) 앱이 동작하지 않습니다.
  if (!isWatchPage()) {
    clearAll(root);
    return;
  }

  const settings = effective(rawSettings);

  Object.keys(CLASS_MAP).forEach((key) => {
    const on = settings[key] !== undefined ? settings[key] : DEFAULTS[key];
    root.classList.toggle(CLASS_MAP[key], !!on);
  });

  root.classList.toggle('ysc-locked', !!settings.locked);

  if (!root.classList.contains('ysc-hide-sidebar')) {
    root.classList.remove('ysc-expand');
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

// 채팅·자막 패널이 열리면 사이드바 자리를 잠시 되살립니다.
// 단, 부모 잠금 중에는 되살리지 않습니다(hide.css 의 ysc-locked 규칙이 우선).
const PANEL_SELECTOR =
  'ytd-live-chat-frame, ytd-engagement-panel-section-list-renderer[visibility="ENGAGEMENT_PANEL_VISIBILITY_EXPANDED"]';

function syncPanelState() {
  const root = document.documentElement;
  if (!root || !isWatchPage()) return;
  const secondary = document.querySelector('#secondary.ytd-watch-flexy');
  const hasPanel = !!(secondary && secondary.querySelector(PANEL_SELECTOR));
  root.classList.toggle('ysc-panel-open', hasPanel);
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
