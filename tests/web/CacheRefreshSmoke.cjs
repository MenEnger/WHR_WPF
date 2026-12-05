const assert = require("node:assert/strict");
const { readFile } = require("node:fs/promises");
const path = require("node:path");

module.exports = async function testCacheRefresh(browser, root, prefix, servePublishedFiles) {
    const sources = new Map(await Promise.all([
        "index.html", "app.css", "map-menu.js", "station-labels.js", "scenario-files.js",
        "_framework/blazor.webassembly.js", "_framework/dotnet.js"
    ].map(async name => [name, await readFile(path.join(root, name), "utf8")])));
    let version = 1;
    const requests = [];
    const server = servePublishedFiles(root, (name, request, response) => {
        if (!sources.has(name)) return false;
        const etag = `"cache-smoke-${version}"`;
        requests.push({ name, etag: request.headers["if-none-match"] });
        response.setHeader("Cache-Control", "public, max-age=600");
        response.setHeader("ETag", etag);
        if (request.headers["if-none-match"] === etag) {
            response.writeHead(304).end();
            return true;
        }
        let body = sources.get(name);
        if (name === "index.html") body = body.replace("<title>", `<title>配布${version} `);
        if (name === "app.css") body += `\n:root { --smoke-release: ${version}; }`;
        if (name === "map-menu.js") body += `\ndocument.body.dataset.mapRelease = "${version}";`;
        if (name === "station-labels.js") body += `\ndocument.body.dataset.labelRelease = "${version}";`;
        if (name === "scenario-files.js") body += `\ndocument.body.dataset.scenarioRelease = "${version}";`;
        response.end(body);
        return true;
    });
    await new Promise((resolve, reject) => {
        server.once("error", reject);
        server.listen(0, "127.0.0.1", resolve);
    });
    const url = `http://127.0.0.1:${server.address().port}${prefix}`;
    const context = await browser.newContext();
    try {
        const playing = await context.newPage();
        playing.setDefaultTimeout(10000);
        await playing.goto(url);
        const verifyRelease = async (page, expected) => {
            await page.getByRole("button", { name: "経営を始める" }).waitFor();
            assert.match(await page.title(), new RegExp(`^配布${expected}`));
            await page.waitForFunction(value => {
                const css = getComputedStyle(document.documentElement).getPropertyValue("--smoke-release").trim();
                return css === value && document.body.dataset.mapRelease === value &&
                    document.body.dataset.labelRelease === value && document.body.dataset.scenarioRelease === value;
            }, String(expected), { timeout: 10000 });
        };
        await verifyRelease(playing, 1);
        await playing.waitForFunction(async () => Boolean((await navigator.serviceWorker.getRegistration())?.active),
            null, { timeout: 10000 });
        assert.equal(await playing.evaluate(async () => (await navigator.serviceWorker.ready).scope), url);
        await playing.getByRole("button", { name: "潮凪地方", exact: true }).click();
        await playing.getByRole("button", { name: "経営を始める" }).click();
        const next = playing.getByRole("button", { name: "次の週へ", exact: true });
        await next.click();
        await playing.getByText("1880年1月・第2週", { exact: true }).waitFor();

        requests.length = 0;
        version = 2;
        for (const target of [url, `${url}index.html`]) {
            const opened = await context.newPage();
            opened.setDefaultTimeout(10000);
            await opened.goto(target);
            await verifyRelease(opened, 2);
            assert.equal(await opened.evaluate(() => Boolean(navigator.serviceWorker.controller)), true);
            await opened.getByRole("button", { name: "経営を始める" }).click();
            await opened.getByRole("group", { name: "鉄道路線図の地図" }).waitFor();
            await opened.close();
        }
        for (const name of sources.keys()) {
            assert.ok(requests.some(request => request.name === name && request.etag === '"cache-smoke-1"'), name);
        }
        assert.match(await playing.title(), /^配布1/);
        await next.click();
        await playing.getByText("1880年1月・第3週", { exact: true }).waitFor();
    } finally {
        await context.close();
        server.close();
    }
};
