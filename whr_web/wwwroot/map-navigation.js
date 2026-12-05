const zoomLevels = [100, 150, 200, 300, 400];
let drag;
let suppressedClick;
let pinch;
let lastWheelStep = -Infinity;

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
    const direction = button.dataset.mapZoom;
    const next = direction === "reset" ? 0 : step(viewport, direction === "in" ? 1 : -1);
    const bounds = viewport.getBoundingClientRect();
    applyZoom(viewport, next, { x: bounds.left + viewport.clientWidth / 2, y: bounds.top + viewport.clientHeight / 2 });
});

function level(viewport) {
    return Number(viewport.dataset.zoomed ?? 0);
}

function step(viewport, direction) {
    return Math.max(0, Math.min(zoomLevels.length - 1, level(viewport) + direction));
}

function applyZoom(viewport, next, anchor, destination = anchor) {
    const map = viewport.firstElementChild;
    const bounds = viewport.getBoundingClientRect();
    // 拡大前に指していた地図上の位置を、操作後の指の位置に合わせる。
    const x = (viewport.scrollLeft + anchor.x - bounds.left) / map.clientWidth;
    const y = (viewport.scrollTop + anchor.y - bounds.top) / map.clientHeight;
    if (next === 0) delete viewport.dataset.zoomed;
    else viewport.dataset.zoomed = next;
    map.style.setProperty("--map-width", `${zoomLevels[next]}%`);
    viewport.scrollTo(map.clientWidth * x - destination.x + bounds.left, map.clientHeight * y - destination.y + bounds.top);
    const navigation = viewport.closest("[data-map-navigation]");
    navigation.querySelector("output").value = `${zoomLevels[next]}%`;
    const zoomOut = navigation.querySelector("[data-map-zoom='out']");
    const zoomIn = navigation.querySelector("[data-map-zoom='in']");
    const reset = navigation.querySelector("[data-map-zoom='reset']");
    const focused = document.activeElement;
    zoomOut.disabled = reset.disabled = next === 0;
    zoomIn.disabled = next === zoomLevels.length - 1;
    if ([zoomOut, zoomIn, reset].includes(focused) && focused.disabled) {
        (next === 0 ? zoomIn : zoomOut).focus({ preventScroll: true });
    }
}

document.addEventListener("wheel", event => {
    const viewport = event.target.closest(".map-viewport");
    if (!viewport || event.ctrlKey || event.metaKey || !event.deltaY || !event.cancelable) return;
    const next = step(viewport, event.deltaY < 0 ? 1 : -1);
    if (next === level(viewport)) return;
    event.preventDefault();
    if (performance.now() - lastWheelStep < 130) return;
    lastWheelStep = performance.now();
    applyZoom(viewport, next, { x: event.clientX, y: event.clientY });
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
    const measured = measurePinch(event.touches);
    pinch = { viewport, ...measured };
}, { passive: false });

document.addEventListener("touchmove", event => {
    if (!pinch?.viewport.isConnected || event.touches.length !== 2 || !event.cancelable) return;
    event.preventDefault();
    const { viewport, distance, center } = pinch;
    const measured = measurePinch(event.touches);
    const ratio = measured.distance / Math.max(distance, 1);
    const next = ratio > 1.24 ? step(viewport, 1) : ratio < 0.8 ? step(viewport, -1) : level(viewport);
    if (next !== level(viewport)) {
        applyZoom(viewport, next, center, measured.center);
        pinch.distance = measured.distance;
    } else {
        viewport.scrollBy(center.x - measured.center.x, center.y - measured.center.y);
    }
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
    revealSelection() {
        const viewport = document.querySelector(".map-viewport[data-zoomed]");
        const selected = viewport?.querySelector(".rail-map [aria-pressed='true']");
        if (!selected) return;
        const target = selected.getBoundingClientRect();
        const view = viewport.getBoundingClientRect();
        viewport.scrollBy(target.left + target.width / 2 - view.left - viewport.clientWidth / 2,
            target.top + target.height / 2 - view.top - viewport.clientHeight / 2);
    }
};
