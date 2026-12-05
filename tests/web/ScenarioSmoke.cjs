const assert = require("node:assert/strict");
const { tapMobileAction } = require("./MobileActions.cjs");
const { mkdir, mkdtemp, readFile, rm, writeFile } = require("node:fs/promises");
const { tmpdir } = require("node:os");
const { dirname, join, resolve } = require("node:path");

function bmp(red, green, blue) {
    const bytes = Buffer.alloc(58);
    bytes.write("BM");
    bytes.writeUInt32LE(58, 2);
    bytes.writeUInt32LE(54, 10);
    bytes.writeUInt32LE(40, 14);
    bytes.writeInt32LE(1, 18);
    bytes.writeInt32LE(1, 22);
    bytes.writeUInt16LE(1, 26);
    bytes.writeUInt16LE(24, 28);
    bytes.writeUInt32LE(4, 34);
    bytes.set([blue, green, red, 0], 54);
    return bytes;
}

function payload(name, contents) {
    return { name, mimeType: name.toLowerCase().endsWith(".bmp") ? "image/bmp" : "text/plain", buffer: Buffer.from(contents) };
}

const modeSettings = `version:3
basicyear:1880
season:3
steamyear:1970
kamotu:1
km:10
rpm:100
linemc:100
tecc:100
infoh:1,4
map:2
hojo:1880,1900,10
#mode:沿岸事業
year:1880
money:5000
message:沿岸を開発します。
ltn:1,1,1
lbs:60,60,60
las:1,1,1
mmoney:1000000
myear:1900
#end
#mode:内陸事業
year:1890
money:13000
elect:200
message:内陸を開発します。
lk:3,3,3
ltn:1,1,1
lbs:60,60,60
las:1,1,1
mmoney:1000000
myear:1910
#end
`;
const stations = Buffer.concat([
    Buffer.from("Common,0,20,480,180,1000,10\nBay,1,12,220,330,1800,10\nHarbor,1,12,710,330,1800,10\n"),
    Buffer.from([0x8b, 0x9e, 0x93, 0x73]), // CP932 の「京都」
    Buffer.from(",2,12,220,470,1800,10\nHill,2,12,710,470,1800,10\n")
]);
const files = [
    payload("INDEX.MOD", modeSettings), payload("town.csv", stations),
    payload("line.csv", "Coast,1,2,1,35,0\nInland,3,4,1,42,0\nSharedLink,0,2,1,23,0\n"),
    payload("longway.csv", ""), payload("diagram.csv", "連絡系統,1,2,1,-1\n連絡系統,3,4,2,-1\n"),
    payload("MAP1.BMP", bmp(20, 50, 90)), payload("MAP2.BMP", bmp(20, 70, 40))
];

const dropZone = page => page.getByRole("region", { name: "シナリオとセーブのドロップ", exact: true });

async function dropPaths(page, target, paths) {
    await target.scrollIntoViewIfNeeded();
    const bounds = await target.boundingBox();
    const session = await page.context().newCDPSession(page);
    try {
        const data = { items: [], files: paths, dragOperationsMask: 1 };
        const x = bounds.x + bounds.width / 2;
        const y = bounds.y + bounds.height / 2;
        for (const type of ["dragEnter", "dragOver", "drop"]) {
            await session.send("Input.dispatchDragEvent", { type, x, y, data });
        }
    } finally {
        await session.detach();
    }
}

async function testScenarioFolder(page, mode) {
    const root = await mkdtemp(join(tmpdir(), "whr-scenario-picker-"));
    try {
        const scenario = join(root, "scenario");
        const nested = join(scenario, "backup");
        await mkdir(nested, { recursive: true });
        await Promise.all(files.map(file => writeFile(join(scenario, file.name), file.buffer)));
        await writeFile(join(nested, "town.csv"), "壊れたバックアップ");
        await Promise.all(Array.from({ length: 64 }, (_, index) => writeFile(join(nested, `memo-${index}.txt`), "")));

        const folderPicker = page.getByRole("button", { name: "シナリオフォルダーを選ぶ", exact: true });
        await folderPicker.setInputFiles(scenario);
        await mode.selectOption({ label: "内陸事業" });
        await folderPicker.setInputFiles(nested);
        await page.getByRole("alert").getByText(/64件まで/).waitFor();
        await folderPicker.setInputFiles(root);
        await page.getByRole("alert").getByText(/index.mod が直接入っている/).waitFor();
        assert.equal(await mode.evaluate(select => select.selectedOptions[0].text), "内陸事業");
        await folderPicker.setInputFiles(scenario);
        await page.getByRole("alert").getByText(/index.mod が直接入っている/).waitFor({ state: "hidden" });
        await mode.selectOption({ label: "沿岸事業" });

        const zone = dropZone(page);
        const dropped = zone.getByRole("status");
        const scenarioFiles = files.map(file => join(scenario, file.name));
        const picker = page.getByRole("button", { name: "シナリオファイルを選ぶ", exact: true });
        const importFiles = async (paths, target = zone) => {
            const previous = await picker.elementHandle();
            try {
                await dropPaths(page, target, paths);
                await previous.waitForElementState("hidden");
            } finally {
                await previous.dispose();
            }
            await mode.selectOption({ label: "内陸事業" });
        };
        await importFiles([scenario], folderPicker);
        await dropPaths(page, picker, [scenario]);
        await page.locator('[data-drop-target="scenario"] .file-drop-message').getByText(/ファイル一式/).waitFor();
        assert.equal(await mode.evaluate(select => select.selectedOptions[0].text), "内陸事業");
        await dropPaths(page, zone, [scenario, scenarioFiles[0]]);
        await dropped.getByText(/フォルダーは1つずつ/).waitFor();
        await dropPaths(page, zone, [nested]);
        await dropped.getByText(/64件まで/).waitFor();
        await dropPaths(page, zone, [root]);
        await dropped.getByText(/index.mod が直接入っている/).waitFor();
        assert.equal(await mode.evaluate(select => select.selectedOptions[0].text), "内陸事業");
        await importFiles(scenarioFiles, picker);
        assert.equal(await dropped.textContent(), "");

        // 列挙を保留してからファイル選択を行い、遅れて届いたエラーを破棄する。
        await page.evaluate(() => {
            const item = DataTransferItem.prototype;
            const method = typeof item.getAsEntry === "function" ? "getAsEntry" : "webkitGetAsEntry";
            const getEntry = item[method];
            item[method] = function () {
                const entry = getEntry.call(this);
                if (!entry?.isDirectory) return entry;
                item[method] = getEntry;
                return {
                    isDirectory: true,
                    createReader() {
                        return {
                            readEntries(_, reject) {
                                window.rejectScenarioDrop = () => reject(new DOMException("Delayed test failure", "NotReadableError"));
                            }
                        };
                    }
                };
            };
        });
        await dropPaths(page, zone, [root]);
        await page.waitForFunction(() => typeof window.rejectScenarioDrop === "function");
        await picker.setInputFiles(files);
        await mode.selectOption({ label: "内陸事業" });
        await page.evaluate(async () => {
            window.rejectScenarioDrop();
            delete window.rejectScenarioDrop;
            await Promise.resolve();
        });
        assert.equal(await dropped.textContent(), "");
    } finally {
        assert.equal(dirname(resolve(root)), resolve(tmpdir()));
        await rm(root, { recursive: true, force: true });
    }
}

module.exports = async function testScenario(browser, url, tenThousandYen) {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
    page.setDefaultTimeout(8_000);
    try {
        await page.goto(url);
        const defaultScenario = page.getByRole("button", { name: "列島幹線", exact: true, pressed: true });
        await defaultScenario.waitFor();
        const picker = page.getByRole("button", { name: "シナリオファイルを選ぶ", exact: true });
        const mode = page.getByLabel("モード", { exact: true });
        await testScenarioFolder(page, mode);
        const badTown = files.map(file => file.name === "town.csv" ? payload("town.csv", "Broken,xyz\n") : file);
        await picker.setInputFiles(badTown.filter(file => file.name !== "MAP2.BMP"));
        await page.getByRole("alert").getByText(/map2.bmp が見つかりません/).waitFor();

        // map.bmp がある場合は map1.bmp を使用せず、ない場合は map1.bmp を使う。
        await picker.setInputFiles([...files, payload("map.bmp", bmp(85, 45, 30))]);
        await mode.selectOption({ label: "内陸事業" });
        await picker.setInputFiles([...files, payload("Town.CSV", stations)]);
        await page.getByRole("alert").getByText(/town.csv が複数/).waitFor();
        await picker.setInputFiles(files.map(file => file.name === "MAP2.BMP" ? payload(file.name, "not a bitmap") : file));
        await page.getByRole("alert").getByText(/map2.bmp を地図画像として表示できません/).waitFor();
        assert.equal(await mode.evaluate(select => select.selectedOptions[0].text), "内陸事業");

        await page.getByRole("button", { name: "経営を始める" }).click();
        await page.getByRole("heading", { name: "内陸事業" }).waitFor();
        await page.getByText("1890年1月・第1週").waitFor();
        const openFinancials = page.getByRole("button", { name: "路線別収支", exact: true });
        await tapMobileAction(page, openFinancials);
        const financials = page.getByRole("region", { name: "路線別収支の表" });
        const totalSort = financials.getByRole("button", { name: /^累計収支（万円）/ });
        await totalSort.tap();
        await tapMobileAction(page, openFinancials);
        assert.equal(await financials.count(), 0);
        await tapMobileAction(page, openFinancials);
        assert.equal(await totalSort.locator("..").getAttribute("aria-sort"), "ascending");
        await financials.getByRole("button", { name: /^Inland / }).tap();
        const selectedDetails = page.getByRole("region", { name: "選択した駅または路線" });
        await selectedDetails.getByRole("heading", { name: /Inland/ }).waitFor();
        assert.equal(await selectedDetails.evaluate(element => element === document.activeElement), true);
        await tapMobileAction(page, openFinancials);
        assert.equal(await totalSort.locator("..").getAttribute("aria-sort"), "ascending");
        await tapMobileAction(page, openFinancials);
        const technologyButton = page.getByRole("button", { name: "技術投資", exact: true });
        await tapMobileAction(page, technologyButton);
        const technology = page.getByRole("region", { name: "技術投資" });
        const linear = technology.getByLabel("リニアモーターの週次投資額");
        assert.equal(await linear.getByRole("option").count(), 7);
        await linear.getByRole("option", { name: "500億円", exact: true }).waitFor({ state: "attached" });
        assert.equal(await technology.getByRole("row").filter({ hasText: "電気モーター" }).locator("td:last-child").textContent(), "0円");
        await tapMobileAction(page, technologyButton);
        await testVehicleDevelopment(page, tenThousandYen);
        await page.getByRole("group", { name: "一覧の表示対象" }).getByRole("button", { name: /^路線/ }).tap();
        await page.getByRole("list", { name: "路線一覧" }).getByRole("button", { name: /Inland/ }).tap();
        const directHeading = page.getByText("直接ダイヤ設定", { exact: true });
        await directHeading.tap();
        const directBeforeCreation = page.getByRole("group", { name: "直接ダイヤ設定" });
        await directBeforeCreation.getByText(/編成管理で編成を作成/).waitFor();
        const manage = page.getByRole("button", { name: "編成管理", exact: true });
        await tapMobileAction(page, manage);
        const compositions = page.getByRole("region", { name: "編成管理" });
        const composeBalance = page.locator(".stat").filter({ hasText: "所持金" }).locator("dd");
        const cashBeforeComposition = await composeBalance.textContent();
        const count = compositions.getByLabel("沿岸41形 の両数", { exact: true });
        await compositions.getByLabel("編成名", { exact: true }).fill("沿岸連絡編成");
        await count.fill("");
        await compositions.getByText(/1両以上/).waitFor();
        await count.fill("17");
        await compositions.getByText(/1車種16両まで/).waitFor();
        assert.equal(await compositions.getByRole("button", { name: "編成を作成" }).isDisabled(), true);
        await count.fill("1");
        const viewNetwork = page.getByRole("button", { name: "路線網を見る", exact: true });
        const returnToManagement = page.getByRole("button", { name: "管理画面に戻る", exact: true });
        await viewNetwork.tap();
        assert.equal(await compositions.isVisible(), false);
        await returnToManagement.tap();
        assert.equal(await count.inputValue(), "1");
        assert.equal(await compositions.getByLabel("編成名", { exact: true }).inputValue(), "沿岸連絡編成");
        await compositions.getByRole("button", { name: "編成を作成" }).tap();
        await viewNetwork.tap();
        await directBeforeCreation.getByLabel("使用する編成").getByRole("option", { name: /沿岸連絡編成/ }).waitFor({ state: "attached" });
        await directHeading.tap();
        await returnToManagement.tap();
        const composition = compositions.getByRole("list", { name: "登録済み編成" }).getByRole("listitem");
        await composition.getByText("沿岸連絡編成").waitFor();
        assert.equal(await composition.count(), 1);
        await composition.getByText("余剰 0 編成").waitFor();
        assert.equal(await composeBalance.textContent(), cashBeforeComposition);
        const trade = compositions.getByRole("group", { name: "沿岸連絡編成の編成取引" });
        const buy = trade.getByRole("button", { name: "購入する", exact: true });
        const sell = trade.getByRole("button", { name: "売却する", exact: true });
        const accept = trade.getByRole("button", { name: "取引を確定", exact: true });
        await trade.getByLabel(/取引数量/).fill("99999");
        assert.equal(await buy.isDisabled(), true);
        await trade.getByLabel(/取引数量/).fill("1");
        const purchase = tenThousandYen(await trade.locator(".vehicle-costs div").filter({ hasText: "購入総額" }).locator("dd").textContent());
        await buy.tap();
        await accept.tap();
        await composition.getByText("余剰 1 編成").waitFor();
        assert.equal(tenThousandYen(await composeBalance.textContent()), tenThousandYen(cashBeforeComposition) - purchase);
        await sell.tap();
        await accept.tap();
        await composition.getByText("余剰 0 編成").waitFor();
        assert.equal(tenThousandYen(await composeBalance.textContent()), tenThousandYen(cashBeforeComposition) - purchase + Math.floor(purchase / 100) * 10);
        await buy.tap();
        await accept.tap();
        await composition.getByText("余剰 1 編成").waitFor();
        await tapMobileAction(page, manage);
        const network = page.getByRole("group", { name: "一覧の表示対象" });
        await network.getByRole("button", { name: /^路線/ }).click();
        await page.getByRole("list", { name: "路線一覧" }).getByRole("button", { name: /Inland/ }).click();
        await page.getByText("直接ダイヤ設定", { exact: true }).tap();
        const direct = page.getByRole("group", { name: "直接ダイヤ設定" });
        await direct.getByLabel("使用する編成").selectOption({ label: "沿岸連絡編成（41 km/h・余剰 1）" });
        await direct.getByLabel("直接運行（本/日）").fill("1");
        const directForecast = direct.getByRole("group", { name: "運行の予測" });
        await directForecast.getByText("電気モーター", { exact: true }).waitFor();
        await directForecast.getByText("1 編成", { exact: true }).waitFor();
        await directForecast.getByText("候補ダイヤ", { exact: true }).waitFor();
        await direct.getByRole("button", { name: "ダイヤを設定" }).tap();
        await direct.getByText("直接ダイヤを設定しました。").waitFor();
        await direct.getByText("1 本/日", { exact: true }).waitFor();
        await direct.getByLabel("直接運行（本/日）").fill("0");
        await direct.getByRole("button", { name: "ダイヤを設定" }).tap();
        await direct.getByLabel("使用する編成").getByRole("option", { name: /余剰 1/ }).waitFor({ state: "attached" });
        const openThrough = page.getByRole("button", { name: "系統ダイヤ", exact: true });
        await tapMobileAction(page, openThrough);
        const throughPanel = page.getByRole("region", { name: "系統ダイヤ" });
        await throughPanel.getByLabel("系統を選ぶ").selectOption({ label: "連絡系統（京都〜Hill）" });
        const through = throughPanel.getByRole("group", { name: "系統の運行設定" });
        const capacity = throughPanel.getByRole("group", { name: "系統の輸送力向上" });
        await capacity.getByRole("button", { name: "輸送力を向上する" }).tap();
        await capacity.getByText("Inland（京都〜Hill）", { exact: true }).waitFor();
        await capacity.getByRole("button", { name: "取り消す" }).tap();
        const throughSpeed = throughPanel.getByRole("group", { name: "系統の速度向上" });
        await throughSpeed.getByRole("button", { name: "系統の速度を向上する" }).tap();
        const speedWork = throughSpeed.getByRole("list", { name: "工事する区間" });
        await speedWork.getByText("60 → 70 km/h").waitFor();
        const sectionCost = tenThousandYen(await speedWork.locator("li > span:last-child").textContent());
        assert.equal(tenThousandYen(await throughSpeed.locator(".work-quote dd").textContent()), sectionCost);
        await throughSpeed.getByRole("button", { name: "取り消す" }).tap();
        await throughPanel.getByRole("list", { name: "経由路線" }).getByRole("button", { name: /Inland/ }).tap();
        await page.getByRole("region", { name: "選択した駅または路線" }).getByRole("heading", { name: /Inland/ }).waitFor();
        await returnToManagement.tap();
        await through.getByLabel("使用する編成").selectOption({ label: "沿岸連絡編成（41 km/h・余剰 1）" });
        await through.getByLabel("系統運行（本/日）").fill("1");
        const throughForecast = through.getByRole("list", { name: "区間別の予想乗車率" });
        await throughForecast.getByText("Inland（京都〜Hill）", { exact: true }).waitFor();
        await throughForecast.getByText("0%", { exact: true }).waitFor();
        await through.getByRole("button", { name: "ダイヤを設定" }).tap();
        await through.getByText("系統ダイヤを設定しました。").waitFor();
        await viewNetwork.tap();
        await direct.getByText("1 本/日", { exact: true }).waitFor();
        await returnToManagement.tap();
        await through.getByLabel("系統運行（本/日）").fill("0");
        await through.getByRole("button", { name: "ダイヤを設定" }).tap();
        await through.getByLabel("使用する編成").getByRole("option", { name: /余剰 1/ }).waitFor({ state: "attached" });
        await tapMobileAction(page, openThrough);
        await tapMobileAction(page, openThrough);
        assert.equal(await throughPanel.getByLabel("系統を選ぶ").inputValue(), "1");
        await tapMobileAction(page, openThrough);
        const map = page.getByRole("group", { name: "鉄道路線図の地図" });
        await map.getByRole("button", { name: "Bay", exact: true }).waitFor();
        await map.getByRole("button", { name: "Common", exact: true }).waitFor();
        assert.equal(await map.getByRole("button", { name: /SharedLink/ }).count(), 0);
        assert.deepEqual(await pixel(map), [85, 45, 30]);
        await network.getByRole("button", { name: /^路線/ }).click();
        await page.getByRole("list", { name: "路線一覧" }).getByRole("button", { name: /SharedLink/ }).click();
        await page.getByRole("heading", { name: /SharedLink/ }).waitFor();
        await page.getByText("地図間の路線", { exact: true }).waitFor();

        const zoomToggle = page.getByRole("button", { name: /^拡大・縮小の操作、現在の倍率/ });
        await zoomToggle.tap();
        await page.getByRole("button", { name: "地図を拡大", exact: true }).tap();
        assert.equal(await page.getByLabel("地図の倍率").textContent(), "150%");
        await page.getByRole("button", { name: "次の地図" }).click();
        assert.equal(await page.getByLabel("地図の倍率").textContent(), "100%");
        await map.getByRole("button", { name: "京都", exact: true }).waitFor();
        await map.getByRole("button", { name: "Common", exact: true }).waitFor();
        assert.equal(await map.getByRole("button", { name: "Bay", exact: true }).count(), 0);
        assert.deepEqual(await pixel(map), [20, 70, 40]);
        await page.getByLabel("駅名表示").uncheck();
        assert.equal(await map.locator(".station-label").count(), 0);
        await map.getByRole("button", { name: "京都", exact: true }).tap();
        await page.getByRole("heading", { name: "京都 駅" }).waitFor();
        const connections = page.getByRole("list", { name: "接続路線" }).getByRole("button", { name: /Inland/ });
        await connections.tap();
        await selectedDetails.getByText("電化標準軌", { exact: true }).waitFor();
        await map.getByRole("button", { name: "京都", exact: true }).tap();
        await selectedDetails.getByText("1,800 万人", { exact: true }).waitFor();
        assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);

        await page.getByRole("button", { name: "次の週へ" }).tap();
        await page.getByText("1890年1月・第2週").waitFor();
        const balance = page.locator(".stat").filter({ hasText: "所持金" }).locator("dd");
        const income = page.locator(".stat").filter({ hasText: "前週の収入" }).locator("dd");
        const expense = page.locator(".stat").filter({ hasText: "前週の支出" }).locator("dd");
        const savedBalance = await balance.textContent();
        const savedIncome = await income.textContent();
        const savedExpense = await expense.textContent();
        const net = page.locator(".stat").filter({ hasText: "前週の差引収支" }).locator("dd");
        const savedNet = await net.textContent();
        assert.equal(tenThousandYen(savedNet), tenThousandYen(savedIncome) - tenThousandYen(savedExpense));
        const downloadEvent = page.waitForEvent("download");
        await tapMobileAction(page, page.getByRole("button", { name: "セーブ", exact: true }));
        const download = await downloadEvent;
        assert.match(download.suggestedFilename(), /\.whrsave$/);
        const saved = await readFile(await download.path());
        if (process.env.WHR_WEB_SAVE_SAMPLE) await writeFile(process.env.WHR_WEB_SAVE_SAMPLE, saved);
        await page.getByText("セーブのダウンロードを開始しました。").waitFor();

        await tapMobileAction(page, page.getByRole("button", { name: "タイトルへ", exact: true }));
        await page.getByRole("button", { name: "タイトルに戻る" }).tap();
        await defaultScenario.waitFor();
        await picker.setInputFiles(files);
        await mode.selectOption({ label: "内陸事業" });
        const resume = page.getByRole("button", { name: "セーブから再開", exact: true });
        await resume.setInputFiles(payload(download.suggestedFilename(), "破損したセーブ"));
        await page.getByRole("alert").getByText(/セーブを読み込めませんでした/).waitFor();
        assert.equal(await mode.evaluate(select => select.selectedOptions[0].text), "内陸事業");
        await resume.setInputFiles(payload(download.suggestedFilename(), saved));
        await page.getByText("1890年1月・第2週").waitFor();
        await tapMobileAction(page, page.getByRole("button", { name: "タイトルへ", exact: true }));
        await page.getByRole("button", { name: "タイトルに戻る" }).tap();
        await defaultScenario.waitFor();
        await picker.setInputFiles(files);
        await mode.selectOption({ label: "内陸事業" });
        const saveDirectory = await mkdtemp(join(tmpdir(), "whr-save-drop-"));
        const savePath = join(saveDirectory, "recovery.WHRSAVE");
        const brokenPath = join(saveDirectory, "broken.whrsave");
        try {
            await writeFile(savePath, saved);
            await writeFile(brokenPath, "破損したセーブ");
            await dropPaths(page, dropZone(page), [savePath, brokenPath]);
            await dropZone(page).getByRole("status").getByText(/セーブファイルは1つずつ/).waitFor();
            await dropPaths(page, dropZone(page), [brokenPath]);
            await page.getByRole("alert").getByText(/セーブを読み込めませんでした/).waitFor();
            assert.equal(await mode.evaluate(select => select.selectedOptions[0].text), "内陸事業");
            await dropPaths(page, resume, [savePath]);
            await page.getByRole("heading", { name: "内陸事業" }).waitFor();
            // ゲーム画面にファイルが落ちてもブラウザーは移動しない。
            await dropPaths(page, page.getByRole("heading", { name: "内陸事業" }), [savePath]);
            assert.equal(page.url(), url);
        } finally {
            assert.equal(dirname(resolve(saveDirectory)), resolve(tmpdir()));
            await rm(saveDirectory, { recursive: true, force: true });
        }
        await page.getByRole("heading", { name: "内陸事業" }).waitFor();
        await page.getByText("1890年1月・第2週").waitFor();
        assert.equal(await balance.textContent(), savedBalance);
        await tapMobileAction(page, openThrough);
        assert.equal(await throughPanel.getByLabel("系統を選ぶ").inputValue(), "1");
        await tapMobileAction(page, openThrough);
        assert.equal(await income.textContent(), savedIncome);
        assert.equal(await expense.textContent(), savedExpense);
        assert.equal(await net.textContent(), savedNet);
        assert.equal(await page.getByLabel("駅名表示").isChecked(), false);
        await map.getByRole("button", { name: "京都", exact: true }).waitFor();
        assert.deepEqual(await pixel(map), [20, 70, 40]);
        await tapMobileAction(page, page.getByRole("button", { name: "車両開発", exact: true }));
        await page.getByRole("list", { name: "開発済み車両" }).getByText("沿岸41形").waitFor();
        await tapMobileAction(page, page.getByRole("button", { name: "車両開発", exact: true }));
        await tapMobileAction(page, manage);
        await page.getByRole("list", { name: "登録済み編成" }).getByText("沿岸連絡編成").waitFor();
        await tapMobileAction(page, manage);
        await page.getByRole("button", { name: "次の週へ" }).tap();
        await page.getByText("1890年1月・第3週").waitFor();
        const auto = page.getByRole("button", { name: /^自動ダイヤ\s*設定$/ });
        const autoPanel = page.getByRole("region", { name: "自動ダイヤ設定" });
        const cashBeforePlan = tenThousandYen(await balance.textContent());
        await tapMobileAction(page, auto);
        await autoPanel.getByRole("list", { name: "切り替える運行" }).getByRole("listitem").first().waitFor();
        const planCost = tenThousandYen(await autoPanel.locator(".vehicle-costs div").filter({ hasText: "追加購入費" }).locator("dd").textContent());
        await autoPanel.getByRole("button", { name: "取り消す" }).tap();
        assert.equal(tenThousandYen(await balance.textContent()), cashBeforePlan);
        await tapMobileAction(page, auto);
        await autoPanel.getByRole("button", { name: "ダイヤを一括設定" }).tap();
        await page.getByText("自動ダイヤを適用しました。", { exact: true }).waitFor();
        assert.equal(tenThousandYen(await balance.textContent()), cashBeforePlan - planCost);
        await page.getByRole("button", { name: "路線網パネルを広げる" }).tap();
        await network.getByRole("button", { name: /^路線/ }).click();
        await page.getByRole("list", { name: "路線一覧" }).getByRole("button", { name: /Inland/ }).tap();
        await page.getByRole("group", { name: "路線工事" }).waitFor();
        await tapMobileAction(page, page.getByRole("button", { name: /^半自動\s*ダイヤ設定$/ }));
        const semi = page.getByRole("region", { name: "半自動ダイヤ設定" });
        assert.equal(await page.getByRole("button", { name: "次の週へ" }).isDisabled(), true);
        assert.equal(await page.getByRole("group", { name: "路線工事" }).count(), 0);
        await semi.getByLabel("変更する運行").selectOption({ label: "系統・連絡系統（京都〜Hill）" });
        await semi.getByRole("button", { name: "運休を下書き" }).tap();
        await semi.getByRole("button", { name: "一括見積もりを確認" }).tap();
        await semi.getByRole("list", { name: "運休になる運行" }).getByText("京都〜Hill").waitFor();
        await semi.getByRole("button", { name: "ダイヤを一括設定" }).tap();
        await page.getByText("半自動ダイヤを適用しました。", { exact: true }).waitFor();
        assert.equal(tenThousandYen(await balance.textContent()), cashBeforePlan - planCost);
        assert.equal(await page.getByRole("button", { name: "次の週へ" }).isEnabled(), true);
        await page.getByRole("group", { name: "路線工事" }).waitFor();

        await tapMobileAction(page, page.getByRole("button", { name: "タイトルへ", exact: true }));
        await page.getByRole("button", { name: "タイトルに戻る" }).tap();
        await defaultScenario.waitFor();
        const inlandMode = modeSettings.slice(modeSettings.lastIndexOf("#mode:"));
        const invalidModes = modeSettings +
            inlandMode.replace("#mode:内陸事業", "#mode:不正な人口補正\npeople:1,0") +
            inlandMode.replace("#mode:内陸事業", "#mode:不正な技術目標\nmtec:5,0");
        await picker.setInputFiles(files.map(file => file.name === "INDEX.MOD" ? payload(file.name, invalidModes) : file));
        await mode.getByRole("option", { name: "沿岸事業" }).waitFor({ state: "attached" });
        const start = page.getByRole("button", { name: "経営を始める" });
        await mode.selectOption({ label: "不正な人口補正" });
        await start.tap();
        await page.getByRole("alert").getByText(/人口補正（people）の分母/).waitFor();
        await mode.selectOption({ label: "不正な技術目標" });
        await start.tap();
        await page.getByRole("alert").getByText(/技術目標（mtec）の動力番号/).waitFor();
        await mode.selectOption({ label: "沿岸事業" });
        await start.tap();
        await map.getByRole("button", { name: "Bay", exact: true }).waitFor();
        assert.deepEqual(await pixel(map), [20, 50, 90]);
    } catch (error) {
        console.error(await page.getByRole("alert").allTextContents());
        throw error;
    } finally {
        await page.close();
    }
};

async function testVehicleDevelopment(page, tenThousandYen) {
    const open = page.getByRole("button", { name: "車両開発", exact: true });
    await tapMobileAction(page, open);
    const panel = page.getByRole("region", { name: "車両開発" });
    const name = panel.getByLabel("車両名", { exact: true });
    const speed = panel.getByLabel(/最高速度/);
    const balance = page.locator(".stat").filter({ hasText: "所持金" }).locator("dd");
    const before = await balance.textContent();
    const review = panel.getByRole("button", { name: "開発内容を確認" });
    await name.fill(" ");
    await panel.getByText("車両名を入力してください。").waitFor();
    assert.equal(await review.isDisabled(), true);
    await name.fill("沿岸41形");
    await panel.getByLabel("動力", { exact: true }).selectOption({ label: "電気モーター" });
    await speed.fill("200");
    await review.tap();
    await panel.getByRole("alert").getByText(/資金が不足/).waitFor();
    assert.equal(await panel.getByRole("button", { name: "開発を確定" }).isDisabled(), true);
    await panel.getByRole("button", { name: "設定に戻る" }).tap();
    assert.equal(await balance.textContent(), before);

    await speed.fill("1e");
    await panel.getByText("最高速度を整数で入力してください。").waitFor();
    assert.equal(await review.isDisabled(), true);
    await speed.fill("41");
    await panel.getByLabel("軌間", { exact: true }).selectOption({ label: "標準軌" });
    await panel.getByLabel("座席", { exact: true }).selectOption({ label: "回転クロスシート" });
    await panel.getByLabel("二階建て", { exact: true }).check();
    await name.fill("A".repeat(160));
    await review.tap();
    await panel.getByRole("heading", { name: "開発内容の確認" }).waitFor();
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    await panel.getByRole("button", { name: "設定に戻る" }).tap();
    await name.fill("沿岸41形");
    await review.tap();
    await panel.getByText(/沿岸41形・電気モーター・41 km\/h・標準軌・二階建て回転クロス/).waitFor();
    const price = await panel.locator(".vehicle-costs div").filter({ hasText: "車両価格" }).locator("dd").textContent();
    const cost = tenThousandYen(await panel.locator(".vehicle-costs div").filter({ hasText: "開発費" }).locator("dd").textContent());
    await panel.getByRole("button", { name: "設定に戻る" }).tap();
    assert.equal(await panel.getByRole("list", { name: "開発済み車両" }).count(), 0);
    assert.equal(await balance.textContent(), before);
    await review.tap();
    await panel.getByRole("button", { name: "開発を確定" }).tap();
    const result = panel.getByRole("list", { name: "開発済み車両" }).getByRole("listitem");
    await result.getByText("沿岸41形").waitFor();
    assert.equal(await result.count(), 1);
    assert.match(await result.textContent(), /41 km\/h・標準軌・二階建て回転クロス/);
    assert.ok((await result.textContent()).includes(price));
    assert.equal(tenThousandYen(await balance.textContent()), tenThousandYen(before) - cost);
    await tapMobileAction(page, open);
}

function pixel(map) {
    return map.locator("img").evaluate(async image => {
        await image.decode();
        const canvas = document.createElement("canvas");
        canvas.width = canvas.height = 1;
        const context = canvas.getContext("2d");
        context.drawImage(image, 0, 0);
        return [...context.getImageData(0, 0, 1, 1).data].slice(0, 3);
    });
}
