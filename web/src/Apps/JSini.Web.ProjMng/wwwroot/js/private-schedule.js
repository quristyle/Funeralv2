/**
 * 「내 개인일정」 서랍의 손짓 둘 — 카드 밀기(오른쪽 완료 · 왼쪽 삭제)와 바닥에 닿으면 더 불러오기.
 * 끄는 동안은 브라우저가 혼자 그린다(서버로 왕복하면 카드가 손가락을 늦게 따라온다).
 * 움직이는 값은 인라인 CSS 변수로 싣는다 — Blazor 가 class 를 다시 그리면 JS 가 붙인 클래스가 지워진다.
 */

const attached = new WeakMap();

/** 방향을 가리기 전에 지켜보는 거리. 탭과 끌기를 여기서 가른다. */
const SLOP = 6;

/** 손을 뗀 뒤 제자리로 돌아가는 시간. CSS 의 전환 시간과 같아야 한다. */
const BACK_MS = 180;

/** 바닥까지 이만큼 남으면 다음 쪽을 부른다. */
const NEAR_PX = 240;

const threshold = (width) => Math.min(96, Math.max(48, width * 0.25));

const findScroller = (el) => {
  for (let p = el?.parentElement; p && p !== document.body; p = p.parentElement) {
    if (/(auto|scroll)/.test(getComputedStyle(p).overflowY)) return p;
  }
  return null;
};

export function attach(root, dotnet) {
  if (!root || attached.has(root)) return;

  const state = { busy: false, loading: false, exhausted: false };

  // ── 밀기 ──
  let card = null;
  let pointer = -1;
  let startX = 0;
  let startY = 0;
  let width = 1;
  let dx = 0;
  let decided = false;
  let live = false;
  let dir = 0;
  let draggedAt = 0;

  const set = (el, name, value) => el.style.setProperty(name, value);

  const back = (el) => {
    set(el, '--pm-swipe-ms', `${BACK_MS}ms`);
    set(el, '--pm-swipe', '0px');
    set(el, '--pm-swipe-ready', '0');
    el.style.removeProperty('user-select');
  };

  const forget = () => {
    card = null;
    pointer = -1;
    decided = false;
    live = false;
    dir = 0;
    dx = 0;
  };

  const allows = (el, d) => (d > 0 ? el.dataset.done === '1' : el.dataset.remove === '1');

  const onDown = (e) => {
    if (card || state.busy) return;
    if (e.pointerType === 'mouse' && e.button !== 0) return;

    const el = e.target.closest ? e.target.closest('.pm-private__card[data-swipe]') : null;
    if (!el || !root.contains(el)) return;

    card = el;
    pointer = e.pointerId;
    startX = e.clientX;
    startY = e.clientY;
    width = el.clientWidth || 1;
    decided = false;
    live = false;
    dir = 0;
    dx = 0;
  };

  const onMove = (e) => {
    if (!card || e.pointerId !== pointer) return;

    const mx = e.clientX - startX;
    const my = e.clientY - startY;

    if (!decided) {
      if (Math.abs(mx) < SLOP && Math.abs(my) < SLOP) return;

      decided = true;

      // 세로가 이겼다 — 목록을 굴리려는 것이다.
      if (Math.abs(my) > Math.abs(mx)) {
        forget();
        return;
      }

      dir = mx > 0 ? 1 : -1;

      if (!allows(card, dir)) {
        forget();
        return;
      }

      live = true;
      card.setPointerCapture?.(pointer);
      set(card, 'user-select', 'none');
      set(card, '--pm-swipe-ms', '0ms');
    }

    if (!live) return;

    e.preventDefault();

    // 방향을 바꿔 끌지 못한다 — 완료로 밀던 것이 삭제로 넘어가면 안 된다.
    dx = dir > 0 ? Math.max(0, Math.min(mx, width)) : Math.min(0, Math.max(mx, -width));

    set(card, '--pm-swipe', `${dx}px`);
    set(card, '--pm-swipe-ready', Math.abs(dx) >= threshold(width) ? '1' : '0');
  };

  const commit = async (el, way) => {
    state.busy = true;

    set(el, '--pm-swipe-ms', `${BACK_MS}ms`);
    set(el, '--pm-swipe', `${way * el.clientWidth}px`);
    set(el, '--pm-swipe-ready', '1');

    try {
      await dotnet.invokeMethodAsync('SwipedAsync', Number(el.dataset.id), way > 0 ? 'done' : 'remove');
    } catch {
      // 회로가 닫혔거나 서버가 못 받았다 — 아래에서 제자리로 돌린다.
    } finally {
      state.busy = false;
      // 처리됐으면 카드는 빠졌거나 새 상태로 다시 그려졌다. 어느 쪽이든 띠는 닫는다.
      back(el);
    }
  };

  const release = (e) => {
    if (!card || e.pointerId !== pointer) return;

    const el = card;
    const moved = live;
    const way = dir;
    const done = live && Math.abs(dx) >= threshold(width) && e.type === 'pointerup';

    forget();
    el.style.removeProperty('user-select');

    if (!moved) return;

    draggedAt = Date.now();

    if (!done) {
      back(el);
      return;
    }

    commit(el, way);
  };

  // 끌고 난 뒤 따라오는 click 을 막는다 — 안 막으면 손을 떼는 순간 수정 창이 뜬다.
  const onClick = (e) => {
    if (Date.now() - draggedAt > 250) return;
    e.preventDefault();
    e.stopPropagation();
  };

  root.addEventListener('pointerdown', onDown);
  root.addEventListener('pointermove', onMove, { passive: false });
  root.addEventListener('pointerup', release);
  root.addEventListener('pointercancel', release);
  root.addEventListener('click', onClick, true);

  // ── 바닥에 닿으면 더 불러오기 ──
  const scroller = findScroller(root);

  const nearBottom = () => {
    const sentinel = root.querySelector('.pm-private__sentinel');
    if (!sentinel || !root.isConnected) return false;

    const r = sentinel.getBoundingClientRect();
    // 서랍이 닫혀 화면 밖에 있거나 감춰져 있으면 부르지 않는다.
    if (r.right <= 0 || r.left >= window.innerWidth || (r.width === 0 && r.height === 0)) return false;

    const bottom = scroller ? scroller.getBoundingClientRect().bottom : window.innerHeight;
    return r.top <= bottom + NEAR_PX;
  };

  const maybeLoad = () => {
    if (state.loading || state.exhausted || !nearBottom()) return;

    state.loading = true;
    dotnet.invokeMethodAsync('LoadMoreAsync')
      .then((hasMore) => { state.exhausted = !hasMore; })
      .catch(() => { state.exhausted = true; })
      .finally(() => {
        state.loading = false;
        // 받은 것이 화면을 다 못 채웠으면 굴릴 일이 없어 다시 깰 계기가 없다 — 그림이 선 뒤 한 번 더 본다.
        requestAnimationFrame(() => setTimeout(maybeLoad, 0));
      });
  };

  const onScroll = () => maybeLoad();
  const target = scroller || window;
  target.addEventListener('scroll', onScroll, { passive: true });

  const observer = new IntersectionObserver(() => maybeLoad());
  const sentinel = root.querySelector('.pm-private__sentinel');
  if (sentinel) observer.observe(sentinel);

  attached.set(root, {
    state,
    maybeLoad,
    dispose: () => {
      observer.disconnect();
      target.removeEventListener('scroll', onScroll);
      root.removeEventListener('pointerdown', onDown);
      root.removeEventListener('pointermove', onMove);
      root.removeEventListener('pointerup', release);
      root.removeEventListener('pointercancel', release);
      root.removeEventListener('click', onClick, true);
    },
  });

  maybeLoad();
}

/** 목록을 처음부터 다시 받았다(조건 바꿈 · 서랍 다시 엶). 끝났다는 표시를 풀고 바닥을 한 번 더 본다. */
export function reset(root, hasMore) {
  const a = attached.get(root);
  if (!a) return;

  a.state.exhausted = !hasMore;
  requestAnimationFrame(() => a.maybeLoad());
}

export function detach(root) {
  const a = attached.get(root);
  if (!a) return;

  a.dispose();
  attached.delete(root);
}
