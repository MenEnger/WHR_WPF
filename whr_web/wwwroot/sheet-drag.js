// スマホの下部シートを取っ手のドラッグで上下させ、離した位置に近い段階（閉じる・半分・全体）へ吸着させる。
// 段階の状態はBlazor側（NetworkPanel）が持ち、ここでは操作中の高さだけを一時的に変える。
const narrow = matchMedia("(max-width: 810px)");
const dragThreshold = 6;

function sheetHeights() {
    // app.css の --sheet-handle-height・--sheet-half・Full の高さと同じ値。
    // CSSの dvh はソフトウェアキーボードで縮まないため、visualViewport ではなく innerHeight を基準にする。
    const height = innerHeight;
    return { Peek: 52, Half: Math.min(height * .4, 320), Full: height * .85 };
}

function nearestState(height, velocity) {
    const heights = sheetHeights();
    // 素早く払ったときは、その向きの次の段階へ進める。
    if (Math.abs(velocity) > .6) {
        const order = ["Peek", "Half", "Full"];
        const below = order.filter(state => heights[state] < height);
        const above = order.filter(state => heights[state] > height);
        if (velocity > 0 && above.length) return above[0];
        if (velocity < 0 && below.length) return below[below.length - 1];
    }
    return Object.entries(heights).reduce((best, entry) =>
        Math.abs(entry[1] - height) < Math.abs(best[1] - height) ? entry : best)[0];
}

window.whrSheetDrag = {
    attach(panel, dotnet) {
        const handle = panel.querySelector(".sheet-handle");
        if (!handle || panel.dataset.sheetDrag) return;
        panel.dataset.sheetDrag = "";
        let drag;

        handle.addEventListener("pointerdown", event => {
            // 操作中に別の指が触れても、最初の指の操作を置き換えない（途中の高さのまま残るのを防ぐ）。
            if (drag || !narrow.matches || event.button !== 0) return;
            drag = { id: event.pointerId, y: event.clientY, height: panel.getBoundingClientRect().height,
                moved: false, lastY: event.clientY, lastTime: event.timeStamp, velocity: 0 };
        });

        handle.addEventListener("pointermove", event => {
            if (drag?.id !== event.pointerId) return;
            const rise = drag.y - event.clientY;
            if (!drag.moved) {
                if (Math.abs(rise) < dragThreshold) return;
                drag.moved = true;
                handle.setPointerCapture(event.pointerId);
                panel.dataset.dragging = "";
            }
            const { Peek, Full } = sheetHeights();
            panel.style.height = `${Math.min(Full, Math.max(Peek, drag.height + rise))}px`;
            const elapsed = event.timeStamp - drag.lastTime;
            if (elapsed > 0) drag.velocity = (drag.lastY - event.clientY) / elapsed;
            drag.lastY = event.clientY;
            drag.lastTime = event.timeStamp;
        });

        const finish = event => {
            if (drag?.id !== event.pointerId) return;
            const { moved, lastTime } = drag;
            // 止めてから離したときは払ったとみなさない。
            const velocity = event.timeStamp - lastTime > 100 ? 0 : drag.velocity;
            drag = undefined;
            if (!moved) return;
            const state = nearestState(panel.getBoundingClientRect().height, velocity);
            // 吸着後の高さはCSSの段階に任せる。.NETの往復を待つ間に元の段階へ戻って見えないよう、先に段階を書く
            // （Blazorの次の描画で同じ値になる）。ドラッグ直後のクリックで段階が進まないようにする。
            if (event.type === "pointerup") panel.dataset.sheet = state;
            panel.style.height = "";
            delete panel.dataset.dragging;
            const suppress = click => {
                click.preventDefault();
                click.stopImmediatePropagation();
            };
            handle.addEventListener("click", suppress, { capture: true, once: true });
            // クリックが発生しなかった場合も、次の通常のタップを妨げないよう外す。
            setTimeout(() => handle.removeEventListener("click", suppress, { capture: true }), 0);
            if (event.type === "pointerup") dotnet.invokeMethodAsync("SetSheet", state);
        };
        handle.addEventListener("pointerup", finish);
        handle.addEventListener("pointercancel", finish);
    }
};
