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
            await page.getByRole("button", { name: "潮凪地方", exact: true }).click();
            await page.getByRole("button", { name: "経営を始める" }).click();
            await page.getByText("1880年1月・第1週").waitFor();
            const reels = page.locator(".weekly-stat-reel");
            const date = page.locator(".stat dd[aria-live]");
            const funds = page.locator(".stats .stat:nth-child(2) dd");
            const net = page.locator(".stats .stat:last-child dd");
            const investmentButton = page.getByRole("button", { name: "技術投資", exact: true });
            const investment = page.getByRole("region", { name: "技術投資" });
            const steam = investment.getByLabel("蒸気機関の週次投資額");
            const plan = investment.getByLabel("新企画の週次投資額");
            assert.equal(await reels.count(), 0);
            await investmentButton.click();
            await steam.selectOption({ label: "2,000万円" });
            await plan.selectOption({ label: "2,000万円" });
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
            assert.match(await net.textContent(), /^−/);
            if (reducedMotion === "reduce") {
                assert.equal(await reels.count(), 0);
            } else {
                await assertNumberWheel(date, "1", "2", 1);
                await assertWheelDirection(funds, -1);
                await assertWheelDirection(net, -1);
            }

            await steam.selectOption({ label: "なし" });
            await plan.selectOption({ label: "なし" });
            await investmentButton.click();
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
                await assertNumberWheel(date, "1", "4", 1);
                await assertWheelDirection(funds, 1);
                await assertWheelDirection(net, 1);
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

async function assertNumberWheel(stat, before, after, direction) {
    const wheel = stat.locator(".weekly-stat-wheel");
    assert.equal(await wheel.count(), 1);
    const digits = await wheel.locator(".weekly-stat-digit").evaluateAll(elements => elements.map(element => element.dataset.text));
    if (direction < 0) digits.reverse();
    assert.equal(digits[0], before);
    assert.equal(digits.at(-1), after);
    assert.ok(digits.length > 2);
    assert.equal(await stat.locator(".weekly-stat-reels").getAttribute("aria-hidden"), "true");
    await assertWheelDirection(stat, direction);
}

async function assertWheelDirection(stat, direction) {
    const travel = await stat.locator(".weekly-stat-wheel").evaluateAll(wheels => wheels.map(wheel => {
        const offsets = wheel.getAnimations()[0].effect.getKeyframes()
            .map(frame => parseFloat(frame.transform.split("(")[1]));
        return Math.sign(offsets[0] - offsets[1]);
    }));
    assert.ok(travel.length > 0);
    assert.ok(travel.every(value => value === direction));
}

async function checkMoneyWithNewUnit(page) {
    const funds = page.locator(".stats .stat:nth-child(2) dd");
    const value = funds.locator(".weekly-stat-value");
    // 金額の単位が追加されても、億の数字は回転しない。
    await value.evaluate(element => {
        element.textContent = "1億2,000万円";
        window.whrWeeklyStats.animate([null, { text: "1億円", direction: 1 }]);
    });
    assert.equal(await funds.locator(".weekly-stat-wheel").count(), 4);
    assert.equal(await funds.textContent(), "1億2,000万円");

    await value.evaluate(element => {
        element.textContent = "1億1,000万円";
        window.whrWeeklyStats.animate([null, { text: "1億2,000万円", direction: -1 }]);
    });
    await assertNumberWheel(funds, "2", "1", -1);
    await value.evaluate(element => { element.textContent = "9,500万円"; });
    await funds.locator(".weekly-stat-reel").first().waitFor({ state: "detached" });
    assert.equal(await funds.textContent(), "9,500万円");

    await page.setViewportSize({ width: 320, height: 800 });
    const wideLoss = "−9,223,372,036,854,775億8,080万円";
    const lines = await value.evaluate((element, amount) => {
        // 折り返し時のアニメーション抑制は、通常の折り返さない表示と独立して確認する。
        element.parentElement.style.whiteSpace = "normal";
        element.parentElement.style.overflowWrap = "anywhere";
        element.textContent = amount;
        window.whrWeeklyStats.animate([null, { text: "9,500万円", direction: -1 }]);
        return element.getClientRects().length;
    }, wideLoss);
    assert.ok(lines > 1);
    assert.equal(await funds.locator(".weekly-stat-reel").count(), 0);
    assert.equal(await funds.textContent(), wideLoss);
}
