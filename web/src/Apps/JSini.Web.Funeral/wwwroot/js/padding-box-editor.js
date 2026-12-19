// [시각적 여백 상자 편집기] — 미리보기 틀의 상·하·좌·우 안쪽 테두리를 60fps 로 끌어 여백(%)을 조절하고,
// 손을 뗄 때 한 번만 Blazor 회로에 확정 값을 넘긴다.

const instances = new WeakMap();

function clamp(value, min, max) {
  return Math.max(min, Math.min(max, value));
}

function readState(root) {
  return {
    top: Number(root.dataset.top) || 0,
    bottom: Number(root.dataset.bottom) || 0,
    left: Number(root.dataset.left) || 0,
    right: Number(root.dataset.right) || 0,
    max: Math.max(0, Number(root.dataset.max) || 50),
    linkMode: root.dataset.linkMode || 'individual',
    enabled: root.dataset.enabled !== 'false',
  };
}

function applyDrag(origin, side, rawValue, mode, max) {
  const v = clamp(Math.round(rawValue), 0, max);

  if (mode === 'all') {
    return { top: v, bottom: v, left: v, right: v };
  }

  if (mode === 'symmetric') {
    if (side === 'top' || side === 'bottom') {
      return { ...origin, top: v, bottom: v };
    }
    if (side === 'left' || side === 'right') {
      return { ...origin, left: v, right: v };
    }
  }

  return { ...origin, [side]: v };
}

function hudLabel(side, values, mode) {
  if (mode === 'all') {
    return `전체 ${values[side]}%`;
  }
  if (mode === 'symmetric') {
    return side === 'top' || side === 'bottom'
      ? `상·하 ${values[side]}%`
      : `좌·우 ${values[side]}%`;
  }
  const names = { top: '상', bottom: '하', left: '좌', right: '우' };
  return `${names[side] || ''} ${values[side]}%`;
}

function renderPreview(root, values) {
  const inner = root.querySelector('[data-pad-inner]');
  if (inner) {
    inner.style.inset = `${values.top}% ${values.right}% ${values.bottom}% ${values.left}%`;
  }

  const dim = root.querySelector('[data-pad-dim]');
  if (dim) {
    const w = Math.max(0, 100 - values.left - values.right);
    const h = Math.max(0, 100 - values.top - values.bottom);
    dim.textContent = `${w}% × ${h}%`;
  }

  for (const side of ['top', 'bottom', 'left', 'right']) {
    const input = root.querySelector(`[data-pad-input="${side}"]`);
    if (input && document.activeElement !== input) {
      input.value = String(values[side]);
    }
  }
}

function setHud(root, text, visible) {
  const hud = root.querySelector('[data-pad-hud]');
  if (!hud) return;
  hud.textContent = text || '';
  hud.classList.toggle('is-visible', Boolean(visible));
}

export function attach(root, dotNetRef) {
  if (!root) return;
  detach(root);

  const state = {
    dotNetRef,
    active: null,
    cleanup: [],
  };

  const on = (el, event, handler, options) => {
    el.addEventListener(event, handler, options);
    state.cleanup.push(() => el.removeEventListener(event, handler, options));
  };

  // 숫자 칸에 상한을 넘는 값(예: 999)을 쳐서 서버 값이 이미 상한과 같을 때도 DOM 표시가 상한으로 되돌아가게 맞춘다.
  on(root, 'change', (evt) => {
    const input = evt.target instanceof HTMLInputElement ? evt.target : null;
    if (!input || !input.dataset.padInput) return;
    const current = readState(root);
    const parsed = Number.parseInt(input.value, 10);
    if (Number.isNaN(parsed)) {
      input.value = String(current[input.dataset.padInput] ?? 0);
    } else {
      input.value = String(clamp(parsed, 0, current.max));
    }
  });

  on(root, 'pointerdown', (evt) => {
    if (evt.button !== 0) return;
    const edgeEl = evt.target instanceof Element ? evt.target.closest('[data-pad-edge]') : null;
    if (!edgeEl || !root.contains(edgeEl)) return;

    const current = readState(root);
    if (!current.enabled) return;

    const frame = root.querySelector('[data-pad-frame]');
    if (!frame) return;

    const rect = frame.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) return;

    evt.preventDefault();

    const side = edgeEl.dataset.padEdge;
    if (!side) return;

    const origin = {
      top: current.top,
      bottom: current.bottom,
      left: current.left,
      right: current.right,
    };

    state.active = {
      pointerId: evt.pointerId,
      edgeEl,
      side,
      rect,
      max: current.max,
      linkMode: current.linkMode,
      origin,
      latest: { ...origin },
    };

    root.classList.add('is-dragging');
    edgeEl.classList.add('is-active');
    setHud(root, hudLabel(side, origin, current.linkMode), true);

    try {
      edgeEl.setPointerCapture(evt.pointerId);
    } catch {
      // 일부 테스트 환경·가상 포인터는 capture 를 지원하지 않는다.
    }
  });

  on(window, 'pointermove', (evt) => {
    const active = state.active;
    if (!active || evt.pointerId !== active.pointerId) return;

    evt.preventDefault();

    const { rect, side, origin, linkMode, max } = active;
    let raw = 0;
    if (side === 'top') {
      raw = ((evt.clientY - rect.top) / rect.height) * 100;
    } else if (side === 'bottom') {
      raw = ((rect.bottom - evt.clientY) / rect.height) * 100;
    } else if (side === 'left') {
      raw = ((evt.clientX - rect.left) / rect.width) * 100;
    } else if (side === 'right') {
      raw = ((rect.right - evt.clientX) / rect.width) * 100;
    }

    const next = applyDrag(origin, side, raw, linkMode, max);
    active.latest = next;
    renderPreview(root, next);
    setHud(root, hudLabel(side, next, linkMode), true);
  });

  const finishDrag = (evt, cancel) => {
    const active = state.active;
    if (!active || (evt && evt.pointerId !== active.pointerId)) return;

    state.active = null;
    root.classList.remove('is-dragging');
    active.edgeEl.classList.remove('is-active');
    setHud(root, '', false);

    try {
      if (active.edgeEl.hasPointerCapture(active.pointerId)) {
        active.edgeEl.releasePointerCapture(active.pointerId);
      }
    } catch {
      // ignore
    }

    if (cancel) {
      renderPreview(root, active.origin);
      return;
    }

    const { origin, latest } = active;
    const changed =
      origin.top !== latest.top ||
      origin.bottom !== latest.bottom ||
      origin.left !== latest.left ||
      origin.right !== latest.right;

    if (changed && state.dotNetRef) {
      state.dotNetRef
        .invokeMethodAsync('CommitDrag', latest.top, latest.bottom, latest.left, latest.right)
        .catch(() => {});
    }
  };

  on(window, 'pointerup', (evt) => finishDrag(evt, false));
  on(window, 'pointercancel', (evt) => finishDrag(evt, true));
  on(window, 'keydown', (evt) => {
    if (evt.key === 'Escape' && state.active) {
      evt.preventDefault();
      finishDrag(null, true);
    }
  });

  instances.set(root, state);
}

export function detach(root) {
  if (!root) return;
  const state = instances.get(root);
  if (!state) return;

  for (const fn of state.cleanup) {
    fn();
  }
  instances.delete(root);
}
