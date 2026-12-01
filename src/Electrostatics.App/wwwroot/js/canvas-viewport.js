import { paletteFromCss, project, rasterPotential, render } from "./canvas-renderer.js";
import { downloadBlob } from "./browser-ui.js";

export function attach(canvas, dotnet) {
    const ctx = canvas.getContext("2d", { alpha: false });
    const events = new AbortController();
    const batches = new Map();
    const pointers = new Map();
    let frame, preview, snap, potentialImage;
    let presentation = { logarithmic: true, opacityPercent: 45, forceContributions: true, forceComponents: false, showLabels: true };
    let palette = paletteFromCss();
    let width = 1, height = 1, scale = 1;
    let drawing = 0, flushing = 0, pendingNav, pendingPointer, pendingDrag;
    let gesture, lastPinch, updating = Promise.resolve();
    let worker, workerTimer, request, rendered, currentEpoch = 0;

    function setLayers(epoch, group, layer) {
        if (epoch !== currentEpoch) return;
        if (layer) batches.set(group, layer);
        else batches.delete(group);
        if (group === 48) potentialImage = layer?.potential ? rasterPotential(layer.potential, palette) : null;
        scheduleDraw();
    }

    function finishSampling(epoch, mode) {
        if (epoch === currentEpoch) {
            rendered = { epoch, mode };
            scheduleDraw();
        }
    }

    function stopWorker(error) {
        if (error) console.warn("Muestreo en el hilo principal", error);
        clearTimeout(workerTimer);
        worker?.terminate();
        worker = null;
        request?.resolve(null);
        request = null;
    }

    function startWorker() {
        try {
            worker = new Worker(new URL("./sampling-worker.js", import.meta.url), { type: "module", name: "Capas electrostáticas" });
            worker.addEventListener("message", ({ data }) => {
                if (data.type === "ready") clearTimeout(workerTimer);
                else if (data.type === "error") stopWorker(data.message);
                else if (request?.epoch === data.epoch && data.epoch === currentEpoch) {
                    if (data.type === "layer") {
                        const result = JSON.parse(data.result);
                        setLayers(data.epoch, data.group, result.layers);
                        if (result.error) request.warnings.push(result.error);
                    } else if (data.type === "done") {
                        finishSampling(data.epoch, "worker");
                        request.resolve(request.warnings);
                        request = null;
                    }
                }
            });
            worker.addEventListener("error", error => stopWorker(error.message));
            const runtime = document.querySelector('link[rel="preload"][href*="/dotnet."]')?.href ??
                new URL("_framework/dotnet.js", document.baseURI).href;
            workerTimer = setTimeout(() => stopWorker("El runtime del worker no respondió."), 10000);
            worker.postMessage({ type: "init", url: runtime });
        } catch (error) { stopWorker(error); }
    }

    function send(method, ...args) {
        updating = updating.then(() => {
            if (!events.signal.aborted) return dotnet.invokeMethodAsync(method, ...args);
        }).catch(error => console.error(`Lienzo · ${method}`, error));
        return updating;
    }

    function draw(exporting = false) {
        drawing = 0;
        ctx.setTransform(scale, 0, 0, scale, 0, 0);
        render(ctx, width, height, frame, batches, potentialImage, exporting === true ? null : preview,
            exporting === true ? null : snap, palette, presentation);
        if (rendered?.epoch === currentEpoch) {
            canvas.dataset.sampling = "complete";
            canvas.dataset.samplingMode = rendered.mode;
            canvas.dataset.sampleEpoch = String(rendered.epoch);
            rendered = null;
        }
    }

    function scheduleDraw() {
        if (!drawing) drawing = requestAnimationFrame(draw);
    }

    function size() {
        const ratio = Math.min(devicePixelRatio || 1, 3);
        const bounds = canvas.getBoundingClientRect();
        if (bounds.width === width && bounds.height === height && ratio === scale) return;
        width = bounds.width;
        height = bounds.height;
        scale = ratio;
        canvas.width = Math.max(1, Math.round(width * ratio));
        canvas.height = Math.max(1, Math.round(height * ratio));
        send("Resize", width, height);
        scheduleDraw();
    }

    function point(e) {
        const rect = canvas.getBoundingClientRect();
        return { x: e.clientX - rect.left, y: e.clientY - rect.top };
    }

    function hit(p, touch) {
        const markers = frame?.markers ?? [];
        const candidates = [...markers].reverse().map(marker => {
            const projected = project(marker.position, frame.camera, width, height);
            return { id: marker.id, distance: Math.hypot(projected.x - p.x, projected.y - p.y),
                radius: touch ? 24 : marker.sign === null ? 14 : 17 };
        }).filter(item => item.distance <= item.radius);
        return candidates.sort((a, b) => a.distance - b.distance)[0]?.id ?? null;
    }

    function flush() {
        if (flushing) cancelAnimationFrame(flushing);
        flushing = 0;
        if (pendingNav) {
            const { factor, tx, ty } = pendingNav;
            const x = width / 2, y = height / 2;
            send("Navigate", (tx - (1 - factor) * x) / factor, (ty - (1 - factor) * y) / factor, factor, x, y);
            pendingNav = null;
        }
        if (pendingDrag) {
            send("Drag", pendingDrag.id, pendingDrag.x, pendingDrag.y, "preview");
            pendingDrag = null;
        }
        if (pendingPointer) {
            send("Pointer", pendingPointer.x, pendingPointer.y);
            pendingPointer = null;
        }
    }

    function scheduleEvents() {
        if (!flushing) flushing = requestAnimationFrame(flush);
    }

    function navigate(dx, dy, factor, anchor) {
        const previous = pendingNav ?? { factor: 1, tx: 0, ty: 0 };
        pendingNav = {
            factor: previous.factor * factor,
            tx: (previous.tx + dx) * factor + (1 - factor) * anchor.x,
            ty: (previous.ty + dy) * factor + (1 - factor) * anchor.y
        };
        scheduleEvents();
    }

    function pinch() {
        const [a, b] = pointers.values();
        return { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, distance: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)) };
    }

    function down(e) {
        if (e.button !== 0 && e.button !== 1) return;
        const p = point(e);
        pointers.set(e.pointerId, p);
        canvas.setPointerCapture(e.pointerId);
        if (pointers.size > 1) {
            pendingDrag = null;
            if (gesture?.id) send("Drag", gesture.id, p.x, p.y, "cancel");
            gesture = null;
            lastPinch = pinch();
            return;
        }
        const tool = canvas.dataset.tool;
        const id = hit(p, e.pointerType === "touch");
        const pan = e.button === 1 || tool === "Pan" || (e.pointerType === "touch" && tool === "Select" && id === null);
        const marker = id && frame.markers.find(item => item.id === id);
        const center = marker ? project(marker.position, frame.camera, width, height) : p;
        gesture = { pointer: e.pointerId, start: p, last: p, id, pan, tool, moved: false, tap: e.button === 0,
            offset: { x: p.x - center.x, y: p.y - center.y } };
    }

    function move(e) {
        const p = point(e);
        pendingPointer = p;
        scheduleEvents();
        if (!pointers.has(e.pointerId)) return;
        pointers.set(e.pointerId, p);
        if (pointers.size >= 2 && lastPinch) {
            const next = pinch();
            navigate(next.x - lastPinch.x, next.y - lastPinch.y, Math.min(4, Math.max(0.25, next.distance / lastPinch.distance)), next);
            lastPinch = next;
            return;
        }
        if (!gesture || gesture.pointer !== e.pointerId) return;
        if (!gesture.moved && Math.hypot(p.x - gesture.start.x, p.y - gesture.start.y) < 4) return;
        gesture.moved = true;
        if (gesture.pan)
            navigate(p.x - gesture.last.x, p.y - gesture.last.y, 1, p);
        else if (gesture.tool === "Select" && gesture.id)
            pendingDrag = { id: gesture.id, x: p.x - gesture.offset.x, y: p.y - gesture.offset.y };
        gesture.last = p;
    }

    function end(e, canceled) {
        if (!pointers.delete(e.pointerId)) return;
        lastPinch = pointers.size >= 2 ? pinch() : null;
        const finished = gesture;
        if (!finished || finished.pointer !== e.pointerId) return;
        gesture = null;
        if (canceled) pendingDrag = null;
        flush();
        const p = point(e);
        if (finished.moved && finished.tool === "Select" && finished.id && !finished.pan) {
            send("Drag", finished.id, p.x - finished.offset.x, p.y - finished.offset.y, canceled ? "cancel" : "commit");
        } else if (!canceled && !finished.moved && finished.tap && (!finished.pan || finished.tool === "Select")) {
            if (finished.tool === canvas.dataset.tool) send("Tap", finished.id, p.x, p.y);
        }
    }

    function wheel(e) {
        e.preventDefault();
        const delta = e.deltaY * ([1, 16, height][e.deltaMode] ?? 1);
        navigate(0, 0, Math.exp(-Math.max(-240, Math.min(240, delta)) * 0.002), point(e));
    }

    function key(e) {
        const center = { x: width / 2, y: height / 2 };
        const offsets = { ArrowLeft: [40, 0], ArrowRight: [-40, 0], ArrowUp: [0, 40], ArrowDown: [0, -40] };
        if (offsets[e.key]) {
            e.preventDefault();
            navigate(...offsets[e.key], 1, center);
        } else if (["+", "=", "-", "−"].includes(e.key)) {
            e.preventDefault();
            navigate(0, 0, e.key === "+" || e.key === "=" ? 1.25 : 0.8, center);
        }
    }

    const on = (event, handler, options) => canvas.addEventListener(event, handler, { ...options, signal: events.signal });
    on("pointerdown", down);
    on("pointermove", move);
    on("pointerup", e => end(e, false));
    on("pointercancel", e => end(e, true));
    on("lostpointercapture", e => end(e, true));
    on("pointerleave", () => {
        pendingPointer = { x: null, y: null };
        scheduleEvents();
    });
    on("wheel", wheel, { passive: false });
    on("keydown", key);
    startWorker();
    const resize = new ResizeObserver(size);
    resize.observe(canvas);
    window.addEventListener("resize", size, { signal: events.signal });
    const theme = new MutationObserver(() => {
        palette = paletteFromCss();
        const potential = batches.get(48)?.potential;
        potentialImage = potential ? rasterPotential(potential, palette) : null;
        scheduleDraw();
    });
    theme.observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
    document.fonts.ready.then(() => { if (!events.signal.aborted) scheduleDraw(); });

    return {
        setFrame(next, invalidate, forceChanged) {
            if (frame && next.revision < frame.revision) return;
            frame = next;
            if (invalidate) {
                batches.clear();
                potentialImage = null;
            } else if (forceChanged && batches.has(71)) {
                Object.assign(batches.get(71), { force: null, contributions: [] });
            }
            scheduleDraw();
        },
        setPresentation(settings) { presentation = settings; scheduleDraw(); },
        setSampling(epoch) {
            if (epoch <= currentEpoch) return;
            currentEpoch = epoch;
            rendered = null;
            canvas.dataset.sampling = "pending";
            request?.resolve([]);
            request = null;
            worker?.postMessage({ type: "invalidate", epoch });
        },
        sample(epoch, revision, width, height, target, groups, scene) {
            if (epoch !== currentEpoch) return [];
            if (!worker) return null;
            return new Promise(resolve => {
                request = { epoch, resolve, warnings: [] };
                worker.postMessage({ type: "sample", epoch, revision, width, height, target, groups, scene });
            });
        },
        setLayers,
        finishSampling,
        preview(markers) { preview = markers; scheduleDraw(); },
        setSnap(position) {
            if (position?.x === snap?.x && position?.y === snap?.y) return;
            snap = position;
            scheduleDraw();
        },
        async exportPng(name, sceneName, legend, scaleLabel, scalePixels, showGradient) {
            await document.fonts.ready;
            if (drawing) cancelAnimationFrame(drawing);
            draw(true);
            const output = document.createElement("canvas");
            output.width = canvas.width;
            const out = output.getContext("2d");
            const inset = 10;
            const lineHeight = 16;
            out.font = `500 ${12 * scale}px IBM Plex Mono, monospace`;
            const lines = [];
            const contentWidth = Math.max(1, output.width - 2 * inset * scale);
            for (const item of [sceneName, scaleLabel, ...legend]) {
                let line = "";
                for (const character of item) {
                    if (line.length && out.measureText(line + character).width > contentWidth) {
                        lines.push(line);
                        line = "";
                    }
                    line += character;
                }
                if (line.length) lines.push(line);
            }
            const graphicHeight = showGradient ? 32 : 16;
            output.height = canvas.height + Math.ceil((2 * inset + lines.length * lineHeight + graphicHeight) * scale);
            out.fillStyle = palette.surface;
            out.fillRect(0, 0, output.width, output.height);
            out.drawImage(canvas, 0, 0);
            out.fillStyle = palette.border;
            out.fillRect(0, canvas.height, output.width, scale);
            out.font = `500 ${12 * scale}px IBM Plex Mono, monospace`;
            out.fillStyle = palette.text;
            out.textBaseline = "top";
            lines.forEach((line, index) => out.fillText(line, inset * scale, canvas.height + (inset + lineHeight * index) * scale));
            const y = canvas.height + (inset + lineHeight * lines.length + 2) * scale;
            const x = inset * scale;
            out.strokeStyle = palette.text;
            out.lineWidth = 1.5 * scale;
            out.beginPath();
            out.moveTo(x, y);
            out.lineTo(x, y + 6 * scale);
            out.lineTo(x + scalePixels * scale, y + 6 * scale);
            out.lineTo(x + scalePixels * scale, y);
            out.stroke();
            if (showGradient) {
                const gradient = out.createLinearGradient(x, 0, x + scalePixels * scale, 0);
                gradient.addColorStop(0, palette["potential-negative"]);
                gradient.addColorStop(0.5, palette["potential-zero"]);
                gradient.addColorStop(1, palette["potential-positive"]);
                out.fillStyle = gradient;
                out.fillRect(x, y + 14 * scale, scalePixels * scale, 10 * scale);
            }
            const blob = await new Promise(resolve => output.toBlob(resolve, "image/png"));
            if (blob) downloadBlob(blob, name + ".png");
            else throw new Error("El navegador no pudo generar la imagen.");
            scheduleDraw();
        },
        dispose() {
            events.abort();
            resize.disconnect();
            theme.disconnect();
            stopWorker();
            cancelAnimationFrame(drawing);
            cancelAnimationFrame(flushing);
        }
    };
}
