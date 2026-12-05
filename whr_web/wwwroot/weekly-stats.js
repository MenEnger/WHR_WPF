(() => {
    const reduceMotion = matchMedia("(prefers-reduced-motion: reduce)");
    const active = new Set();

    function glyph(text, className) {
        const span = document.createElement("span");
        span.className = className;
        span.dataset.text = text;
        return span;
    }

    function animateStat(stat, change) {
        if (!change?.direction) return;
        const before = change.text;
        const descending = change.direction < 0;
        const step = descending ? -1 : 1;
        const value = stat.querySelector(".weekly-stat-value");
        const overlay = stat.querySelector(".weekly-stat-reels");
        const after = value.textContent;
        if (before === after || value.getClientRects().length !== 1) return;

        // 日付・金額は単位ごとに下の桁を揃える。単位や区切り文字は動かさない。
        const oldDigits = new Map(Array.from(before.matchAll(/(\d[\d,]*)([年月週億万円])/g),
            ([, digits, unit]) => [unit, digits.replaceAll(",", "")]));
        const wheels = [];
        const parts = after.split(/(\d[\d,]*)/);
        const content = document.createDocumentFragment();
        for (let i = 0; i < parts.length; i++) {
            const part = parts[i];
            if (i % 2 === 0) {
                if (part) content.append(glyph(part, "weekly-stat-text"));
                continue;
            }
            const old = oldDigits.get(parts[i + 1][0]) ?? "";
            let index = old.length - part.replaceAll(",", "").length;
            for (const character of part) {
                if (character === ",") {
                    content.append(glyph(character, "weekly-stat-text"));
                    continue;
                }
                const previous = old[index++];
                if (previous === character) {
                    content.append(glyph(character, "weekly-stat-text"));
                    continue;
                }
                const next = Number(character);
                const start = previous === undefined ? (next - 3 * step + 10) % 10 : Number(previous);
                let steps = ((next - start) * step + 10) % 10;
                if (steps < 3) steps += 10;
                const reel = document.createElement("span");
                reel.className = "weekly-stat-reel";
                const wheel = document.createElement("span");
                wheel.className = "weekly-stat-wheel";
                for (let frame = 0; frame <= steps; frame++) {
                    const offset = descending ? steps - frame : frame;
                    wheel.append(glyph(String((start + offset * step + 20) % 10), "weekly-stat-digit"));
                }
                reel.append(wheel);
                content.append(reel);
                wheels.push({ wheel, steps });
            }
        }
        if (wheels.length === 0) return;

        const animations = wheels.map(({ wheel, steps }, index) => {
            const top = "translateY(0)";
            const bottom = `translateY(-${100 * steps / (steps + 1)}%)`;
            return wheel.animate({ transform: descending ? [bottom, top] : [top, bottom] },
                { duration: 480 + Math.min(index, 3) * 55, easing: "cubic-bezier(.16, .8, .3, 1)", fill: "both" });
        });
        const observer = new MutationObserver(stop);
        function stop() {
            if (!active.delete(stop)) return;
            observer.disconnect();
            for (const animation of animations) animation.cancel();
            overlay.replaceChildren();
        }
        active.add(stop);
        // 購入やまとめ送りの途中で確定表示が変わったら、以前の演出を消す。
        observer.observe(value, { subtree: true, childList: true, characterData: true });
        overlay.append(content);
        Promise.allSettled(animations.map(animation => animation.finished)).then(stop);
    }

    window.whrWeeklyStats = {
        animate(changes) {
            for (const stop of active) stop();
            if (reduceMotion.matches || !Element.prototype.animate) return;
            document.querySelectorAll(".stats dd").forEach((stat, index) => animateStat(stat, changes[index]));
        }
    };
})();
