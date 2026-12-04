const zoomLevels = [100, 150, 200, 300, 400];
let drag;
let suppressedClick;

document.addEventListener("click", event => {
    if (!suppressedClick || event.detail === 0 || !suppressedClick.contains(event.target)) return;
    suppressedClick = undefined;
    event.preventDefault();
    event.stopImmediatePropagation();
}, true);

document.addEventListener("click", event => {
    const button = event.target.closest("[data-map-zoom]");
    if (!button) return;
    const navigation = button.closest("[data-map-navigation]");
    const viewport = navigation.querySelector(".map-viewport");
    const map = viewport.firstElementChild;
    const current = Number(viewport.dataset.zoomed ?? 0);
    const direction = button.dataset.mapZoom;
    const next = direction === "reset" ? 0
        : Math.max(0, Math.min(zoomLevels.length - 1, current + (direction === "in" ? 1 : -1)));

    // 表示の中心が指す地図上の位置を、拡大前後で揃える。
    const x = (viewport.scrollLeft + viewport.clientWidth / 2) / map.clientWidth;
    const y = (viewport.scrollTop + viewport.clientHeight / 2) / map.clientHeight;
    if (next === 0) delete viewport.dataset.zoomed;
    else viewport.dataset.zoomed = next;
    map.style.setProperty("--map-width", `${zoomLevels[next]}%`);
    viewport.scrollTo(map.clientWidth * x - viewport.clientWidth / 2, map.clientHeight * y - viewport.clientHeight / 2);
    navigation.querySelector("output").value = `${zoomLevels[next]}%`;
    const zoomOut = navigation.querySelector("[data-map-zoom='out']");
    const zoomIn = navigation.querySelector("[data-map-zoom='in']");
    const reset = navigation.querySelector("[data-map-zoom='reset']");
    const buttonHadFocus = button === document.activeElement;
    zoomOut.disabled = reset.disabled = next === 0;
    zoomIn.disabled = next === zoomLevels.length - 1;
    if (button.disabled && buttonHadFocus) {
        (next === 0 ? zoomIn : zoomOut).focus({ preventScroll: true });
    }
});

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
