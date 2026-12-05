const assert = require("node:assert/strict");

module.exports = async function testJapanPractice(browser, url) {
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    try {
        await page.goto(url);
        const choices = page.getByRole("group", { name: "同梱シナリオ" });
        assert.equal(await choices.getByRole("button").first().textContent(), "列島幹線");
        await choices.getByRole("button", { name: "列島幹線", exact: true }).click();
        const mode = page.getByLabel("モード");
        await mode.selectOption({ label: "高速網と路線整理" });
        await page.getByRole("button", { name: "練習を始める" }).click();
        await page.getByRole("heading", { name: "列島幹線の練習" }).waitFor();
        assert.equal(await page.getByRole("button", { name: "セーブ", exact: true }).isDisabled(), true);
        const confirm = page.getByRole("button", { name: "この段階を確認" });
        await page.getByRole("group", { name: "一覧の表示対象" }).getByRole("button", { name: /^路線/ }).click();
        const routeList = page.getByRole("list", { name: "路線一覧" });
        await routeList.getByRole("button", { name: /総武本線.*千葉〜東京/ }).click();
        const details = page.getByRole("region", { name: "選択した駅または路線" });
        const works = details.getByRole("group", { name: "路線工事" });
        await works.getByRole("button", { name: "建設する" }).click();
        await works.getByLabel("軌道規格").selectOption({ label: "非電化狭軌" });
        await works.getByLabel("線数", { exact: true }).selectOption({ label: "単線" });
        await works.getByRole("button", { name: "見積もりを確認" }).click();
        await works.getByRole("button", { name: "工事を確定" }).click();
        await confirm.click();
        await page.getByRole("heading", { name: "練習 2 / 4" }).waitFor();

        const manage = page.getByRole("button", { name: "編成管理", exact: true });
        await manage.click();
        const comp = page.getByRole("region", { name: "編成管理" });
        await comp.getByRole("list", { name: "登録済み編成" }).getByRole("button", { name: /明治形蒸気編成/ }).click();
        await comp.getByRole("button", { name: "購入する", exact: true }).click();
        await comp.getByRole("button", { name: "取引を確定", exact: true }).click();
        await manage.click();
        await confirm.click();
        await page.getByRole("heading", { name: "練習 3 / 4" }).waitFor();

        await details.getByText("直接ダイヤ設定", { exact: true }).click();
        const direct = details.getByRole("group", { name: "直接ダイヤ設定" });
        const stock = direct.getByLabel("使用する編成").locator("option").filter({ hasText: /明治形蒸気編成/ });
        await direct.getByLabel("使用する編成").selectOption(await stock.getAttribute("value"));
        await direct.getByLabel("直接運行（本/日）").fill("1");
        await direct.getByRole("button", { name: "ダイヤを設定" }).click();
        await confirm.click();
        await page.getByRole("heading", { name: "練習 4 / 4" }).waitFor();
        await page.getByRole("button", { name: "次の週へ" }).click();
        await confirm.click();
        await page.getByRole("heading", { name: "練習完了" }).waitFor();
        await page.getByRole("button", { name: "練習を終了する" }).click();
        await page.getByRole("button", { name: "タイトルに戻る" }).click();
        await page.getByRole("heading", { name: "列島幹線", exact: true }).waitFor();
        assert.equal(await mode.evaluate(select => select.selectedOptions[0].textContent), "高速網と路線整理");
        await page.getByRole("button", { name: "経営を始める" }).click();
        await page.getByText("1985年1月・第1週").waitFor();
        const map = page.getByRole("group", { name: "鉄道路線図の地図" });
        assert.equal(await map.getByRole("button", { name: "北陸新幹線 金沢〜長野", exact: true }).getAttribute("data-map-route"), "planned");
    } finally {
        await page.close();
    }
};
