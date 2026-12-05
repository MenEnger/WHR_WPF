const assert = require("node:assert/strict");

module.exports = async function testFullscreen(browser, url) {
    const page = await browser.newPage({ viewport: { width: 1600, height: 900 } });
    page.setDefaultTimeout(8_000);
    try {
        await page.addInitScript(() => {
            const request = Element.prototype.requestFullscreen;
            let rejectFirst = true;
            Element.prototype.requestFullscreen = function () {
                if (!rejectFirst) return request.call(this);
                rejectFirst = false;
                return Promise.reject(new DOMException("Test refusal", "NotAllowedError"));
            };
        });
        await page.goto(url);
        const enter = page.getByRole("button", { name: "全画面", exact: true });
        const exit = page.getByRole("button", { name: "全画面を終了", exact: true });
        const message = page.getByText("全画面表示を切り替えられませんでした。", { exact: true });
        const main = page.locator("#main");
        const maxWidth = () => main.evaluate(element => getComputedStyle(element).maxWidth);
        await enter.press("Enter");
        await message.waitFor();
        assert.equal(await maxWidth(), "1440px");
        await enter.press("Enter");
        await exit.waitFor();
        assert.equal(await page.evaluate(() => document.fullscreenElement === document.documentElement), true);
        assert.equal(await maxWidth(), "none");
        assert.equal(await message.count(), 0);
        await page.getByRole("button", { name: "潮凪地方", exact: true }).click();
        await page.getByRole("button", { name: "経営を始める" }).click();
        const map = page.getByRole("group", { name: "鉄道路線図の地図" });
        const wide = page.getByRole("button", { name: "ワイド表示", exact: true });
        await page.getByRole("button", { name: "地図を拡大", exact: true }).click();
        const search = page.getByRole("searchbox", { name: "この地図の駅名で検索" });
        await search.fill("白浦");
        await page.getByRole("list", { name: "駅一覧" }).getByRole("button", { name: /^白浦/ }).click();
        await wide.click();
        assert.equal(await wide.getAttribute("aria-pressed"), "true");
        const mapBounds = await page.getByRole("region", { name: "鉄道路線図", exact: true }).boundingBox();
        const networkBounds = await page.getByRole("complementary", { name: "路線網" }).boundingBox();
        assert.ok(networkBounds.y >= mapBounds.y + mapBounds.height);
        const reachedEnd = await page.evaluate(() => {
            const scrolling = document.scrollingElement;
            scrolling.scrollTop = scrolling.scrollHeight;
            return scrolling.scrollTop > 0 &&
                scrolling.scrollHeight - scrolling.scrollTop - scrolling.clientHeight <= 1;
        });
        assert.equal(reachedEnd, true);
        await search.focus();
        await page.evaluate(() => document.exitFullscreen());
        await enter.waitFor();
        assert.equal(await maxWidth(), "none");
        assert.equal(await search.evaluate(element => document.activeElement === element), true);
        assert.equal(await search.inputValue(), "白浦");
        assert.equal(await map.getByRole("button", { name: "白浦", exact: true }).getAttribute("aria-pressed"), "true");
        assert.equal(await page.getByLabel("地図の倍率").textContent(), "150%");
        await wide.click();
        assert.equal(await maxWidth(), "1440px");

        await enter.click();
        await exit.waitFor();
        await page.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await page.getByRole("button", { name: "タイトルに戻る" }).click();
        await page.getByRole("button", { name: "経営を始める" }).waitFor();
        await exit.click();
        await enter.waitFor();
        assert.equal(await page.evaluate(() => document.fullscreenElement), null);
    } finally {
        await page.close();
    }

    const unavailable = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
    try {
        await unavailable.addInitScript(() => {
            Object.defineProperty(document, "fullscreenEnabled", { value: false });
        });
        await unavailable.goto(url);
        await unavailable.getByRole("button", { name: "経営を始める" }).tap();
        await unavailable.getByRole("group", { name: "鉄道路線図の地図" }).waitFor();
        await unavailable.getByRole("button", { name: "操作メニュー", exact: true }).tap();
        assert.equal(await unavailable.getByRole("button", { name: "全画面", exact: true }).count(), 0);
    } finally {
        await unavailable.close();
    }
};
