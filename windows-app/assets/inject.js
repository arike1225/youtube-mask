/* 유튜브 도파민 지킴이 (Windows 앱) — 페이지 주입 스크립트
   확장프로그램의 content.js 를 앱용으로 옮긴 것입니다.
   ● 문서가 만들어지는 순간(document-created)에 실행됩니다.
   ● hide.css 내용과 현재 설정값은 빌드/실행 시 아래 자리표시자에 채워집니다.
   ● 영상 시청(/watch) 페이지에서만 동작합니다. */

(function () {
  'use strict';

  var CSS = "__YSC_CSS__";
  var INIT = __YSC_SETTINGS__;

  // 시청(/watch) 페이지에서만 쓰는 클래스
  var CLASS_MAP = {
    hideSidebar: 'ysc-hide-sidebar',
    expandPlayer: 'ysc-expand',
    hideEndscreen: 'ysc-hide-endscreen',
    hidePause: 'ysc-hide-pause'
  };

  var SHORTS_CLASS = 'ysc-shorts-lock';

  // 이미 주입된 문서라면 설정만 갱신하고 끝냅니다.
  if (window.__ysc) {
    window.__ysc.set(INIT);
    return;
  }

  var state = INIT;

  function isWatchPage() {
    return location.pathname === '/watch';
  }

  // 쇼츠를 보고 있는지 판별합니다. (youtube.com/shorts/...)
  // 홈·검색 결과에 섞여 나오는 쇼츠 목록은 주소가 바뀌지 않으므로 해당되지 않습니다.
  function isShortsPage() {
    return location.pathname.indexOf('/shorts') === 0;
  }

  // 잠금 중에는 자녀가 우회하지 못하도록 Curtain을 강제로 켭니다.
  function effective(s) {
    var o = {};
    for (var k in s) { if (Object.prototype.hasOwnProperty.call(s, k)) o[k] = s[k]; }
    if (o.locked) {
      o.hideSidebar = true;
      o.hideEndscreen = true;
      o.hidePause = true;
      o.blockShortsScroll = true;
    }
    return o;
  }

  // <head> 가 아직 없을 수 있으므로 <html> 에라도 붙입니다(CSS 는 그대로 적용됨).
  function injectStyle() {
    var root = document.documentElement;
    if (!root) return;
    var el = document.getElementById('ysc-style');
    if (el) {
      if (el.textContent !== CSS) el.textContent = CSS;
      return;
    }
    el = document.createElement('style');
    el.id = 'ysc-style';
    el.textContent = CSS;
    (document.head || root).appendChild(el);
  }

  function apply() {
    var root = document.documentElement;
    if (!root) return;

    injectStyle();

    var s = effective(state);
    var watch = isWatchPage();
    var shorts = isShortsPage();

    // 시청 페이지가 아니면(홈/검색/구독 등) 아무것도 가리지 않습니다.
    for (var key in CLASS_MAP) {
      if (!Object.prototype.hasOwnProperty.call(CLASS_MAP, key)) continue;
      root.classList.toggle(CLASS_MAP[key], watch && !!s[key]);
    }

    root.classList.toggle(SHORTS_CLASS, shorts && !!s.blockShortsScroll);
    root.classList.toggle('ysc-locked', (watch || shorts) && !!s.locked);

    if (!root.classList.contains('ysc-hide-sidebar')) {
      root.classList.remove('ysc-expand');
    }
    if (!watch && !shorts) {
      root.classList.remove('ysc-panel-open');
      return;
    }

    try { window.dispatchEvent(new Event('resize')); } catch (e) {}
  }

  /* ----------------------------------------------------------
     재생 상태 신호
     앱은 '영상이 실제로 재생되는 동안'에만 남은 시간을 줄입니다.
     멈춰 두거나(일시정지) 시청 화면을 벗어나면 타이머도 함께 멈춥니다.
     시청(/watch)·쇼츠(/shorts) 화면만 셉니다.
     (홈 화면에서 썸네일 위에 잠깐 뜨는 미리보기는 세지 않습니다.)
     ---------------------------------------------------------- */

  var lastPlayState = null;

  function isReallyPlaying() {
    if (!isWatchPage() && !isShortsPage()) return false;
    var vids = document.getElementsByTagName('video');
    for (var i = 0; i < vids.length; i++) {
      var v = vids[i];
      // readyState > 2 : 버퍼링(멈춰서 기다리는 중)은 재생으로 세지 않습니다.
      if (!v.paused && !v.ended && v.readyState > 2) return true;
    }
    return false;
  }

  function reportPlayState() {
    var now = isReallyPlaying();
    if (now === lastPlayState) return;
    try {
      if (window.chrome && window.chrome.webview && window.chrome.webview.postMessage) {
        window.chrome.webview.postMessage(now ? 'ysc:playing' : 'ysc:paused');
        lastPlayState = now;
      }
    } catch (e) { /* 무시 */ }
  }

  // 미디어 이벤트는 위로 전달되지 않으므로 캡처 단계에서 듣습니다(즉시 반영용).
  var mediaEvents = ['playing', 'play', 'pause', 'ended', 'waiting', 'emptied'];
  for (var mi = 0; mi < mediaEvents.length; mi++) {
    document.addEventListener(mediaEvents[mi], function (e) {
      var t = e.target;
      if (t && t.tagName === 'VIDEO') reportPlayState();
    }, true);
  }

  // 영상 요소가 통째로 바뀌거나 이벤트를 놓치는 경우를 대비해 1초마다 실제 상태로 맞춥니다.
  setInterval(reportPlayState, 1000);

  /* ----------------------------------------------------------
     쇼츠 연속 시청 막기
     hide.css 가 넘기기 버튼과 스크롤을 잠그고, 여기서는 휠·키보드·스와이프로
     다음 쇼츠로 넘어가는 것을 막습니다.
     ---------------------------------------------------------- */

  var SHORTS_KEYS = ['ArrowDown', 'ArrowUp', 'PageDown', 'PageUp', 'Home', 'End'];

  // 쇼츠 화면을 넘기는 컨테이너들 — 여기서 일어난 스크롤은 막습니다.
  var REEL_TAGS = ['YTD-SHORTS', 'YTD-REEL-VIDEO-RENDERER', 'YTM-SHORTS-CONTAINER'];
  var REEL_IDS = ['shorts-container', 'shorts-inner-container'];

  function shortsLockOn() {
    return isShortsPage() && document.documentElement.classList.contains(SHORTS_CLASS);
  }

  // 글자를 입력하는 중이면(검색창·댓글 등) 키를 가로채지 않습니다.
  function isTyping(el) {
    if (!el || el.nodeType !== 1) return false;
    var tag = el.tagName;
    return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || el.isContentEditable === true;
  }

  // 댓글처럼 '스스로 스크롤되는' 영역 안에서는 휠을 살려둡니다.
  // 단, 쇼츠를 넘기는 컨테이너를 먼저 만나면 막습니다.
  function allowsOwnScroll(target) {
    var el = target;
    var depth = 0;
    while (el && el.nodeType === 1 && depth++ < 20) {
      if (REEL_TAGS.indexOf(el.tagName) !== -1) return false;
      if (el.id && REEL_IDS.indexOf(el.id) !== -1) return false;
      try {
        var style = getComputedStyle(el);
        var oy = style.overflowY;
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

  var CAPTURE = { capture: true, passive: false };
  window.addEventListener('wheel', onScrollGesture, CAPTURE);
  window.addEventListener('mousewheel', onScrollGesture, CAPTURE);
  window.addEventListener('touchmove', onScrollGesture, CAPTURE);
  window.addEventListener('keydown', onKey, true);
  window.addEventListener('keyup', onKey, true);

  // 채팅·자막·Gemini(Ask) 패널이 열리면 그 자리는 되살립니다.
  // 패널이 #secondary 밖(1열 레이아웃 등)에 붙는 경우도 있어 페이지 전체에서 찾습니다.
  // 자리가 되살아나도 추천 목록 자체는 hide.css 가 계속 가리므로 잠금 중에도 안전합니다.
  var PANEL_SELECTOR =
    'ytd-live-chat-frame:not([collapsed]), ytd-engagement-panel-section-list-renderer[visibility="ENGAGEMENT_PANEL_VISIBILITY_EXPANDED"]';

  function syncPanelState() {
    var root = document.documentElement;
    if (!root || !isWatchPage()) return;
    var hasPanel = !!document.querySelector(PANEL_SELECTOR);
    if (root.classList.contains('ysc-panel-open') === hasPanel) return;
    root.classList.toggle('ysc-panel-open', hasPanel);
    // 패널이 열리고 닫힐 때 영상 확대가 켜졌다 꺼지므로, 바뀐 크기에 맞춰
    // 유튜브가 패널 높이를 다시 계산하도록 알려 줍니다(잘림 방지).
    try { window.dispatchEvent(new Event('resize')); } catch (e) {}
  }

  var panelsWatched = false;
  function watchPanels() {
    if (panelsWatched || !document.body) return;
    panelsWatched = true;
    syncPanelState();
    var observer = new MutationObserver(syncPanelState);
    observer.observe(document.body, {
      childList: true,
      subtree: true,
      attributes: true,
      attributeFilter: ['visibility', 'collapsed', 'hidden']
    });
  }

  window.__ysc = {
    set: function (next) {
      if (next) state = next;
      apply();
    },
    get: function () { return state; }
  };

  // 유튜브는 새로고침 없이 페이지를 이동하므로 이동할 때마다 다시 판단합니다.
  window.addEventListener('yt-navigate-finish', apply, true);
  window.addEventListener('popstate', apply, true);
  window.addEventListener('DOMContentLoaded', function () { apply(); watchPanels(); }, true);
  window.addEventListener('load', function () { apply(); watchPanels(); }, true);

  // yt-navigate-finish 를 놓치는 경우(주소만 바뀌는 이동)를 위한 보조 감시.
  var lastHref = location.href;
  setInterval(function () {
    if (location.href !== lastHref) {
      lastHref = location.href;
      apply();
    }
    watchPanels();
  }, 400);

  // 문서가 아직 만들어지기 전이면 준비될 때까지 기다립니다.
  (function boot() {
    if (!document.documentElement) {
      setTimeout(boot, 4);
      return;
    }
    apply();
    watchPanels();
  })();
})();
