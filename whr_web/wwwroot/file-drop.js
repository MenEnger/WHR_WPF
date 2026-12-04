const pickerSelector = "#scenario-folder, #scenario-files, #resume-file";
const hasFiles = event => Array.from(event.dataTransfer?.types ?? []).includes("Files");
const isIndex = name => name.toLowerCase() === "index.mod";
const dropTarget = event => event.target.closest?.("[data-drop-target]");
const targetHints = {
    folder: "この欄にはシナリオフォルダーをドロップしてください。",
    scenario: "この欄には index.mod を含むシナリオファイル一式をドロップしてください。",
    save: "この欄には .whrsave のセーブファイルを1つドロップしてください。"
};

// 領域外に落としたファイルでページが移動しないようにする。
for (const type of ["dragover", "drop"]) {
    document.addEventListener(type, event => {
        if (!hasFiles(event) || dropTarget(event)) return;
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
    #highlighted;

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

    #clearNotices() {
        for (const message of this.querySelectorAll(".file-drop-message")) message.textContent = "";
    }

    #highlight = event => {
        const target = dropTarget(event);
        if (!target || !hasFiles(event)) return;
        event.preventDefault();
        event.dataTransfer.dropEffect = "copy";
        if (target === this.#highlighted) return;
        this.#clearHighlight();
        this.#highlighted = target;
        target.setAttribute("data-dragging", "");
    };

    #clearHighlight = event => {
        if (event?.relatedTarget instanceof Node && this.#highlighted?.contains(event.relatedTarget)) return;
        this.#highlighted?.removeAttribute("data-dragging");
        this.#highlighted = undefined;
    };

    #pickerChanged = event => {
        if (!event.target.matches?.(pickerSelector)) return;
        this.#generation++;
        this.#clearNotices();
    };

    #drop = async event => {
        const target = dropTarget(event);
        if (!target || !hasFiles(event)) return;
        event.preventDefault();
        this.#clearHighlight();

        const scenario = document.getElementById("scenario-files");
        const resume = document.getElementById("resume-file");
        if (!scenario || !resume || scenario.disabled || resume.disabled) return;
        const generation = ++this.#generation;
        const current = () => generation === this.#generation && this.isConnected && this.contains(target) &&
            scenario.isConnected && resume.isConnected && !scenario.disabled && !resume.disabled;
        const announce = message => { if (current()) target.querySelector(".file-drop-message").textContent = message; };
        this.#clearNotices();

        try {
            // drop の処理中にファイルとフォルダーへの参照を確保する。
            const items = Array.from(event.dataTransfer.items).filter(item => item.kind === "file");
            const directories = items.map(item => item.getAsEntry?.() ?? item.webkitGetAsEntry?.())
                .filter(entry => entry?.isDirectory);
            let files = Array.from(event.dataTransfer.files);
            const limit = Number(this.dataset.fileLimit);
            const saveDropped = files.some(file => file.name.toLowerCase().endsWith(this.dataset.saveExtension));
            const kind = directories.length > 0 ? "folder" : saveDropped ? "save" : "scenario";
            const accepted = target.dataset.dropTarget;
            if (accepted !== "auto" && accepted !== kind) {
                announce(targetHints[accepted]);
                return;
            }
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
            } else if (saveDropped) {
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
