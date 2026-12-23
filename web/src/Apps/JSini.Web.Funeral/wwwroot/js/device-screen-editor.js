// [장비 화면 편집기] — 1920x1080 / 1080x1920 기준 캔버스의 비율 축소, 장식·문구 드래그 이동·크기 조절,
// 팔레트 드롭, 키보드 미세 이동을 브라우저에서 60fps 로 처리하고 놓는 시점에만 회로에 확정 값을 넘긴다.

const instances = new WeakMap();

function round3(value) {
  return Math.round(value * 1000) / 1000;
}

function clamp(value, min, max) {
  return Math.max(min, Math.min(max, value));
}

function norm360(deg) {
  return ((Math.round(deg) % 360) + 360) % 360;
}

function snapRotation(deg, shiftKey, allowSnap) {
  const n = norm360(deg);
  if (shiftKey) {
    return norm360(Math.round(n / 15) * 15);
  }
  if (!allowSnap) return n;
  for (const target of [0, 90, 180, 270, 360]) {
    if (Math.abs(n - target) <= 3) return target % 360;
  }
  return n;
}

function isEditableFocus(target) {
  if (!target || !(target instanceof Element)) return false;
  const tag = target.tagName;
  if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return true;
  if (target.closest('[contenteditable="true"]')) return true;
  if (target.closest('.dxbl-editor')) return true;
  return false;
}

function updateScale(root) {
  const viewport = root.querySelector('.fn-scred__viewport');
  const frame = root.querySelector('.fn-scred__frame');
  const stage = root.querySelector('.fn-scred__stage');
  if (!viewport || !frame || !stage) return;

  const designW = Number(stage.dataset.designW) || 1920;
  const designH = Number(stage.dataset.designH) || 1080;

  const rect = viewport.getBoundingClientRect();
  const availW = Math.max(rect.width - 16, 160);
  const availH = Math.max(rect.height - 16, 120);

  const scale = Math.min(availW / designW, availH / designH, 1);
  const safeScale = scale > 0.05 ? scale : 0.05;

  frame.style.width = `${Math.max(120, Math.round(designW * safeScale))}px`;
  frame.style.height = `${Math.max(90, Math.round(designH * safeScale))}px`;
  stage.style.width = `${designW}px`;
  stage.style.height = `${designH}px`;
  stage.style.transform = `scale(${safeScale})`;
  stage.style.setProperty('--fn-scred-stage-inv-scale', String(1 / safeScale));
}

function snapCoord(value, size, allowSnap) {
  if (!allowSnap) return value;
  const threshold = 0.6;
  // 양 끝과 정중앙(항목 중심 = 50%)에 가볍게 맞춘다.
  const center = value + size / 2;
  if (Math.abs(center - 50) <= threshold) return 50 - size / 2;
  if (Math.abs(value) <= threshold) return 0;
  if (Math.abs(value + size - 100) <= threshold) return 100 - size;
  return value;
}

export function attach(root, dotNetRef) {
  if (!root) return;
  detach(root);

  const state = {
    dotNetRef,
    resizeObserver: null,
    dragSourceId: null,
    active: null,
    cleanup: [],
  };

  const on = (el, event, handler, options) => {
    el.addEventListener(event, handler, options);
    state.cleanup.push(() => el.removeEventListener(event, handler, options));
  };

  const viewport = root.querySelector('.fn-scred__viewport');
  if (viewport && typeof ResizeObserver !== 'undefined') {
    state.resizeObserver = new ResizeObserver(() => updateScale(root));
    state.resizeObserver.observe(viewport);
  }

  updateScale(root);

  function setHud(text, visible) {
    const hud = root.querySelector('.fn-scred__hud');
    if (!hud) return;
    hud.textContent = text || '';
    hud.classList.toggle('is-visible', Boolean(visible));
  }

  function showGuides(snapX, snapY) {
    const gx = root.querySelector('.fn-scred__guide--x');
    const gy = root.querySelector('.fn-scred__guide--y');
    if (gx) gx.classList.toggle('is-visible', Boolean(snapX));
    if (gy) gy.classList.toggle('is-visible', Boolean(snapY));
  }

  // ── 캔버스 내 장식·문구 포인터 이동 · 크기 조절 · 회전 ──
  on(root, 'pointerdown', (evt) => {
    if (evt.button !== 0) return;

    const canvas = root.querySelector('.fn-scred__canvas');
    if (!canvas || canvas.dataset.editable !== 'true') return;

    const rotateEl = evt.target.closest('[data-scred-rotate]');
    const handleEl = evt.target.closest('[data-scred-handle]');
    const itemEl = evt.target.closest('[data-scred-item]');
    if (!itemEl || !canvas.contains(itemEl)) return;

    // 항목 안의 삭제 버튼 등 조작 버튼은 클릭으로 넘긴다.
    if (evt.target.closest('[data-scred-action]')) return;

    evt.preventDefault();
    evt.stopPropagation();

    const mode = rotateEl ? 'rotate' : (handleEl ? handleEl.dataset.scredHandle : 'move');
    const itemType = itemEl.dataset.scredType;
    const itemId = itemEl.dataset.scredId;
    const canvasRect = canvas.getBoundingClientRect();
    if (canvasRect.width <= 0 || canvasRect.height <= 0) return;

    const startLeft = Number(itemEl.dataset.left) || 0;
    const startTop = Number(itemEl.dataset.top) || 0;
    const startWidth = Number(itemEl.dataset.width) || 10;
    const startHeight = Number(itemEl.dataset.height) || 10;
    const startRot = norm360(Number(itemEl.dataset.rot) || 0);
    const deviceRot = norm360(Number(canvas.dataset.deviceRot) || 0);
    const itemRect = itemEl.getBoundingClientRect();
    const innerEl = itemEl.querySelector('.fn-scred__item-inner');

    state.active = {
      pointerId: evt.pointerId,
      mode,
      itemEl,
      innerEl,
      itemType,
      itemId,
      canvasRect,
      centerX: itemRect.left + itemRect.width / 2,
      centerY: itemRect.top + itemRect.height / 2,
      startX: evt.clientX,
      startY: evt.clientY,
      startLeft,
      startTop,
      startWidth,
      startHeight,
      startRot,
      deviceRot,
      curLeft: startLeft,
      curTop: startTop,
      curWidth: startWidth,
      curHeight: startHeight,
      curRot: startRot,
      moved: false,
    };

    try {
      itemEl.setPointerCapture(evt.pointerId);
    } catch {
      // 일부 합성 포인터에서는 캡처를 지원하지 않는다.
    }

    itemEl.classList.add('is-dragging');
  });

  on(window, 'pointermove', (evt) => {
    const a = state.active;
    if (!a || evt.pointerId !== a.pointerId) return;

    const dxPx = evt.clientX - a.startX;
    const dyPx = evt.clientY - a.startY;
    if (!a.moved && Math.hypot(dxPx, dyPx) < 2) return;
    a.moved = true;

    if (a.mode === 'rotate') {
      const rawDeg = Math.atan2(evt.clientY - a.centerY, evt.clientX - a.centerX) * (180 / Math.PI) + 90;
      const itemDeg = snapRotation(rawDeg - a.deviceRot, evt.shiftKey, !evt.altKey);
      const totalDeg = norm360(itemDeg + a.deviceRot);
      a.curRot = itemDeg;
      a.itemEl.style.setProperty('--fn-item-rot', `${totalDeg}deg`);
      if (a.innerEl) {
        a.innerEl.style.position = '';
        a.innerEl.style.inset = '';
        a.innerEl.style.top = '';
        a.innerEl.style.left = '';
        a.innerEl.style.width = '';
        a.innerEl.style.height = '';
        a.innerEl.style.transform = `rotate(${totalDeg}deg)`;
      }
      setHud(`회전 ${itemDeg}°`, true);
      return;
    }

    const dxPct = (dxPx / a.canvasRect.width) * 100;
    const dyPct = (dyPx / a.canvasRect.height) * 100;
    const minW = a.itemType === 'overlay' ? 5 : 1;
    const minH = a.itemType === 'overlay' ? 3 : 1;
    const allowSnap = !evt.altKey;

    let left = a.startLeft;
    let top = a.startTop;
    let width = a.startWidth;
    let height = a.startHeight;
    let snappedCenterX = false;
    let snappedCenterY = false;

    if (a.mode === 'move') {
      left = clamp(a.startLeft + dxPct, 0, 100 - width);
      top = clamp(a.startTop + dyPct, 0, 100 - height);
      const snappedL = snapCoord(left, width, allowSnap);
      const snappedT = snapCoord(top, height, allowSnap);
      snappedCenterX = Math.abs(snappedL + width / 2 - 50) < 0.01;
      snappedCenterY = Math.abs(snappedT + height / 2 - 50) < 0.01;
      left = clamp(snappedL, 0, 100 - width);
      top = clamp(snappedT, 0, 100 - height);
    } else {
      const right = a.startLeft + a.startWidth;
      const bottom = a.startTop + a.startHeight;

      if (a.mode.includes('e')) {
        width = clamp(a.startWidth + dxPct, minW, 100 - a.startLeft);
      }
      if (a.mode.includes('s')) {
        height = clamp(a.startHeight + dyPct, minH, 100 - a.startTop);
      }
      if (a.mode.includes('w')) {
        const nextLeft = clamp(a.startLeft + dxPct, 0, right - minW);
        width = right - nextLeft;
        left = nextLeft;
      }
      if (a.mode.includes('n')) {
        const nextTop = clamp(a.startTop + dyPct, 0, bottom - minH);
        height = bottom - nextTop;
        top = nextTop;
      }
    }

    a.curLeft = round3(left);
    a.curTop = round3(top);
    a.curWidth = round3(width);
    a.curHeight = round3(height);

    a.itemEl.style.left = `${a.curLeft}%`;
    a.itemEl.style.top = `${a.curTop}%`;
    a.itemEl.style.width = `${a.curWidth}%`;
    a.itemEl.style.height = `${a.curHeight}%`;

    showGuides(snappedCenterX, snappedCenterY);
    setHud(
      `X ${a.curLeft.toFixed(1)}% · Y ${a.curTop.toFixed(1)}%   ${a.curWidth.toFixed(1)} × ${a.curHeight.toFixed(1)}%`,
      true,
    );
  });

  function finishPointer(evt) {
    const a = state.active;
    if (!a || (evt && evt.pointerId !== a.pointerId)) return;
    state.active = null;

    try {
      a.itemEl.releasePointerCapture(a.pointerId);
    } catch {
      // 이미 해제됨
    }

    a.itemEl.classList.remove('is-dragging');
    showGuides(false, false);
    setHud('', false);

    if (a.moved && a.mode === 'rotate') {
      a.itemEl.dataset.rot = String(a.curRot);
      state.dotNetRef.invokeMethodAsync(
        'OnItemRotationCommitted',
        a.itemType,
        a.itemId,
        a.curRot,
      );
    } else if (a.moved) {
      a.itemEl.dataset.left = String(a.curLeft);
      a.itemEl.dataset.top = String(a.curTop);
      a.itemEl.dataset.width = String(a.curWidth);
      a.itemEl.dataset.height = String(a.curHeight);
      state.dotNetRef.invokeMethodAsync(
        'OnItemGeometryCommitted',
        a.itemType,
        a.itemId,
        a.curLeft,
        a.curTop,
        a.curWidth,
        a.curHeight,
      );
    } else {
      state.dotNetRef.invokeMethodAsync('OnItemSelected', a.itemType, a.itemId);
    }
  }

  on(window, 'pointerup', finishPointer);
  on(window, 'pointercancel', finishPointer);

  // ── 팔레트 장식 → 캔버스 드래그 앤 드롭 ──
  on(root, 'dragstart', (evt) => {
    const src = evt.target.closest('[data-scred-source-id]');
    if (!src) return;
    const sourceId = src.dataset.scredSourceId;
    if (!sourceId) return;

    state.dragSourceId = sourceId;
    if (evt.dataTransfer) {
      evt.dataTransfer.effectAllowed = 'copy';
      evt.dataTransfer.setData('text/plain', sourceId);
    }

    const canvas = root.querySelector('.fn-scred__canvas');
    if (canvas) canvas.classList.add('is-drop-ready');
  });

  on(root, 'dragend', () => {
    state.dragSourceId = null;
    const canvas = root.querySelector('.fn-scred__canvas');
    if (canvas) canvas.classList.remove('is-drop-ready', 'is-drop-over');
  });

  on(root, 'dragover', (evt) => {
    const canvas = root.querySelector('.fn-scred__canvas');
    if (!canvas || canvas.dataset.editable !== 'true') return;
    if (!canvas.contains(evt.target)) return;

    evt.preventDefault();
    if (evt.dataTransfer) evt.dataTransfer.dropEffect = 'copy';
    canvas.classList.add('is-drop-over');
  });

  on(root, 'dragleave', (evt) => {
    const canvas = root.querySelector('.fn-scred__canvas');
    if (!canvas) return;
    if (evt.target === canvas) canvas.classList.remove('is-drop-over');
  });

  on(root, 'drop', (evt) => {
    const canvas = root.querySelector('.fn-scred__canvas');
    if (!canvas || canvas.dataset.editable !== 'true') return;
    if (!canvas.contains(evt.target)) return;

    evt.preventDefault();
    canvas.classList.remove('is-drop-ready', 'is-drop-over');

    const sourceId = state.dragSourceId || (evt.dataTransfer ? evt.dataTransfer.getData('text/plain') : '');
    state.dragSourceId = null;
    if (!sourceId) return;

    const rect = canvas.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) return;

    const xPct = round3(clamp(((evt.clientX - rect.left) / rect.width) * 100, 0, 100));
    const yPct = round3(clamp(((evt.clientY - rect.top) / rect.height) * 100, 0, 100));

    state.dotNetRef.invokeMethodAsync('OnDecorationDropped', sourceId, xPct, yPct);
  });

  // ── 키보드 미세 이동 · 삭제 ──
  on(root, 'keydown', (evt) => {
    const canvas = root.querySelector('.fn-scred__canvas');
    if (!canvas || canvas.dataset.editable !== 'true') return;
    if (isEditableFocus(evt.target)) return;

    const step = evt.shiftKey ? 2 : 0.5;
    if (evt.key === 'ArrowLeft') {
      evt.preventDefault();
      state.dotNetRef.invokeMethodAsync('OnKeyNudge', -step, 0);
    } else if (evt.key === 'ArrowRight') {
      evt.preventDefault();
      state.dotNetRef.invokeMethodAsync('OnKeyNudge', step, 0);
    } else if (evt.key === 'ArrowUp') {
      evt.preventDefault();
      state.dotNetRef.invokeMethodAsync('OnKeyNudge', 0, -step);
    } else if (evt.key === 'ArrowDown') {
      evt.preventDefault();
      state.dotNetRef.invokeMethodAsync('OnKeyNudge', 0, step);
    } else if (evt.key === 'Delete' || evt.key === 'Backspace') {
      evt.preventDefault();
      state.dotNetRef.invokeMethodAsync('OnKeyDelete');
    } else if (evt.key === 'Escape') {
      evt.preventDefault();
      state.dotNetRef.invokeMethodAsync('OnKeyEscape');
    }
  });

  instances.set(root, state);
}

export function refreshScale(root) {
  if (!root) return;
  updateScale(root);
}

export function detach(root) {
  if (!root) return;
  const state = instances.get(root);
  if (!state) return;

  if (state.resizeObserver) {
    state.resizeObserver.disconnect();
    state.resizeObserver = null;
  }

  for (const fn of state.cleanup) {
    fn();
  }
  state.cleanup = [];
  instances.delete(root);
}
