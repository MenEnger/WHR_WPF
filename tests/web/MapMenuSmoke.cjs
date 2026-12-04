const assert = require("node:assert/strict");

module.exports = async function testMapMenu(browser, url) {
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    page.setDefaultTimeout(8_000);
    try {
        await page.goto(url);
        await page.getByRole("button", { name: "経営を始める" }).click();
        const map = page.getByRole("group", { name: "鉄道路線図の地図" });
        const menu = page.getByRole("region", { name: "地図の操作" });
        const detail = page.getByRole("region", { name: "選択した駅または路線" });
        const discover = page.getByRole("button", { name: "地図メニュー", exact: true });
        const technology = page.getByRole("button", { name: "技術投資", exact: true });
        await technology.focus();
        await technology.press("Shift+F10");
        await menu.getByRole("button", { name: "次の週へ" }).waitFor();
        assert.equal(await menu.getByRole("button", { name: /情報$/ }).filter({ hasText: /^この/ }).count(), 0);
        await page.keyboard.press("Escape");
        assert.equal(await menu.count(), 0);
        assert.equal(await technology.evaluate(element => element === document.activeElement), true);

        const station = map.getByRole("button", { name: "柊野", exact: true });
        await station.click({ button: "right" });
        await menu.getByRole("button", { name: "この駅の都市情報" }).waitFor();
        assert.equal(await station.getAttribute("aria-pressed"), "false");
        await menu.getByRole("button", { name: "この駅の都市情報" }).click();
        await detail.getByRole("heading", { name: "柊野 駅" }).waitFor();
        assert.equal(await detail.evaluate(element => element === document.activeElement), true);
        const otherStation = map.getByRole("button", { name: "白浦", exact: true });
        await station.click({ button: "right" });
        await otherStation.click({ button: "right" });
        await menu.getByRole("button", { name: "この駅の都市情報" }).click();
        await detail.getByRole("heading", { name: "白浦 駅" }).waitFor();
        await otherStation.click({ button: "right" });
        await station.click();
        await detail.getByRole("heading", { name: "柊野 駅" }).waitFor();
        assert.equal(await menu.count(), 0);

        const route = map.getByRole("button", { name: "中央線 白浦〜柊野" });
        await route.click({ button: "right" });
        await menu.getByRole("button", { name: "この路線の情報" }).waitFor();
        assert.equal(await route.getAttribute("aria-pressed"), "false");
        await menu.getByRole("button", { name: "この路線の情報" }).click();
        await detail.getByRole("heading", { name: /中央線/ }).waitFor();
        const proposed = map.getByRole("button", { name: "朝峰線 柊野〜朝峰" });
        await proposed.click({ button: "right" });
        await menu.getByRole("button", { name: "路線コマンド" }).waitFor();
        assert.equal(await menu.getByRole("button", { name: "この路線の情報" }).count(), 0);
        await page.keyboard.press("Escape");

        await discover.click();
        await menu.getByRole("button", { name: "駅名表示" }).click();
        assert.equal(await page.getByLabel("駅名表示", { exact: true }).isChecked(), false);
        await discover.click();
        const outside = page.getByRole("button", { name: "全体情報", exact: true }).first();
        await outside.click();
        assert.equal(await menu.count(), 0);
        assert.equal(await outside.evaluate(element => element === document.activeElement), true);
        await page.getByRole("region", { name: "全体情報", exact: true }).waitFor();
        await page.getByRole("button", { name: "複数週", exact: true }).click();
        await discover.click();
        assert.equal(await menu.getByRole("button", { name: "次の週へ" }).isDisabled(), true);
        await menu.getByRole("button", { name: "技術投資" }).click();
        const investment = page.getByRole("region", { name: "技術投資" });
        assert.equal(await investment.getByLabel("蒸気機関の週次投資額").isDisabled(), true);
        await page.getByRole("region", { name: "複数週送り" }).getByRole("button", { name: "取り消す" }).click();
        await testOverlappingTracks(page, menu);
    } catch (error) {
        console.error(await page.getByRole("alert").allTextContents());
        throw error;
    } finally {
        await page.close();
    }
    const mobile = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
    try {
        await mobile.goto(url);
        await mobile.getByRole("button", { name: "経営を始める" }).tap();
        await mobile.getByRole("button", { name: "地図メニュー", exact: true }).tap();
        const menu = mobile.getByRole("region", { name: "地図の操作" });
        await menu.getByRole("button", { name: "次の週へ" }).tap();
        await mobile.getByText("1880年1月・第2週").waitFor();
        assert.equal(await menu.count(), 0);
    } finally {
        await mobile.close();
    }
};

async function testOverlappingTracks(page, menu) {
    await page.getByRole("button", { name: "タイトルへ", exact: true }).click();
    await page.getByRole("button", { name: "タイトルに戻る" }).click();
    const bmp = Buffer.alloc(58);
    bmp.write("BM");
    bmp.writeUInt32LE(58, 2);
    bmp.writeUInt32LE(54, 10);
    bmp.writeUInt32LE(40, 14);
    bmp.writeInt32LE(1, 18);
    bmp.writeInt32LE(1, 22);
    bmp.writeUInt16LE(1, 26);
    bmp.writeUInt16LE(24, 28);
    bmp.writeUInt32LE(4, 34);
    const files = {
        "index.mod": "version:3\nbasicyear:1880\nseason:3\nsteamyear:1970\nkamotu:1\nkm:10\nrpm:100\nlinemc:100\ntecc:100\ninfoh:1\nmap:1\nhojo:1880,1900,10\n#mode:Overlap\nyear:1880\nmoney:5000\nmessage:Test\nltn:0,1,1\nlbs:0,60,60\nlas:0,1,1\nmmoney:1000000\nmyear:1900\n#end\n",
        "town.csv": "A,1,12,200,200,35,10\nB,1,12,750,200,35,10\nC,1,12,200,204,35,10\nD,1,12,750,204,35,10\nE,1,12,200,208,35,10\nF,1,12,750,208,35,10\n",
        "line.csv": "Planned,4,5,1,10,0\nFirst,0,1,1,10,0\nSecond,2,3,1,10,0\n",
        "longway.csv": "", "diagram.csv": "", "map.bmp": bmp
    };
    await page.getByRole("button", { name: "シナリオファイルを選ぶ" }).setInputFiles(
        Object.entries(files).map(([name, bytes]) => ({ name, mimeType: "application/octet-stream", buffer: Buffer.from(bytes) })));
    await page.getByLabel("モード", { exact: true }).getByRole("option", { name: "Overlap", exact: true }).waitFor({ state: "attached" });
    await page.getByRole("button", { name: "経営を始める" }).click();
    await page.getByRole("heading", { name: "Overlap", exact: true }).waitFor();
    const map = page.getByRole("group", { name: "鉄道路線図の地図" });
    await map.scrollIntoViewIfNeeded();
    const bounds = await map.boundingBox();
    const x = bounds.x + bounds.width * 470 / 980;
    const y = bounds.y + bounds.height * 200 / 684;
    const detail = page.getByRole("region", { name: "選択した駅または路線" });
    await page.mouse.click(x, y, { button: "right" });
    await menu.getByRole("button", { name: "この路線の情報" }).click();
    await detail.getByRole("heading", { name: /^First/ }).waitFor();
    await map.scrollIntoViewIfNeeded();
    const nextBounds = await map.boundingBox();
    await page.mouse.click(nextBounds.x + bounds.width * 470 / 980, nextBounds.y + bounds.height * 196 / 684);
    await detail.getByRole("heading", { name: /^Second/ }).waitFor();
    await map.scrollIntoViewIfNeeded();
    const plannedBounds = await map.boundingBox();
    const plannedPoint = { x: plannedBounds.x + plannedBounds.width * 470 / 980, y: plannedBounds.y + plannedBounds.height * 208 / 684 };
    const rawTarget = await page.evaluate(({ x, y }) => document.elementFromPoint(x, y)?.closest("[data-map-route]")?.dataset.mapRoute, plannedPoint);
    assert.equal(rawTarget, "built");
    await page.mouse.click(plannedPoint.x, plannedPoint.y, { button: "right" });
    await menu.getByRole("button", { name: "路線コマンド" }).waitFor();
    assert.equal(await menu.getByRole("button", { name: "この路線の情報" }).count(), 0);
    await page.keyboard.press("Escape");
    await map.scrollIntoViewIfNeeded();
    const afterMenu = await map.boundingBox();
    await page.mouse.click(afterMenu.x + afterMenu.width * 470 / 980, afterMenu.y + afterMenu.height * 208 / 684);
    await detail.getByRole("heading", { name: /^Planned/ }).waitFor();
}
