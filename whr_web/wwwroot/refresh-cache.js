const scope = new URL(self.registration.scope);
const revalidate = new Set(["script", "style", "image"]);

self.addEventListener("fetch", event => {
    const request = event.request;
    if (request.method !== "GET") return;

    const url = new URL(request.url);
    if (url.origin !== scope.origin || !url.pathname.startsWith(scope.pathname)) return;
    if (request.mode !== "navigate" && !revalidate.has(request.destination)) return;

    // HTML と固定名の起動モジュールを再検証し、変更がなければ HTTP キャッシュを使う。
    event.respondWith(fetch(request, { cache: "no-cache" }));
});
