/* 단축키(기본 Alt+Shift+H)로 Curtain을 켜고 끕니다.
   단, 잠금(locked)이 켜져 있으면 무시합니다. */

chrome.commands.onCommand.addListener((command) => {
  if (command !== 'toggle-sidebar') return;
  chrome.storage.sync.get({ hideSidebar: true, locked: false }, ({ hideSidebar, locked }) => {
    if (locked) return; // 잠금 중에는 단축키로 끌 수 없습니다.
    chrome.storage.sync.set({ hideSidebar: !hideSidebar });
  });
});
