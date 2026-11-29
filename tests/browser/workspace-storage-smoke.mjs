import { spawn } from "node:child_process";
import { once } from "node:events";
import { mkdtemp, readFile, rm } from "node:fs/promises";
import { createServer } from "node:http";
import { tmpdir } from "node:os";
import { join } from "node:path";

const executable = process.argv[2];
if (!executable) {
    throw new Error("Indica la ruta del ejecutable Chromium.");
}

const moduleBytes = await readFile(new URL(
    "../../src/Electrostatics.App/wwwroot/js/workspace-storage.js", import.meta.url));
const profile = await mkdtemp(join(tmpdir(), "electrostatics-browser-"));
const runner = `<!doctype html><meta charset="utf-8"><script type="module">
import { read, tryWrite } from "/lab/workspace-storage.js";

const checks = [];
function check(name, condition) {
    checks.push({ name, passed: Boolean(condition) });
}

async function run() {
    if (!location.search) {
        check("Contexto local seguro", isSecureContext);
        check("Lectura inicial", read().status === "ok" && read().value === null);
        check("Primera escritura", (await tryWrite(null, "primero")).status === "ok");
        sessionStorage.setItem("checks", JSON.stringify(checks));
        location.replace("?reload");
        return;
    }

    checks.push(...JSON.parse(sessionStorage.getItem("checks")));
    check("Persistencia tras recarga", read().value === "primero");
    check("Valor obsoleto rechazado", (await tryWrite(null, "obsoleto")).status === "conflict");
    const outcomes = await Promise.all([tryWrite("primero", "segundo"), tryWrite("primero", "tercero")]);
    check("Una sola escritura concurrente confirmada",
        outcomes.filter(item => item.status === "ok").length === 1 &&
        outcomes.filter(item => item.status === "conflict").length === 1);
    const winner = read().value;
    check("Contenido coherente con la escritura ganadora", winner === (outcomes[0].status === "ok" ? "segundo" : "tercero"));
    const quota = await tryWrite(winner, "x".repeat(6 * 1024 * 1024));
    check("Cuota detectada y valor previo conservado", quota.status === "quota" && read().value === winner);

    const denied = new Promise(resolve => {
        const iframe = document.createElement("iframe");
        iframe.sandbox = "allow-scripts";
        iframe.srcdoc = '<script type="module">import {read} from "' +
            location.origin + '/lab/workspace-storage.js"; parent.postMessage(read().status, "*");<' + '/script>';
        window.addEventListener("message", event => {
            if (event.source === iframe.contentWindow) resolve(event.data);
        });
        document.body.append(iframe);
    });
    check("Acceso a LocalStorage bloqueado en origen opaco", await denied === "unavailable");
    await report();
}

async function report() {
    await fetch("/result", { method: "POST", body: JSON.stringify(checks) });
}

document.addEventListener("DOMContentLoaded", () => {
    run().catch(async error => {
        check(error.message, false);
        await report();
    });
});
</script><body></body>`;

let receiveResult;
const result = new Promise(resolve => { receiveResult = resolve; });
const server = createServer(async (request, response) => {
    if (request.url === "/lab/workspace-storage.js") {
        response.writeHead(200, { "Content-Type": "text/javascript", "Access-Control-Allow-Origin": "*" });
        response.end(moduleBytes);
    } else if (request.url?.startsWith("/lab/")) {
        response.writeHead(200, { "Content-Type": "text/html; charset=utf-8" });
        response.end(runner);
    } else if (request.url === "/result" && request.method === "POST") {
        let body = "";
        for await (const part of request) body += part;
        response.end();
        receiveResult(JSON.parse(body));
    } else {
        response.writeHead(404).end();
    }
});

let browser;
let stopped;
let timeout;
try {
    server.listen(0, "127.0.0.1");
    await once(server, "listening");
    const url = `http://127.0.0.1:${server.address().port}/lab/`;
    browser = spawn(executable, [
        "--headless=new", "--no-first-run", "--disable-background-networking",
        `--user-data-dir=${profile}`, url
    ], { stdio: "ignore", windowsHide: true });
    stopped = once(browser, "exit");
    const limit = new Promise((_, reject) => {
        timeout = setTimeout(() => reject(new Error("El navegador no devolvió resultados en 25 s.")), 25_000);
    });
    const checks = await Promise.race([
        result,
        stopped.then(([code]) => { throw new Error(`El navegador terminó antes de la prueba (${code}).`); }),
        limit
    ]);
    for (const check of checks) console.log(`${check.passed ? "OK" : "ERROR"}  ${check.name}`);
    if (checks.length !== 9 || checks.some(check => !check.passed)) process.exitCode = 1;
} finally {
    clearTimeout(timeout);
    server.close();
    server.closeAllConnections();
    if (browser && browser.exitCode === null && browser.signalCode === null && browser.pid) {
        browser.kill();
        await stopped;
    }
    await rm(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 150 });
}
