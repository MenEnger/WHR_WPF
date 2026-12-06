const assert = require("node:assert/strict");
const { createHash } = require("node:crypto");
const { mkdir, readFile, writeFile } = require("node:fs/promises");
const { join } = require("node:path");
const { chromium } = require("playwright");
const { stations, corridors, modes, through, demand } = require("./japan-network.cjs");

const width = 980;
const height = 684;
const sourceUrl = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_10m_admin_0_countries.geojson";
const sourceHash = "239eec57ac17f100a11e2536cffc56752c318b50ae765b0918ff7aab4ce8f255";
const output = join(__dirname, "../../assets/scenarios/japan");
const radians = degrees => degrees * Math.PI / 180;

function makeMap(countries) {
    const japan = countries.features.find(feature => feature.properties.ADM0_A3 === "JPN");
    assert.equal(japan?.geometry.type, "MultiPolygon");
    // 本州・北海道・四国・九州と近隣の島を含む。南西諸島はこのシナリオの範囲外。
    const polygons = japan.geometry.coordinates.filter(([coast]) =>
        coast.some(([lon, lat]) => lon >= 128 && lon <= 147 && lat >= 31 && lat <= 46) &&
        !coast.every(([lon, lat]) => lon >= 138.7 && lon <= 140.1 && lat < 34.65));
    function coastArea([coast]) {
        return Math.abs(coast.slice(1).reduce((sum, [lon, lat], index) =>
            sum + coast[index][0] * lat - lon * coast[index][1], 0));
    }
    const mainIslands = polygons.toSorted((a, b) => coastArea(b) - coastArea(a)).slice(0, 4);
    const honshu = mainIslands[0];
    // ゲーム内に駅がない伊豆半島の張り出しを省き、陸続きの海岸線を短絡する。
    const [honshuCoast, ...honshuHoles] = honshu;
    const simplifiedHonshu = [honshuCoast.filter(([lon, lat]) =>
        !(lon >= 138.68 && lon <= 139.22 && lat >= 34.55 && lat < 35.08)), ...honshuHoles];
    const angle = radians(21);
    function rotate(lon, lat) {
        const x = (lon - 137) * Math.cos(radians(37));
        const y = 37 - lat;
        return [x * Math.cos(angle) - y * Math.sin(angle), x * Math.sin(angle) + y * Math.cos(angle)];
    }
    // 遠い島で縮尺が下がらないよう、主要四島の輪郭を収める。
    const points = [simplifiedHonshu, ...mainIslands.slice(1)].flat(2).map(([lon, lat]) => rotate(lon, lat));
    const bounds = points.reduce(([left, top, right, bottom], [x, y]) =>
        [Math.min(left, x), Math.min(top, y), Math.max(right, x), Math.max(bottom, y)],
        [Infinity, Infinity, -Infinity, -Infinity]);
    const [left, top, right, bottom] = bounds;
    const scale = Math.min((width - 40) / (right - left), (height - 40) / (bottom - top));
    function project(lon, lat) {
        const [x, y] = rotate(lon, lat);
        return [width / 2 + (x - (left + right) / 2) * scale, height / 2 + (y - (top + bottom) / 2) * scale];
    }
    const paths = polygons.map(coast => {
        const polygon = coast === honshu ? simplifiedHonshu : coast;
        const outline = polygon.map(ring => "M" + ring.map(([lon, lat]) =>
            project(lon, lat).map(value => value.toFixed(2)).join(" ")).join("L") + "Z").join("");
        return `    <path d="${outline}"/>`;
    }).join("\n");
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}">
  <title>列島幹線の背景地図</title>
  <desc>Natural Earth 1:10m v5.1.2 Admin 0 Countries の日本の海岸線を加工。伊豆半島・周辺の島は表示用に簡略化。</desc>
  <defs>
    <linearGradient id="sea" x2="1" y2="1"><stop stop-color="#142d42"/><stop offset="1" stop-color="#285267"/></linearGradient>
    <linearGradient id="land" x2="1" y2="1"><stop stop-color="#4a6d60"/><stop offset="1" stop-color="#63836b"/></linearGradient>
  </defs>
  <rect width="${width}" height="${height}" fill="url(#sea)"/>
  <g fill="url(#land)" stroke="#9bb296" stroke-width="0.9" fill-rule="evenodd" stroke-linejoin="round">
${paths}
  </g>
</svg>
`;
    return { project, svg };
}

async function toBitmap(svg) {
    const browser = await chromium.launch({ channel: process.env.WHR_BROWSER_CHANNEL || "msedge" });
    try {
        const page = await browser.newPage();
        const encoded = await page.evaluate(async ({ source, width, height }) => {
            const image = new Image();
            image.src = "data:image/svg+xml;charset=utf-8," + encodeURIComponent(source);
            await image.decode();
            const canvas = document.createElement("canvas");
            canvas.width = width;
            canvas.height = height;
            const context = canvas.getContext("2d");
            context.drawImage(image, 0, 0);
            const rgba = context.getImageData(0, 0, width, height).data;
            let binary = "";
            for (let start = 0; start < rgba.length; start += 8192)
                binary += String.fromCharCode(...rgba.subarray(start, start + 8192));
            return btoa(binary);
        }, { source: svg, width, height });
        const rgba = Buffer.from(encoded, "base64");
        const rowSize = Math.ceil(width * 3 / 4) * 4;
        const bmp = Buffer.alloc(54 + rowSize * height);
        bmp.write("BM");
        bmp.writeUInt32LE(bmp.length, 2);
        bmp.writeUInt32LE(54, 10);
        bmp.writeUInt32LE(40, 14);
        bmp.writeInt32LE(width, 18);
        bmp.writeInt32LE(height, 22);
        bmp.writeUInt16LE(1, 26);
        bmp.writeUInt16LE(24, 28);
        bmp.writeUInt32LE(rowSize * height, 34);
        // 24ビットBMPは下の行からBGR順で格納する。
        for (let y = 0; y < height; y++) {
            for (let x = 0; x < width; x++) {
                const from = (y * width + x) * 4;
                const to = 54 + (height - 1 - y) * rowSize + x * 3;
                bmp.set([rgba[from + 2], rgba[from + 1], rgba[from]], to);
            }
        }
        return bmp;
    } finally {
        await browser.close();
    }
}

function estimateDistance(a, b) {
    const dLat = radians(b.lat - a.lat);
    const dLon = radians(b.lon - a.lon);
    const h = Math.sin(dLat / 2) ** 2 +
        Math.cos(radians(a.lat)) * Math.cos(radians(b.lat)) * Math.sin(dLon / 2) ** 2;
    return Math.max(1, Math.round(6371 * 2 * Math.asin(Math.sqrt(h)) * 1.18));
}

function scenarioFiles(project) {
    const towns = new Map(stations.map((station, id) => {
        const [name, lat, lon, population, freight] = station.split(" ");
        return [name, { id, lat: Number(lat), lon: Number(lon), population: Number(population), freight: Number(freight), degree: 0 }];
    }));
    assert.equal(towns.size, stations.length);
    const lineIds = new Map();
    const lineRows = [];
    const edgeKey = (a, b) => [a, b].sort().join(" ");
    for (const [name, grade, terrain, route] of corridors) {
        const stops = route.split(" ");
        for (let i = 1; i < stops.length; i++) {
            const key = edgeKey(stops[i - 1], stops[i]);
            const start = towns.get(stops[i - 1]);
            const end = towns.get(stops[i]);
            assert.ok(start && end && start !== end && !lineIds.has(key), key);
            start.degree++;
            end.degree++;
            lineIds.set(key, lineRows.length);
            lineRows.push([name, start.id, end.id, grade, estimateDistance(start, end), terrain]);
        }
    }
    function routeIds(route) {
        const stops = route.split(" ");
        const lines = stops.slice(1).map((stop, i) => {
            const line = lineIds.get(edgeKey(stops[i], stop));
            assert.notEqual(line, undefined, `${stops[i]}～${stop}`);
            return line;
        });
        return { start: towns.get(stops[0]).id, end: towns.get(stops.at(-1)).id, lines };
    }
    const townRows = [...towns].map(([name, town]) => {
        assert.ok(town.degree > 0, name);
        const [x, y] = project(town.lon, town.lat).map(Math.round);
        assert.ok(x >= 0 && x < width && y >= 0 && y < height, name);
        return [name, 0, name === "東京" ? 20 : town.degree >= 3 ? 16 : 12, x, y, town.population, town.freight];
    });
    const longwayRows = demand.map(([route, freight]) => {
        const { start, end, lines } = routeIds(route);
        return [start, end, ...lines.map(id => id + 1), freight ? -1 : -2];
    });
    const diagramRows = through.map(([name, route]) => {
        const { start, end, lines } = routeIds(route);
        return [name, start, end, ...lines.map(id => id + 1), -1];
    });
    const modeRows = modes.flatMap(mode => {
        const opened = new Map();
        for (const [route, car, frequency, speed, tracks, rail] of mode.operating) {
            for (const id of routeIds(route).lines) {
                assert.ok(!opened.has(id), route);
                opened.set(id, { car, frequency, speed, tracks, rail });
            }
        }
        // others を持つモードは、unbuilt に挙げた区間を除く残りを同じ設備で開業済みにする。
        assert.ok(!mode.unbuilt || mode.others, `${mode.name}: unbuilt は others と組で指定する`);
        const unbuilt = new Set((mode.unbuilt ?? []).flatMap(route => routeIds(route).lines));
        for (const id of unbuilt) assert.ok(!opened.has(id), `${mode.name}: ${lineRows[id][0]}は開業と未成の両方に指定されている`);
        if (mode.others) {
            const [car, frequency, speed, tracks, rail] = mode.others;
            lineRows.forEach((_, id) => {
                if (!opened.has(id) && !unbuilt.has(id)) opened.set(id, { car, frequency, speed, tracks, rail });
            });
        }
        const goals = mode.goals ?? {};
        const settings = { ltn: "opened", lk: "rail", lbs: "speed", las: "tracks", ulc: "car", ulcr: "frequency" };
        return [`#mode:${mode.name}`, `year:${mode.year}`, `money:${mode.money}`, `message:${mode.message}`,
            ...(mode.basicYear ? [`modebasicyear:${mode.basicYear}`] : []),
            ...(mode.population ? [`people:${mode.population}`] : []),
            ...mode.technology, ...mode.cars.map(car => `car:${car}`),
            ...Object.entries(settings).map(([key, field]) =>
                `${key}:${lineRows.map((_, id) => field === "opened" ? Number(opened.has(id)) : (opened.get(id)?.[field] ?? 0)).join(",")}`),
            ...(goals.build ? [`mmake:${goals.build}`] : []),
            ...(goals.speed ? [`mlbs:${goals.speed.join(",")}`] : []),
            // tec は [動力（1=蒸気）, 速度]。
            ...(goals.tec ? [`mtec:${goals.tec.join(",")}`] : []),
            ...(goals.money ? [`mmoney:${goals.money}`] : []), `myear:${mode.deadline}`, "#end"];
    });
    const settings = ["version:3", "basicyear:1955", "season:3", "steamyear:2030", "kamotu:1", "km:13",
        "rpm:100", "linemc:100", "tecc:100", "infoh:1", "map:1", "hojo:1955,1965,150"];
    const csv = rows => rows.map(row => row.join(",")).join("\n") + "\n";
    return {
        "index.mod": [...settings, ...modeRows, ""].join("\n"),
        "town.csv": csv(townRows),
        "line.csv": csv(lineRows),
        "longway.csv": csv(longwayRows),
        "diagram.csv": csv(diagramRows)
    };
}

async function main() {
    const file = process.argv[2];
    const bytes = file ? await readFile(file) : Buffer.from(await fetch(sourceUrl).then(response => {
        assert.ok(response.ok, `Natural Earth: HTTP ${response.status}`);
        return response.arrayBuffer();
    }));
    assert.equal(createHash("sha256").update(bytes).digest("hex"), sourceHash, "地理データが所定の版と一致しません。");
    const { project, svg } = makeMap(JSON.parse(bytes));
    const files = scenarioFiles(project);
    const bitmap = await toBitmap(svg);
    await mkdir(output, { recursive: true });
    await Promise.all(Object.entries({ ...files, "map.svg": svg, "map.bmp": bitmap })
        .map(([name, data]) => writeFile(join(output, name), data)));
}

main().catch(error => { console.error(error); process.exitCode = 1; });
