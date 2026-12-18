// [영정사진 편집] — 고른 사진을 브라우저 안에서 열어 비율대로 자르고, 90° 돌리기·뒤집기·밝기·대비·채도·흑백을 입혀
// 결과 한 장(JPEG)만 회로로 넘긴다. 끌기·크기 조절은 여기서 끝내고 서버로 pointermove 를 보내지 않는다.
//
// 좌표는 「돌리고 뒤집은 뒤의 그림」의 원래 픽셀이다(crop.x · y · w · h). 화면에는 그것을 scale 만큼 줄여 그린다.
// 미리보기의 색 보정은 CSS filter 로, 내보내기는 픽셀을 직접 고친다 — 캔버스 filter 는 사파리가 안 받는다.

const instances = new WeakMap();
const MIN_BOX = 24; // 화면 픽셀 — 이보다 작게 줄이면 손잡이가 서로 겹쳐 다시 못 잡는다.

function clamp(v, min, max) {
  return Math.max(min, Math.min(max, v));
}

function parseRatio(key, st) {
  if (key === 'free') return null;
  if (key === 'original') return st.img ? rotatedSize(st).w / rotatedSize(st).h : null;
  const m = /^(\d+(?:\.\d+)?):(\d+(?:\.\d+)?)$/.exec(key || '');
  return m ? Number(m[1]) / Number(m[2]) : null;
}

function rotatedSize(st) {
  const w = st.img.naturalWidth;
  const h = st.img.naturalHeight;
  return st.rot % 180 === 0 ? { w, h } : { w: h, h: w };
}

/** 비율에 맞는 가장 큰 칸을 그림 가운데에 둔다. */
function fitCrop(st) {
  if (!st.img) return;
  const { w, h } = rotatedSize(st);
  const r = parseRatio(st.ratioKey, st);
  if (!r) {
    st.crop = { x: 0, y: 0, w, h };
    return;
  }
  let cw = w;
  let ch = cw / r;
  if (ch > h) {
    ch = h;
    cw = ch * r;
  }
  st.crop = { x: (w - cw) / 2, y: (h - ch) / 2, w: cw, h: ch };
}

/** 그림 좌표계 → 돌리고 뒤집은 좌표계로 옮기는 변환을 건다. */
function applyTransform(ctx, st) {
  const { w, h } = rotatedSize(st);
  ctx.translate(w / 2, h / 2);
  ctx.scale(st.flipH ? -1 : 1, st.flipV ? -1 : 1);
  ctx.rotate((st.rot * Math.PI) / 180);
  ctx.drawImage(st.img, -st.img.naturalWidth / 2, -st.img.naturalHeight / 2);
}

function cssFilter(st) {
  const a = st.adj;
  return `brightness(${a.brightness}%) contrast(${a.contrast}%) saturate(${a.saturate}%)${st.gray ? ' grayscale(100%)' : ''}`;
}

function layout(root) {
  const st = instances.get(root);
  if (!st || !st.img) return;
  const stage = root.querySelector('[data-pedit-stage]');
  const canvas = root.querySelector('[data-pedit-canvas]');
  if (!stage || !canvas) return;

  const availW = stage.clientWidth - 24; // 판의 좌우 여백(12px)을 뺀다
  const availH = Math.max(160, Math.min(window.innerHeight * 0.55, 560));
  if (availW <= 0) return; // 감춰진 동안은 셀 수 없다 — 다시 설 때 ResizeObserver 가 부른다.

  const { w, h } = rotatedSize(st);
  st.scale = Math.min(availW / w, availH / h, 1);
  const dw = Math.max(1, Math.round(w * st.scale));
  const dh = Math.max(1, Math.round(h * st.scale));

  const dpr = window.devicePixelRatio || 1;
  canvas.width = Math.round(dw * dpr);
  canvas.height = Math.round(dh * dpr);
  canvas.style.width = `${dw}px`;
  canvas.style.height = `${dh}px`;
  canvas.style.filter = cssFilter(st);

  const ctx = canvas.getContext('2d');
  ctx.save();
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  ctx.scale(st.scale * dpr, st.scale * dpr);
  ctx.imageSmoothingQuality = 'high';
  applyTransform(ctx, st);
  ctx.restore();

  placeBox(root);
}

function placeBox(root) {
  const st = instances.get(root);
  const box = root.querySelector('[data-pedit-box]');
  const canvas = root.querySelector('[data-pedit-canvas]');
  if (!st || !st.img || !box || !canvas) return;
  const s = st.scale;
  box.style.left = `${canvas.offsetLeft + st.crop.x * s}px`;
  box.style.top = `${canvas.offsetTop + st.crop.y * s}px`;
  box.style.width = `${st.crop.w * s}px`;
  box.style.height = `${st.crop.h * s}px`;
  writeInfo(root);
}

function outputSize(st, maxSide) {
  const cw = Math.max(1, Math.round(st.crop.w));
  const ch = Math.max(1, Math.round(st.crop.h));
  const k = Math.min(1, maxSide / Math.max(cw, ch));
  return { w: Math.max(1, Math.round(cw * k)), h: Math.max(1, Math.round(ch * k)) };
}

function writeInfo(root) {
  const st = instances.get(root);
  const info = root.querySelector('[data-pedit-info]');
  if (!st || !info || !st.img) return;
  const sel = root.querySelector('.fn-pedit__size select');
  const maxSide = Number(sel?.value) || 2000;
  const o = outputSize(st, maxSide);
  const src = rotatedSize(st);
  info.textContent = `원본 ${src.w}×${src.h} → 결과 ${o.w}×${o.h}`;
}

// ── 끌기 ──

function toImage(st, canvas, clientX, clientY) {
  const rect = canvas.getBoundingClientRect();
  return { x: (clientX - rect.left) / st.scale, y: (clientY - rect.top) / st.scale };
}

function resize(st, handle, p, start) {
  const { w: W, h: H } = rotatedSize(st);
  const r = parseRatio(st.ratioKey, st);
  const min = MIN_BOX / st.scale;
  const c = start;
  const left = c.x;
  const top = c.y;
  const right = c.x + c.w;
  const bottom = c.y + c.h;

  if (!r) {
    let l = left, t = top, rr = right, b = bottom;
    if (handle.includes('w')) l = clamp(p.x, 0, rr - min);
    if (handle.includes('e')) rr = clamp(p.x, l + min, W);
    if (handle.includes('n')) t = clamp(p.y, 0, b - min);
    if (handle.includes('s')) b = clamp(p.y, t + min, H);
    return { x: l, y: t, w: rr - l, h: b - t };
  }

  if (handle.length === 2) {
    // 모서리: 맞은편 모서리를 붙박고 비율대로 늘린다.
    const ax = handle.includes('w') ? right : left;
    const ay = handle.includes('n') ? bottom : top;
    const dirX = handle.includes('w') ? -1 : 1;
    const dirY = handle.includes('n') ? -1 : 1;
    let w = Math.max(Math.abs(p.x - ax), Math.abs(p.y - ay) * r, min);
    let h = w / r;
    const maxW = dirX > 0 ? W - ax : ax;
    const maxH = dirY > 0 ? H - ay : ay;
    if (w > maxW) { w = maxW; h = w / r; }
    if (h > maxH) { h = maxH; w = h * r; }
    return { x: dirX > 0 ? ax : ax - w, y: dirY > 0 ? ay : ay - h, w, h };
  }

  if (handle === 'e' || handle === 'w') {
    const ax = handle === 'w' ? right : left;
    const cy = top + c.h / 2;
    let w = Math.max(Math.abs(p.x - ax), min);
    let h = w / r;
    const maxW = handle === 'e' ? W - ax : ax;
    const maxH = 2 * Math.min(cy, H - cy);
    if (w > maxW) { w = maxW; h = w / r; }
    if (h > maxH) { h = maxH; w = h * r; }
    return { x: handle === 'e' ? ax : ax - w, y: cy - h / 2, w, h };
  }

  const ay = handle === 'n' ? bottom : top;
  const cx = left + c.w / 2;
  let h = Math.max(Math.abs(p.y - ay), min);
  let w = h * r;
  const maxH = handle === 's' ? H - ay : ay;
  const maxW = 2 * Math.min(cx, W - cx);
  if (h > maxH) { h = maxH; w = h * r; }
  if (w > maxW) { w = maxW; h = w / r; }
  return { x: cx - w / 2, y: handle === 's' ? ay : ay - h, w, h };
}

function onPointerDown(root, e) {
  const st = instances.get(root);
  if (!st || !st.img || e.button > 0) return;
  const box = root.querySelector('[data-pedit-box]');
  if (!box || !box.contains(e.target)) return;
  const canvas = root.querySelector('[data-pedit-canvas]');
  const handle = e.target.closest('[data-pedit-handle]')?.dataset.peditHandle || null;

  e.preventDefault();
  box.setPointerCapture?.(e.pointerId);
  st.drag = { id: e.pointerId, handle, start: { ...st.crop }, from: toImage(st, canvas, e.clientX, e.clientY) };
  root.classList.add('fn-pedit--dragging');
}

function onPointerMove(root, e) {
  const st = instances.get(root);
  if (!st || !st.drag || st.drag.id !== e.pointerId) return;
  const canvas = root.querySelector('[data-pedit-canvas]');
  const p = toImage(st, canvas, e.clientX, e.clientY);
  const { w: W, h: H } = rotatedSize(st);

  if (!st.drag.handle) {
    const s = st.drag.start;
    st.crop = {
      x: clamp(s.x + (p.x - st.drag.from.x), 0, W - s.w),
      y: clamp(s.y + (p.y - st.drag.from.y), 0, H - s.h),
      w: s.w,
      h: s.h,
    };
  } else {
    st.crop = resize(st, st.drag.handle, { x: clamp(p.x, 0, W), y: clamp(p.y, 0, H) }, st.drag.start);
  }
  placeBox(root);
}

function onPointerUp(root, e) {
  const st = instances.get(root);
  if (!st || !st.drag || st.drag.id !== e.pointerId) return;
  st.drag = null;
  root.classList.remove('fn-pedit--dragging');
}

// ── 불러오기 ──

function loadSource(root, src, revoke) {
  const st = instances.get(root);
  if (!st) return;
  const img = new Image();
  img.decoding = 'async';
  img.onload = () => {
    if (st.objectUrl && st.objectUrl !== src) URL.revokeObjectURL(st.objectUrl);
    st.objectUrl = revoke ? src : null;
    st.img = img;
    resetEdits(root, false);
    fitCrop(st);
    st.dotnet.invokeMethodAsync('OnImageReady').then(() => requestAnimationFrame(() => layout(root)));
  };
  img.onerror = () => {
    if (revoke) URL.revokeObjectURL(src);
    st.dotnet.invokeMethodAsync('OnImageFailed', '그림 파일이 아니거나 읽을 수 없습니다');
  };
  img.src = src;
}

function resetEdits(root, redraw = true) {
  const st = instances.get(root);
  if (!st) return;
  st.rot = 0;
  st.flipH = false;
  st.flipV = false;
  st.gray = false;
  st.adj = { brightness: 100, contrast: 100, saturate: 100 };
  root.querySelectorAll('[data-pedit-adj]').forEach((input) => {
    input.value = '100';
    syncOutput(root, input);
  });
  root.querySelector('[data-pedit-act="gray"]')?.classList.remove('fn-pedit__tool--on');
  if (redraw && st.img) {
    fitCrop(st);
    layout(root);
  }
}

function syncOutput(root, input) {
  const out = root.querySelector(`[data-pedit-out="${input.dataset.peditAdj}"]`);
  if (out) out.textContent = `${input.value}%`;
}

function onAction(root, act) {
  const st = instances.get(root);
  if (!st || !st.img) return;
  switch (act) {
    case 'rotl': st.rot = (st.rot + 270) % 360; fitCrop(st); break;
    case 'rotr': st.rot = (st.rot + 90) % 360; fitCrop(st); break;
    case 'fliph': st.flipH = !st.flipH; break;
    case 'flipv': st.flipV = !st.flipV; break;
    case 'gray':
      st.gray = !st.gray;
      root.querySelector('[data-pedit-act="gray"]')?.classList.toggle('fn-pedit__tool--on', st.gray);
      break;
    case 'fit': fitCrop(st); break;
    case 'reset': resetEdits(root); return;
    default: return;
  }
  layout(root);
}

// ── 픽셀 보정 (CSS filter 와 같은 식·같은 차례) ──

function adjustPixels(ctx, w, h, st) {
  const a = st.adj;
  if (a.brightness === 100 && a.contrast === 100 && a.saturate === 100 && !st.gray) return;
  const data = ctx.getImageData(0, 0, w, h);
  const d = data.data;
  const b = a.brightness / 100;
  const k = a.contrast / 100;
  const s = a.saturate / 100;
  // saturate 행렬(Filter Effects 규격)
  const m = [
    0.213 + 0.787 * s, 0.715 - 0.715 * s, 0.072 - 0.072 * s,
    0.213 - 0.213 * s, 0.715 + 0.285 * s, 0.072 - 0.072 * s,
    0.213 - 0.213 * s, 0.715 - 0.715 * s, 0.072 + 0.928 * s,
  ];
  for (let i = 0; i < d.length; i += 4) {
    let r = d[i] * b;
    let g = d[i + 1] * b;
    let bl = d[i + 2] * b;
    r = (r - 127.5) * k + 127.5;
    g = (g - 127.5) * k + 127.5;
    bl = (bl - 127.5) * k + 127.5;
    let nr = m[0] * r + m[1] * g + m[2] * bl;
    let ng = m[3] * r + m[4] * g + m[5] * bl;
    let nb = m[6] * r + m[7] * g + m[8] * bl;
    if (st.gray) {
      const y = 0.2126 * nr + 0.7152 * ng + 0.0722 * nb;
      nr = ng = nb = y;
    }
    d[i] = clamp(nr, 0, 255);
    d[i + 1] = clamp(ng, 0, 255);
    d[i + 2] = clamp(nb, 0, 255);
  }
  ctx.putImageData(data, 0, 0);
}

// ── 내보내는 함수들 ──

export function attach(root, dotnet, ratioKey) {
  if (!root || instances.has(root)) return;
  const st = {
    dotnet, ratioKey: ratioKey || 'free', img: null, objectUrl: null,
    rot: 0, flipH: false, flipV: false, gray: false,
    adj: { brightness: 100, contrast: 100, saturate: 100 },
    crop: { x: 0, y: 0, w: 1, h: 1 }, scale: 1, drag: null,
  };
  instances.set(root, st);

  st.onChange = (e) => {
    const input = e.target;
    if (input.matches?.('[data-pedit-file]')) {
      const file = input.files && input.files[0];
      input.value = ''; // 같은 파일을 다시 골라도 change 가 오게
      if (!file) return;
      if (file.type && !file.type.startsWith('image/')) {
        dotnet.invokeMethodAsync('OnImageFailed', '그림 파일이 아닙니다');
        return;
      }
      st.file = file;
      loadSource(root, URL.createObjectURL(file), true);
      // 원본도 보관함에 남긴다 — 바이트는 .NET 이 pickedFile 로 받아 간다.
      dotnet.invokeMethodAsync('OnFilePicked', file.name || null, file.type || null);
    } else if (input.matches?.('.fn-pedit__size select')) {
      writeInfo(root);
    }
  };
  st.onInput = (e) => {
    const input = e.target;
    if (!input.matches?.('[data-pedit-adj]')) return;
    st.adj[input.dataset.peditAdj] = Number(input.value);
    syncOutput(root, input);
    const canvas = root.querySelector('[data-pedit-canvas]');
    if (canvas) canvas.style.filter = cssFilter(st);
  };
  st.onClick = (e) => {
    const btn = e.target.closest?.('[data-pedit-act]');
    if (btn && root.contains(btn)) onAction(root, btn.dataset.peditAct);
  };
  st.onDown = (e) => onPointerDown(root, e);
  st.onMove = (e) => onPointerMove(root, e);
  st.onUp = (e) => onPointerUp(root, e);

  root.addEventListener('change', st.onChange);
  root.addEventListener('input', st.onInput);
  root.addEventListener('click', st.onClick);
  root.addEventListener('pointerdown', st.onDown);
  root.addEventListener('pointermove', st.onMove);
  root.addEventListener('pointerup', st.onUp);
  root.addEventListener('pointercancel', st.onUp);

  const stage = root.querySelector('[data-pedit-stage]');
  if (stage && 'ResizeObserver' in window) {
    st.observer = new ResizeObserver(() => layout(root));
    st.observer.observe(stage);
  }
}

export function detach(root) {
  const st = instances.get(root);
  if (!st) return;
  root.removeEventListener('change', st.onChange);
  root.removeEventListener('input', st.onInput);
  root.removeEventListener('click', st.onClick);
  root.removeEventListener('pointerdown', st.onDown);
  root.removeEventListener('pointermove', st.onMove);
  root.removeEventListener('pointerup', st.onUp);
  root.removeEventListener('pointercancel', st.onUp);
  st.observer?.disconnect();
  if (st.objectUrl) URL.revokeObjectURL(st.objectUrl);
  instances.delete(root);
}

/** 지금 걸린 사진(포털 중계 주소 — 같은 출처라 캔버스가 더럽혀지지 않는다)을 불러온다. */
export function loadUrl(root, url) {
  if (!url) return;
  loadSource(root, url, false);
}

export function setRatio(root, key) {
  const st = instances.get(root);
  if (!st) return;
  st.ratioKey = key;
  if (st.img) {
    fitCrop(st);
    layout(root);
  }
}

export function close(root) {
  const st = instances.get(root);
  if (!st) return;
  if (st.objectUrl) URL.revokeObjectURL(st.objectUrl);
  st.objectUrl = null;
  st.img = null;
  st.file = null;
}

/** 마지막으로 고른 파일의 원본 바이트. .NET 이 보관함에 올린다. 한 번 넘기면 놓는다. */
export async function pickedFile(root) {
  const st = instances.get(root);
  const file = st?.file;
  if (!file) return null;
  st.file = null;
  return new Uint8Array(await file.arrayBuffer());
}

/** 같은 출처(포털 중계) 주소의 파일 바이트. 보관함 전의 사진을 보관함에 옮겨 담을 때 쓴다. */
export async function fetchFile(url) {
  const r = await fetch(url, { credentials: 'same-origin' });
  if (!r.ok) return null;
  return new Uint8Array(await r.arrayBuffer());
}

/** 자른 결과를 JPEG 바이트로 돌려준다. .NET 은 IJSStreamReference 로 받는다(회로 메시지 한도에 안 걸린다). */
export async function exportImage(root, maxSide) {
  const st = instances.get(root);
  if (!st || !st.img) return null;
  const o = outputSize(st, Number(maxSide) || 2000);
  const canvas = document.createElement('canvas');
  canvas.width = o.w;
  canvas.height = o.h;
  const ctx = canvas.getContext('2d');
  ctx.fillStyle = '#fff'; // JPEG 에는 투명이 없다 — 안 깔면 투명한 곳이 검게 나온다.
  ctx.fillRect(0, 0, o.w, o.h);
  ctx.imageSmoothingEnabled = true;
  ctx.imageSmoothingQuality = 'high';
  ctx.save();
  ctx.scale(o.w / st.crop.w, o.h / st.crop.h);
  ctx.translate(-st.crop.x, -st.crop.y);
  applyTransform(ctx, st);
  ctx.restore();
  adjustPixels(ctx, o.w, o.h, st);

  const blob = await new Promise((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.92));
  if (!blob) return null;
  return new Uint8Array(await blob.arrayBuffer());
}
