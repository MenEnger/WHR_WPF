const assert = require("node:assert/strict");
const { showMobileActions, tapMobileAction } = require("./MobileActions.cjs");

module.exports = async function testPractice(browser, url) {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
    page.setDefaultTimeout(8_000);
    try {
        await page.goto(url);
        const practice = page.getByRole("button", { name: "練習を始める" });
        await practice.tap();
        await page.getByRole("heading", { name: "潮凪地方の練習" }).waitFor();
        const save = page.getByRole("button", { name: "セーブ", exact: true });
        const confirm = page.getByRole("button", { name: "この段階を確認" });
        await showMobileActions(page);
        assert.equal(await save.isDisabled(), true);
        await page.getByRole("button", { name: "操作メニュー", exact: true }).tap();
        await confirm.tap();
        await page.getByRole("alert").getByText("この段階の条件をまだ満たしていません。").waitFor();
        await page.getByRole("button", { name: "路線網パネルを広げる" }).tap();
        await page.getByRole("group", { name: "一覧の表示対象" }).getByRole("button", { name: /^路線/ }).tap();
        await page.getByRole("list", { name: "路線一覧" }).getByRole("button", { name: /朝峰線/ }).tap();
        const details = page.getByRole("region", { name: "選択した駅または路線" });
        const works = details.getByRole("group", { name: "路線工事" });
        await works.getByRole("button", { name: "建設する" }).tap();
        await works.getByLabel("軌道規格").selectOption({ label: "非電化狭軌" });
        await works.getByLabel("線数", { exact: true }).selectOption({ label: "単線" });
        await works.getByRole("button", { name: "見積もりを確認" }).tap();
        await works.getByRole("button", { name: "工事を確定" }).tap();
        await confirm.tap();
        await page.getByRole("heading", { name: "練習 2 / 4" }).waitFor();

        const manage = page.getByRole("button", { name: "編成管理", exact: true });
        await tapMobileAction(page, manage);
        const comp = page.getByRole("region", { name: "編成管理" });
        await comp.getByRole("list", { name: "登録済み編成" }).getByRole("button", { name: /潮凪の蒸気編成/ }).tap();
        await comp.getByRole("button", { name: "購入する", exact: true }).tap();
        await comp.getByRole("button", { name: "取引を確定", exact: true }).tap();
        await tapMobileAction(page, manage);
        await confirm.tap();
        await page.getByRole("heading", { name: "練習 3 / 4" }).waitFor();

        await details.getByText("直接ダイヤ設定", { exact: true }).tap();
        const direct = details.getByRole("group", { name: "直接ダイヤ設定" });
        await direct.getByLabel("使用する編成").selectOption({ label: "潮凪の蒸気編成（60 km/h・余剰 2）" });
        await direct.getByLabel("直接運行（本/日）").fill("1");
        await direct.getByRole("button", { name: "ダイヤを設定" }).tap();
        await confirm.tap();
        await page.getByRole("heading", { name: "練習 4 / 4" }).waitFor();
        await confirm.tap();
        await page.getByRole("alert").getByText("この段階の条件をまだ満たしていません。").waitFor();
        await page.getByRole("button", { name: "次の週へ" }).tap();
        await page.getByText("1880年1月・第2週").waitFor();
        const passengers = details.locator("dl > div").filter({ hasText: "前週の乗車数" }).locator("dd");
        assert.match(await passengers.textContent(), /^[1-9][0-9,]* 人$/);
        await confirm.tap();
        await page.getByRole("heading", { name: "練習完了" }).waitFor();
        await page.getByRole("button", { name: "練習を終了する" }).tap();
        await page.getByRole("button", { name: "続ける" }).tap();
        await page.getByRole("heading", { name: "練習完了" }).waitFor();
        await page.getByRole("button", { name: "練習を終了する" }).tap();
        await page.getByRole("button", { name: "タイトルに戻る" }).tap();
        await practice.tap();
        await page.getByRole("heading", { name: "練習 1 / 4" }).waitFor();
        await page.getByRole("button", { name: "複数週", exact: true }).tap();
        const advance = page.getByRole("region", { name: "複数週送り" });
        await advance.getByLabel(/^週数上限/).fill("600");
        await advance.getByRole("button", { name: "週送りを開始" }).tap();
        await page.getByRole("status").getByText("練習期間が終了しました。").waitFor({ timeout: 15_000 });
        await page.getByRole("button", { name: "経営を始める" }).tap();
        await showMobileActions(page);
        assert.equal(await save.isEnabled(), true);
        await page.getByRole("button", { name: "操作メニュー", exact: true }).tap();
        await page.getByText("1880年1月・第1週").waitFor();
        await tapMobileAction(page, manage);
        assert.equal(await page.getByRole("region", { name: "編成管理" }).getByText("潮凪の蒸気編成").count(), 0);
    } finally {
        await page.close();
    }
};
