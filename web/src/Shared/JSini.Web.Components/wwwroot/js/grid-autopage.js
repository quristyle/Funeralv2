// 표(CommGrd)의 한 쪽 줄 수 「자동」 — 표가 화면에 보이는 높이에 들어가는 줄 수를 재어 C# 에 알린다.
//
// 줄이 들어갈 자리 = 구르는 칸의 높이 − 칸 머리(thead) − 꼬리(tfoot).
// 판이 높이를 주는 표(CommCont 안)는 구르는 칸이 이미 그 높이로 묶여 있다. 높이를 안 주는 표는
// max-height(--commgrd-max-height)까지 자랄 수 있으므로 남은 만큼을 더한다 — 안 더하면
// 지금 깔린 줄 수가 곧 답이 되어 처음 값에서 영영 안 움직인다.
//
// 줄 높이는 그려진 자료 줄(tr[data-visible-index])의 평균이다. 줄이 없으면(빈 표) 재지 않는다.

const watched = new WeakMap();
const MAX = 500;

/** 표를 담은 구르는 칸. 클래스 이름 대신 성질(넘침을 가두는 칸)로 찾는다 — 이름은 판올림마다 바뀔 수 있다. */
function viewerOf(table, grid) {
    for (let el = table.parentElement; el && el !== grid; el = el.parentElement) {
        const oy = getComputedStyle(el).overflowY;
        if (oy === 'auto' || oy === 'scroll' || oy === 'hidden') return el;
    }

    return table.parentElement;
}

export function measure(root) {
    const grid = root.querySelector(':scope > .dxbl-grid');
    if (!grid || grid.offsetHeight === 0) return 0;

    const rows = grid.querySelectorAll('tbody > tr[data-visible-index]');
    if (!rows.length) return 0;

    let sum = 0;
    for (const row of rows) sum += row.getBoundingClientRect().height;

    const rowHeight = sum / rows.length;
    if (!(rowHeight >= 8)) return 0;

    const table = rows[0].closest('table');
    const viewer = viewerOf(table, grid);
    const part = el => (el && viewer.contains(el) ? el.getBoundingClientRect().height : 0);

    let room = viewer.clientHeight - part(table.tHead) - part(table.tFoot);

    const max = parseFloat(getComputedStyle(grid).maxHeight);
    if (Number.isFinite(max)) room += Math.max(0, max - grid.getBoundingClientRect().height);

    return Math.min(MAX, Math.max(1, Math.floor((room + 1) / rowHeight)));
}

export function watch(root, ref) {
    if (!root || watched.has(root)) return;

    const state = { ref, last: 0, queued: false };

    const run = () => {
        state.queued = false;

        if (!root.isConnected) {
            unwatch(root);
            return;
        }

        const rows = measure(root);
        if (rows > 0 && rows !== state.last) {
            state.last = rows;
            ref.invokeMethodAsync('AutoRowsMeasured', rows).catch(() => {});
        }
    };

    // 줄을 바꿔 그리면 변이가 수십 번 오므로 한 그림에 한 번만 잰다.
    const schedule = () => {
        if (state.queued) return;
        state.queued = true;
        requestAnimationFrame(run);
    };

    state.sizes = new ResizeObserver(schedule);
    state.sizes.observe(root);
    state.tree = new MutationObserver(schedule);
    state.tree.observe(root, { childList: true, subtree: true });

    // vh 로 묶은 상한은 창 높이를 따라 바뀌는데 표 자신의 크기는 그대로일 수 있다.
    state.resize = schedule;
    window.addEventListener('resize', schedule);

    watched.set(root, state);
    schedule();
}

export function unwatch(root) {
    const state = root && watched.get(root);
    if (!state) return;

    state.sizes.disconnect();
    state.tree.disconnect();
    window.removeEventListener('resize', state.resize);
    watched.delete(root);
}
