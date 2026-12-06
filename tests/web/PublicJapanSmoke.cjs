const assert = require("node:assert/strict");
const { readFile } = require("node:fs/promises");

module.exports = async function testPublicJapan(browser, url) {
    const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } });
    try {
        await page.goto(url);
        const choices = page.getByRole("group", { name: "同梱シナリオ" });
        const japan = choices.getByRole("button", { name: "列島幹線", exact: true });
        await page.getByRole("heading", { name: "列島幹線", exact: true }).waitFor();
        assert.equal(await japan.getAttribute("aria-pressed"), "true");
        assert.equal(await choices.getByRole("button", { name: "日本鉄道網", exact: true }).count(), 0);
        await page.getByText("41駅・56路線", { exact: true }).waitFor();
        const mode = page.getByLabel("モード");
        assert.deepEqual(await mode.locator("option").allTextContents(), ["新幹線の時代", "高速網と路線整理", "明治日本の鉄道開発"]);
        await choices.getByRole("button", { name: "潮凪地方", exact: true }).click();
        await page.getByRole("button", { name: "練習を始める" }).waitFor();
        await japan.click();
        await mode.selectOption({ label: "高速網と路線整理" });
        await page.getByRole("button", { name: "経営を始める" }).click();
        await page.getByText("1985年1月・第1週").waitFor();
        const map = page.getByRole("group", { name: "鉄道路線図の地図" });
        await map.getByRole("button", { name: "山陰本線 益田〜下関", exact: true }).waitFor();
        await map.getByRole("button", { name: "山陽本線・鹿児島本線 下関〜小倉", exact: true }).waitFor();
        const mountainLink = map.getByRole("button", { name: "中央本線 甲府〜名古屋", exact: true });
        await mountainLink.waitFor();
        assert.equal(await mountainLink.getAttribute("data-map-route"), "built");
        const hokurikuLink = map.getByRole("button", { name: "北陸新幹線 金沢〜長野", exact: true });
        await hokurikuLink.waitFor();
        assert.equal(await hokurikuLink.getAttribute("data-map-route"), "planned");
        await map.getByRole("button", { name: "中央本線・篠ノ井線 甲府〜長野", exact: true }).waitFor();
        assert.equal(await map.getByRole("button", { name: /(?:長野〜名古屋|名古屋〜長野)$/ }).count(), 0);
        const senmoLink = map.getByRole("button", { name: "釧網本線 釧路〜網走", exact: true });
        await senmoLink.waitFor();
        assert.equal(await senmoLink.getAttribute("data-map-route"), "built");
        for (const station of ["高崎", "宮崎", "益田", "新宮", "網走"]) {
            await map.getByRole("button", { name: station, exact: true }).waitFor();
        }
        const mapBounds = await map.boundingBox();
        for (const station of ["稚内", "網走", "鹿児島"]) {
            const marker = await map.getByRole("button", { name: station, exact: true }).boundingBox();
            assert.ok(marker.x >= mapBounds.x && marker.y >= mapBounds.y &&
                marker.x + marker.width <= mapBounds.x + mapBounds.width &&
                marker.y + marker.height <= mapBounds.y + mapBounds.height, station);
        }
        await map.getByRole("button", { name: "稚内", exact: true }).click();
        await page.getByRole("heading", { name: "稚内 駅" }).waitFor();
        // 全体表示では密集した駅のラベルが省略されるため、拡大してから駅名を操作する。
        await page.getByRole("button", { name: "地図を拡大", exact: true }).click();
        const yokohamaLabel = map.getByRole("button", { name: "横浜", exact: true }).locator(".station-label[data-placed]");
        await yokohamaLabel.click();
        await page.getByRole("heading", { name: "横浜 駅" }).waitFor();
        await yokohamaLabel.click({ button: "right" });
        await page.getByRole("button", { name: "この駅の都市情報" }).waitFor();
        await page.keyboard.press("Escape");
        await page.getByRole("button", { name: "全体表示", exact: true }).click();
        const dimensions = await map.locator("img.map-image").evaluate(async image => {
            await image.decode();
            return [image.naturalWidth, image.naturalHeight];
        });
        assert.deepEqual(dimensions, [980, 684]);
        if (process.env.WHR_JAPAN_MAP_SCREENSHOT) await map.screenshot({ path: process.env.WHR_JAPAN_MAP_SCREENSHOT });
        await page.getByRole("button", { name: "次の週へ" }).click();
        await page.getByText("1985年1月・第2週").waitFor();
        const downloadPromise = page.waitForEvent("download");
        await page.getByRole("button", { name: "セーブ", exact: true }).click();
        const download = await downloadPromise;
        const buffer = await readFile(await download.path());
        await page.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await page.getByRole("button", { name: "タイトルに戻る" }).click();
        await page.getByRole("button", { name: "列島幹線", exact: true, pressed: true }).waitFor();
        await page.getByRole("button", { name: "セーブから再開", exact: true }).setInputFiles({
            name: download.suggestedFilename(), mimeType: "application/octet-stream", buffer
        });
        await page.getByText("1985年1月・第2週").waitFor();
        await map.getByRole("button", { name: "鹿児島", exact: true }).waitFor();
        await senmoLink.waitFor();
        await page.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await page.getByRole("button", { name: "タイトルに戻る" }).click();
        await japan.click();
        await mode.selectOption({ label: "明治日本の鉄道開発" });
        await page.getByRole("button", { name: "経営を始める" }).click();
        await page.getByText("1872年1月・第1週").waitFor();
        // 明治は東京～横浜だけが開業した状態から始まる（#187）。
        assert.equal(await map.locator('[data-map-route="built"]').count(), 1);
        assert.equal(await map.getByRole("button", { name: "東海道本線 東京〜横浜", exact: true }).getAttribute("data-map-route"), "built");
        await page.getByRole("button", { name: "次の週へ" }).click();
        await page.getByText("1872年1月・第2週").waitFor();
    } finally {
        await page.close();
    }
};
