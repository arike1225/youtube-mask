const DEFAULTS = {
  hideSidebar: true,
  expandPlayer: true,
  hideEndscreen: true,
  hidePause: true,
  blockShortsScroll: true,
  locked: false,
  pinHash: ''
};

const rows = Array.from(document.querySelectorAll('.row'));
const preview = document.getElementById('preview');
const body = document.body;

// PIN 은 평문으로 저장하지 않고 SHA-256 해시로만 보관합니다.
async function sha256(text) {
  const buf = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return Array.from(new Uint8Array(buf)).map((b) => b.toString(16).padStart(2, '0')).join('');
}

function get() {
  return new Promise((resolve) => chrome.storage.sync.get(DEFAULTS, resolve));
}
function set(obj) {
  return new Promise((resolve) => chrome.storage.sync.set(obj, resolve));
}

function render(settings) {
  body.classList.toggle('is-locked', !!settings.locked);

  // 잠금 시 실제로 적용되는 값(강제 켜짐)을 미리보기에 반영
  const shownHide = settings.locked ? true : settings.hideSidebar;

  rows.forEach((row) => {
    const key = row.dataset.key;
    row.setAttribute('aria-checked', String(!!settings[key]));
  });

  const expandRow = rows.find((r) => r.dataset.key === 'expandPlayer');
  expandRow.toggleAttribute('disabled', !settings.hideSidebar);

  preview.classList.toggle('is-hidden', !!shownHide);
  preview.classList.toggle('is-expanded', !!(settings.hideSidebar && settings.expandPlayer));
  preview.classList.toggle('is-locked', !!settings.locked);

  // 잠금 상태 태그
  const setupTag = document.querySelector('#lockSetup .tag');
  if (setupTag) {
    setupTag.textContent = settings.locked ? '켜짐' : '꺼짐';
    setupTag.classList.toggle('on', !!settings.locked);
    setupTag.classList.toggle('off', !settings.locked);
  }
}

async function load() {
  render(await get());
}

// ---- 설정 토글 ----
rows.forEach((row) => {
  row.addEventListener('click', async () => {
    if (row.hasAttribute('disabled')) return;
    const settings = await get();
    if (settings.locked) return; // 잠금 중에는 설정 변경 불가
    const key = row.dataset.key;
    const next = { ...settings, [key]: !settings[key] };
    await set(next);
    render(next);
  });
});

// ---- 잠금 켜기 ----
document.getElementById('lockBtn').addEventListener('click', async () => {
  const msg = document.getElementById('setupMsg');
  const pin1 = document.getElementById('pin1').value.trim();
  const pin2 = document.getElementById('pin2').value.trim();

  const show = (text, cls) => { msg.textContent = text; msg.className = 'msg ' + cls; };

  if (pin1.length < 4) return show('PIN은 4자리 이상이어야 합니다.', 'err');
  if (pin1 !== pin2) return show('두 PIN이 서로 다릅니다.', 'err');

  const pinHash = await sha256(pin1);
  await set({
    locked: true,
    pinHash,
    // 잠금과 동시에 Curtain을 확실히 켬
    hideSidebar: true,
    hideEndscreen: true,
    hidePause: true,
    blockShortsScroll: true
  });
  document.getElementById('pin1').value = '';
  document.getElementById('pin2').value = '';
  show('잠금이 켜졌습니다. 이제 PIN 없이는 끌 수 없습니다.', 'ok');
  load();
});

// ---- 잠금 해제 ----
document.getElementById('unlockBtn').addEventListener('click', async () => {
  const msg = document.getElementById('unlockMsg');
  const show = (text, cls) => { msg.textContent = text; msg.className = 'msg ' + cls; };
  const pin = document.getElementById('pinUnlock').value.trim();
  if (!pin) return show('PIN을 입력하세요.', 'err');

  const settings = await get();
  const pinHash = await sha256(pin);
  if (pinHash !== settings.pinHash) return show('PIN이 올바르지 않습니다.', 'err');

  await set({ locked: false });
  document.getElementById('pinUnlock').value = '';
  show('잠금이 해제되었습니다.', 'ok');
  load();
});

// Enter 키로 해제
document.getElementById('pinUnlock').addEventListener('keydown', (e) => {
  if (e.key === 'Enter') document.getElementById('unlockBtn').click();
});

load();
