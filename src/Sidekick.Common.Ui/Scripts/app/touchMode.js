// How far a pointer moves before it scrolls instead of clicking, in pixels.
const dragDistance = 10;

const isEditable = (element) => element.closest("input, textarea, select, [contenteditable='true'], [data-no-drag-scroll]") !== null;

const canScroll = (element) => {
    const overflow = getComputedStyle(element).overflowY;
    return (overflow === "auto" || overflow === "scroll") && element.scrollHeight > element.clientHeight + 1;
};

const findScrollable = (element) => {
    while (element && element !== document.documentElement) {
        if (canScroll(element)) return element;
        element = element.parentElement;
    }

    return null;
};

let enabled = false;
let drag = null;
let momentum = 0;

/*
 * WebKitGTK scrolls by itself when it receives real touches. Depending on the desktop, a finger arrives as a mouse
 * instead, and dragging would then select text. This scrolls in that case.
 */
const onPointerDown = (event) => {
    cancelAnimationFrame(momentum);
    drag = null;
    if (!enabled || event.pointerType !== "mouse" || event.button !== 0 || isEditable(event.target)) return;

    // A press on the scrollbar belongs to the scrollbar.
    const element = findScrollable(event.target);
    if (!element || event.clientX > element.getBoundingClientRect().left + element.clientWidth * (element.currentCSSZoom ?? 1)) return;

    drag = { element, startY: event.clientY, lastY: event.clientY, lastTime: event.timeStamp, speed: 0, active: false };
};

const onPointerMove = (event) => {
    if (!drag) return;
    if ((event.buttons & 1) === 0) {
        drag = null;
        return;
    }

    if (!drag.active && Math.abs(event.clientY - drag.startY) < dragDistance) return;

    drag.active = true;
    const moved = drag.lastY - event.clientY;
    const elapsed = Math.max(1, event.timeStamp - drag.lastTime);
    drag.element.scrollTop += moved;
    drag.speed = 0.7 * (moved / elapsed) + 0.3 * drag.speed;
    drag.lastY = event.clientY;
    drag.lastTime = event.timeStamp;
};

const onPointerUp = (event) => {
    if (!drag) return;
    const { element, active, lastTime } = drag;
    let speed = drag.speed;
    drag = null;
    if (!active) return;

    // The release would also click what is under the finger.
    const swallow = (click) => {
        click.stopPropagation();
        click.preventDefault();
    };
    window.addEventListener("click", swallow, { capture: true, once: true });
    setTimeout(() => window.removeEventListener("click", swallow, { capture: true }), 50);

    if (event.timeStamp - lastTime > 80) return;

    let previous = performance.now();
    const glide = (now) => {
        const elapsed = Math.min(40, now - previous);
        previous = now;
        element.scrollTop += speed * elapsed;
        speed *= Math.pow(0.996, elapsed);
        if (Math.abs(speed) > 0.03) momentum = requestAnimationFrame(glide);
    };
    momentum = requestAnimationFrame(glide);
};

/*
 * The on-screen keyboard only opens for fingers. The mouse events that follow a touch look like those of a mouse, so the
 * touch before them tells them apart. There is no click when a field removes its placeholder during the tap.
 */
let dotNetRef = null;
let touchedAt = -Infinity;

const findField = (element) => {
    const field = element?.closest?.("input, textarea, [contenteditable='true']");
    if (!field || field.disabled || field.readOnly) return null;
    if (field.tagName === "INPUT" && !["text", "number", "search", "url", "email", "tel", "password"].includes(field.type)) return null;
    return field;
};

const selectAll = (field) => {
    if (field.select) field.select();
    else getSelection().selectAllChildren(field);
};

const notify = (method, ...args) => dotNetRef?.invokeMethodAsync(method, ...args).catch(() => {});

const onMouseUp = (event) => {
    if (event.timeStamp - touchedAt > 1000) return;

    const field = findField(event.target);
    if (!field) return;

    field.scrollIntoView({ block: "nearest" });
    const box = field.getBoundingClientRect();
    const isNumeric = field.type === "number" || field.inputMode === "decimal" || field.inputMode === "numeric";

    // The next digit replaces the number, which is easier than hitting the right side of it. WebKit still places the caret
    // after this event.
    if (isNumeric) setTimeout(() => selectAll(field));

    // A filter has two values next to each other. The number pad goes next to both.
    const line = (isNumeric && field.closest(".range") ? field.closest(".group") : null) ?? field;
    const right = line.getBoundingClientRect().right;
    notify("OnFieldTapped", isNumeric, box.left / innerWidth, box.top / innerHeight, right / innerWidth, box.bottom / innerHeight);
};

const onFocusOut = (event) => {
    // Going from one field to the next keeps the keyboard open.
    if (findField(event.target) && !findField(event.relatedTarget)) notify("OnFieldLeft");
};

window.addEventListener("touchstart", (event) => touchedAt = event.timeStamp, { capture: true, passive: true });
window.addEventListener("mouseup", onMouseUp, { capture: true });
window.addEventListener("focusout", onFocusOut, { capture: true });
window.addEventListener("pointerdown", onPointerDown, { capture: true });
window.addEventListener("pointermove", onPointerMove, { capture: true });
window.addEventListener("pointerup", onPointerUp, { capture: true });

export default {
    update(value, ref) {
        enabled = value;
        dotNetRef = ref ?? null;
        document.documentElement.classList.toggle("sidekick-touch", value);
    },
};
