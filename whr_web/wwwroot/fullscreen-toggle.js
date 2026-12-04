class FullscreenToggle extends HTMLElement {
    #button = document.createElement("button");
    #status = document.createElement("span");
    #pending = false;

    connectedCallback() {
        this.hidden = !document.fullscreenEnabled ||
            typeof document.documentElement.requestFullscreen !== "function" ||
            typeof document.exitFullscreen !== "function";
        if (this.hidden) return;

        if (!this.#button.parentNode) {
            this.#button.type = "button";
            this.#button.className = "quiet-button";
            this.#button.addEventListener("click", this.#toggle);
            this.#status.className = "fullscreen-message";
            this.#status.setAttribute("role", "status");
            this.append(this.#button, this.#status);
        }
        document.addEventListener("fullscreenchange", this.#syncLabel);
        this.#syncLabel();
    }

    disconnectedCallback() {
        document.removeEventListener("fullscreenchange", this.#syncLabel);
    }

    #syncLabel = () => {
        this.#button.textContent = document.fullscreenElement === document.documentElement
            ? "全画面を終了" : "全画面";
    };

    #toggle = async () => {
        if (this.#pending) return;
        this.#pending = true;
        this.#status.textContent = "";
        try {
            // ブラウザーが要求するユーザー操作の中で全画面化を呼び出す。
            if (document.fullscreenElement === document.documentElement) {
                await document.exitFullscreen();
            } else {
                await document.documentElement.requestFullscreen();
            }
        } catch {
            this.#status.textContent = "全画面表示を切り替えられませんでした。";
        } finally {
            this.#pending = false;
        }
    };
}

customElements.define("whr-fullscreen-toggle", FullscreenToggle);
