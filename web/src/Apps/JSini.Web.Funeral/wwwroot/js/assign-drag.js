/* 배정 판(건물별 사용자)의 두 목록 사이 끌어놓기.
   HTML5 끌기(draggable)는 파이어폭스·사파리·손가락에서 갈려 포인터 이벤트로 짓는다.
   끄는 것은 `data-bu-drag`(줄 열쇠), 놓는 자리는 `data-bu-drop`(on · off)이 말하고,
   다른 목록에 놓은 순간에만 `DropFromJs(key, target)` 로 회로에 간다 — 끄는 동안은 왕복이 없다.
   목록이 섰다 사라지므로(기준을 안 고르면 판이 없다) 손잡이는 문서에 한 번 건다. */

const DRAG_SLOP = 5;
const TOUCH_HOLD_MS = 350;

export function attach(dotnet) {
    let press = null;
    let drag = null;

    function clearPress() {
        if (press?.timer) clearTimeout(press.timer);
        press = null;
    }

    function onDown(e) {
        if (e.button !== 0 && e.pointerType === 'mouse') return;
        if (e.target.closest?.('button, a, input')) return;

        const source = e.target.closest?.('[data-bu-drag]');
        if (!source) return;

        clearPress();
        press = { el: source, id: e.pointerId, x: e.clientX, y: e.clientY, ready: e.pointerType !== 'touch' };

        if (!press.ready) {
            const pending = press;
            pending.timer = setTimeout(() => {
                if (press === pending) begin(pending.x, pending.y);
            }, TOUCH_HOLD_MS);
        }
    }

    function begin(x, y) {
        const source = press.el;
        const from = source.closest('[data-bu-drop]');
        const rect = source.getBoundingClientRect();
        const ghost = source.cloneNode(true);

        // 고른 줄을 끌면 그 목록에서 고른 것이 함께 간다 — 몇 개인지 유령에 적는다.
        const picked = source.classList.contains('fn-bu-item--picked')
            ? from?.querySelectorAll('.fn-bu-item--picked').length ?? 1
            : 1;

        ghost.classList.add('fn-bu-ghost');
        ghost.removeAttribute('data-bu-drag');
        ghost.style.width = `${rect.width}px`;
        if (picked > 1) ghost.setAttribute('data-count', String(picked));
        document.body.appendChild(ghost);

        drag = {
            source,
            from,
            pointerId: press.id,
            key: source.getAttribute('data-bu-drag'),
            dx: x - rect.left,
            dy: y - rect.top,
            ghost,
            over: null,
        };

        clearPress();
        source.classList.add('fn-bu-item--dragging');
        document.documentElement.classList.add('fn-bu-dragging');
        move(x, y);
    }

    function targetAt(x, y) {
        const hit = document.elementFromPoint(x, y)?.closest?.('[data-bu-drop]');
        if (!hit || hit === drag.from) return null;
        return hit;
    }

    function move(x, y) {
        drag.ghost.style.transform = `translate(${x - drag.dx}px, ${y - drag.dy}px)`;

        const over = targetAt(x, y);
        if (over === drag.over) return;

        drag.over?.classList.remove('fn-bu-list--over');
        over?.classList.add('fn-bu-list--over');
        drag.over = over;
    }

    function end(commit) {
        const done = drag;
        drag = null;

        done.ghost.remove();
        done.source.classList.remove('fn-bu-item--dragging');
        done.over?.classList.remove('fn-bu-list--over');
        document.documentElement.classList.remove('fn-bu-dragging');

        // 놓은 직후 브라우저가 쏘는 click 이 줄 고르기로 먹지 않게 한 번 삼킨다.
        const swallow = (ev) => { ev.stopPropagation(); ev.preventDefault(); };
        window.addEventListener('click', swallow, { capture: true, once: true });
        setTimeout(() => window.removeEventListener('click', swallow, { capture: true }), 0);

        if (!commit || !done.over) return;

        dotnet?.invokeMethodAsync('DropFromJs', done.key, done.over.getAttribute('data-bu-drop'));
    }

    function onMove(e) {
        if (drag && e.pointerId === drag.pointerId) {
            e.preventDefault();
            move(e.clientX, e.clientY);
            return;
        }

        if (!press || e.pointerId !== press.id) return;
        if (Math.hypot(e.clientX - press.x, e.clientY - press.y) <= DRAG_SLOP) return;

        if (press.ready) {
            begin(e.clientX, e.clientY);
        } else {
            // 손가락이 기다리기 전에 움직였다 — 목록을 굴리려는 것이다.
            clearPress();
        }
    }

    function onUp(e) {
        if (drag && e.pointerId === drag.pointerId) {
            end(e.type === 'pointerup');
            return;
        }

        if (press && e.pointerId === press.id) clearPress();
    }

    // 끄는 동안 손가락 굴림을 막는다. 목록이 구르는 상자라 안 막으면 브라우저가 집어 간다.
    function onTouchMove(e) {
        if (drag) e.preventDefault();
    }

    // 글자를 끌면 브라우저가 제 HTML5 끌기를 시작해 포인터 이벤트가 끊긴다.
    function onNativeDrag(e) {
        if (e.target.closest?.('[data-bu-drag]')) e.preventDefault();
    }

    // 길게 누르는 동안 휴대폰이 띄우는 글자 고르기·메뉴를 막는다.
    function onContextMenu(e) {
        if (drag || press) e.preventDefault();
    }

    function onKey(e) {
        if (e.key === 'Escape' && drag) end(false);
    }

    document.addEventListener('pointerdown', onDown);
    window.addEventListener('pointermove', onMove, { passive: false });
    window.addEventListener('pointerup', onUp);
    window.addEventListener('pointercancel', onUp);
    document.addEventListener('touchmove', onTouchMove, { passive: false });
    document.addEventListener('dragstart', onNativeDrag);
    document.addEventListener('contextmenu', onContextMenu);
    window.addEventListener('keydown', onKey);

    return {
        dispose() {
            if (drag) end(false);
            clearPress();
            document.removeEventListener('pointerdown', onDown);
            window.removeEventListener('pointermove', onMove);
            window.removeEventListener('pointerup', onUp);
            window.removeEventListener('pointercancel', onUp);
            document.removeEventListener('touchmove', onTouchMove);
            document.removeEventListener('dragstart', onNativeDrag);
            document.removeEventListener('contextmenu', onContextMenu);
            window.removeEventListener('keydown', onKey);
        },
    };
}
