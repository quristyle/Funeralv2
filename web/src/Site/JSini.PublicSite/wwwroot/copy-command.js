// 자료실의 설치 명령 「복사」 단추. 회로가 없는 사이트라 문서에 한 번 걸고 누른 단추에서 명령 칸을 찾는다.
(() => {
  const fallback = (text) => {
    // clipboard API 는 https 에서만 열린다. 개발 장비(http)에서도 되도록 고른 글자를 복사한다.
    const area = document.createElement('textarea');
    area.value = text;
    area.setAttribute('readonly', '');
    area.style.position = 'fixed';
    area.style.opacity = '0';
    document.body.appendChild(area);
    area.select();
    try { document.execCommand('copy'); } finally { area.remove(); }
  };

  document.addEventListener('click', async (event) => {
    const button = event.target.closest('[data-copy]');
    if (!button) return;

    const code = button.closest('.cmd')?.querySelector('.cmd__code');
    if (!code) return;

    const text = code.textContent.trim();
    try {
      if (navigator.clipboard && window.isSecureContext) await navigator.clipboard.writeText(text);
      else fallback(text);
    } catch {
      fallback(text);
    }

    // 단추 속은 그림이라 글자를 갈아 끼우지 않는다 — 보이는 그림은 클래스가 고르고, 낭독기와 풍선 도움말에만 「복사됨」을 적는다.
    const label = button.dataset.label ?? button.getAttribute('aria-label') ?? '';
    button.dataset.label = label;
    const done = button.dataset.copied || label;
    button.setAttribute('aria-label', done);
    button.title = done;
    button.classList.add('cmd__copy--done');
    clearTimeout(button._reset);
    button._reset = setTimeout(() => {
      button.setAttribute('aria-label', label);
      button.title = label;
      button.classList.remove('cmd__copy--done');
    }, 1500);
  });
})();
