const gap = 4;
const clearance = 2;

function intersects(first, second) {
    return first.left < second.right + clearance && first.right + clearance > second.left &&
        first.top < second.bottom + clearance && first.bottom + clearance > second.top;
}

function positions(dot, width, height, selected) {
    const centerX = (dot.left + dot.right) / 2 - width / 2;
    const centerY = (dot.top + dot.bottom) / 2 - height / 2;
    const up = dot.top - height - gap;
    const down = dot.bottom + gap;
    const left = dot.left - width - gap;
    const right = dot.right + gap;
    const candidates = [
        [centerX, up], [centerX, down], [right, centerY], [left, centerY],
        [centerX - width / 3, up], [centerX + width / 3, up],
        [centerX - width / 3, down], [centerX + width / 3, down],
        [right, centerY - height / 2], [right, centerY + height / 2],
        [left, centerY - height / 2], [left, centerY + height / 2],
        [right, up], [left, up], [right, down], [left, down]
    ];
    if (selected) {
        candidates.push([centerX, up - height - gap], [centerX, down + height + gap],
            [right + width + gap, centerY], [left - width - gap, centerY]);
    }
    return candidates;
}

function placeLabels(map) {
    const bounds = map.getBoundingClientRect();
    if (bounds.width === 0 || bounds.height === 0) return;
    const stations = Array.from(map.querySelectorAll("[data-map-station]"), button => ({
        button,
        dot: button.querySelector(".station-dot").getBoundingClientRect(),
        label: button.querySelector(".station-label"),
        selected: button.getAttribute("aria-pressed") === "true"
    }));
    const occupied = stations.map(station => station.dot);
    stations.sort((first, second) => Number(second.selected) - Number(first.selected));

    // ラベルの寸法を先に読み、次の描画で配置結果だけを書き込む。
    const placements = [];
    for (const { button, dot, label, selected } of stations) {
        if (!label) continue;
        const width = label.offsetWidth;
        const height = label.offsetHeight;
        const target = positions(dot, width, height, selected).map(([left, top]) => ({
            left, top, right: left + width, bottom: top + height
        })).find(rect => rect.left >= bounds.left && rect.top >= bounds.top &&
            rect.right <= bounds.right && rect.bottom <= bounds.bottom &&
            !occupied.some(other => intersects(rect, other)));
        if (!target) {
            placements.push({ label });
            continue;
        }
        occupied.push(target);
        const origin = button.getBoundingClientRect();
        placements.push({ label, x: target.left - origin.left, y: target.top - origin.top });
    }

    for (const { label, x, y } of placements) {
        label.toggleAttribute("data-placed", x !== undefined);
        if (x !== undefined) label.style.translate = `${x}px ${y}px`;
    }
}

class RailMapLabels extends HTMLElement {
    #frame = 0;
    #size = new ResizeObserver(() => this.#schedule());
    #content = new MutationObserver(() => this.#schedule());

    connectedCallback() {
        this.#size.observe(this);
        this.#content.observe(this, { childList: true, subtree: true, attributes: true, attributeFilter: ["aria-pressed"] });
        window.addEventListener("resize", this.#schedule);
        document.fonts?.ready.then(this.#schedule);
        this.#schedule();
    }

    disconnectedCallback() {
        this.#size.disconnect();
        this.#content.disconnect();
        window.removeEventListener("resize", this.#schedule);
        cancelAnimationFrame(this.#frame);
        this.#frame = 0;
    }

    #schedule = () => {
        if (!this.isConnected || this.#frame) return;
        this.#frame = requestAnimationFrame(() => {
            this.#frame = 0;
            placeLabels(this);
        });
    };
}

customElements.define("whr-rail-map", RailMapLabels);
