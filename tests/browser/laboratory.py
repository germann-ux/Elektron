"""Exercise the published Blazor artifacts under a repository subpath."""

import argparse
import csv
import io
import json
import math
import os
import ssl
import struct
import threading
import uuid
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

from playwright.sync_api import expect, sync_playwright


class PublishedSite(SimpleHTTPRequestHandler):
    extensions_map = {**SimpleHTTPRequestHandler.extensions_map, ".wasm": "application/wasm",
                      ".woff2": "font/woff2", ".webmanifest": "application/manifest+json"}

    def translate_path(self, path):
        route = urlsplit(path).path
        if not route.startswith("/lab/"):
            return os.fspath(self.server.release / "unavailable")
        self.directory = os.fspath(self.server.release)
        return super().translate_path(route.removeprefix("/lab"))

    def end_headers(self):
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()

    def log_message(self, *_args):
        pass


def button(page, name):
    return page.get_by_role("button", name=name, exact=True)


def menu(page, name):
    page.locator(f'summary[aria-label="{name}"]').click()


def title(page, name):
    expect(button(page, "Renombrar escena: " + name)).to_be_visible(timeout=15000)


def download(page, trigger):
    with page.expect_download() as event:
        trigger()
    return Path(event.value.path()).read_bytes()


def export_scene(page, format_name="JSON"):
    menu(page, "Importar o exportar")
    action = {"CSV": "Exportar sondas CSV", "PNG": "Exportar imagen PNG"}.get(format_name, "Exportar escena JSON")
    return download(page, lambda: button(page, action).click())


def upload(page, payload):
    menu(page, "Importar o exportar")
    page.locator("input#import-scene").set_input_files({"name": "escena.json", "mimeType": "application/json", "buffer": payload})


def import_scene(page, scene):
    upload(page, json.dumps(scene, ensure_ascii=False).encode())
    button(page, "Importar copia").click()
    title(page, scene["name"])


def wait_layers(page, backend=None):
    canvas = page.locator("canvas")
    expect(canvas).to_have_attribute("data-sampling", "complete", timeout=30000)
    if backend is not None:
        expect(canvas).to_have_attribute("data-sampling-mode", backend)


def rename_scene(page, previous, new):
    button(page, "Renombrar escena: " + previous).click()
    textbox = page.get_by_role("textbox", name="Nombre de la escena")
    expect(textbox).to_be_focused()
    textbox.fill(new)
    textbox.press("Enter")
    title(page, new)


def click_world(page, x, y, *, scale=90, center=(0, 0)):
    canvas = page.locator("canvas")
    box = canvas.bounding_box()
    canvas.click(position={"x": box["width"] / 2 + (x - center[0]) * scale,
                           "y": box["height"] / 2 - (y - center[1]) * scale})


def canvas_fingerprint(page):
    page.evaluate("new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))")
    return page.locator("canvas").evaluate("(canvas) => canvas.toDataURL()")


def check_visual_layout(page, evidence):
    def contrast(foreground, background):
        def luminance(color):
            rgb = [int(color[i:i + 2], 16) / 255 for i in (1, 3, 5)]
            linear = [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in rgb]
            return sum(v * weight for v, weight in zip(linear, (0.2126, 0.7152, 0.0722)))

        lighter, darker = sorted((luminance(foreground), luminance(background)), reverse=True)
        return (lighter + 0.05) / (darker + 0.05)

    pairs = [("text", "surface", 4.5), ("text-secondary", "surface", 4.5), ("text-muted", "surface-raised", 4.5),
             ("accent", "selected", 4.5), ("on-accent", "accent", 4.5), ("danger", "surface-raised", 4.5),
             ("border-strong", "surface", 3), ("focus", "surface", 3), ("axis", "canvas", 3),
             ("charge-on", "charge-positive", 4.5), ("charge-on", "charge-negative", 4.5)]
    for theme, label in (("light", "Claro"), ("dark", "Oscuro")):
        menu(page, "Preferencia de tema")
        button(page, label).click()
        expect(page.locator("html")).to_have_attribute("data-theme", theme)
        tokens = page.evaluate("""names => Object.fromEntries(names.map(name =>
            [name, getComputedStyle(document.documentElement).getPropertyValue('--' + name).trim()]))""",
                               list({name for a, b, _ in pairs for name in (a, b)}))
        for foreground, background, threshold in pairs:
            ratio = contrast(tokens[foreground], tokens[background])
            assert ratio >= threshold, (theme, foreground, background, ratio, threshold)
        for width, height in ((1440, 900), (1024, 768), (768, 1024), (390, 844), (360, 800)):
            page.set_viewport_size({"width": width, "height": height})
            wait_layers(page)
            assert page.evaluate("document.documentElement.scrollWidth === innerWidth")
            expect(page.locator(".left-panel")).to_be_visible(visible=width >= 1280)
            expect(page.locator(".right-panel")).to_be_visible(visible=width >= 900)
            if evidence:
                page.screenshot(path=evidence / f"laboratorio-{width}x{height}-{theme}.png")
    menu(page, "Preferencia de tema")
    button(page, "Claro").click()
    page.set_viewport_size({"width": 1440, "height": 900})
    wait_layers(page)
    print("OK RNF-05/RNF-06 · cinco tamaños, 22 pares de contraste y dos temas")


def verify_browser(browser, url):
    context = browser.new_context(viewport={"width": 1440, "height": 900}, ignore_https_errors=True)
    errors, external = [], []
    host = urlsplit(url).netloc
    context.on("request", lambda request: external.append(request.url)
               if urlsplit(request.url).scheme in ("http", "https") and urlsplit(request.url).netloc != host else None)
    page = context.new_page()
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.on("console", lambda message: errors.append(message.text) if message.type == "error" else None)
    page.goto(url, wait_until="domcontentloaded")
    title(page, "Dipolo eléctrico")
    wait_layers(page, "worker")
    expect(page.get_by_text("Sin conexión disponible", exact=True)).to_be_visible(timeout=20000)
    expect(page.get_by_role("table", name="Medición de la sonda")).to_contain_text("0 V · Nulo")
    rename_scene(page, "Dipolo eléctrico", "Recuperación de prueba")
    expect(page.locator(".save-status")).to_have_text("Autoguardado")
    page.reload(wait_until="domcontentloaded")
    button(page, "Recuperar escena").click()
    title(page, "Recuperación de prueba")
    assert not errors, errors
    context.close()
    assert not external, external


def full_flow(browser, url, server, update_directory, evidence):
    context = browser.new_context(viewport={"width": 1440, "height": 900}, reduced_motion="reduce", ignore_https_errors=True)
    errors, external = [], []
    host = urlsplit(url).netloc
    context.on("request", lambda request: external.append(request.url)
               if urlsplit(request.url).scheme in ("http", "https") and urlsplit(request.url).netloc != host else None)
    page = context.new_page()
    page.on("pageerror", lambda error: errors.append(error.stack or str(error)))
    page.on("console", lambda message: errors.append(message.text) if message.type == "error" else None)
    page.goto(url, wait_until="domcontentloaded")
    title(page, "Dipolo eléctrico")
    expect(page.get_by_text("Sin conexión disponible", exact=True)).to_be_visible(timeout=20000)
    wait_layers(page, "worker")
    check_visual_layout(page, evidence)
    initial = page.get_by_role("table", name="Medición de la sonda")
    expect(initial).to_contain_text("17975,1 N/C")
    expect(initial).to_contain_text("0 V · Nulo")
    page.locator("canvas").focus()
    page.keyboard.press("ArrowRight")
    page.keyboard.press("+")
    expect(initial).to_contain_text("17975,1 N/C")
    page.keyboard.press("-")
    button(page, "Restaurar origen (0,0)").click()
    print("OK VF-02/VF-04 · dipolo y medición invariante con teclado")

    # Compare actual frames as layers toggle, with an unchanged scene and camera.
    labels = ["Cuadrícula", "Ejes cartesianos", "Campo vectorial", "Líneas de campo", "Equipotenciales", "Mapa de potencial"]
    for label in labels:
        wait_layers(page)
        before = canvas_fingerprint(page)
        checkbox = page.get_by_role("checkbox", name=label, exact=True)
        checkbox.click()
        wait_layers(page)
        assert before != canvas_fingerprint(page), label
        checkbox.click()
    page.get_by_text("Leyenda científica", exact=True).click()
    expect(page.locator(".legend-content")).to_contain_text("20 × 20")
    page.get_by_text("Leyenda científica", exact=True).click()
    page.get_by_text("Configuración de capas", exact=True).click()
    labels_before = canvas_fingerprint(page)
    labels = page.get_by_role("checkbox", name="Mostrar etiquetas sobre el lienzo", exact=True)
    labels.uncheck()
    assert labels_before != canvas_fingerprint(page)
    labels.check()
    assert labels_before == canvas_fingerprint(page)
    field_before = canvas_fingerprint(page)
    page.get_by_role("combobox", name="Escala de flechas").select_option("linear")
    assert canvas_fingerprint(page) != field_before
    columns = page.get_by_role("textbox", name="Columnas de campo")
    columns.fill("23")
    columns.press("Tab")
    wait_layers(page)
    page.get_by_text("Leyenda científica", exact=True).click()
    expect(page.locator(".legend-content")).to_contain_text("23 × 20")
    page.get_by_text("Leyenda científica", exact=True).click()
    expect(initial).to_contain_text("17975,1 N/C")
    print("OK VF-05 · raster de seis capas, leyenda y refinamiento")

    button(page, "Experimentos didácticos guiados").click()
    expect(page.locator(".experiment-item")).to_have_count(5)
    guide = download(page, lambda: button(page, "Descargar guía de Carga aislada").click())
    assert "## Predicción" in guide.decode()
    button(page, "Abrir copia de Carga aislada").click()
    button(page, "Confirmar apertura").click()
    title(page, "Carga aislada")
    expect(page.get_by_text("Predicción", exact=True)).to_be_visible()
    button(page, "A · 1 m").click()
    expect(initial).to_contain_text("8987,552 N/C")
    button(page, "B · 2 m").click()
    expect(initial).to_contain_text("2246,888 N/C")
    print("OK VF-01/VF-06 · experiencia y lecturas de carga aislada")

    button(page, "Fuente +").click()
    magnitude = page.get_by_role("textbox", name="Magnitud con signo")
    page.get_by_role("combobox", name="Unidad", exact=True).select_option("Nanocoulomb")
    assert math.isclose(float(magnitude.input_value()), 1000)
    page.get_by_role("textbox", name="Etiqueta", exact=True).fill("Fuente editada")
    button(page, "Aplicar").click()
    exported = json.loads(export_scene(page))
    assert exported["charges"][0]["coulombs"] == 1e-6
    assert exported["charges"][0]["label"] == "Fuente editada"
    magnitude.fill("1e-999")
    button(page, "Aplicar").click()
    expect(page.locator(".properties-form [role='alert']")).to_contain_text("fuera del rango")
    button(page, "Cancelar").click()
    magnitude.fill("-2")
    button(page, "Aplicar").click()
    assert json.loads(export_scene(page))["charges"][0]["coulombs"] == -2e-6
    button(page, "Deshacer (Ctrl+Z)").click()
    assert json.loads(export_scene(page))["charges"][0]["coulombs"] == 1e-6

    button(page, "Crear carga positiva (P)").click()
    click_world(page, 0, 0)
    expect(page.get_by_role("alert")).to_contain_text("coordenadas")
    expect(page.locator(".status-count")).to_contain_text("1 carga")
    button(page, "Crear carga negativa (N)").click()
    click_world(page, -1, -1)
    button(page, "Crear carga nula (0)").click()
    click_world(page, 1, -1)
    expect(page.locator(".status-count")).to_contain_text("3 cargas")
    button(page, "Crear sonda (S)").click()
    click_world(page, 0, 0)
    expect(initial).to_contain_text("Indefinido")
    expect(page.get_by_text("La sonda coincide con una fuente activa.", exact=False)).to_be_visible()
    singular = list(csv.DictReader(io.StringIO(export_scene(page, "CSV").decode())))
    assert singular[-1]["e_state"] == "Undefined" and singular[-1]["ex_N_per_C"] == ""
    button(page, "Eliminar (D)").click()
    click_world(page, 0, 0)
    expect(page.locator(".status-count")).to_contain_text("2 sondas")
    button(page, "Seleccionar (V)").click()
    canvas = page.locator("canvas").bounding_box()
    x, y = canvas["x"] + canvas["width"] / 2, canvas["y"] + canvas["height"] / 2
    page.mouse.move(x, y)
    page.mouse.down()
    page.mouse.move(x + 45, y + 45, steps=8)
    page.mouse.up()
    expect(page.get_by_role("textbox", name="Posición X")).to_have_value("0.5")
    expect(page.get_by_role("textbox", name="Posición Y")).to_have_value("-0.5")
    page.locator("canvas").focus()
    page.keyboard.press("Control+z")
    expect(page.get_by_role("textbox", name="Posición X")).to_have_value("0")
    page.keyboard.press("Control+y")
    expect(page.get_by_role("textbox", name="Posición X")).to_have_value("0.5")
    button(page, "Duplicar entidad seleccionada").click()
    expect(page.locator(".status-count")).to_contain_text("4 cargas")
    button(page, "Eliminar entidad seleccionada").click()
    expect(page.locator(".status-count")).to_contain_text("3 cargas")
    page.get_by_role("searchbox").fill("Fuente editada")
    expect(page.locator(".entity-row")).to_have_count(1)
    button(page, "Localizar Fuente editada").click()
    page.get_by_role("searchbox").clear()
    expect(page.get_by_role("table", name="Fuerza neta")).to_contain_text("N")
    expect(page.get_by_role("table", name="Energía por pares")).to_contain_text("J")
    wait_layers(page)
    force_before = canvas_fingerprint(page)
    checkbox = page.get_by_role("checkbox", name="Fuerzas", exact=True)
    if not checkbox.is_checked():
        checkbox.check()
    wait_layers(page)
    assert canvas_fingerprint(page) != force_before
    page.get_by_role("textbox", name="Posición X").fill("17")
    button(page, "Cancelar").click()
    expect(page.get_by_role("textbox", name="Posición X")).to_have_value("0.5")
    print("OK VF-03/VF-04/VF-05 · fuerza, energía, singularidad y transacciones de edición")

    rename_scene(page, "Carga aislada", "Aula de pruebas")
    menu(page, "Archivo")
    button(page, "Guardar en biblioteca local").click()
    expect(page.get_by_text("Escena guardada.", exact=True)).to_be_visible()
    scene_json = export_scene(page)
    scene = json.loads(scene_json)
    assert scene["schemaVersion"] == 1 and scene["units"]["position"] == "m"
    png = export_scene(page, "PNG")
    assert png[:8] == b"\x89PNG\r\n\x1a\n"
    width, height = struct.unpack(">2I", png[16:24])
    assert width == int(page.locator("canvas").evaluate("canvas => canvas.width"))
    assert height > int(page.locator("canvas").evaluate("canvas => canvas.height"))
    if evidence:
        (evidence / "escena-exportada.png").write_bytes(png)
    invalid = dict(scene, schemaVersion=999)
    upload(page, json.dumps(invalid).encode())
    expect(page.get_by_role("alert")).to_contain_text("versión")
    assert export_scene(page) == scene_json
    upload(page, b" " * (2 * 1024 * 1024 + 1))
    expect(page.get_by_role("alert")).to_contain_text("2 MiB")
    import_scene(page, scene)
    copied = json.loads(export_scene(page))
    assert copied.pop("id") != scene.pop("id")
    assert copied == scene
    if page.get_by_text("Actividad didáctica", exact=True).is_visible():
        page.get_by_text("Actividad didáctica", exact=True).click()
    button(page, "Reiniciar experiencia").click()
    page.get_by_role("dialog").get_by_role("button", name="Reiniciar experiencia", exact=True).click()
    title(page, "Carga aislada")
    menu(page, "Archivo")
    button(page, "Escenas guardadas").click()
    button(page, "Renombrar Aula de pruebas").click()
    page.get_by_role("textbox", name="Nuevo nombre").fill("Guardada por el docente")
    button(page, "Confirmar nombre").click()
    button(page, "Abrir Guardada por el docente").click()
    button(page, "Abrir escena guardada").click()
    title(page, "Guardada por el docente")
    expect(page.locator(".status-count")).to_contain_text("3 cargas")
    print(f"OK VF-06 · biblioteca, copia JSON fiel, validación y PNG {width} × {height}")

    menu(page, "Preferencia de tema")
    button(page, "Oscuro").click()
    expect(page.locator("html")).to_have_attribute("data-theme", "dark")
    expect(page.locator(".save-status")).to_have_text("Autoguardado")
    context.set_offline(True)
    page.reload(wait_until="domcontentloaded")
    button(page, "Recuperar escena").click()
    title(page, "Guardada por el docente")
    wait_layers(page, "worker")
    expect(page.locator("html")).to_have_attribute("data-theme", "dark")
    button(page, "Guía de uso y modelo físico").click()
    expect(page.get_by_role("dialog")).to_contain_text("Versión 1.0.0")
    page.keyboard.press("Escape")
    expect(page.get_by_role("dialog")).to_have_count(0)
    rename_scene(page, "Guardada por el docente", "Editada sin red")
    expect(page.locator(".save-status")).to_have_text("Autoguardado")
    assert json.loads(export_scene(page))["name"] == "Editada sin red"
    context.set_offline(False)
    print("OK RNF-04 · recarga, ayuda, edición, muestreo, recuperación y exportación sin red")

    if update_directory:
        server.release = update_directory
        page.evaluate("navigator.serviceWorker.getRegistration().then(registration => registration.update())")
        button(page, "Actualizar aplicación").click()
        with page.expect_navigation():
            button(page, "Guardar y actualizar").click()
        button(page, "Recuperar escena").click()
        title(page, "Editada sin red")
        button(page, "Guía de uso y modelo físico").click()
        expect(page.get_by_role("dialog")).to_contain_text("Versión 1.0.1")
        page.keyboard.press("Escape")
        print("OK RNF-10 · actualización real de 1.0.0 a 1.0.1 conserva cambios")

    menu(page, "Archivo")
    button(page, "Escenas guardadas").click()
    button(page, "Eliminar Guardada por el docente").click()
    button(page, "Eliminar escena guardada").click()
    expect(page.get_by_text("Todavía no hay escenas guardadas.")).to_be_visible()
    page.keyboard.press("Escape")
    menu(page, "Archivo")
    button(page, "Vaciar escena").click()
    button(page, "Cancelar").click()
    expect(page.locator(".status-count")).to_contain_text("3 cargas")
    menu(page, "Archivo")
    button(page, "Vaciar escena").click()
    page.get_by_role("dialog").get_by_role("button", name="Vaciar escena", exact=True).click()
    expect(page.locator(".status-count")).to_contain_text("0 cargas")
    assert not errors, errors
    assert not external, external
    print("OK RF-13/RF-29/RNF-07 · confirmaciones y solicitudes a un único origen")
    context.close()


def mobile_and_performance(browser, url, check_performance):
    context = browser.new_context(viewport={"width": 360, "height": 800}, is_mobile=True, has_touch=True,
                                  device_scale_factor=2, ignore_https_errors=True)
    page = context.new_page()
    cdp = context.new_cdp_session(page)
    page.goto(url, wait_until="domcontentloaded")
    wait_layers(page, "worker")
    assert page.evaluate("document.documentElement.scrollWidth === innerWidth && innerWidth === 360")
    for item in page.locator(".mobile-tools button, .scene-toolbar nav > button, .scene-toolbar nav summary").all():
        rect = item.bounding_box()
        assert rect["width"] >= 44 and rect["height"] >= 44, rect
    canvas = page.locator("canvas")
    button(page, "Crear carga positiva (P)").tap()
    box = canvas.bounding_box()
    x, y = box["x"] + box["width"] / 2, box["y"] + box["height"] / 2 + 50

    def touch(kind, *points):
        cdp.send("Input.dispatchTouchEvent", {"type": kind, "touchPoints": [
            {"id": i, "x": px, "y": py} for i, (px, py) in enumerate(points)]})

    touch("touchStart", (x - 20, y), (x + 20, y))
    touch("touchMove", (x - 40, y - 15), (x + 30, y - 15))
    touch("touchEnd")
    expect(page.locator(".status-count")).to_contain_text("2 cargas")
    assert page.locator(".status-scale").inner_text() != "90 px/m"
    page.touchscreen.tap(x, y)
    expect(page.locator(".status-count")).to_contain_text("3 cargas")
    button(page, "Abrir inspector").tap()
    expect(page.get_by_role("complementary", name="Inspector de propiedades y mediciones")).to_be_visible()
    expect(page.get_by_role("textbox", name="Posición X")).to_be_visible()
    button(page, "Plegar inspector").tap()
    print("OK RF-05/RF-15/RNF-05 · 360 CSS px, controles de 44 px y pellizco sin edición")

    scene = json.loads(export_scene(page))
    scene["name"] = "Medición de rendimiento"
    scene["camera"] = {"center": {"x": 0, "y": 0}, "pixelsPerMeter": 90}
    scene["charges"] = [{"id": str(uuid.uuid4()), "label": f"q{i + 1}",
                         "coulombs": (1 if i % 2 == 0 else -1) * 1e-6,
                         "position": {"x": (i % 5 - 2) * 0.55, "y": (i // 5 - 0.5) * 1.5}} for i in range(10)]
    scene["probes"] = []
    scene["display"]["enabledLayers"] = 127
    scene["display"]["vectorColumns"] = 20
    scene["display"]["vectorRows"] = 20
    import_scene(page, scene)
    wait_layers(page, "worker")
    before = canvas.get_attribute("data-sample-epoch")
    fps = page.evaluate("""({ x, y }) => new Promise(resolve => {
        const element = document.querySelector("canvas");
        const context = element.getContext("2d");
        const fill = context.fillRect;
        let paints = 0, begin;
        context.fillRect = function (left, top, width, height) {
            if (left === 0 && top === 0 && width === element.clientWidth && height === element.clientHeight) paints++;
            return fill.call(this, left, top, width, height);
        };
        requestAnimationFrame(function tick(time) {
            begin ??= time;
            const elapsed = time - begin;
            if (elapsed >= 1800) {
                context.fillRect = fill;
                resolve(paints * 1000 / elapsed);
                return;
            }
            element.dispatchEvent(new WheelEvent("wheel", {
                clientX: x, clientY: y, deltaY: Math.sin(elapsed / 160) > 0 ? 12 : -12, cancelable: true
            }));
            requestAnimationFrame(tick);
        });
    })""", {"x": x, "y": y})
    page.wait_for_function("epoch => document.querySelector('canvas').dataset.sampleEpoch !== epoch", arg=before)
    current = json.loads(export_scene(page))
    camera = current["camera"]
    marker = current["charges"][0]["position"]
    start_x = box["x"] + box["width"] / 2 + (marker["x"] - camera["center"]["x"]) * camera["pixelsPerMeter"]
    start_y = box["y"] + box["height"] / 2 - (marker["y"] - camera["center"]["y"]) * camera["pixelsPerMeter"]
    button(page, "Seleccionar (V)").tap()
    page.evaluate("""() => {
        const element = document.querySelector("canvas");
        const original = element.dataset.sampleEpoch;
        window.layerLatency = new Promise((resolve, reject) => {
            const observer = new MutationObserver(() => {
                if (element.dataset.sampleEpoch !== original && element.dataset.sampling === "complete") {
                    observer.disconnect();
                    clearTimeout(deadline);
                    resolve(performance.now() - window.editStart);
                }
            });
            observer.observe(element, { attributes: true });
            const deadline = setTimeout(() => {
                observer.disconnect();
                reject(new Error("El muestreo tras el arrastre no terminó en 5 s."));
            }, 5000);
        });
        element.addEventListener("pointerup", () => { window.editStart = performance.now(); }, { once: true });
    }""")
    touch("touchStart", (start_x, start_y))
    touch("touchMove", (start_x + 30, start_y + 20))
    touch("touchEnd")
    elapsed = page.evaluate("layerLatency")
    wait_layers(page, "worker")
    if check_performance:
        assert elapsed <= 1000 and fps >= 30, (fps, elapsed)
    print(f"RNF-02 parcial · escritorio con emulación táctil, 10 cargas, 400 flechas, {fps:.1f} FPS de Canvas, {elapsed:.0f} ms")
    context.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("wwwroot", type=Path)
    parser.add_argument("--update", type=Path)
    parser.add_argument("--browser", choices=["chromium", "chrome", "msedge", "firefox", "webkit"], default="chromium")
    parser.add_argument("--basic", action="store_true", help="Cubre arranque, worker, caché y lectura científica.")
    parser.add_argument("--check-performance", action="store_true", help="Comprueba los umbrales en la máquina local.")
    parser.add_argument("--evidence", type=Path, help="Guarda capturas y el PNG exportado en el directorio indicado.")
    parser.add_argument("--tls-cert", type=Path)
    parser.add_argument("--tls-key", type=Path)
    args = parser.parse_args()
    if args.evidence:
        args.evidence.mkdir(parents=True, exist_ok=True)
    with ThreadingHTTPServer(("127.0.0.1", 0), partial(PublishedSite, directory=args.wwwroot)) as server:
        server.release = args.wwwroot.resolve()
        if args.tls_cert:
            tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
            tls.load_cert_chain(args.tls_cert, args.tls_key)
            server.socket = tls.wrap_socket(server.socket, server_side=True)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        url = f"{'https' if args.tls_cert else 'http'}://127.0.0.1:{server.server_port}/lab/"
        try:
            with sync_playwright() as playwright:
                if args.browser in ("chrome", "msedge", "chromium"):
                    options = {} if args.browser == "chromium" else {"channel": args.browser}
                    if args.tls_cert:
                        options["args"] = ["--ignore-certificate-errors"]
                    browser = playwright.chromium.launch(**options)
                else:
                    browser = getattr(playwright, args.browser).launch()
                print(f"{args.browser} {browser.version} · {url}", flush=True)
                if args.basic or args.browser in ("firefox", "webkit"):
                    verify_browser(browser, url)
                    print("OK inicio estático, worker C#, caché, lectura del dipolo y recuperación")
                else:
                    full_flow(browser, url, server, args.update and args.update.resolve(), args.evidence)
                    server.release = args.wwwroot.resolve()
                    mobile_and_performance(browser, url, args.check_performance)
                browser.close()
        finally:
            server.shutdown()


if __name__ == "__main__":
    main()
