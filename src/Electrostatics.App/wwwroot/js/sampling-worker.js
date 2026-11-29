let runtime;
let latest;
let running = false;

async function start(url) {
    const { dotnet } = await import(url);
    const { getAssemblyExports, getConfig } = await dotnet.create();
    const exports = await getAssemblyExports(getConfig().mainAssemblyName);
    return exports.Electrostatics.App.Interop.CanvasSampling.Sample;
}

async function drain() {
    if (running) return;
    running = true;
    try {
        const sample = await runtime;
        while (latest) {
            const request = latest;
            for (const group of request.groups) {
                if (latest !== request) break;
                const result = sample(request.scene, group, request.revision, request.width, request.height, request.target);
                postMessage({ type: "layer", epoch: request.epoch, group, result });
                // Let invalidation messages replace an obsolete job between independently rendered groups.
                await new Promise(resolve => setTimeout(resolve, 0));
            }
            if (latest === request) {
                latest = null;
                postMessage({ type: "done", epoch: request.epoch });
            }
        }
    } catch (error) {
        latest = null;
        postMessage({ type: "error", message: String(error) });
    } finally {
        running = false;
    }
}

addEventListener("message", ({ data }) => {
    if (data.type === "init") {
        runtime = start(data.url);
        runtime.then(() => postMessage({ type: "ready" }),
            error => postMessage({ type: "error", message: String(error) }));
    } else if (data.type === "sample") {
        latest = data;
        void drain();
    } else if (data.type === "invalidate" && latest && latest.epoch < data.epoch) {
        latest = null;
    }
});
