export async function decodeMap(bytes) {
    const url = URL.createObjectURL(new Blob([bytes], { type: "image/bmp" }));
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

export function releaseMaps(urls) {
    for (const url of urls) URL.revokeObjectURL(url);
}
