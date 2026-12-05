const assert = require("node:assert/strict");

module.exports = async function testWeeklyAnimation(browser, url) {
    for (const reducedMotion of ["no-preference", "reduce"]) {
        const page = await browser.newPage({ reducedMotion });
        try {
            await page.addInitScript(() => {
                let cancelled = 0;
                const animate = Element.prototype.animate;
                Element.prototype.animate = function (...args) {
                    const animation = animate.apply(this, args);
                    if (this.matches(".weekly-stat-wheel")) {
                        animation.pause();
                        animation.addEventListener("cancel", () => cancelled++);
                    }
                    return animation;
                };
                window.weeklyAnimationCancels = () => cancelled;
            });
            await page.goto(url);
            await page.getByRole("button", { name: "経営を始める" }).click();
            await page.getByText("1880年1月・第1週").waitFor();
            const reels = page.locator(".weekly-stat-reel");
            const date = page.locator(".stat dd[aria-live]");
            assert.equal(await reels.count(), 0);
            await page.evaluate(() => {
                window.weeklyAnimationCalls = 0;
                const animate = window.whrWeeklyStats.animate;
                window.whrWeeklyStats.animate = before => {
                    window.weeklyAnimationCalls++;
                    animate(before);
                };
            });
            await page.getByRole("button", { name: "次の週へ" }).click();
            await page.waitForFunction(() => window.weeklyAnimationCalls === 1);
            assert.equal(await date.textContent(), "1880年1月・第2週");
            if (reducedMotion === "reduce") {
                assert.equal(await reels.count(), 0);
            } else {
                await assertDateWheel(date, "1", "2");
            }

            await page.getByRole("button", { name: "複数週", exact: true }).click();
            const weeks = page.getByRole("region", { name: "複数週送り" });
            await weeks.getByLabel(/^週数上限/).fill("12");
            await weeks.getByRole("button", { name: "週送りを開始" }).click();
            await page.getByText(/12週完了/).waitFor();
            await page.waitForFunction(() => window.weeklyAnimationCalls === 2);
            assert.equal(await date.textContent(), "1880年4月・第2週");
            if (reducedMotion === "reduce") {
                assert.equal(await reels.count(), 0);
                assert.equal(await page.evaluate(() => window.weeklyAnimationCancels()), 0);
            } else {
                await page.waitForFunction(() => window.weeklyAnimationCancels() > 0);
                await assertDateWheel(date, "1", "4");
                await page.evaluate(() => document.getAnimations().forEach(animation => {
                    if (animation.effect.target.matches(".weekly-stat-wheel")) animation.finish();
                }));
                await reels.first().waitFor({ state: "detached" });
                await checkMoneyWithNewUnit(page);
            }
        } finally {
            await page.close();
        }
    }
};

async function assertDateWheel(date, before, after) {
    const wheel = date.locator(".weekly-stat-wheel");
    assert.equal(await wheel.count(), 1);
    const digits = await wheel.locator(".weekly-stat-digit").evaluateAll(elements => elements.map(element => element.dataset.text));
    assert.equal(digits[0], before);
    assert.equal(digits.at(-1), after);
    assert.ok(digits.length > 2);
    assert.equal(await date.locator(".weekly-stat-reels").getAttribute("aria-hidden"), "true");
}

async function checkMoneyWithNewUnit(page) {
    const funds = page.locator(".stats .stat:nth-child(2) dd");
    const value = funds.locator(".weekly-stat-value");
    // 金額の単位が追加されても、億の数字は回転しない。
    await value.evaluate(element => {
        element.textContent = "1億2,000万円";
        const before = Array.from(document.querySelectorAll(".weekly-stat-value"), stat => stat.textContent);
        before[1] = "1億円";
        window.whrWeeklyStats.animate(before);
    });
    assert.equal(await funds.locator(".weekly-stat-wheel").count(), 4);
    assert.equal(await funds.textContent(), "1億2,000万円");
    await value.evaluate(element => { element.textContent = "9,500万円"; });
    await funds.locator(".weekly-stat-reel").first().waitFor({ state: "detached" });
    assert.equal(await funds.textContent(), "9,500万円");

    await page.setViewportSize({ width: 320, height: 800 });
    const wideLoss = "−9,223,372,036,854,775億8,080万円";
    const lines = await value.evaluate((element, amount) => {
        element.textContent = amount;
        window.whrWeeklyStats.animate(["", "9,500万円"]);
        return element.getClientRects().length;
    }, wideLoss);
    assert.ok(lines > 1);
    assert.equal(await funds.locator(".weekly-stat-reel").count(), 0);
    assert.equal(await funds.textContent(), wideLoss);
}
