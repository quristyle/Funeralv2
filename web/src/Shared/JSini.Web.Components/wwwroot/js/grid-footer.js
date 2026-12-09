// 표 아래 띠(.commgrd__footer)의 실제 폭을 재어 페이저 줄이 비워 둘 자리로 알린다 (CommGrd · CommTree 가 함께 쓴다).
//
// 띠는 DevExpress 가 그린 페이저 줄(.dxbl-grid-bottom-panel) 위에 겹쳐 앉는다 —
// DxGrid 에는 그 줄에 끼울 슬롯이 없다. 그래서 페이저 줄은 왼쪽에 띠만큼
// 자리(padding-left = --commgrd-footer-pad)를 비워야 하는데, 띠의 폭은 건수의
// 자릿수 · 권한에 따라 서는 단추 수 · 화면이 끼운 조각(FooterLeft)에 따라 달라
// CSS 가 미리 알 수 없다. 고정 값(18rem)으로 두면 좁은 표에서는 페이저가 띠 밑으로
// 들어가고, 넓은 표에서는 남는 자리가 있는데도 페이저가 줄어든다.
//
// 비워 둔 자리를 뺀 폭이 페이저의 축약 단계(@container commgrd-pager)를 정한다.
// 띠 자신의 축약은 표 폭(@container commgrd-foot)만 보므로, 여기서 값을 바꿔도
// 띠의 폭은 안 바뀌고 되먹임이 생기지 않는다.
//
// 값은 뿌리의 인라인 스타일로 적는다. Blazor 는 그 칸에 style 을 그리지 않으므로
// 다시 그려도 지워지지 않는다.

const PAD = '--commgrd-footer-pad';
const GAP = 6; // 띠와 페이저 사이(px)

/** 뿌리 → 지켜보는 장치. 같은 뿌리를 두 번 지켜보지 않는다. */
const watched = new WeakMap();

function measure(root) {
    const panel = root.querySelector('.dxbl-grid-bottom-panel');
    const footer = root.querySelector(':scope > .commgrd__foot > .commgrd__footer');

    if (!panel || !footer) {
        root.style.removeProperty(PAD);
        return;
    }

    const right = footer.getBoundingClientRect().right;
    const left = panel.getBoundingClientRect().left;

    // 감춰진 판(0 × 0)에서는 잰 값이 뜻이 없다 — 그대로 두고 다시 보일 때 잰다.
    if (footer.offsetWidth === 0 && panel.offsetWidth === 0) return;

    root.style.setProperty(PAD, `${Math.max(0, Math.ceil(right - left)) + GAP}px`);
}

export function watch(root) {
    if (!root || watched.has(root)) return;

    let footer = null;
    let queued = false;

    const run = () => {
        queued = false;

        if (!root.isConnected) {
            unwatch(root);
            return;
        }

        const now = root.querySelector(':scope > .commgrd__foot > .commgrd__footer');
        if (now !== footer) {
            if (footer) sizes.unobserve(footer);
            footer = now;
            if (footer) sizes.observe(footer);
        }

        measure(root);
    };

    // 표가 다시 그려질 때마다 변이가 수십 번 오므로 한 그림에 한 번만 잰다.
    const schedule = () => {
        if (queued) return;
        queued = true;
        requestAnimationFrame(run);
    };

    const sizes = new ResizeObserver(schedule);
    sizes.observe(root);

    // 띠는 건수가 생기고 사라질 때 통째로 서고 걷히며, 페이저 줄도 쪽이 하나가 되면 사라진다.
    const tree = new MutationObserver(schedule);
    tree.observe(root, { childList: true, subtree: true });

    watched.set(root, { sizes, tree });
    run();
}

export function unwatch(root) {
    const w = root && watched.get(root);
    if (!w) return;

    w.sizes.disconnect();
    w.tree.disconnect();
    watched.delete(root);
}
