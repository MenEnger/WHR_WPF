const assert = require("node:assert/strict");

module.exports = async function testMapMenu(browser, url) {
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
    page.setDefaultTimeout(8_000);
    try {
        await page.goto(url);
        await page.getByRole("button", { name: "潮凪地方", exact: true }).click();
        await page.getByRole("button", { name: "経営を始める" }).click();
        const map = page.getByRole("group", { name: "鉄道路線図の地図" });
        const menu = page.getByRole("region", { name: "地図の操作" });
        const detail = page.getByRole("region", { name: "選択した駅または路線" });
        const discover = page.getByRole("button", { name: "地図メニュー", exact: true });
        const viewport = page.locator(".map-viewport");
        await viewport.scrollIntoViewIfNeeded();
        const wheelDefault = await viewport.evaluate(element => [-100, 100].map(deltaY =>
            element.dispatchEvent(new WheelEvent("wheel", { deltaY, bubbles: true, cancelable: true }))));
        assert.deepEqual(wheelDefault, [false, false]);
        const zoomLevel = page.getByRole("status", { name: "地図の倍率" });
        await zoomLevel.filter({ hasText: /^100%$/ }).waitFor();
        const view = await viewport.boundingBox();
        await page.mouse.move(view.x + view.width * .4, view.y + view.height * .4);
        await page.mouse.wheel(0, -100);
        await zoomLevel.filter({ hasText: /^120%$/ }).waitFor();
        const mapPoint = await viewport.evaluate(element =>
            (element.scrollLeft + .4 * element.clientWidth) / element.firstElementChild.clientWidth);
        assert.ok(Math.abs(mapPoint - .4) < .02);
        await page.getByRole("button", { name: "全体表示", exact: true }).click();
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
        await mobile.getByRole("button", { name: "潮凪地方", exact: true }).tap();
        await mobile.getByRole("button", { name: "経営を始める" }).tap();
        const sheet = mobile.getByRole("complementary", { name: "路線網" });
        const search = sheet.getByRole("searchbox");
        assert.equal(await search.isVisible(), false);
        await sheet.getByRole("button", { name: "路線網パネルを広げる" }).tap();
        await search.waitFor();
        await sheet.getByRole("button", { name: "路線網パネルを広げる" }).tap();
        await sheet.getByRole("button", { name: "路線網パネルを閉じる" }).tap();
        await search.waitFor({ state: "hidden" });
        const viewport = mobile.locator(".map-viewport");
        await viewport.scrollIntoViewIfNeeded();
        const area = await viewport.boundingBox();
        const session = await mobile.context().newCDPSession(mobile);
        const points = gap => [-gap, gap].map(offset => ({
            x: area.x + area.width / 2 + offset, y: area.y + area.height / 2
        }));
        const gesture = (type, touchPoints) => session.send("Input.dispatchTouchEvent", { type, touchPoints });
        await gesture("touchStart", points(25));
        await gesture("touchMove", points(48));
        await gesture("touchEnd", []);
        const zoomToggle = mobile.getByRole("button", { name: /^拡大・縮小の操作、現在の倍率/ });
        await zoomToggle.getByText("192%", { exact: true }).waitFor();
        await gesture("touchStart", points(48));
        await gesture("touchMove", points(25));
        await gesture("touchEnd", []);
        await zoomToggle.getByText("100%", { exact: true }).waitFor();
        const outsideMovePrevented = await viewport.evaluate(element => {
            const inside = new Touch({ identifier: 1, target: element, clientX: 30, clientY: 30 });
            const second = new Touch({ identifier: 2, target: element, clientX: 70, clientY: 30 });
            const outside = new Touch({ identifier: 3, target: document.body, clientX: 260, clientY: 30 });
            const send = (target, type, touches) =>
                target.dispatchEvent(new TouchEvent(type, { bubbles: true, cancelable: true, touches }));
            send(element, "touchstart", [inside, second]);
            send(element, "touchend", [inside]);
            send(document.body, "touchstart", [inside, outside]);
            return !send(document.body, "touchmove", [inside, outside]);
        });
        assert.equal(outsideMovePrevented, false);
        await zoomToggle.getByText("100%", { exact: true }).waitFor();
        await mobile.getByRole("group", { name: "鉄道路線図の地図" }).getByRole("button", { name: "白浦", exact: true }).tap();
        await mobile.getByRole("heading", { name: "白浦 駅" }).waitFor();
        await mobile.waitForFunction(() => {
            const station = document.querySelector(".map-station.selected .station-dot").getBoundingClientRect();
            const sheet = document.querySelector(".network-panel[data-sheet='Half']").getBoundingClientRect();
            const zoom = document.querySelector(".map-zoom-controls").getBoundingClientRect();
            return station.bottom <= sheet.top && zoom.bottom <= sheet.top;
        });
        await zoomToggle.tap();
        const zoomIn = mobile.getByRole("button", { name: "地図を拡大", exact: true });
        await zoomIn.tap();
        await zoomIn.tap();
        await zoomToggle.tap();
        await viewport.scrollIntoViewIfNeeded();
        const beforeSwipe = await viewport.evaluate(element => {
            // 慣性スクロールが終わってから次のタップを行う。
            const initial = element.scrollLeft;
            element.addEventListener("scrollend", function onScrollEnd() {
                if (element.scrollLeft <= initial) return;
                element.dataset.smokeSwipeEnded = "true";
                element.removeEventListener("scrollend", onScrollEnd);
            });
            return initial;
        });
        const bounds = await viewport.boundingBox();
        const touch = (type, x) => session.send("Input.dispatchTouchEvent", {
            type, touchPoints: x == null ? [] : [{ x, y: bounds.y + bounds.height / 2 }]
        });
        await touch("touchStart", bounds.x + bounds.width * .7);
        await touch("touchMove", bounds.x + bounds.width * .55);
        await touch("touchMove", bounds.x + bounds.width * .3);
        await touch("touchEnd");
        await mobile.waitForFunction(left => document.querySelector(".map-viewport").scrollLeft > left, beforeSwipe, { timeout: 5000 });
        await viewport.and(mobile.locator('[data-smoke-swipe-ended="true"]')).waitFor();
        await session.detach();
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
    await page.getByRole("button", { name: "列島幹線", exact: true, pressed: true }).waitFor();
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
        "index.mod": "version:3\nbasicyear:1880\nseason:3\nsteamyear:1970\nkamotu:1\nkm:10\nrpm:100\nlinemc:100\ntecc:100\ninfoh:1\nmap:1\nhojo:1880,1900,10\n#mode:Overlap\nyear:1880\nmoney:500000\nmessage:Test\nltn:0,1,1,1,1,1,1,1\nlk:0,1,3,4,1,1,1,1\nlbs:0,60,60,120,60,60,60,60\nlas:0,1,2,4,3,5,6,7\nmmoney:1000000\nmyear:1900\n#end\n",
        "town.csv": "A,1,12,200,200,35,10\nB,1,12,750,200,35,10\nC,1,12,200,204,35,10\nD,1,12,750,204,35,10\nE,1,12,200,212,35,10\nF,1,12,750,212,35,10\nG,1,12,200,320,35,10\nH,1,12,750,320,35,10\nI,1,12,200,450,35,10\nJ,1,12,750,450,35,10\n",
        "line.csv": "Planned,4,5,1,10,0\nFirst,0,1,1,10,0\nSecond,2,3,1,10,0\nLinear,6,7,1,10,0\nThree,8,9,1,10,0\nFive,8,9,1,10,0\nSix,8,9,1,10,0\nSeven,8,9,1,10,0\n",
        "longway.csv": "", "diagram.csv": "", "map.bmp": bmp
    };
    await page.getByRole("button", { name: "シナリオファイルを選ぶ" }).setInputFiles(
        Object.entries(files).map(([name, bytes]) => ({ name, mimeType: "application/octet-stream", buffer: Buffer.from(bytes) })));
    await page.getByLabel("モード", { exact: true }).getByRole("option", { name: "Overlap", exact: true }).waitFor({ state: "attached" });
    await page.getByRole("button", { name: "経営を始める" }).click();
    await page.getByRole("heading", { name: "Overlap", exact: true }).waitFor();
    const map = page.getByRole("group", { name: "鉄道路線図の地図" });
    const showNames = page.getByLabel("駅名表示", { exact: true });
    await showNames.uncheck();
    assert.equal(await map.locator(".station-label").count(), 0);
    assert.equal(await map.getByRole("button", { name: "A", exact: true }).getAttribute("title"), null);
    await showNames.check();
    await map.locator(".station-label[data-placed]").first().waitFor();
    const placement = await map.evaluate(element => {
        const rect = selector => Array.from(element.querySelectorAll(selector), node => node.getBoundingClientRect());
        const names = rect(".station-label[data-placed]");
        const dots = rect(".station-dot");
        const frame = element.getBoundingClientRect();
        const intersects = (a, b) => a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
        return {
            count: names.length,
            overlap: names.some((name, index) => dots.some(dot => intersects(name, dot)) ||
                names.slice(index + 1).some(other => intersects(name, other))),
            clipped: names.some(name => name.left < frame.left || name.top < frame.top ||
                name.right > frame.right || name.bottom > frame.bottom)
        };
    });
    assert.ok(placement.count >= 4);
    assert.equal(placement.overlap, false);
    assert.equal(placement.clipped, false);
    assert.equal(await map.getByRole("button", { name: "A", exact: true }).getAttribute("title"), "A");
    assert.equal(await map.getByRole("button", { name: "C", exact: true }).count(), 1);
    assert.equal(await map.getByRole("button", { name: "E", exact: true }).count(), 1);
    const route = name => map.getByRole("button", { name, exact: true });
    const stroke = indicator => indicator.evaluate(element => {
        const border = getComputedStyle(element);
        return [border.borderTopColor, border.borderTopWidth];
    });
    const kindLegend = page.getByRole("list", { name: "路線の種類" });
    const widthLegend = page.getByRole("list", { name: "線数" });
    for (const [name, kind, width, description] of [
        ["First A〜B", "非電化", "単線", "非電化標準軌"],
        ["Second C〜D", "電化", "複線", "電化標準軌"],
        ["Linear G〜H", "リニア", "複々線", "リニア軌道"]
    ]) {
        const [color, thickness] = await stroke(route(name).locator("span"));
        assert.equal(color, (await stroke(kindLegend.getByText(kind, { exact: true }).locator("span")))[0]);
        assert.equal(thickness, (await stroke(widthLegend.getByText(width, { exact: true }).locator("span")))[1]);
        assert.equal(await route(name).getAttribute("aria-description"), `敷設済み、${description}、${width}`);
    }
    const centerStyle = name => route(name).locator("span").evaluate(element => getComputedStyle(element, "::after").borderTopStyle);
    assert.equal(await centerStyle("First A〜B"), "dashed");
    assert.equal(await centerStyle("Second C〜D"), "none");
    assert.deepEqual(await stroke(route("Linear G〜H").locator("span")), ["rgb(163, 54, 27)", "8px"]);
    for (const [name, thickness] of [["Three", "7px"], ["Five", "9px"], ["Six", "9px"], ["Seven", "10px"]]) {
        assert.equal((await stroke(route(`${name} I〜J`).locator("span")))[1], thickness);
    }
    await map.scrollIntoViewIfNeeded();
    const bounds = await map.boundingBox();
    const x = bounds.x + bounds.width * 470 / 980;
    const y = bounds.y + bounds.height * 200 / 684;
    const detail = page.getByRole("region", { name: "選択した駅または路線" });
    await page.mouse.click(x, y, { button: "right" });
    await menu.getByRole("button", { name: "この路線の情報" }).click();
    await detail.getByRole("heading", { name: /^First/ }).waitFor();
    assert.deepEqual(await stroke(route("First A〜B").locator("span")), ["rgb(11, 99, 206)", "4px"]);
    // 選択中の路線がないときは、拡張範囲の重なりを通常の描画順で解決する。
    await map.getByRole("button", { name: "G", exact: true }).click();
    await detail.getByRole("heading", { name: "G 駅", exact: true }).waitFor();
    await map.scrollIntoViewIfNeeded();
    const nextBounds = await map.boundingBox();
    await page.mouse.click(nextBounds.x + nextBounds.width * 470 / 980, nextBounds.y + nextBounds.height * 196 / 684);
    await detail.getByRole("heading", { name: /^Second/ }).waitFor();
    await map.scrollIntoViewIfNeeded();
    const plannedBounds = await map.boundingBox();
    const plannedPoint = { x: plannedBounds.x + plannedBounds.width * 470 / 980, y: plannedBounds.y + plannedBounds.height * 212 / 684 };
    const rawTarget = await page.evaluate(({ x, y }) => document.elementFromPoint(x, y)?.closest("[data-map-route]")?.dataset.mapRoute, plannedPoint);
    assert.equal(rawTarget, "built");
    await page.mouse.click(plannedPoint.x, plannedPoint.y, { button: "right" });
    await menu.getByRole("button", { name: "路線コマンド" }).waitFor();
    assert.equal(await menu.getByRole("button", { name: "この路線の情報" }).count(), 0);
    await page.keyboard.press("Escape");
    await map.scrollIntoViewIfNeeded();
    const afterMenu = await map.boundingBox();
    await page.mouse.click(afterMenu.x + afterMenu.width * 470 / 980, afterMenu.y + afterMenu.height * 212 / 684);
    await detail.getByRole("heading", { name: /^Planned/ }).waitFor();

    const zoomIn = page.getByRole("button", { name: "地図を拡大", exact: true });
    await zoomIn.click();
    await zoomIn.click();
    const viewport = page.locator(".map-viewport");
    const scrollLeft = () => viewport.evaluate(element => element.scrollLeft);
    const beforeDrag = await scrollLeft();
    const routePoint = async y => {
        const bounds = await map.boundingBox();
        return { x: bounds.x + bounds.width * 470 / 980, y: bounds.y + bounds.height * y / 684 };
    };
    const dragStart = await routePoint(200);
    await page.mouse.move(dragStart.x, dragStart.y);
    await page.mouse.down();
    await page.mouse.move(dragStart.x - 72, dragStart.y, { steps: 4 });
    await page.mouse.up();
    assert.ok(await scrollLeft() > beforeDrag);
    await detail.getByRole("heading", { name: /^Planned/ }).waitFor();
    const zoomed = await routePoint(200);
    await page.mouse.click(zoomed.x, zoomed.y, { button: "right" });
    await menu.getByRole("button", { name: "この路線の情報" }).click();
    await detail.getByRole("heading", { name: /^First/ }).waitFor();
    await viewport.scrollIntoViewIfNeeded();
    const secondPoint = await routePoint(204);
    await page.mouse.click(secondPoint.x, secondPoint.y);
    await detail.getByRole("heading", { name: /^Second/ }).waitFor();

    const beforeKey = await scrollLeft();
    await map.evaluate(element => element.focus({ preventScroll: true }));
    await page.keyboard.press("ArrowLeft");
    assert.ok(await scrollLeft() < beforeKey);
    const search = page.getByRole("searchbox", { name: "路線名・両端の駅名で検索" });
    await search.fill(" First ");
    const results = page.getByRole("list", { name: "路線一覧" });
    assert.equal(await results.getByRole("button").count(), 1);
    await viewport.evaluate(element => { element.scrollTop = element.scrollHeight; });
    const isFirstInViewport = async () => {
        const point = await routePoint(200);
        const bounds = await viewport.boundingBox();
        return point.x >= bounds.x && point.x <= bounds.x + bounds.width &&
            point.y >= bounds.y && point.y <= bounds.y + bounds.height;
    };
    assert.equal(await isFirstInViewport(), false);
    await results.getByRole("button", { name: /^First/ }).click();
    await detail.getByRole("heading", { name: /^First/ }).waitFor();
    assert.equal(await isFirstInViewport(), true);
    const zoomOut = page.getByRole("button", { name: "地図を縮小", exact: true });
    await zoomIn.press("Enter");
    await zoomIn.press("Enter");
    assert.equal(await page.getByLabel("地図の倍率").textContent(), "400%");
    assert.equal(await zoomOut.evaluate(element => document.activeElement === element), true);
    await page.getByRole("button", { name: "全体表示", exact: true }).press("Enter");
    assert.equal(await scrollLeft(), 0);
    assert.equal(await page.getByLabel("地図の倍率").textContent(), "100%");
    assert.equal(await zoomIn.evaluate(element => document.activeElement === element), true);

    const layout = detail.getByRole("group", { name: "線数・待避線の変更" });
    await layout.getByRole("button", { name: "増線する" }).click();
    await layout.getByText("単線 → 複線", { exact: true }).waitFor();
    await layout.getByRole("button", { name: "線路工事を確定" }).click();
    await layout.getByText("線路設備を変更しました。").waitFor();
    assert.deepEqual(await stroke(route("First A〜B").locator("span")), ["rgb(11, 99, 206)", "6px"]);
    assert.equal(await route("First A〜B").getAttribute("aria-description"), "敷設済み、非電化標準軌、複線");

    await search.fill("Three");
    await results.getByRole("button", { name: /^Three/ }).click();
    await detail.getByRole("heading", { name: /^Three/ }).waitFor();
    await map.scrollIntoViewIfNeeded();
    const overlap = await routePoint(450);
    assert.equal(await page.evaluate(({ x, y }) =>
        document.elementFromPoint(x, y)?.closest("[data-map-route]")?.getAttribute("aria-label"), overlap), "Three I〜J");
    await page.mouse.click(overlap.x, overlap.y, { button: "right" });
    await menu.getByRole("button", { name: "この路線の情報" }).click();
    await detail.getByRole("heading", { name: /^Three/ }).waitFor();

    const clickPoint = await routePoint(450);
    await page.mouse.click(clickPoint.x, clickPoint.y);
    await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
    assert.equal(await route("Three I〜J").getAttribute("aria-pressed"), "true");

    await page.mouse.click(clickPoint.x, clickPoint.y + 9, { button: "right" });
    await menu.getByRole("button", { name: "この路線の情報" }).click();
    await detail.getByRole("heading", { name: /^Three/ }).waitFor();

    // 選択路線の拡張範囲と別の路線の実線が重なる位置では、実線を優先する。
    const tracePoint = await routePoint(450);
    await page.mouse.click(tracePoint.x, tracePoint.y + 4);
    await detail.getByRole("heading", { name: /^Seven/ }).waitFor();
}
