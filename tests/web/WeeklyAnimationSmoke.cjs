const assert = require("node:assert/strict");

module.exports = async function testWeeklyAnimation(browser, url) {
    for (const reducedMotion of ["no-preference", "reduce"]) {
        const page = await browser.newPage({ reducedMotion });
        try {
            await page.addInitScript(() => {
                let calls = 0;
                let cancelled = 0;
                const animate = Element.prototype.animate;
                Element.prototype.animate = function (...args) {
                    const animation = animate.apply(this, args);
                    if (this.matches(".stats dd")) {
                        calls++;
                        animation.pause();
                        animation.addEventListener("cancel", () => cancelled++);
                    }
                    return animation;
                };
                window.weeklyAnimationCalls = () => calls;
                window.weeklyAnimationCancels = () => cancelled;
            });
            await page.goto(url);
            await page.getByRole("button", { name: "経営を始める" }).click();
            await page.getByText("1880年1月・第1週").waitFor();
            assert.equal(await page.evaluate(() => window.weeklyAnimationCalls()), 0);
            await page.getByRole("button", { name: "次の週へ" }).click();
            await page.getByText("1880年1月・第2週").waitFor();
            const values = await page.locator(".stats dd").count();
            const expected = reducedMotion === "reduce" ? 0 : values;
            await page.waitForFunction(count => window.weeklyAnimationCalls() === count, expected);
            await page.getByRole("button", { name: "複数週", exact: true }).click();
            const weeks = page.getByRole("region", { name: "複数週送り" });
            await weeks.getByLabel(/^週数上限/).fill("12");
            await weeks.getByRole("button", { name: "週送りを開始" }).click();
            await page.getByText(/12週完了/).waitFor();
            await page.waitForFunction(count => window.weeklyAnimationCalls() === count, expected * 2);
            await page.waitForFunction(count => window.weeklyAnimationCancels() === count, expected);
        } finally {
            await page.close();
        }
    }
};
