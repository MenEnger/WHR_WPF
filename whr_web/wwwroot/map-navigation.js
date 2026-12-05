// ホイールとピンチは連続値、ボタンは定めた倍率で止める。
const minZoom = 1;
const maxZoom = 4;
const zoomStops = [1, 1.5, 2, 3, 4];
const animations = new WeakMap();
const reducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
let drag;
let suppressedClick;
let pinch;

document.addEventListener("click", event => {
    if (!suppressedClick || event.detail === 0 || !suppressedClick.contains(event.target)) return;
    suppressedClick = undefined;
    event.preventDefault();
    event.stopImmediatePropagation();
}, true);

document.addEventListener("click", event => {
    const button = event.target.closest("[data-map-zoom]");
    if (!button) return;
    const viewport = button.closest("[data-map-navigation]").querySelector(".map-viewport");
    const current = targetZoom(viewport);
    const direction = button.dataset.mapZoom;
    const next = direction === "reset" ? minZoom
        : direction === "in" ? zoomStops.find(stop => stop > current + 0.01) ?? maxZoom
        : zoomStops.findLast(stop => stop < current - 0.01) ?? minZoom;
    const bounds = viewport.getBoundingClientRect();
    stopZoomAnimation(viewport);
    setZoom(viewport, next, { x: bounds.left + viewport.clientWidth / 2, y: bounds.top + viewport.clientHeight / 2 });
});

function clamp(zoom) {
    return Math.min(maxZoom, Math.max(minZoom, zoom));
}

function currentZoom(viewport) {
    return Number(viewport.dataset.zoom ?? minZoom);
}

// アニメーション中は行き先の倍率を基準に、続けて回したホイールの量を積み上げる。
function targetZoom(viewport) {
    return animations.get(viewport)?.target ?? currentZoom(viewport);
}

function setZoom(viewport, zoom, anchor, destination = anchor) {
    const map = viewport.firstElementChild;
    zoom = clamp(zoom);
    // 地図は表示枠に収まる幅を基準に中央寄せされるため、余白を含めず地図自身の矩形から位置を求める。
    const before = map.getBoundingClientRect();
    const x = (anchor.x - before.left) / before.width;
    const y = (anchor.y - before.top) / before.height;
    viewport.dataset.zoom = zoom;
    viewport.toggleAttribute("data-zoomed", zoom > minZoom + 0.001);
    map.style.setProperty("--map-zoom", zoom);
    // 操作前に指していた地図上の位置を、操作後の指やカーソルの位置に合わせる。
    const after = map.getBoundingClientRect();
    viewport.scrollBy(after.left + after.width * x - destination.x, after.top + after.height * y - destination.y);
    const navigation = viewport.closest("[data-map-navigation]");
    const level = `${Math.round(zoom * 100)}%`;
    navigation.querySelector("output").value = level;
    // スマホで畳んだときの丸ボタンにも同じ倍率を出す。Blazorが作った文字ノードは差し替えず値だけ変える。
    const toggleLevel = navigation.querySelector(".map-zoom-level")?.firstChild;
    if (toggleLevel) toggleLevel.nodeValue = level;
    const zoomOut = navigation.querySelector("[data-map-zoom='out']");
    const zoomIn = navigation.querySelector("[data-map-zoom='in']");
    const reset = navigation.querySelector("[data-map-zoom='reset']");
    const focused = document.activeElement;
    zoomOut.disabled = reset.disabled = zoom <= minZoom + 0.001;
    zoomIn.disabled = zoom >= maxZoom - 0.001;
    if ([zoomOut, zoomIn, reset].includes(focused) && focused.disabled) {
        (zoomOut.disabled ? zoomIn : zoomOut).focus({ preventScroll: true });
    }
}

// 行き先の倍率へ数フレームかけて近づける。動きを減らす設定では即座に切り替える。
function zoomTo(viewport, target, anchor) {
    target = clamp(target);
    const running = animations.get(viewport);
    if (reducedMotion.matches) {
        if (running) cancelAnimationFrame(running.frame);
        animations.delete(viewport);
        setZoom(viewport, target, anchor);
        return;
    }
    const animation = running ?? {};
    animation.target = target;
    animation.anchor = anchor;
    animations.set(viewport, animation);
    if (running) return;
    const tick = () => {
        if (!viewport.isConnected) return animations.delete(viewport);
        const current = currentZoom(viewport);
        const remaining = animation.target - current;
        const done = Math.abs(remaining) < 0.003;
        setZoom(viewport, done ? animation.target : current + remaining * 0.32, animation.anchor);
        if (done) animations.delete(viewport);
        else animation.frame = requestAnimationFrame(tick);
    };
    animation.frame = requestAnimationFrame(tick);
}

function stopZoomAnimation(viewport) {
    const running = animations.get(viewport);
    if (running) cancelAnimationFrame(running.frame);
    animations.delete(viewport);
}

document.addEventListener("wheel", event => {
    const viewport = event.target.closest(".map-viewport");
    if (!viewport || event.ctrlKey || event.metaKey || !event.deltaY || !event.cancelable) return;
    // 行・ページ単位のホイールも画素量にそろえ、マウスとタッチパッドで同じ感覚にする。
    const pixels = event.deltaY * (event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? viewport.clientHeight : 1);
    const current = targetZoom(viewport);
    const next = clamp(current * Math.exp(-pixels * 0.0018));
    // 上限・下限でも、地図上のホイールをページ送りに切り替えない。
    event.preventDefault();
    if (Math.abs(next - current) < 0.0001) return;
    zoomTo(viewport, next, { x: event.clientX, y: event.clientY });
}, { passive: false });

function measurePinch([first, second]) {
    return {
        distance: Math.hypot(first.clientX - second.clientX, first.clientY - second.clientY),
        center: { x: (first.clientX + second.clientX) / 2, y: (first.clientY + second.clientY) / 2 }
    };
}

document.addEventListener("touchstart", event => {
    pinch = undefined;
    const viewport = event.target.closest(".map-viewport");
    if (!viewport || event.touches.length !== 2 || !event.cancelable ||
        !Array.from(event.touches).every(touch => viewport.contains(touch.target))) return;
    event.preventDefault();
    stopZoomAnimation(viewport);
    const measured = measurePinch(event.touches);
    pinch = { viewport, zoom: currentZoom(viewport), startDistance: measured.distance, center: measured.center };
}, { passive: false });

document.addEventListener("touchmove", event => {
    if (!pinch?.viewport.isConnected || event.touches.length !== 2 || !event.cancelable) return;
    event.preventDefault();
    const { viewport, zoom, startDistance, center } = pinch;
    const measured = measurePinch(event.touches);
    // 指の間隔に比例して倍率を変え、2本指の中点の移動で地図も一緒に動かす。
    setZoom(viewport, zoom * measured.distance / Math.max(startDistance, 1), center, measured.center);
    pinch.center = measured.center;
}, { passive: false });

function endPinch(event) {
    if (!pinch) return;
    if (event.cancelable) event.preventDefault();
    suppressedClick = pinch.viewport;
    pinch = undefined;
}

document.addEventListener("touchend", endPinch, { passive: false });
document.addEventListener("touchcancel", endPinch, { passive: false });

document.addEventListener("keydown", event => {
    if (!event.target.matches(".map-viewport[data-zoomed] > .rail-map")) return;
    const offset = { ArrowLeft: [-80, 0], ArrowRight: [80, 0], ArrowUp: [0, -80], ArrowDown: [0, 80] }[event.key];
    if (!offset) return;
    event.preventDefault();
    event.target.parentElement.scrollBy(...offset);
});

document.addEventListener("pointerdown", event => {
    suppressedClick = undefined;
    if (event.pointerType !== "mouse" || event.button !== 0) return;
    const viewport = event.target.closest(".map-viewport[data-zoomed] .rail-map")?.parentElement;
    if (!viewport) return;
    drag = { viewport, id: event.pointerId, x: event.clientX, y: event.clientY,
        left: viewport.scrollLeft, top: viewport.scrollTop };
});

document.addEventListener("pointermove", event => {
    if (drag?.id !== event.pointerId) return;
    const { viewport, x, y, left, top } = drag;
    if (!viewport.isConnected) {
        drag = undefined;
        return;
    }
    const dx = event.clientX - x, dy = event.clientY - y;
    if (!viewport.hasPointerCapture(event.pointerId)) {
        if (Math.hypot(dx, dy) < 6) return;
        viewport.setPointerCapture(event.pointerId);
        viewport.dataset.dragging = "";
    }
    viewport.scrollTo(left - dx, top - dy);
});

function endDrag(event) {
    if (drag?.id !== event.pointerId) return;
    if (event.type === "pointerup" && drag.viewport.hasPointerCapture(event.pointerId)) {
        suppressedClick = drag.viewport;
    }
    delete drag.viewport.dataset.dragging;
    drag = undefined;
}

document.addEventListener("pointerup", endDrag);
document.addEventListener("pointercancel", endDrag);
document.addEventListener("lostpointercapture", endDrag);

window.whrMapNavigation = {
    revealSelection(onlyIfHidden = false) {
        const viewport = document.querySelector(".map-viewport");
        const sheet = document.querySelector(".network-panel[data-sheet='Half'] .sheet-content");
        const detail = sheet?.querySelector(".selected-info");
        if (viewport && detail && matchMedia("(max-width: 810px)").matches) {
            sheet.scrollBy(0, detail.getBoundingClientRect().top - sheet.getBoundingClientRect().top);
            const sheetTop = sheet.parentElement.getBoundingClientRect().top;
            const controlsBottom = viewport.closest("[data-map-navigation]").getBoundingClientRect().bottom;
            const hiddenHeight = controlsBottom - sheetTop;
            if (hiddenHeight > 0) window.scrollBy(0, hiddenHeight);
        }
        if (!viewport?.hasAttribute("data-zoomed")) return;
        const selected = viewport?.querySelector(".rail-map [aria-pressed='true']");
        if (!selected) return;
        const target = selected.getBoundingClientRect();
        const view = viewport.getBoundingClientRect();
        // 地図上で直接選んだときは、見えている対象まで動かさない。
        if (onlyIfHidden && target.left >= view.left && target.right <= view.right &&
            target.top >= view.top && target.bottom <= view.bottom) return;
        viewport.scrollBy(target.left + target.width / 2 - view.left - viewport.clientWidth / 2,
            target.top + target.height / 2 - view.top - viewport.clientHeight / 2);
    }
};
