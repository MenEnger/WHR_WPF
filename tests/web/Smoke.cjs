const assert = require("node:assert/strict");
const { createReadStream } = require("node:fs");
const { stat } = require("node:fs/promises");
const { createServer } = require("node:http");
const path = require("node:path");
const { chromium } = require("playwright");

const prefix = "/WHR_WPF/";
const contentTypes = {
    ".html": "text/html; charset=utf-8", ".css": "text/css", ".js": "text/javascript",
    ".mjs": "text/javascript", ".wasm": "application/wasm", ".json": "application/json"
};

function servePublishedFiles(root) {
    return createServer(async (request, response) => {
        const pathname = new URL(request.url, "http://localhost").pathname;
        const file = path.resolve(root, pathname.slice(prefix.length) || "index.html");
        if (!pathname.startsWith(prefix) || !file.startsWith(root + path.sep) ||
            !(await stat(file).catch(() => null))?.isFile()) {
            response.writeHead(404).end();
            return;
        }
        response.setHeader("Content-Type", contentTypes[path.extname(file)] || "application/octet-stream");
        createReadStream(file).pipe(response);
    });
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
        await desktop.getByRole("button", { name: "次の週へ" }).click();
        await desktop.getByText("1880年1月・第2週").waitFor();
        await desktop.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await desktop.getByRole("button", { name: "続ける" }).click();
        await detail.getByText("未敷設").waitFor();
        if (process.env.WHR_WEB_SCREENSHOT) await desktop.screenshot({ path: process.env.WHR_WEB_SCREENSHOT });
        await desktop.getByRole("button", { name: "タイトルへ", exact: true }).click();
        await desktop.getByRole("button", { name: "タイトルに戻る" }).click();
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
        const previousDate = await desktop.locator(".stat dd[aria-live]").textContent();
        await next.click();
        assert.notEqual(await desktop.locator(".stat dd[aria-live]").textContent(), previousDate);
        assert.deepEqual(errors, []);

        const mobile = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
        await mobile.goto(url);
        await mobile.getByRole("button", { name: "経営を始める" }).tap();
        await mobile.getByRole("list", { name: "駅一覧" }).getByRole("button", { name: /柊野/ }).tap();
        await mobile.getByRole("heading", { name: "柊野 駅" }).waitFor();
        assert.equal(await mobile.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
        if (process.env.WHR_WEB_MOBILE_SCREENSHOT) await mobile.screenshot({ path: process.env.WHR_WEB_MOBILE_SCREENSHOT, fullPage: true });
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
