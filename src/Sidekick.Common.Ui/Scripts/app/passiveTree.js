/*
 * The passive tree of the build page. It is drawn on a canvas, since thousands of elements would be too slow to move with
 * two fingers. The art and the positions come from images/passive-tree, which .touch/build-data/tree_art.py makes.
 */
const folder = "/_content/Sidekick.Common.Ui/images/passive-tree/";

// The kinds of passives in tree.json.
const [small, notable, keystone, socket, classStart, ascendancyStart, ascendancySmall, ascendancyNotable] = [0, 1, 2, 3, 4, 5, 6, 7];

// Half the size of the icon and of its frame in the units of the tree, as in the game.
const iconSizes = { [small]: 37, [notable]: 54, [keystone]: 82, [socket]: 60, [ascendancySmall]: 37, [ascendancyNotable]: 54 };
const frameSizes = { [small]: 54, [notable]: 80, [keystone]: 120, [socket]: 76, [ascendancySmall]: 80, [ascendancyNotable]: 100 };
const patternSize = 380;
const ringSize = 2000;

const minimumScale = 0.012;
const maximumScale = 0.9;

// How far a finger can move and still be a tap, and how close to a passive it has to be, in pixels.
const tapDistance = 12;
const tapRadius = 30;

const setColors = ["#f2c14e", "#f0524f", "#2fbf71", "#4c8dff"];

/*
 * Loads everything once, the pages share it.
 */
let art = null;

const loadImage = (name) => new Promise((resolve) => {
    const image = new Image();
    image.onload = () => resolve(image);

    // The tree also works without a picture.
    image.onerror = () => resolve(null);
    image.src = folder + name;
});

const loadArt = () => art ??= (async () => {
    const tree = await (await fetch(folder + "tree.json")).json();
    const [icons, frames, patterns, ring, ringActive] = await Promise.all(["icons.webp", "frames.webp", "patterns.webp", "ring.webp", "ring-active.webp"].map(loadImage));
    const nodes = tree.nodes.map(([id, x, y, kind, icon, frame, pattern, ascendancy, only]) => ({ id, x, y, kind, icon, frame, pattern, ascendancy, only, edges: [] }));
    const edges = tree.edges.map(([from, to, cx, cy, radius, start, end]) => ({ from: nodes[from], to: nodes[to], arc: radius ? { cx, cy, radius, start, end } : null }));
    for (const edge of edges) {
        edge.from.edges.push(edge);
        edge.to.edges.push(edge);
    }

    return { ...tree, nodes, edges, icons, frames, patterns, ring, ringActive, iconPlaces: tree.icons, framePlaces: tree.frames, patternPlaces: tree.patterns, byId: new Map(nodes.map((x) => [x.id, x])), portraits: new Map() };
})().catch((error) => {
    art = null;
    throw error;
});

class PassiveTree {
    constructor(canvas, dotNetRef, tree) {
        this.canvas = canvas;
        this.context = canvas.getContext("2d");
        this.card = document.getElementById(`${canvas.id}-card`);
        this.dotNetRef = dotNetRef;
        this.tree = tree;
        this.states = new Map();
        this.view = { x: 0, y: 0, scale: 0.1 };
        this.fingers = new Map();
        this.visibleNames = new Set();
        this.selected = null;

        // What a search found.
        this.matches = [];
        this.base = null;
        this.frame = 0;
        this.motion = 0;

        this.abort = new AbortController();
        this.observer = new ResizeObserver(() => this.resize());
        this.observer.observe(canvas);
        this.listen();
        this.resize();
    }

    close() {
        this.abort.abort();
        this.observer.disconnect();
        cancelAnimationFrame(this.frame);
        cancelAnimationFrame(this.motion);
        this.isClosed = true;
    }

    /* The build and the character */

    update(data) {
        const { tree } = this;
        this.states = new Map(data.passives.map(([id, state, set, order]) => [id, { state, set, order }]));
        this.next = data.next ?? [];
        this.wrong = new Set(data.wrong ?? []);
        const key = `${data.className}|${data.ascendancies.join("|")}`;
        if (key !== this.key) {
            this.key = key;
            this.visibleNames = new Set(data.ascendancies.map((x) => tree.names.indexOf(x)));
            this.nodes = tree.nodes.filter((x) => (x.ascendancy < 0 || this.visibleNames.has(x.ascendancy)) && (x.only < 0 || this.visibleNames.has(x.only)));
            const shown = new Set(this.nodes);
            this.edges = tree.edges.filter((x) => shown.has(x.from) && shown.has(x.to));
            this.places = [
                ...data.ascendancies.map((x) => tree.ascendancies[x]).filter(Boolean),
                ...(tree.classes[data.className] ? [tree.classes[data.className]] : []),
            ];
            this.start = tree.byId.get(data.startId);
            this.radius = Math.max(...this.nodes.map((x) => Math.hypot(x.x, x.y)));
            this.bounds = [Infinity, Infinity, -Infinity, -Infinity];
            for (const { x, y } of this.nodes) {
                this.bounds = [Math.min(this.bounds[0], x - 300), Math.min(this.bounds[1], y - 300), Math.max(this.bounds[2], x + 300), Math.max(this.bounds[3], y + 300)];
            }

            this.base = null;
            for (const [file] of this.places) {
                if (tree.portraits.has(file)) continue;
                tree.portraits.set(file, null);
                loadImage(file).then((image) => {
                    tree.portraits.set(file, image);
                    this.base = null;
                    this.draw();
                });
            }
        }

        this.draw();
    }

    /* The view: the middle of the canvas in units of the tree, and how many pixels a unit has */

    resize() {
        const { canvas } = this;
        const ratio = window.devicePixelRatio || 1;
        this.width = canvas.clientWidth;
        this.height = canvas.clientHeight;
        canvas.width = Math.max(1, Math.round(this.width * ratio));
        canvas.height = Math.max(1, Math.round(this.height * ratio));
        this.ratio = ratio;
        this.draw(true);
    }

    toScreen(x, y) {
        const { view } = this;
        return [(x - view.x) * view.scale + this.width / 2, (y - view.y) * view.scale + this.height / 2];
    }

    toTree(x, y) {
        const { view } = this;
        return [(x - this.width / 2) / view.scale + view.x, (y - this.height / 2) / view.scale + view.y];
    }

    setView(x, y, scale) {
        // The tree is round, there is nothing to see further out.
        const inside = Math.min(1, this.radius / Math.max(1, Math.hypot(x, y)));
        this.view = {
            x: x * inside,
            y: y * inside,
            scale: Math.min(maximumScale, Math.max(minimumScale, scale)),
        };
        this.draw();

        // The app opens the tree here again.
        clearTimeout(this.moved);
        this.moved = setTimeout(() => {
            if (!this.isClosed) this.dotNetRef.invokeMethodAsync("OnMoved", this.view.x, this.view.y, this.view.scale).catch(() => {});
        }, 200);
    }

    /* Zooms so that the point under the fingers stays there. */
    zoomAt(x, y, factor) {
        const [treeX, treeY] = this.toTree(x, y);
        const scale = Math.min(maximumScale, Math.max(minimumScale, this.view.scale * factor));
        this.setView(treeX - (x - this.width / 2) / scale, treeY - (y - this.height / 2) / scale, scale);
    }

    animate(target, duration = 420) {
        cancelAnimationFrame(this.motion);
        const from = { ...this.view };
        const start = performance.now();

        // A long way goes over the top, or it would be a blur.
        const distance = Math.hypot(target.x - from.x, target.y - from.y) * Math.min(from.scale, target.scale);
        const lift = Math.min(1.2, Math.max(0, Math.log2(distance / Math.max(1, this.width) || 1)) * 0.6);
        const step = (now) => {
            const time = Math.min(1, (now - start) / duration);
            const part = time < 0.5 ? 4 * time ** 3 : 1 - (-2 * time + 2) ** 3 / 2;
            const scale = Math.exp(Math.log(from.scale) + (Math.log(target.scale) - Math.log(from.scale)) * part - lift * Math.sin(Math.PI * part));
            this.setView(from.x + (target.x - from.x) * part, from.y + (target.y - from.y) * part, scale);
            if (time < 1) this.motion = requestAnimationFrame(step);
        };
        this.motion = requestAnimationFrame(step);
    }

    /* Shows some passives, or a part of the tree: "next", "ascendancy" or "all". */
    show(target, isInstant) {
        const nodes = Array.isArray(target) ? target.map((x) => this.tree.byId.get(x)).filter(Boolean)
            : target === "ascendancy" ? (this.nodes ?? []).filter((x) => x.ascendancy >= 0)
            : target === "all" ? [...this.states.keys()].map((x) => this.tree.byId.get(x)).filter((x) => x && x.ascendancy < 0)
            : this.next.map((x) => this.tree.byId.get(x)).filter(Boolean);
        if (nodes.length === 0 && this.start) nodes.push(this.start);
        if (nodes.length === 0) return;

        const xs = nodes.map((x) => x.x);
        const ys = nodes.map((x) => x.y);
        const [left, right, top, bottom] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
        const room = target === "all" ? 700 : target === "ascendancy" ? 250 : 900;
        const fitting = Math.min(this.width / (right - left + room * 2), this.height / (bottom - top + room * 2));
        const view = { x: (left + right) / 2, y: (top + bottom) / 2, scale: Math.min(0.34, Math.max(minimumScale, fitting)) };
        if (isInstant) this.setView(view.x, view.y, view.scale);
        else this.animate(view);
    }

    /* Lights up passives, and shows all of them. */
    highlight(ids) {
        const shown = new Set(this.nodes);
        this.matches = ids.map((x) => this.tree.byId.get(x)).filter((x) => shown.has(x));
        if (this.matches.length > 0) this.show(this.matches.map((x) => x.id));
        this.draw();
    }

    select(id, isShown) {
        this.selected = this.tree.byId.get(id) ?? null;
        if (this.selected && (isShown || !this.findPlace())) {
            // The box with the info goes above, so both have to fit.
            const scale = Math.min(0.5, Math.max(0.2, this.view.scale));
            const box = Math.min(this.height * 0.6, this.card?.offsetHeight ?? 0);
            this.animate({ x: this.selected.x, y: this.selected.y - box / 2 / scale, scale });
        }

        this.draw();
    }

    /* Fingers, the mouse and the trackpad */

    listen() {
        const { canvas } = this;
        const signal = this.abort.signal;
        const point = (event) => {
            const box = canvas.getBoundingClientRect();
            const zoom = box.width / canvas.clientWidth || 1;
            return [(event.clientX - box.left) / zoom, (event.clientY - box.top) / zoom];
        };

        // Depending on the desktop, WebKit has fingers as touches, as pointers or as both. Touches are the ones that can be
        // stopped from zooming the page.
        let hasTouches = false;
        const onTouch = (handle) => (event) => {
            if (!hasTouches) {
                hasTouches = true;
                this.fingers.clear();
            }

            event.preventDefault();
            for (const touch of event.changedTouches) handle(`touch${touch.identifier}`, ...point(touch));
        };
        canvas.addEventListener("touchstart", onTouch((...x) => this.press(...x)), { signal, passive: false });
        canvas.addEventListener("touchmove", onTouch((...x) => this.move(...x)), { signal, passive: false });
        canvas.addEventListener("touchend", onTouch((...x) => this.release(...x)), { signal, passive: false });
        canvas.addEventListener("touchcancel", onTouch((id) => this.fingers.delete(id)), { signal, passive: false });

        const isTouch = (event) => event.pointerType === "touch" && hasTouches;
        canvas.addEventListener("pointerdown", (event) => {
            if (isTouch(event) || event.button !== 0) return;
            canvas.setPointerCapture(event.pointerId);
            this.press(event.pointerId, ...point(event));
        }, { signal });
        canvas.addEventListener("pointermove", (event) => isTouch(event) || this.move(event.pointerId, ...point(event)), { signal });
        canvas.addEventListener("pointerup", (event) => isTouch(event) || this.release(event.pointerId, ...point(event)), { signal });
        canvas.addEventListener("pointercancel", (event) => this.fingers.delete(event.pointerId), { signal });

        canvas.addEventListener("wheel", (event) => {
            event.preventDefault();
            cancelAnimationFrame(this.motion);
            const amount = event.deltaMode === 1 ? event.deltaY * 30 : event.deltaY;
            this.zoomAt(...point(event), Math.exp(-Math.max(-240, Math.min(240, amount)) / 400));
        }, { signal, passive: false });
    }

    press(id, x, y) {
        cancelAnimationFrame(this.motion);
        if (this.fingers.size >= 2) return;

        this.fingers.set(id, { x, y });
        const now = performance.now();
        if (this.fingers.size === 1) {
            this.gesture = { x, y, isTap: true, speedX: 0, speedY: 0, time: now };
        } else {
            this.gesture.isTap = false;
            this.gesture.speedX = this.gesture.speedY = 0;
        }
    }

    move(id, x, y) {
        const finger = this.fingers.get(id);
        if (!finger) return;

        const { gesture } = this;
        if (this.fingers.size === 1) {
            if (gesture.isTap && Math.hypot(x - gesture.x, y - gesture.y) < tapDistance) return;

            if (gesture.isTap) {
                // Without the way the finger made so far, or the tree would jump.
                gesture.isTap = false;
                Object.assign(finger, { x, y });
                return;
            }

            const now = performance.now();
            const elapsed = Math.max(1, now - gesture.time);
            gesture.speedX = 0.6 * (x - finger.x) / elapsed + 0.4 * gesture.speedX;
            gesture.speedY = 0.6 * (y - finger.y) / elapsed + 0.4 * gesture.speedY;
            gesture.time = now;
            this.setView(this.view.x - (x - finger.x) / this.view.scale, this.view.y - (y - finger.y) / this.view.scale, this.view.scale);
            Object.assign(finger, { x, y });
            return;
        }

        // The middle of the fingers moves the tree, their distance zooms it.
        const other = [...this.fingers.entries()].find(([key]) => key !== id)[1];
        const before = { x: (finger.x + other.x) / 2, y: (finger.y + other.y) / 2, distance: Math.hypot(finger.x - other.x, finger.y - other.y) };
        const after = { x: (x + other.x) / 2, y: (y + other.y) / 2, distance: Math.hypot(x - other.x, y - other.y) };
        Object.assign(finger, { x, y });
        this.setView(this.view.x - (after.x - before.x) / this.view.scale, this.view.y - (after.y - before.y) / this.view.scale, this.view.scale);
        if (before.distance > 10 && after.distance > 10) this.zoomAt(after.x, after.y, after.distance / before.distance);
    }

    release(id, x, y) {
        if (!this.fingers.delete(id) || this.fingers.size > 0) return;

        const { gesture } = this;
        const now = performance.now();
        if (gesture.isTap) {
            this.tap(x, y, now);
            return;
        }

        // The tree glides on after a flick.
        let { speedX, speedY } = gesture;
        if (now - gesture.time > 60 || Math.hypot(speedX, speedY) < 0.15) return;

        let previous = now;
        const glide = (time) => {
            const elapsed = Math.min(40, time - previous);
            previous = time;
            this.setView(this.view.x - speedX * elapsed / this.view.scale, this.view.y - speedY * elapsed / this.view.scale, this.view.scale);
            const slower = Math.pow(0.993, elapsed);
            speedX *= slower;
            speedY *= slower;
            if (Math.hypot(speedX, speedY) > 0.03) this.motion = requestAnimationFrame(glide);
        };
        this.motion = requestAnimationFrame(glide);
    }

    tap(x, y, now) {
        const node = this.find(x, y);
        const isDouble = now - (this.lastTap?.time ?? -Infinity) < 320 && Math.hypot(x - this.lastTap.x, y - this.lastTap.y) < 40;
        this.lastTap = isDouble ? null : { x, y, time: now };
        if (isDouble && !node) {
            const [treeX, treeY] = this.toTree(x, y);
            const scale = Math.min(maximumScale, this.view.scale * 2.4);
            this.animate({ x: treeX - (x - this.width / 2) / scale, y: treeY - (y - this.height / 2) / scale, scale }, 260);
            return;
        }

        const id = node && node !== this.selected ? node.id : null;
        this.selected = id == null ? null : node;
        this.draw();
        this.dotNetRef.invokeMethodAsync("OnTapped", id).catch(() => {});
    }

    /* The passive under the finger. From far away they are tiny, then those of the build come first. */
    find(x, y) {
        let best = null;
        let bestDistance = Infinity;
        for (const node of this.nodes ?? []) {
            if (!(node.kind in iconSizes)) continue;
            const [nodeX, nodeY] = this.toScreen(node.x, node.y);
            const size = frameSizes[node.kind] * this.view.scale;
            let distance = Math.hypot(nodeX - x, nodeY - y);
            if (distance > Math.max(size, tapRadius)) continue;
            distance -= size;
            if (this.states.has(node.id) || this.matches.includes(node)) distance -= 12;
            if (distance < bestDistance) {
                best = node;
                bestDistance = distance;
            }
        }

        // Nobody can aim at a passive of a few pixels.
        return best && (this.states.has(best.id) || this.matches.includes(best) || this.view.scale > 0.045) ? best : null;
    }

    /* Drawing */

    draw(isNow) {
        if (this.isClosed) return;
        if (isNow) {
            cancelAnimationFrame(this.frame);
            this.frame = 0;
            this.paint();
            return;
        }

        this.frame ||= requestAnimationFrame(() => {
            this.frame = 0;
            this.paint();
        });
    }

    paint() {
        const { context, view, ratio, canvas } = this;
        if (!this.nodes || this.width === 0) return;

        context.setTransform(1, 0, 0, 1, 0, 0);
        context.fillStyle = "#07070a";
        context.fillRect(0, 0, canvas.width, canvas.height);
        const scale = view.scale * ratio;
        context.setTransform(scale, 0, 0, scale, canvas.width / 2 - view.x * scale, canvas.height / 2 - view.y * scale);
        context.imageSmoothingQuality = "high";

        const halfWidth = this.width / 2 / view.scale;
        const halfHeight = this.height / 2 / view.scale;
        const area = [view.x - halfWidth, view.y - halfHeight, view.x + halfWidth, view.y + halfHeight];

        // From far away nearly everything is in view. One picture of it is much faster than thousands of small ones.
        const base = scale < baseScale * 1.5 ? this.base ??= this.paintBase() : null;
        if (base) context.drawImage(base.canvas, base.x, base.y, base.width, base.height);
        else this.paintTree(context, scale, area);

        this.paintBuild(context, scale, area);
        this.placeCard();
    }

    /* The whole tree in the size it has from far away. */
    paintBase() {
        const canvas = document.createElement("canvas");
        const [left, top] = [this.bounds[0] - 1300, this.bounds[1] - 1300];
        const [width, height] = [this.bounds[2] + 1300 - left, this.bounds[3] + 1300 - top];
        canvas.width = Math.ceil(width * baseScale);
        canvas.height = Math.ceil(height * baseScale);
        const context = canvas.getContext("2d");
        context.setTransform(baseScale, 0, 0, baseScale, -left * baseScale, -top * baseScale);
        context.imageSmoothingQuality = "high";
        this.paintTree(context, baseScale, [left, top, left + width, top + height]);
        return { canvas, x: left, y: top, width, height };
    }

    /* Everything that isn't part of the build, in the dark colors the game has for it. */
    paintTree(context, scale, area) {
        const { tree } = this;
        for (const [file, x, y, size] of this.places) {
            const image = tree.portraits.get(file);
            if (!image || !isVisible(x, y, size, area)) continue;
            context.globalAlpha = 0.75;
            context.drawImage(image, x - size, y - size, size * 2, size * 2);
        }

        context.globalAlpha = 1;
        if (tree.ring && isVisible(0, 0, ringSize, area)) {
            context.drawImage(tree.ring, -ringSize, -ringSize, ringSize * 2, ringSize * 2);
            if (this.start && tree.ringActive) {
                context.save();
                context.rotate(Math.atan2(this.start.y, this.start.x) + Math.PI / 2);
                context.drawImage(tree.ringActive, -ringSize, -ringSize, ringSize * 2, ringSize * 2);
                context.restore();
            }
        }

        // The patterns are only a hint of color behind a group.
        context.globalAlpha = 0.13;
        for (const node of this.nodes) {
            if (node.pattern >= 0 && isVisible(node.x, node.y, patternSize, area)) this.paintPattern(context, node);
        }

        context.globalAlpha = 1;
        context.lineWidth = Math.max(8, 1.1 / scale);
        context.strokeStyle = "#5d5340";
        context.beginPath();
        for (const edge of this.edges) {
            if (isEdgeVisible(edge, area)) tracePath(context, edge);
        }

        context.stroke();
        for (const node of this.nodes) {
            if (isVisible(node.x, node.y, 130, area)) this.paintNode(context, node, 0, 0.62);
        }

        context.globalAlpha = 1;
    }

    /* The passives of the build and of the character. */
    paintBuild(context, scale, area) {
        const { states } = this;
        const edges = new Map();
        for (const id of states.keys()) {
            const node = this.tree.byId.get(id);
            for (const edge of node?.edges ?? []) {
                const other = edge.from === node ? edge.to : edge.from;
                const second = states.get(other.id) ?? (other.kind === classStart || other.kind === ascendancyStart ? startState : null);
                if (second && isEdgeVisible(edge, area)) edges.set(edge, further(states.get(id), second));
            }
        }

        // What is taken goes on top of what is planned.
        const width = Math.max(16, 2.4 / scale);
        for (const kind of ["later", "remove", "next", "done"]) {
            for (const [edge, state] of edges) {
                if (state.state !== kind) continue;
                context.beginPath();
                tracePath(context, edge);
                context.setLineDash(kind === "later" ? [width * 1.6, width * 1.4] : []);
                context.lineWidth = kind === "later" ? width * 0.75 : width;
                context.strokeStyle = kind === "remove" ? "#c026d3" : kind === "next" ? "#fff3c4" : setColors[state.set] ?? setColors[0];
                context.globalAlpha = kind === "later" ? 0.75 : 1;
                context.stroke();
            }
        }

        context.setLineDash([]);
        for (const [id, state] of states) {
            const node = this.tree.byId.get(id);
            if (!node || !isVisible(node.x, node.y, patternSize, area) || (node.ascendancy >= 0 && !this.visibleNames.has(node.ascendancy))) continue;

            if (state.state === "done" && node.pattern >= 0) {
                context.globalAlpha = 0.8;
                this.paintPattern(context, node);
            }

            // Far away a passive would be a dot that nobody sees, so the build gets bigger than the rest.
            const grow = Math.max(1, (state.state === "next" ? 7 : 4) / (iconSizes[node.kind] ?? 40) / scale);
            this.paintNode(context, node, state.state === "done" ? 2 : 1, state.state === "later" ? 0.8 : 1, grow);
            this.paintMark(context, node, state, grow, scale);
        }

        this.paintMatches(context, scale, area);
        if (this.selected) {
            const size = Math.max((frameSizes[this.selected.kind] ?? 60) + 18, 16 / scale);
            context.globalAlpha = 1;
            context.lineWidth = Math.max(9, 3 / scale);
            context.strokeStyle = "#ffffff";
            context.shadowColor = "#a78bfa";
            context.shadowBlur = 18;
            context.beginPath();
            context.arc(this.selected.x, this.selected.y, size, 0, Math.PI * 2);
            context.stroke();
            context.shadowBlur = 0;
        }

        context.globalAlpha = 1;
    }

    /* What a search found, bright enough to see from far away. */
    paintMatches(context, scale, area) {
        for (const node of this.matches) {
            const size = Math.max((frameSizes[node.kind] ?? 60) + 6, 7 / scale);
            if (!isVisible(node.x, node.y, size * 2, area)) continue;

            context.globalAlpha = 1;
            this.paintNode(context, node, this.states.get(node.id)?.state === "done" ? 2 : 1, 1, Math.max(1, 5 / (iconSizes[node.kind] ?? 40) / scale));
            context.globalAlpha = 0.3;
            context.fillStyle = "#22d3ee";
            context.beginPath();
            context.arc(node.x, node.y, size * 1.5, 0, Math.PI * 2);
            context.arc(node.x, node.y, size * 0.8, 0, Math.PI * 2, true);
            context.fill();
            context.globalAlpha = 1;
            context.lineWidth = Math.max(10, 2.2 / scale);
            context.strokeStyle = "#22d3ee";
            context.beginPath();
            context.arc(node.x, node.y, size, 0, Math.PI * 2);
            context.stroke();
        }
    }

    /* The color of the weapon set around a passive, and the number of the next ones. */
    paintMark(context, node, state, grow, scale) {
        const size = (iconSizes[node.kind] ?? 37) * grow;
        context.globalAlpha = 1;
        const isWrong = this.wrong.has(node.id);
        const color = isWrong ? "#fb923c" : state.state === "remove" ? "#e879f9" : state.state === "next" ? "#ffe08a" : state.set > 0 ? setColors[state.set] : null;
        if (color) {
            context.beginPath();
            context.arc(node.x, node.y, size + 5, 0, Math.PI * 2);
            context.lineWidth = Math.max(9, 1.8 / scale);
            context.strokeStyle = color;
            context.stroke();
        }

        if (isWrong || state.state === "remove") {
            context.beginPath();
            context.moveTo(node.x - size * 0.6, node.y - size * 0.6);
            context.lineTo(node.x + size * 0.6, node.y + size * 0.6);
            context.moveTo(node.x + size * 0.6, node.y - size * 0.6);
            context.lineTo(node.x - size * 0.6, node.y + size * 0.6);
            context.stroke();
        }

        if (!state.order || state.state !== "next" || scale < 0.08) return;

        const radius = Math.max(30, 11 * this.ratio / scale);
        const [x, y] = [node.x + size * 0.95, node.y - size * 0.95];
        context.beginPath();
        context.arc(x, y, radius, 0, Math.PI * 2);
        context.fillStyle = state.set > 0 ? setColors[state.set] : "#ffc53d";
        context.fill();
        context.fillStyle = "#17120a";
        context.font = `700 ${radius * 1.35}px sans-serif`;
        context.textAlign = "center";
        context.textBaseline = "middle";
        context.fillText(state.order, x, y + radius * 0.08);
    }

    /* A passive as in the game: its icon and the frame around it. Level 0 is not taken, 1 can be taken and 2 is taken. */
    paintNode(context, node, level, light, grow = 1) {
        const { tree } = this;
        if (!(node.kind in iconSizes)) return;

        const size = iconSizes[node.kind] * grow;
        const place = tree.iconPlaces[node.icon];
        if (place && tree.icons) {
            context.globalAlpha = 1;
            context.fillStyle = "#000";
            context.beginPath();
            context.arc(node.x, node.y, size, 0, Math.PI * 2);
            context.fill();
            context.globalAlpha = light;

            context.drawImage(tree.icons, ...place, node.x - size, node.y - size, size * 2, size * 2);
        }

        const frame = tree.framePlaces[node.frame]?.[level];
        if (frame && tree.frames) {
            const [x, y, width, height] = frame;
            const outer = frameSizes[node.kind] * grow;
            context.globalAlpha = level === 0 ? 0.85 : 1;
            context.drawImage(tree.frames, x, y, width, height, node.x - outer, node.y - outer * height / width, outer * 2, outer * 2 * height / width);
        }
    }

    paintPattern(context, node) {
        const place = this.tree.patternPlaces[node.pattern];
        if (place && this.tree.patterns) context.drawImage(this.tree.patterns, ...place, node.x - patternSize, node.y - patternSize, patternSize * 2, patternSize * 2);
    }

    /* Keeps the info next to its passive while the tree moves. */
    placeCard() {
        const card = this.card;
        if (!card) return;

        const node = this.selected;
        const [x, y] = node ? this.toScreen(node.x, node.y) : [0, 0];
        const isShown = node && card.childElementCount > 0 && x > -20 && y > -20 && x < this.width + 20 && y < this.height + 20;
        card.style.visibility = isShown ? "visible" : "hidden";
        if (!isShown) return;

        const { offsetWidth: width, offsetHeight: height } = card;
        const [placeX, placeY] = this.findPlace() ?? [x - width / 2, y - height - 30];
        const left = Math.min(this.width - width - 8, Math.max(8, placeX));
        const top = Math.min(this.height - height - 8, Math.max(8, placeY));
        card.style.transform = `translate(${Math.round(left)}px, ${Math.round(top)}px)`;
    }

    /* A place next to the selected passive with enough room for its info, so that it isn't covered. */
    findPlace() {
        const { card, selected } = this;
        const [x, y] = this.toScreen(selected.x, selected.y);
        const gap = Math.max((frameSizes[selected.kind] ?? 60) * this.view.scale, 12) + 14;
        const { offsetWidth: width, offsetHeight: height } = card;
        const fits = (value, size, room) => value >= 8 && value + size <= room - 8;
        if (fits(y - gap - height, height, this.height)) return [x - width / 2, y - gap - height];
        if (fits(y + gap, height, this.height)) return [x - width / 2, y + gap];
        if (fits(x + gap, width, this.width)) return [x + gap, y - height / 2];
        return fits(x - gap - width, width, this.width) ? [x - gap - width, y - height / 2] : null;
    }
}

// The size of the picture for far away, in pixels per unit.
const baseScale = 0.075;

const startState = { state: "done", set: 0 };

const isVisible = (x, y, size, [left, top, right, bottom]) => x + size > left && x - size < right && y + size > top && y - size < bottom;

const isEdgeVisible = ({ from, to, arc }, [left, top, right, bottom]) => {
    // An arc can go a bit further out than its ends.
    const extra = arc ? arc.radius : 20;
    return Math.max(from.x, to.x) + extra > left && Math.min(from.x, to.x) - extra < right && Math.max(from.y, to.y) + extra > top && Math.min(from.y, to.y) - extra < bottom;
};

const tracePath = (context, { from, to, arc }) => {
    if (arc) {
        context.moveTo(arc.cx + arc.radius * Math.cos(arc.start), arc.cy + arc.radius * Math.sin(arc.start));
        context.arc(arc.cx, arc.cy, arc.radius, arc.start, arc.end);
    } else {
        context.moveTo(from.x, from.y);
        context.lineTo(to.x, to.y);
    }
};

/* A line has the state of the end that is further away from being done. */
const further = (first, second) => {
    const ranks = { done: 0, next: 1, remove: 2, later: 3 };
    if (first.state === second.state) return { state: first.state, set: Math.max(first.set, second.set) };
    return ranks[first.state] > ranks[second.state] ? first : second;
};

const trees = new Map();

// The newest data of trees that are still loading.
const waiting = new Map();

export default {
    /* "last" is the part that was shown when the tree was open before. */
    async open(id, dotNetRef, data, target, last) {
        const canvas = document.getElementById(id);
        if (!canvas) return;

        waiting.set(id, data);
        const tree = await loadArt().finally(() => {
            data = waiting.get(id) ?? data;
            waiting.delete(id);
        });

        // The page can be closed again before everything is loaded.
        if (!canvas.isConnected) return;

        trees.get(id)?.close();
        const view = new PassiveTree(canvas, dotNetRef, tree);
        trees.set(id, view);
        view.update(data);
        if (last) view.setView(last.x, last.y, last.scale);
        else view.show("next", true);
        if (target) view.select(target, !last);
    },
    update(id, data) {
        if (waiting.has(id)) waiting.set(id, data);
        else trees.get(id)?.update(data);
    },
    show: (id, target) => trees.get(id)?.show(target),
    select: (id, passive, isShown) => trees.get(id)?.select(passive, isShown),
    highlight: (id, passives) => trees.get(id)?.highlight(passives),
    zoom: (id, factor) => {
        const tree = trees.get(id);
        if (tree) tree.animate({ ...tree.view, scale: Math.min(maximumScale, Math.max(minimumScale, tree.view.scale * factor)) }, 200);
    },
    close(id) {
        trees.get(id)?.close();
        trees.delete(id);
    },

    /* Puts the icon of a passive into an element of a list. */
    async paintIcon(element, id) {
        const tree = await loadArt();
        const place = tree.iconPlaces[tree.byId.get(id)?.icon];
        if (!element || !place || !tree.icons) return;

        const factor = element.clientWidth / place[2];
        Object.assign(element.style, {
            backgroundImage: `url("${folder}icons.webp")`,
            backgroundSize: `${tree.icons.width * factor}px ${tree.icons.height * factor}px`,
            backgroundPosition: `${-place[0] * factor}px ${-place[1] * factor}px`,
        });
    },
};
