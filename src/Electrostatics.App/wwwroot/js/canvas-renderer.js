// Projection and Canvas 2D drawing adapted from the supplied renderer.
const paletteNames = ["canvas", "surface", "text", "text-muted", "border", "grid-minor", "grid-major", "axis",
    "charge-positive", "charge-negative", "charge-neutral", "charge-on", "probe", "field-vector", "field-line",
    "equipotential", "force-resultant", "force-component", "potential-positive", "potential-zero", "potential-negative",
    "selection-ring", "warning"];
const font = 'IBM Plex Mono, monospace';
const localNumber = new Intl.NumberFormat("es-MX", { maximumSignificantDigits: 4, useGrouping: false });

export function paletteFromCss() {
    const style = getComputedStyle(document.documentElement);
    return Object.fromEntries(paletteNames.map(name => [name, style.getPropertyValue("--" + name).trim()]));
}

export function project(point, camera, width, height) {
    return {
        x: width / 2 + (point.x - camera.center.x) * camera.scale,
        y: height / 2 - (point.y - camera.center.y) * camera.scale
    };
}

function number(value) {
    const abs = Math.abs(value);
    return abs >= 1000 || (abs > 0 && abs < 0.01) ? value.toExponential(2) : localNumber.format(value);
}

function stroke(ctx, x1, y1, x2, y2) {
    ctx.moveTo(x1, y1);
    ctx.lineTo(x2, y2);
}

function drawArrow(ctx, x1, y1, x2, y2, headLen = 7, headAngle = Math.PI / 6) {
    const length = Math.hypot(x2 - x1, y2 - y1);
    if (length < 1.5) return;
    const angle = Math.atan2(y2 - y1, x2 - x1);
    ctx.beginPath();
    stroke(ctx, x1, y1, x2, y2);
    ctx.stroke();
    const head = Math.min(headLen, length * 0.45);
    ctx.beginPath();
    ctx.moveTo(x2, y2);
    ctx.lineTo(x2 - head * Math.cos(angle - headAngle), y2 - head * Math.sin(angle - headAngle));
    ctx.lineTo(x2 - head * Math.cos(angle + headAngle), y2 - head * Math.sin(angle + headAngle));
    ctx.closePath();
    ctx.fill();
}

function drawGrid(ctx, grid, screen, width, height, palette) {
    if (!grid) return;
    const origin = screen({ x: 0, y: 0 });
    const axisX = grid.yAxis ? Math.max(4, Math.min(origin.x + 6, width - 55)) : 4;
    const axisY = grid.xAxis ? Math.max(2, Math.min(origin.y - 15, height - 17)) : height - 17;
    ctx.strokeStyle = palette["grid-minor"];
    ctx.lineWidth = 1;
    ctx.beginPath();
    for (const x of grid.vertical) {
        const px = screen({ x, y: 0 }).x;
        if (px >= 0 && px <= width) stroke(ctx, Math.round(px) + 0.5, 0, Math.round(px) + 0.5, height);
    }
    for (const y of grid.horizontal) {
        const py = screen({ x: 0, y }).y;
        if (py >= 0 && py <= height) stroke(ctx, 0, Math.round(py) + 0.5, width, Math.round(py) + 0.5);
    }
    ctx.stroke();
    ctx.strokeStyle = palette.axis;
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    if (grid.xAxis && origin.y >= 0 && origin.y <= height) stroke(ctx, 0, origin.y, width, origin.y);
    if (grid.yAxis && origin.x >= 0 && origin.x <= width) stroke(ctx, origin.x, 0, origin.x, height);
    ctx.stroke();
    ctx.fillStyle = palette["text-muted"];
    ctx.font = `500 11px ${font}`;
    ctx.textBaseline = "top";
    ctx.textAlign = "center";
    for (const x of grid.vertical) {
        const px = screen({ x, y: 0 }).x;
        if (x !== 0 && px > 26 && px < width - 29) ctx.fillText(number(x), px, axisY);
    }
    ctx.textAlign = "left";
    for (const y of grid.horizontal) {
        const py = screen({ x: 0, y }).y;
        if (y !== 0 && py > 20 && py < height - 20 && Math.abs(py - origin.y) > 14)
            ctx.fillText(number(y), axisX, py + 3);
    }
    if (grid.origin && visible(origin, width, height, 0)) ctx.fillText("0", origin.x + 6, origin.y + 5);
    if (grid.xAxis) ctx.fillText("X (m)", width - 38, axisY);
    if (grid.yAxis) ctx.fillText("Y (m)", axisX, 4);
}

function rgb(hex) {
    const value = Number.parseInt(hex.slice(1), 16);
    return [(value >> 16) & 255, (value >> 8) & 255, value & 255];
}

export function rasterPotential(grid, palette) {
    const offscreen = document.createElement("canvas");
    const cols = grid.columns - 1;
    const rows = grid.rows - 1;
    offscreen.width = cols * 2;
    offscreen.height = rows * 2;
    const ctx = offscreen.getContext("2d");
    const result = ctx.createImageData(offscreen.width, offscreen.height);
    const positive = rgb(palette["potential-positive"]);
    const negative = rgb(palette["potential-negative"]);
    const zero = rgb(palette["potential-zero"]);
    for (let row = 0; row < rows; row++) {
        for (let col = 0; col < cols; col++) {
            if (grid.excluded[row * cols + col]) continue;
            const i = row * grid.columns + col;
            const a = grid.values[i], b = grid.values[i + 1];
            const c = grid.values[i + grid.columns], d = grid.values[i + grid.columns + 1];
            if ([a, b, c, d].includes(null)) continue;
            for (let sy = 0; sy < 2; sy++) {
                for (let sx = 0; sx < 2; sx++) {
                    const u = 0.25 + sx * 0.5, v = 0.25 + sy * 0.5;
                    const val = (a + (b - a) * u) * (1 - v) + (c + (d - c) * u) * v;
                    const target = val < 0 ? negative : positive;
                    const t = Math.abs(val);
                    const pixel = ((offscreen.height - 1 - 2 * row - sy) * offscreen.width + 2 * col + sx) * 4;
                    for (let channel = 0; channel < 3; channel++)
                        result.data[pixel + channel] = zero[channel] + (target[channel] - zero[channel]) * t;
                    result.data[pixel + 3] = 255 * (0.15 + 0.85 * Math.pow(t, 0.72));
                }
            }
        }
    }
    ctx.putImageData(result, 0, 0);
    return offscreen;
}

function drawPotential(ctx, grid, screen, raster, opacity) {
    if (!grid || !raster) return;
    const { minX, minY, maxX, maxY } = grid.bounds;
    const top = screen({ x: minX, y: maxY });
    const bottom = screen({ x: maxX, y: minY });
    if (![top.x, top.y, bottom.x, bottom.y].every(Number.isFinite)) return;
    ctx.save();
    ctx.globalAlpha = opacity;
    ctx.imageSmoothingEnabled = false;
    ctx.drawImage(raster, top.x, top.y, bottom.x - top.x, bottom.y - top.y);
    ctx.restore();
}

function visible(p, width, height, pad = 40) {
    return p.x >= -pad && p.x <= width + pad && p.y >= -pad && p.y <= height + pad;
}

function tag(ctx, x, y, text, palette, border = palette.border, color = palette.text) {
    ctx.font = `600 11px ${font}`;
    ctx.textAlign = "left";
    ctx.textBaseline = "middle";
    const width = ctx.measureText(text).width + 8;
    ctx.fillStyle = palette.surface;
    ctx.fillRect(x, y - 9, width, 18);
    ctx.strokeStyle = border;
    ctx.lineWidth = 1;
    ctx.strokeRect(x, y - 9, width, 18);
    ctx.fillStyle = color;
    ctx.fillText(text, x + 4, y);
}

function drawContours(ctx, contours, screen, width, height, palette, showLabels) {
    ctx.save();
    ctx.strokeStyle = palette.equipotential;
    ctx.lineWidth = 1.4;
    ctx.setLineDash([5, 4]);
    for (const contour of contours) {
        ctx.beginPath();
        let label = null;
        for (let i = 0; i < contour.endpoints.length; i += 2) {
            const a = screen(contour.endpoints[i]), b = screen(contour.endpoints[i + 1]);
            if (![a.x, a.y, b.x, b.y].every(Number.isFinite)) continue;
            stroke(ctx, a.x, a.y, b.x, b.y);
            if (!label && a.x > 40 && a.x < width - 85 && a.y > 42 && a.y < height - 40) label = a;
        }
        ctx.stroke();
        if (label && showLabels) {
            ctx.setLineDash([]);
            tag(ctx, label.x, label.y, `${number(contour.volts)} V`, palette, palette.equipotential, palette.equipotential);
            ctx.lineWidth = 1.4;
            ctx.setLineDash([5, 4]);
        }
    }
    ctx.restore();
}

function drawLines(ctx, lines, screen, palette) {
    ctx.strokeStyle = ctx.fillStyle = palette["field-line"];
    ctx.lineWidth = 1.4;
    for (const line of lines) {
        if (line.points.length < 2) continue;
        const points = line.points.map(screen);
        ctx.beginPath();
        for (const p of points) ctx.lineTo(p.x, p.y);
        ctx.stroke();
        const i = Math.floor((points.length - 1) / 2);
        const a = points[line.reverse ? i + 1 : i];
        const b = points[line.reverse ? i : i + 1];
        const len = Math.hypot(b.x - a.x, b.y - a.y);
        if (len > 0) drawArrow(ctx, b.x - 11 * (b.x - a.x) / len, b.y - 11 * (b.y - a.y) / len, b.x, b.y, 6);
    }
}

function drawVector(ctx, value, scale, screen, { length, cap, drawZero, logarithmic, centered, margin = 0 }) {
    if (value.magnitude === null) return null;
    const origin = screen(value.origin);
    if (!Number.isFinite(origin.x) || !Number.isFinite(origin.y)) return null;
    if (value.magnitude === 0 && drawZero) {
        ctx.beginPath();
        ctx.arc(origin.x, origin.y, 1.5, 0, Math.PI * 2);
        ctx.fill();
        return null;
    }
    if (value.direction === null) return null;
    const ratio = value.magnitude / scale;
    const size = Math.max(2, Math.min(cap, length * (logarithmic ? Math.log1p(9 * ratio) / Math.LN10 : ratio)));
    const dx = size * Math.cos(value.direction), dy = -size * Math.sin(value.direction);
    const offset = centered ? -0.5 : margin / size;
    const start = { x: origin.x + dx * offset, y: origin.y + dy * offset };
    const end = { x: start.x + dx, y: start.y + dy };
    drawArrow(ctx, start.x, start.y, end.x, end.y, length > 30 ? 9 : 7);
    return { start, end };
}

const forceLimits = { length: 52, cap: 96, margin: 17 };

function drawForces(ctx, layers, screen, palette, presentation) {
    if (!layers?.force) return;
    ctx.save();
    ctx.strokeStyle = ctx.fillStyle = palette["force-component"];
    ctx.lineWidth = 1.5;
    for (const value of presentation.forceContributions ? layers.contributions : []) {
        ctx.setLineDash([4, 3]);
        const arrow = drawVector(ctx, value, layers.forceScale, screen, forceLimits);
        if (arrow) {
            ctx.setLineDash([]);
            if (presentation.showLabels)
                tag(ctx, arrow.end.x + 4, arrow.end.y + 10, `F(${value.label})`, palette, palette["force-component"]);
            ctx.strokeStyle = ctx.fillStyle = palette["force-component"];
        }
    }
    ctx.setLineDash([]);
    ctx.strokeStyle = ctx.fillStyle = palette["force-resultant"];
    ctx.lineWidth = 2.5;
    const arrow = drawVector(ctx, layers.force, layers.forceScale, screen, forceLimits);
    if (arrow) {
        const { start, end } = arrow;
        if (presentation.forceComponents) {
            ctx.strokeStyle = palette["force-component"];
            ctx.lineWidth = 1.25;
            ctx.setLineDash([3, 3]);
            ctx.beginPath();
            stroke(ctx, start.x, start.y, end.x, start.y);
            ctx.lineTo(end.x, end.y);
            stroke(ctx, start.x, start.y, start.x, end.y);
            ctx.lineTo(end.x, end.y);
            ctx.stroke();
            ctx.setLineDash([]);
        }
        if (presentation.showLabels)
            tag(ctx, end.x + 5, end.y - 10, `|F| ${number(layers.force.magnitude)} N`, palette, palette["force-resultant"]);
    }
    ctx.restore();
}

function markerPath(ctx, x, y, radius, probe) {
    ctx.beginPath();
    if (probe) {
        ctx.moveTo(x, y - radius);
        ctx.lineTo(x + radius, y);
        ctx.lineTo(x, y + radius);
        ctx.lineTo(x - radius, y);
        ctx.closePath();
    } else {
        ctx.arc(x, y, radius, 0, Math.PI * 2);
    }
}

function drawMarker(ctx, marker, p, selected, palette, showLabels) {
    const { x, y } = p;
    const probe = marker.sign === null;
    const radius = probe ? 10 : 14;
    if (selected) {
        ctx.strokeStyle = palette["selection-ring"];
        ctx.lineWidth = 2.25;
        markerPath(ctx, x, y, radius + 5, probe);
        ctx.stroke();
    }
    const tone = probe ? (marker.singular ? "warning" : "probe") :
        marker.sign > 0 ? "charge-positive" : marker.sign < 0 ? "charge-negative" : "charge-neutral";
    ctx.fillStyle = palette[tone];
    ctx.strokeStyle = palette["charge-on"];
    ctx.lineWidth = 1.75;
    markerPath(ctx, x, y, radius, probe);
    ctx.fill();
    ctx.stroke();
    if (probe || marker.sign !== 0) {
        ctx.beginPath();
        const size = probe ? 4 : 5.5;
        stroke(ctx, x - size, y, x + size, y);
        if (probe || marker.sign > 0) stroke(ctx, x, y - size, x, y + size);
        ctx.stroke();
    } else {
        ctx.fillStyle = palette["charge-on"];
        ctx.font = `600 13px ${font}`;
        ctx.textAlign = "center";
        ctx.textBaseline = "middle";
        ctx.fillText("0", x, y);
    }
    if (showLabels)
        tag(ctx, x + radius + 5, y, marker.label + (marker.singular ? " · Indefinido" : ""), palette,
            probe ? palette[tone] : palette.border, marker.singular ? palette.warning : palette.text);
}

export function render(ctx, width, height, frame, batches, raster, preview, snap, palette, presentation) {
    ctx.fillStyle = palette.canvas;
    ctx.fillRect(0, 0, width, height);
    if (!frame) return;
    const screen = point => project(point, frame.camera, width, height);
    const regular = batches.get(71);
    const scalar = batches.get(48);
    const lines = batches.get(8);
    drawPotential(ctx, scalar?.potential, screen, raster, presentation.opacityPercent / 100);
    drawGrid(ctx, regular?.grid, screen, width, height, palette);
    if (scalar) drawContours(ctx, scalar.contours, screen, width, height, palette, presentation.showLabels);
    if (lines) drawLines(ctx, lines.lines, screen, palette);
    if (regular) {
        const fieldLimits = { length: 21, cap: 32, centered: true,
            drawZero: frame.markers.some(marker => marker.sign), logarithmic: presentation.logarithmic };
        ctx.strokeStyle = ctx.fillStyle = palette["field-vector"];
        ctx.lineWidth = 1.4;
        for (const vector of regular.vectors) {
            if (visible(screen(vector.origin), width, height, 30))
                drawVector(ctx, vector, regular.fieldScale, screen, fieldLimits);
        }
        if (!preview) drawForces(ctx, regular, screen, palette, presentation);
    }
    for (const marker of preview ?? frame.markers) {
        const p = screen(marker.position);
        if (visible(p, width, height))
            drawMarker(ctx, marker, p, marker.id === frame.selectedId, palette, presentation.showLabels);
    }
    if (snap) {
        const { x, y } = screen(snap);
        ctx.strokeStyle = palette["selection-ring"];
        ctx.lineWidth = 1;
        ctx.setLineDash([3, 3]);
        ctx.beginPath();
        stroke(ctx, x - 12, y, x + 12, y);
        stroke(ctx, x, y - 12, x, y + 12);
        ctx.stroke();
        ctx.setLineDash([]);
    }
}
