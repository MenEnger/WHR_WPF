const assert = require("node:assert/strict");
const { createReadStream } = require("node:fs");
const { stat } = require("node:fs/promises");
const { createServer } = require("node:http");
const path = require("node:path");
const { chromium } = require("playwright");
const testScenario = require("./ScenarioSmoke.cjs");
const testPublicJapan = require("./PublicJapanSmoke.cjs");
const testJapanPractice = require("./JapanPracticeSmoke.cjs");
const testWeeklyAnimation = require("./WeeklyAnimationSmoke.cjs");
const testPractice = require("./PracticeSmoke.cjs");
const testMapMenu = require("./MapMenuSmoke.cjs");
const testWeeklyTrends = require("./WeeklyTrendsSmoke.cjs");
const testFullscreen = require("./FullscreenSmoke.cjs");
const testCacheRefresh = require("./CacheRefreshSmoke.cjs");

const prefix = "/WHR_WPF/";
const contentTypes = {
    ".html": "text/html; charset=utf-8", ".css": "text/css", ".js": "text/javascript",
    ".mjs": "text/javascript", ".wasm": "application/wasm", ".json": "application/json", ".png": "image/png"
};

function servePublishedFiles(root, writeOverride) {
    return createServer(async (request, response) => {
        const pathname = new URL(request.url, "http://localhost").pathname;
        const file = path.resolve(root, pathname.slice(prefix.length) || "index.html");
        if (!pathname.startsWith(prefix) || !file.startsWith(root + path.sep) ||
            !(await stat(file).catch(() => null))?.isFile()) {
            response.writeHead(404).end();
            return;
        }
        response.setHeader("Content-Type", contentTypes[path.extname(file)] || "application/octet-stream");
        if (writeOverride?.(path.relative(root, file).split(path.sep).join("/"), request, response)) return;
        createReadStream(file).pipe(response);
    });
}

function tenThousandYen(text) {
    if (text.startsWith("−")) return -tenThousandYen(text.slice(1));
    const parts = /^(?:(\d+)億)?(?:(\d+)万)?円$/.exec(text.replaceAll(",", ""));
    if (text === "0円") return 0;
    if (!parts || (!parts[1] && !parts[2])) throw new Error(`金額を読めません: ${text}`);
    return Number(parts[1] || 0) * 10_000 + Number(parts[2] || 0);
}

function weekIndex(text) {
    const parts = /^(\d+)年(\d+)月・第([1-4])週$/.exec(text);
    if (!parts) throw new Error(`日付を読めません: ${text}`);
    const [, year, month, week] = parts.map(Number);
    return year * 48 + (month - 1) * 4 + (week - 1);
}

async function main() {
    const directory = process.argv[2];
    if (!directory) throw new Error("公開ビルドの wwwroot を指定してください。");
    const server = servePublishedFiles(path.resolve(directory));
    await new Promise((resolve, reject) => {
        server.once("error", reject);
        server.listen(0, "127.0.0.1", resolve);
    });
    const url = `http://127.0.0.1:${server.address().port}${prefix}`;
    let browser;
    let desktop;
    const errors = [];
    try {
        browser = await chromium.launch({ channel: process.env.WHR_BROWSER_CHANNEL || "msedge" });
        desktop = await browser.newPage({ viewport: { width: 1440, height: 900 } });
        desktop.setDefaultTimeout(8_000);
        desktop.on("pageerror", error => errors.push(error.message));
        desktop.on("console", message => { if (message.type() === "error") errors.push(message.text()); });
        desktop.on("response", response => {
            if (response.status() >= 400) errors.push(`${response.status()} ${response.url()}`);
        });
        await desktop.goto(url);
        const ogImage = new URL(await desktop.locator('meta[property="og:image"]').getAttribute("content"));
        assert.equal(ogImage.origin, "https://menenger.github.io");
        const shareImage = await desktop.request.get(new URL(ogImage.pathname, url).href);
        assert.equal(shareImage.status(), 200);
        const png = await shareImage.body();
        for (const [index, dimension] of [[16, "width"], [20, "height"]]) {
            assert.equal(png.readUInt32BE(index), Number(await desktop.locator(`meta[property="og:image:${dimension}"]`).getAttribute("content")));
        }
        await desktop.getByRole("button", { name: "潮凪地方", exact: true }).click();
        await desktop.getByRole("button", { name: "経営を始める" }).click();
        const map = desktop.getByRole("group", { name: /鉄道路線図/ });
        const detail = desktop.getByRole("region", { name: "選択した駅または路線" });
        await desktop.getByRole("group", { name: "一覧の表示対象" }).getByRole("button", { name: /^路線/ }).click();
        await map.getByRole("button", { name: "潮凪港", exact: true }).click();
        await desktop.getByRole("list", { name: "駅一覧" }).waitFor();
        const selection = map.getByRole("button", { name: "白浦", exact: true });
        await selection.focus();
        await selection.press("Enter");
        await detail.getByRole("heading", { name: "白浦 駅" }).waitFor();
        assert.equal(await selection.getAttribute("aria-pressed"), "true");
        const route = map.getByRole("button", { name: "朝峰線 柊野〜朝峰" });
        await route.click();
        await detail.getByText("未敷設").waitFor();
        const routeList = desktop.getByRole("list", { name: "路線一覧" });
        assert.equal(await routeList.getByRole("button", { name: /朝峰線/ }).getAttribute("aria-pressed"), "true");

        await desktop.getByText("1880年1月・第1週").waitFor();
        const weeklyValue = label => desktop.locator(".stat").filter({ hasText: label }).locator("dd");
        assert.equal(await weeklyValue("前週の差引収支").textContent(), "—");
        const overviewButton = desktop.getByRole("button", { name: "全体情報", exact: true });
        await overviewButton.focus();
        await overviewButton.press("Enter");
        const overview = desktop.getByRole("region", { name: "全体情報" });
        await overview.getByText("標準", { exact: true }).waitFor();
        await overview.getByText("開発可能最高速度", { exact: true }).waitFor();
        const technologyButton = desktop.getByRole("button", { name: "技術投資", exact: true });
        await technologyButton.click();
        const technology = desktop.getByRole("region", { name: "技術投資" });
        const steam = technology.getByLabel("蒸気機関の週次投資額");
        const plan = technology.getByLabel("新企画の週次投資額");
        const steamPaid = technology.getByRole("row").filter({ hasText: "蒸気機関" }).locator("td:last-child");
        const planPaid = technology.getByRole("row").filter({ hasText: "新企画" }).locator("td:last-child");
        const cashBeforeInvestment = await desktop.locator(".stat").filter({ hasText: "所持金" }).locator("dd").textContent();
        await technology.getByRole("row").filter({ hasText: "電気モーター" }).getByText("投資不可").waitFor();
        await steam.selectOption({ label: "2,000万円" });
        await plan.selectOption({ label: "2,000万円" });
        assert.equal(await steam.inputValue(), "200");
        assert.equal(await steamPaid.textContent(), "0円");
        assert.equal(await planPaid.textContent(), "0円");
        assert.equal(await desktop.locator(".stat").filter({ hasText: "所持金" }).locator("dd").textContent(), cashBeforeInvestment);
        await desktop.getByRole("button", { name: "次の週へ" }).click();
        await desktop.getByText("1880年1月・第2週").waitFor();
        const net = tenThousandYen(await weeklyValue("前週の差引収支").textContent());
        assert.equal(net, tenThousandYen(await weeklyValue("前週の収入").textContent()) -
            tenThousandYen(await weeklyValue("前週の支出").textContent()));
        assert.ok(net < 0);
        assert.equal(await steamPaid.textContent(), "2,000万円");
        assert.equal(await planPaid.textContent(), "2,000万円");
        await overview.getByRole("term").filter({ hasText: /^経済動向指数$/ }).waitFor();
        await overviewButton.click();
        await steam.selectOption({ label: "なし" });
        await plan.selectOption({ label: "なし" });
        await desktop.getByRole("button", { name: "次の月へ" }).click();
        await desktop.getByText("1880年2月・第2週").waitFor();
        await desktop.getByText("4週完了。指定週数に達しました。").waitFor();
        assert.equal(await steamPaid.textContent(), "2,000万円");
        assert.equal(await planPaid.textContent(), "2,000万円");
        await technologyButton.click();
        await desktop.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await desktop.getByRole("button", { name: "続ける" }).click();
        await detail.getByText("未敷設").waitFor();
        if (process.env.WHR_WEB_SCREENSHOT) await desktop.screenshot({ path: process.env.WHR_WEB_SCREENSHOT });

        const works = detail.getByRole("group", { name: "路線工事" });
        const balance = desktop.locator(".stat").filter({ hasText: "所持金" }).locator("dd");
        const balanceBeforeWorks = await balance.textContent();
        await works.getByRole("button", { name: "建設する" }).click();
        assert.equal(await works.evaluate(element => element === document.activeElement), true);
        await works.getByLabel("最高速度（km/h）").fill("301");
        assert.equal(await works.getByRole("button", { name: "見積もりを確認" }).isDisabled(), true);
        await works.getByLabel("軌道規格").selectOption({ label: "リニア軌道" });
        await works.getByLabel("線数", { exact: true }).selectOption({ label: "複々線" });
        await works.getByLabel("最高速度（km/h）").fill("990");
        await works.getByRole("button", { name: "見積もりを確認" }).click();
        await works.getByRole("alert").getByText("工事費に対して資金が不足しています。").waitFor();
        assert.equal(await works.getByRole("button", { name: "工事を確定" }).isDisabled(), true);
        await works.getByRole("button", { name: "設定に戻る" }).click();
        await works.getByRole("button", { name: "取り消す" }).click();
        await detail.getByText("未敷設").waitFor();
        assert.equal(await balance.textContent(), balanceBeforeWorks);

        await works.getByRole("button", { name: "建設する" }).click();
        await works.getByLabel("軌道規格").selectOption({ label: "非電化狭軌" });
        await works.getByLabel("線数", { exact: true }).selectOption({ label: "単線" });
        await works.getByLabel("最高速度（km/h）").fill("57");
        await works.getByLabel("待避線").selectOption({ label: "なし" });
        await works.getByRole("button", { name: "見積もりを確認" }).click();
        const cost = works.locator(".work-quote div").filter({ hasText: "工事費" }).locator("dd");
        const constructionCost = tenThousandYen(await cost.textContent());
        await works.getByRole("button", { name: "工事を確定" }).click();
        await works.getByText("路線を建設しました。").waitFor();
        assert.equal(tenThousandYen(await balance.textContent()), tenThousandYen(balanceBeforeWorks) - constructionCost);
        assert.match(await route.getAttribute("class"), /\bbuilt\b/);
        assert.equal(await route.getAttribute("aria-description"), "敷設済み、非電化狭軌、単線");

        await works.getByRole("button", { name: "休止する" }).click();
        await works.getByRole("button", { name: "休止を確定" }).click();
        await detail.getByText("休止中", { exact: true }).waitFor();
        assert.equal(await route.getAttribute("aria-description"), "休止中、非電化狭軌、単線");
        assert.equal(await route.locator("span").evaluate(element => getComputedStyle(element).borderTopStyle), "dotted");
        const balanceBeforeReconstruction = await balance.textContent();
        await works.getByRole("button", { name: "再建する" }).click();
        assert.equal(await works.getByLabel("最高速度（km/h）").inputValue(), "57");
        assert.equal(await works.getByLabel("線数", { exact: true }).inputValue(), "1");
        assert.equal(await works.getByLabel("待避線").inputValue(), "None");
        assert.equal(await works.getByLabel("軌道規格").evaluate(select => select.selectedOptions[0].label), "非電化狭軌");
        await works.getByRole("button", { name: "見積もりを確認" }).click();
        const reconstructionCost = tenThousandYen(await cost.textContent());
        await works.getByRole("button", { name: "工事を確定" }).click();
        await works.getByText("路線を再建しました。").waitFor();
        assert.equal(tenThousandYen(await balance.textContent()), tenThousandYen(balanceBeforeReconstruction) - reconstructionCost);
        assert.match(await route.getAttribute("class"), /\bbuilt\b/);
        const speed = detail.getByRole("group", { name: "路線の速度向上" });
        const fundBeforeSpeed = tenThousandYen(await balance.textContent());
        await speed.getByRole("button", { name: "速度を向上する" }).click();
        await speed.getByText("57 → 67 km/h", { exact: true }).waitFor();
        const speedCost = tenThousandYen(await speed.locator(".work-quote div").filter({ hasText: "工事費" }).locator("dd").textContent());
        await speed.getByRole("button", { name: "取り消す" }).click();
        assert.equal(tenThousandYen(await balance.textContent()), fundBeforeSpeed);
        await speed.getByRole("button", { name: "速度を向上する" }).click();
        await speed.getByRole("button", { name: "速度向上を確定" }).click();
        await detail.getByText("67 km/h", { exact: true }).waitFor();
        assert.equal(tenThousandYen(await balance.textContent()), fundBeforeSpeed - speedCost);
        const standard = detail.getByRole("group", { name: "電化・軌間の変更" });
        const centerStyle = () => route.locator("span").evaluate(element => getComputedStyle(element, "::after").borderTopStyle);
        assert.equal(await centerStyle(), "dashed");
        const fundsBeforeElectrifying = tenThousandYen(await balance.textContent());
        await standard.getByRole("button", { name: "電化する", exact: true }).click();
        const electrifyCost = tenThousandYen(await standard.locator(".work-quote div").filter({ hasText: "工事費" }).locator("dd").textContent());
        await standard.getByRole("button", { name: "設備変更を確定" }).click();
        await standard.getByText("路線設備を変更しました。").waitFor();
        await standard.getByRole("button", { name: "非電化にする" }).waitFor();
        assert.equal(await route.getAttribute("aria-description"), "敷設済み、電化狭軌、単線");
        assert.equal(await centerStyle(), "none");
        assert.equal(tenThousandYen(await balance.textContent()), fundsBeforeElectrifying - electrifyCost);
        const layout = detail.getByRole("group", { name: "線数・待避線の変更" });
        await layout.getByRole("button", { name: "待避線を変更" }).click();
        await layout.getByLabel("変更後の待避線").selectOption({ label: "100 kmごと" });
        await layout.getByRole("button", { name: "見積もりを確認" }).click();
        await layout.getByText("なし → 100 kmごと").waitFor();
        await layout.getByRole("button", { name: "線路工事を確定" }).click();
        await layout.getByText("線路設備を変更しました。").waitFor();
        await layout.getByRole("button", { name: "待避線を変更" }).click();
        assert.equal(await layout.getByLabel("変更後の待避線").inputValue(), "Every100km");
        await layout.getByRole("button", { name: "取り消す" }).click();
        await works.getByRole("button", { name: "作り直す" }).click();
        assert.equal(await works.getByLabel("最高速度（km/h）").inputValue(), "120");
        await works.getByLabel("軌道規格").selectOption({ label: "非電化狭軌" });
        await works.getByLabel("線数", { exact: true }).selectOption({ label: "単線" });
        await works.getByLabel("最高速度（km/h）").fill("50");
        await works.getByLabel("待避線").selectOption({ label: "なし" });
        const reviewRebuild = works.getByRole("button", { name: "見積もりを確認" });
        const confirmRebuild = works.getByRole("button", { name: "工事を確定" });
        await reviewRebuild.click();
        await works.getByText(/速度向上の回数は0回/).waitFor();
        // 景気により工費が変動する。連続工事後に不足した場合は補助金を受け取って見積もり直す。
        const nextSubsidy = desktop.getByRole("button", { name: "次の週へ" });
        for (let week = 0; week < 100 && await confirmRebuild.isDisabled(); week++) {
            const priorDate = await desktop.locator(".stat dd[aria-live]").textContent();
            await nextSubsidy.click();
            assert.notEqual(await desktop.locator(".stat dd[aria-live]").textContent(), priorDate);
            await works.getByRole("button", { name: "設定に戻る" }).click();
            await reviewRebuild.click();
        }
        assert.equal(await confirmRebuild.isEnabled(), true);
        const balanceBeforeRebuild = tenThousandYen(await balance.textContent());
        const rebuildCost = tenThousandYen(await cost.textContent());
        await confirmRebuild.click();
        await works.getByText("路線を作り直しました。").waitFor();
        assert.equal(tenThousandYen(await balance.textContent()), balanceBeforeRebuild - rebuildCost);

        const dateDisplay = desktop.locator(".stat dd[aria-live]");
        const beforeBatch = await dateDisplay.textContent();
        const beforeBatchMoney = await balance.textContent();
        const openBatch = desktop.getByRole("button", { name: "複数週", exact: true });
        const batchSettings = desktop.getByRole("region", { name: "複数週送り" });
        const startBatch = batchSettings.getByRole("button", { name: "週送りを開始" });
        const limit = batchSettings.getByLabel(/^週数上限/);
        const target = batchSettings.getByLabel(/目標資金/);
        await openBatch.click();
        await startBatch.click();
        await batchSettings.getByRole("alert").getByText("停止条件を1つ以上指定してください。").waitFor();
        await limit.fill("1000");
        await startBatch.click();
        await batchSettings.getByRole("alert").getByText(/週数は1〜999/).waitFor();
        const stopAtYear = batchSettings.getByLabel("年が変わったら停止");
        await stopAtYear.check();
        await limit.fill("1e");
        await startBatch.click();
        await batchSettings.getByRole("alert").getByText(/週数は1〜999/).waitFor();
        assert.equal(await dateDisplay.textContent(), beforeBatch);
        await stopAtYear.uncheck();
        await limit.fill("");
        await target.fill("9223372036854776");
        await startBatch.click();
        await batchSettings.getByRole("alert").getByText(/目標資金は/).waitFor();
        await target.fill("0");
        await startBatch.click();
        await desktop.getByText("0週完了。目標資金に達しました。").waitFor();
        assert.equal(await dateDisplay.textContent(), beforeBatch);
        assert.equal(await balance.textContent(), beforeBatchMoney);

        await openBatch.click();
        await limit.fill("999");
        await startBatch.click();
        const stop = desktop.getByRole("button", { name: "週送りを中断" });
        await stop.waitFor();
        assert.equal(await desktop.getByRole("button", { name: "タイトルへ", exact: true }).isDisabled(), true);
        assert.equal(await works.count(), 0);
        await stop.click();
        const stopped = desktop.getByText(/\d+週完了。週送りを中断しました。/);
        const completedWeeks = Number((await stopped.textContent()).match(/^\d+/)[0]);
        assert.equal(weekIndex(await dateDisplay.textContent()) - weekIndex(beforeBatch), completedWeeks);
        await openBatch.click();
        await batchSettings.getByLabel("年が変わったら停止").check();
        await startBatch.click();
        await desktop.getByText(/週完了。年を越しました。/).waitFor();
        assert.match(await dateDisplay.textContent(), /年1月・第1週$/);

        await desktop.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await desktop.getByRole("button", { name: "タイトルに戻る" }).click();
        await desktop.getByRole("button", { name: "潮凪地方", exact: true }).click();
        await desktop.getByRole("button", { name: "経営を始める" }).click();
        await desktop.getByText("1880年1月・第1週").waitFor();
        await detail.getByRole("heading", { name: "潮凪港 駅" }).waitFor();
        const next = desktop.getByRole("button", { name: "次の週へ" });
        await next.evaluate(async button => {
            // 独自シナリオの補助金で目標額に届くまで、実際の次週ボタンを使う。
            for (let week = 0; week < 530 && !button.disabled; week++) {
                button.click();
                await new Promise(resolve => setTimeout(resolve, 0));
                if (document.querySelector(".dashboard-heading p")?.textContent === "フリーモード") break;
            }
        });
        await desktop.getByText("フリーモード", { exact: true }).waitFor();
        await overviewButton.click();
        await overview.getByText("目標なし（フリーモード）", { exact: true }).waitFor();
        const previousDate = await desktop.locator(".stat dd[aria-live]").textContent();
        await next.click();
        assert.notEqual(await desktop.locator(".stat dd[aria-live]").textContent(), previousDate);
        assert.deepEqual(errors, []);

        const mobile = await browser.newPage({ viewport: { width: 320, height: 844 }, isMobile: true, hasTouch: true });
        await mobile.goto(url);
        await mobile.getByRole("button", { name: "潮凪地方", exact: true }).tap();
        await mobile.getByRole("button", { name: "経営を始める" }).tap();
        const mobileMenu = mobile.getByRole("button", { name: "操作メニュー", exact: true });
        assert.equal(await mobile.getByRole("button", { name: "車両開発", exact: true }).count(), 0);
        await mobileMenu.tap();
        await mobile.getByRole("button", { name: "車両開発", exact: true }).tap();
        const mobileVehicles = mobile.getByRole("region", { name: "車両開発" });
        await mobileVehicles.getByRole("button", { name: "車両開発を閉じる", exact: true }).tap();
        await mobileVehicles.waitFor({ state: "hidden" });
        assert.equal(await mobileMenu.getAttribute("aria-expanded"), "false");
        assert.equal(await mobileMenu.evaluate(button => button === document.activeElement), true);
        const mobileOverview = mobile.getByRole("region", { name: "全体情報" });
        for (const visible of [true, false]) {
            await mobileMenu.tap();
            await mobile.getByRole("button", { name: "全体情報", exact: true }).tap();
            await mobileOverview.waitFor({ state: visible ? "visible" : "hidden" });
        }
        assert.equal(await mobileMenu.evaluate(button => button === document.activeElement), true);
        await mobile.getByRole("button", { name: "路線網パネルを広げる" }).tap();
        await mobile.getByRole("list", { name: "駅一覧" }).getByRole("button", { name: /柊野/ }).tap();
        await mobile.getByRole("heading", { name: "柊野 駅" }).waitFor();
        assert.equal(await mobile.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
        if (process.env.WHR_WEB_MOBILE_SCREENSHOT) await mobile.screenshot({ path: process.env.WHR_WEB_MOBILE_SCREENSHOT, fullPage: true });
        await testScenario(browser, url, tenThousandYen);
        await testPublicJapan(browser, url);
        await testJapanPractice(browser, url);
        await testWeeklyAnimation(browser, url);
        await testPractice(browser, url);
        await testMapMenu(browser, url);
        await testWeeklyTrends(browser, url);
        await testFullscreen(browser, url);
        await testCacheRefresh(browser, path.resolve(directory), prefix, servePublishedFiles);
        console.log("Web版の静的配信、選択、週送り、再開始、スマートフォン幅を確認しました。");
    } catch (error) {
        for (const message of errors) console.error(message);
        if (desktop && process.env.WHR_WEB_SCREENSHOT) await desktop.screenshot({ path: process.env.WHR_WEB_SCREENSHOT });
        throw error;
    } finally {
        await browser?.close();
        server.close();
    }
}

main().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
