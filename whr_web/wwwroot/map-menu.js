import "./map-navigation.js";

const trigger = () => document.getElementById("map-menu-toggle");
const panel = () => document.getElementById("map-action-menu");
let previousFocus;

function dismissOutside(event) {
    const openPanel = panel();
    if (openPanel && !event.target.closest("#map-menu-toggle, #map-action-menu")) {
        openPanel.querySelector("[data-map-menu-dismiss]").click();
    }
}

function drawsInFront(route, previous) {
    // 選択中の路線はCSSで前面に出る。同じ層ならDOM後方の路線が手前に描かれる。
    return route.classList.contains("selected") || !previous?.classList.contains("selected");
}

function findRoute(map, event) {
    const rect = map.getBoundingClientRect();
    const x = event.clientX - rect.left;
    const y = event.clientY - rect.top;
    const scaleX = rect.width / 980;
    const scaleY = rect.height / 684;
    let visible;
    let expanded;
    for (const route of map.querySelectorAll("[data-map-route]")) {
        const startX = Number(route.dataset.x1) * scaleX;
        const startY = Number(route.dataset.y1) * scaleY;
        const dx = Number(route.dataset.x2) * scaleX - startX;
        const dy = Number(route.dataset.y2) * scaleY - startY;
        const lengthSquared = dx * dx + dy * dy;
        if (lengthSquared === 0) continue;
        const along = ((x - startX) * dx + (y - startY) * dy) / lengthSquared;
        if (along < 0 || along > 1) continue;
        const distance = Math.hypot(x - startX - along * dx, y - startY - along * dy);
        if (distance <= route.offsetHeight / 2 && drawsInFront(route, expanded)) expanded = route;
        const traceWidth = Number.parseFloat(getComputedStyle(route.firstElementChild).borderTopWidth);
        if (distance <= traceWidth / 2 && drawsInFront(route, visible)) visible = route;
    }
    // 描画線をクリックできる範囲の拡張より優先する。
    return visible ?? expanded;
}

document.addEventListener("click", event => {
    if (!event.isTrusted) return;
    if (event.target === trigger() && !panel()) previousFocus = trigger();
    const map = event.target.closest(".rail-map");
    const route = map && event.detail > 0 && !event.target.closest("[data-map-station]") ? findRoute(map, event) : null;
    // 地図が動く前に実際のクリック位置を判定する。押し始めでは閉じない。
    dismissOutside(event);
    if (!route || route.contains(event.target)) return;
    event.preventDefault();
    event.stopImmediatePropagation();
    route.click();
}, true);

document.addEventListener("contextmenu", event => {
    if (!event.isTrusted) return;
    const map = event.target.closest(".rail-map");
    if (!map) {
        dismissOutside(event);
        return;
    }
    previousFocus = event.target.closest("button") ?? map;
    if (event.target.closest("[data-map-station]")) return;
    const current = event.target.closest("[data-map-route='built']");
    const winner = findRoute(map, event);
    const route = winner?.dataset.mapRoute === "built" ? winner : null;
    if (route === current || (!route && !current)) return;
    event.preventDefault();
    event.stopImmediatePropagation();
    (route ?? map).dispatchEvent(new MouseEvent("contextmenu", { bubbles: true, cancelable: true }));
}, true);

document.addEventListener("keydown", event => {
    const button = trigger();
    if (!button || !event.target.closest(".topbar, .dispatch-strip, #main")) return;
    if (event.key === "Escape" && panel()) {
        event.preventDefault();
        panel().querySelector("[data-map-menu-close]").click();
        return;
    }
    const menuKey = event.key === "ContextMenu" || (event.shiftKey && event.key === "F10");
    if (!menuKey || event.target.closest("input, select, textarea, [contenteditable]")) return;
    event.preventDefault();
    if (panel()) {
        panel().querySelector("[data-map-menu-close]").click();
    } else {
        previousFocus = event.target;
        button.click();
    }
});

window.whrMapMenu = {
    focusFirst(element) {
        element.querySelector("button:not([disabled]):not([hidden])")?.focus();
    },
    restoreFocus() {
        const target = previousFocus?.isConnected ? previousFocus : trigger();
        previousFocus = undefined;
        target?.focus();
    },
    focusPanelTrigger(id) {
        const button = document.querySelector(`[data-panel-trigger="${id}"]`);
        const target = button?.getClientRects().length ? button : document.getElementById("mobile-actions-toggle");
        target?.focus();
    },
    focusPanel(id) {
        const element = document.getElementById(id);
        const headings = element?.querySelectorAll("h2");
        const target = headings ? Array.from(headings).find(heading => heading.getClientRects().length) ?? element : element;
        target?.setAttribute("tabindex", "-1");
        target?.focus();
    }
};
