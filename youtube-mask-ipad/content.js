/* 유튜브 추천목록 Curtain (자녀용 아이패드 전용) — 콘텐츠 스크립트
   ● 설정·저장소·팝업 없음. 끄거나 해제할 방법이 없습니다.
   ● 영상 시청(/watch) 페이지에서만 오른쪽 추천 목록을 항상 가립니다.
   ● 홈·검색 등 그 외 화면에서는 아무것도 하지 않습니다. */

function isWatchPage() {
  return location.pathname === '/watch';
}

function apply() {
  const root = document.documentElement;
  if (!root) return;
  root.classList.toggle('ysc-on', isWatchPage());
}

// document_start 부터 즉시 적용 (첫 화면 깜빡임 방지)
apply();

// 유튜브는 새로고침 없이 이동하므로 이동할 때마다 다시 판단합니다.
window.addEventListener('yt-navigate-finish', apply);
document.addEventListener('DOMContentLoaded', apply);

// 안전장치: 초기 렌더 지연에 대비해 잠깐 동안 반복 적용합니다.
let ticks = 0;
const iv = setInterval(() => {
  apply();
  if (++ticks > 20) clearInterval(iv);
}, 500);
