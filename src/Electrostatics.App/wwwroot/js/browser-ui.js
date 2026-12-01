const themeKey = "electrostatics.ui.theme.v1";
const widthsKey = "electrostatics.ui.panels.v1";
const canvasKey = "electrostatics.ui.canvas.v1";
const themeValues = ["auto", "light", "dark"];

function readPreference(key) {
    try { return localStorage.getItem(key); }
    catch { return null; }
}

function writePreference(key, value) {
    try { localStorage.setItem(key, value); }
    catch { /* Workspace storage reports access and quota failures. */ }
}

export function readPresentation() {
    let saved = {};
    try { saved = JSON.parse(readPreference(canvasKey)) ?? {}; }
    catch { /* Ignore incompatible presentation preferences. */ }
    return {
        logarithmic: saved.logarithmic !== false,
        opacityPercent: Number.isInteger(saved.opacityPercent) && saved.opacityPercent >= 5 &&
            saved.opacityPercent <= 100 ? saved.opacityPercent : 45,
        forceContributions: saved.forceContributions !== false,
        forceComponents: saved.forceComponents === true,
        showLabels: saved.showLabels !== false
    };
}

export function writePresentation(settings) {
    writePreference(canvasKey, JSON.stringify(settings));
}

export function downloadBlob(blob, rawName) {
    const name = rawName.replace(/[<>:"/\\|?*\x00-\x1f]/g, "_").trim() || "electrostatica";
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = name;
    document.body.append(anchor);
    anchor.click();
    anchor.remove();
    setTimeout(() => URL.revokeObjectURL(url), 5000);
}

export function download(name, contentType, bytes) {
    downloadBlob(new Blob([bytes], { type: contentType }), name);
}

export function openDialog(dialog) {
    if (!dialog?.isConnected) return;
    dialog.addEventListener("cancel", event => {
        event.preventDefault();
        dialog.querySelector(".dialog-dismiss").click();
    });
    dialog.showModal();
}

export function closeDialog(dialog) {
    if (dialog?.open) dialog.close();
}

function requestWorkerStatus(worker) {
    if (!worker) return Promise.resolve(false);
    return new Promise(resolve => {
        const channel = new MessageChannel();
        const timeout = setTimeout(() => finish(false), 1200);
        const finish = ready => {
            clearTimeout(timeout);
            channel.port1.close();
            resolve(ready);
        };
        channel.port1.onmessage = event => finish(event.data?.offline === true);
        worker.postMessage({ type: "offline-status" }, [channel.port2]);
    });
}

export function attach(dotnet) {
    const lifetime = new AbortController();
    const signal = lifetime.signal;
    const dark = matchMedia("(prefers-color-scheme: dark)");
    const standalone = matchMedia("(display-mode: standalone)");
    const ios = /iPad|iPhone|iPod/.test(navigator.userAgent) ||
        (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
    const stored = readPreference(themeKey);
    let preference = themeValues.includes(stored) ? stored : "auto";
    let installPrompt = window.electrostaticsInstallPrompt ?? null;
    let registration, cacheReady = false, refreshRequested = false, statusCheck = 0;

    function setTheme(value) {
        preference = themeValues.includes(value) ? value : "auto";
        document.documentElement.dataset.theme = preference === "auto" ? (dark.matches ? "dark" : "light") : preference;
        document.querySelector('meta[name="theme-color"]').content = document.documentElement.dataset.theme === "dark" ? "#111923" : "#1746BA";
    }

    function notify() {
        if (!signal.aborted)
            void dotnet.invokeMethodAsync("BrowserStatus", navigator.onLine, cacheReady, Boolean(installPrompt),
                Boolean(registration?.waiting && navigator.serviceWorker.controller),
                ios && !standalone.matches && !navigator.standalone, preference);
    }

    async function checkCache() {
        const check = ++statusCheck;
        const ready = await requestWorkerStatus(registration?.active);
        if (check === statusCheck) {
            cacheReady = ready;
            notify();
        }
    }

    function watchWorker(worker) {
        worker?.addEventListener("statechange", () => { notify(); void checkCache(); }, { signal });
    }

    async function register() {
        if (!("serviceWorker" in navigator) || !isSecureContext) return;
        try {
            registration = await navigator.serviceWorker.register("service-worker.js", { updateViaCache: "none" });
            if (signal.aborted) return;
            registration.addEventListener("updatefound", () => watchWorker(registration.installing), { signal });
            watchWorker(registration.installing);
            navigator.serviceWorker.addEventListener("controllerchange", () => {
                if (refreshRequested) location.reload();
                else void checkCache();
            }, { signal });
            await checkCache();
        } catch (error) {
            console.warn("Caché PWA", error);
            notify();
        }
    }

    setTheme(preference);
    dark.addEventListener("change", () => setTheme(preference), { signal });
    standalone.addEventListener("change", notify, { signal });
    window.addEventListener("beforeinstallprompt", event => {
        event.preventDefault();
        installPrompt = event;
        notify();
    }, { signal });
    window.addEventListener("appinstalled", () => {
        installPrompt = null;
        window.electrostaticsInstallPrompt = null;
        notify();
    }, { signal });
    window.addEventListener("online", notify, { signal });
    window.addEventListener("offline", notify, { signal });

    function closeMenus(except = null) {
        for (const menu of document.querySelectorAll(".toolbar-menu[open]"))
            if (menu !== except) menu.open = false;
    }

    document.addEventListener("click", event => {
        const menu = event.target.closest(".toolbar-menu");
        if (!menu || event.target.closest(".menu-item button, button.menu-item")) closeMenus();
        else closeMenus(menu);
    }, { signal });
    document.addEventListener("change", event => {
        if (event.target.matches('input[type="file"]')) closeMenus();
    }, { signal });

    window.addEventListener("keydown", event => {
        const target = event.target;
        if (document.querySelector("dialog[open]") || target.closest("input, textarea, select, [contenteditable]") || event.altKey) return;
        const key = event.key.toLowerCase();
        if (key === "escape" && document.querySelector(".toolbar-menu[open]")) {
            const menu = document.querySelector(".toolbar-menu[open]");
            closeMenus();
            menu.querySelector("summary").focus();
            return;
        }
        let command;
        if (event.ctrlKey || event.metaKey) {
            if (key === "z") command = event.shiftKey ? "redo" : "undo";
            else if (key === "y") command = "redo";
        } else if (["v", "p", "n", "0", "s", "h", "d", "f", "delete", "escape"].includes(key)) {
            command = key;
        }
        if (command) {
            event.preventDefault();
            void dotnet.invokeMethodAsync("Shortcut", command);
        }
    }, { signal });

    queueMicrotask(notify);
    void register();
    return {
        setTheme(value) { setTheme(value); writePreference(themeKey, preference); notify(); },
        async install() {
            const prompt = installPrompt;
            if (!prompt) return;
            installPrompt = null;
            window.electrostaticsInstallPrompt = null;
            await prompt.prompt();
            notify();
        },
        activateUpdate() {
            if (!registration?.waiting) return false;
            refreshRequested = true;
            registration.waiting.postMessage({ type: "activate" });
            return true;
        },
        dispose() { lifetime.abort(); }
    };
}

export function attachPanels(shell) {
    const lifetime = new AbortController();
    const signal = lifetime.signal;
    let widths = {};
    try { widths = JSON.parse(readPreference(widthsKey)) ?? {}; }
    catch { /* Ignore incompatible presentation preferences. */ }

    for (const [side, min, max, initial] of [["left", 200, 360, 248], ["right", 280, 440, 320]]) {
        const input = shell.querySelector(`.${side}-resize`);
        let origin;
        function apply(value, save = false) {
            const width = Math.round(Math.min(max, Math.max(min, value)));
            input.value = width;
            shell.style.setProperty(`--${side}-panel-width`, `${width}px`);
            if (save) {
                widths = { ...widths, [side]: width };
                writePreference(widthsKey, JSON.stringify(widths));
            }
        }
        apply(Number.isFinite(widths[side]) ? widths[side] : initial);
        input.addEventListener("input", () => apply(input.valueAsNumber, true), { signal });
        input.addEventListener("pointerdown", event => {
            event.preventDefault();
            input.focus();
            input.setPointerCapture(event.pointerId);
            origin = { x: event.clientX, width: input.valueAsNumber };
        }, { signal });
        input.addEventListener("pointermove", event => {
            if (origin) apply(origin.width + (event.clientX - origin.x) * (side === "left" ? 1 : -1));
        }, { signal });
        input.addEventListener("lostpointercapture", () => {
            origin = null;
            apply(input.valueAsNumber, true);
        }, { signal });
    }
    return { dispose() { lifetime.abort(); } };
}
