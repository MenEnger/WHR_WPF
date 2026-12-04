export function supportsFolderSelection() {
    return "webkitdirectory" in document.createElement("input");
}

export function directFileIndices(input, limit) {
    const indices = [];
    for (let index = 0; index < input.files.length && indices.length < limit; index++) {
        // フォルダー選択は子孫も含むため、選んだフォルダー直下のファイルだけを渡す。
        if (input.files[index].webkitRelativePath.split("/").length === 2) indices.push(index);
    }
    return indices;
}

export async function decodeMap(bytes, type) {
    const url = URL.createObjectURL(new Blob([bytes], { type }));
    try {
        const image = new Image();
        image.src = url;
        await image.decode();
        return url;
    } catch (error) {
        URL.revokeObjectURL(url);
        throw error;
    }
}

export async function toPng(url) {
    const image = new Image();
    image.src = url;
    await image.decode();
    const canvas = document.createElement("canvas");
    canvas.width = image.naturalWidth;
    canvas.height = image.naturalHeight;
    canvas.getContext("2d").drawImage(image, 0, 0);
    const png = await new Promise((resolve, reject) => canvas.toBlob(blob => {
        if (blob) resolve(blob);
        else reject(new Error("地図をPNGに変換できません。"));
    }, "image/png"));
    return new Uint8Array(await png.arrayBuffer());
}

export function downloadSave(bytes, name) {
    const url = URL.createObjectURL(new Blob([bytes], { type: "application/zip" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = name;
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 30_000);
}

export function releaseMaps(urls) {
    for (const url of urls) URL.revokeObjectURL(url);
}
