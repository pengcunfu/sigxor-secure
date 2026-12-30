(() => {
  'use strict';

  const bridge = window.chrome && window.chrome.webview ? window.chrome.webview : null;
  const title = document.getElementById('progressTitle');
  const bar = document.getElementById('progressBar');
  const percent = document.getElementById('progressPercent');

  if (!bridge) return;

  bridge.addEventListener('message', (event) => {
    const message = event.data;
    if (!message || typeof message !== 'object' || message.type !== 'progress') return;

    if (typeof message.title === 'string') {
      title.textContent = message.title;
    }

    const value = Math.max(0, Math.min(100, Number(message.percent) || 0));
    bar.value = value;
    percent.textContent = `${value}%`;
  });

  bridge.postMessage({ type: 'ready' });
})();
