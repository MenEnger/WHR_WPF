const reduceMotion = matchMedia("(prefers-reduced-motion: reduce)");
let previous = [];

window.whrWeeklyStats = {
    animate() {
        previous.forEach(animation => animation.cancel());
        previous = [];
        if (reduceMotion.matches || !Element.prototype.animate) return;
        // DOMにはすでに確定値が入っている。表示位置だけを短く動かす。
        const current = Array.from(document.querySelectorAll(".stats dd"), value => value.animate(
            [{ transform: "translateY(.45em)", opacity: .65 }, { transform: "translateY(0)", opacity: 1 }],
            { duration: 210, easing: "ease-out" }));
        previous = current;
        Promise.allSettled(current.map(animation => animation.finished)).then(() => {
            if (previous === current) previous = [];
        });
    }
};
