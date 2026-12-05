const assert = require("node:assert/strict");
const { readFile } = require("node:fs/promises");

module.exports = async function testWeeklyTrends(browser, url) {
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    try {
        await page.goto(url);
        await page.getByRole("button", { name: "潮凪地方", exact: true }).click();
        await page.getByRole("button", { name: "経営を始める" }).click();
        await page.getByRole("button", { name: "全体情報", exact: true }).click();
        const overview = page.getByRole("region", { name: "全体情報" });
        await overview.getByText("週次の推移", { exact: true }).click();
        await overview.getByText("週送り後に実績が表示されます。").waitFor();
        await page.getByRole("button", { name: "複数週", exact: true }).click();
        const settings = page.getByRole("region", { name: "複数週送り" });
        await settings.getByLabel(/^週数上限/).fill("52");
        await settings.getByRole("button", { name: "週送りを開始" }).click();
        await page.getByText(/52週完了/).waitFor();
        await overview.getByText("週別の数値", { exact: true }).click();
        const rows = overview.getByRole("row");
        assert.equal(await rows.count(), 49);
        assert.match(await rows.nth(1).textContent(), /1880年2月・第1週/);
        assert.match(await rows.last().textContent(), /1881年1月・第4週/);

        const map = page.getByRole("group", { name: "鉄道路線図の地図" });
        const detail = page.getByRole("region", { name: "選択した駅または路線" });
        await map.getByRole("button", { name: "中央線 白浦〜柊野", exact: true }).click();
        await detail.getByText("週次の推移", { exact: true }).click();
        await detail.getByText("週別の数値", { exact: true }).click();
        assert.equal(await detail.getByRole("row").count(), 49);
        assert.ok((await detail.getByRole("row").last().getByRole("cell").first().textContent()).includes("円"));
        await map.getByRole("button", { name: "朝峰線 柊野〜朝峰", exact: true }).click();
        await detail.getByText("週次の推移", { exact: true }).click();
        await detail.getByText("この区間の開業後の記録はありません。").first().waitFor();

        const saving = page.waitForEvent("download");
        await page.getByRole("button", { name: "セーブ", exact: true }).click();
        const download = await saving;
        const buffer = await readFile(await download.path());
        await page.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await page.getByRole("button", { name: "タイトルに戻る" }).click();
        await page.getByRole("button", { name: "列島幹線", exact: true, pressed: true }).waitFor();
        await page.getByRole("button", { name: "セーブから再開", exact: true }).setInputFiles({
            name: download.suggestedFilename(), mimeType: "application/octet-stream", buffer
        });
        await page.getByText("1881年2月・第1週").waitFor();
        await page.getByRole("button", { name: "全体情報", exact: true }).click();
        await overview.getByText("週次の推移", { exact: true }).click();
        await overview.getByText("週送り後に実績が表示されます。").waitFor();
        await testInterruptedHistory(page, overview);
    } finally {
        await page.close();
    }
};

async function testInterruptedHistory(page, overview) {
    const next = page.getByRole("button", { name: "次の週へ", exact: true });
    await next.click();
    await page.getByText("1881年2月・第2週", { exact: true }).waitFor();
    await overview.getByText("週別の数値", { exact: true }).click();
    const observations = overview.locator("tbody tr");
    const firstValues = await observations.first().getByRole("cell").allTextContents();
    assert.equal(firstValues.length, 3);

    await next.click();
    await page.getByText("1881年2月・第3週", { exact: true }).waitFor();
    assert.equal(await observations.count(), 2);
    assert.deepEqual(await observations.first().getByRole("cell").allTextContents(), firstValues);

    await page.getByRole("button", { name: "複数週", exact: true }).click();
    const settings = page.getByRole("region", { name: "複数週送り" });
    await settings.getByLabel(/^週数上限/).fill("24");
    await page.evaluate(() => {
        // 週送りが途中まで完了した表示を待ってから、実画面の中断ボタンを押す。
        const observer = new MutationObserver(() => {
            const panel = document.querySelector('section[aria-label="週送りを実行中"]');
            const progress = panel?.querySelector('[role="status"]').textContent.match(/(\d+) 週完了/);
            if (!progress || Number(progress[1]) < 8) return;
            observer.disconnect();
            panel.querySelector("button").click();
        });
        observer.observe(document.body, { childList: true, subtree: true, characterData: true });
    });
    await settings.getByRole("button", { name: "週送りを開始" }).click();
    const result = page.getByText(/\d+週完了。週送りを中断しました。/);
    const completed = Number((await result.textContent()).match(/^\d+/)[0]);
    assert.ok(completed >= 8 && completed < 24);
    assert.equal(await observations.count(), 2 + completed);
    assert.deepEqual(await observations.first().getByRole("cell").allTextContents(), firstValues);
    const lastWeekOffset = 1 + completed;
    const lastMonth = 2 + Math.floor(lastWeekOffset / 4);
    const lastWeek = lastWeekOffset % 4 + 1;
    assert.equal(await observations.last().getByRole("rowheader").textContent(),
        `1881年${lastMonth}月・第${lastWeek}週`);
}
