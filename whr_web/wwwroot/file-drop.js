const pickerSelector = "#scenario-folder, #scenario-files, #resume-file";
const hasFiles = event => Array.from(event.dataTransfer?.types ?? []).includes("Files");
const isIndex = name => name.toLowerCase() === "index.mod";

// 領域外に落としたファイルでページが移動しないようにする。
for (const type of ["dragover", "drop"]) {
    document.addEventListener(type, event => {
        if (!hasFiles(event) || event.target.closest("whr-file-drop")) return;
        event.preventDefault();
        if (type === "dragover") event.dataTransfer.dropEffect = "none";
    });
}

async function readDirectEntries(directory, limit) {
    const reader = directory.createReader();
    const files = [];
    for (;;) {
        // ブラウザーは複数回に分けて直下の項目を返す。
        const batch = await new Promise((resolve, reject) => reader.readEntries(resolve, reject));
        if (batch.length === 0) return files;
        for (const entry of batch) {
            if (entry.isFile) files.push(entry);
            if (files.length > limit) return files;
        }
    }
}

class GameFileDrop extends HTMLElement {
    #generation = 0;

    connectedCallback() {
        this.addEventListener("dragover", this.#highlight);
        this.addEventListener("dragleave", this.#clearHighlight);
        this.addEventListener("drop", this.#drop);
        document.addEventListener("change", this.#pickerChanged, true);
    }

    disconnectedCallback() {
        this.#generation++;
        this.removeEventListener("dragover", this.#highlight);
        this.removeEventListener("dragleave", this.#clearHighlight);
        this.removeEventListener("drop", this.#drop);
        document.removeEventListener("change", this.#pickerChanged, true);
    }

    #notice(message) {
        this.querySelector(".file-drop-message").textContent = message;
    }

    #highlight = event => {
        if (!hasFiles(event)) return;
        event.preventDefault();
        event.dataTransfer.dropEffect = "copy";
        this.setAttribute("data-dragging", "");
    };

    #clearHighlight = () => this.removeAttribute("data-dragging");

    #pickerChanged = event => {
        if (!event.target.matches(pickerSelector)) return;
        this.#generation++;
        this.#notice("");
    };

    #drop = async event => {
        if (!hasFiles(event)) return;
        event.preventDefault();
        this.#clearHighlight();

        const scenario = document.getElementById("scenario-files");
        const resume = document.getElementById("resume-file");
        if (!scenario || !resume || scenario.disabled || resume.disabled) return;
        const generation = ++this.#generation;
        const current = () => generation === this.#generation && this.isConnected &&
            scenario.isConnected && resume.isConnected && !scenario.disabled && !resume.disabled;
        const announce = message => { if (current()) this.#notice(message); };
        this.#notice("");

        try {
            // drop の処理中にファイルとフォルダーへの参照を確保する。
            const items = Array.from(event.dataTransfer.items).filter(item => item.kind === "file");
            const directories = items.map(item => item.getAsEntry?.() ?? item.webkitGetAsEntry?.())
                .filter(entry => entry?.isDirectory);
            let files = Array.from(event.dataTransfer.files);
            const limit = Number(this.dataset.fileLimit);
            let picker = scenario;
            if (directories.length > 0) {
                if (Math.max(items.length, files.length) !== 1) {
                    announce("シナリオフォルダーは1つずつドロップしてください。");
                    return;
                }
                const entries = await readDirectEntries(directories[0], limit);
                if (!current()) return;
                if (entries.length > limit) {
                    announce(`ドロップで選べるシナリオファイルは${limit}件までです。`);
                    return;
                }
                if (!entries.some(entry => isIndex(entry.name))) {
                    announce("index.mod が直接入っているシナリオフォルダーをドロップしてください。");
                    return;
                }
                files = await Promise.all(entries.map(entry => new Promise((resolve, reject) => entry.file(resolve, reject))));
            } else if (files.some(file => file.name.toLowerCase().endsWith(this.dataset.saveExtension))) {
                if (Math.max(items.length, files.length) !== 1) {
                    announce("セーブファイルは1つずつドロップしてください。");
                    return;
                }
                picker = resume;
            } else if (!files.some(file => isIndex(file.name))) {
                announce("シナリオフォルダーか index.mod を含むファイル一式、またはセーブをドロップしてください。ZIPの場合は先に解凍してください。");
                return;
            }
            if (!current()) return;
            const selection = new DataTransfer();
            for (const file of files) selection.items.add(file);
            picker.files = selection.files;
            picker.dispatchEvent(new Event("change", { bubbles: true }));
        } catch {
            announce("ドロップしたファイルを開けませんでした。ファイル選択をお試しください。");
        }
    };
}

customElements.define("whr-file-drop", GameFileDrop);
