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

// The field the keyboard types in, and where it is.
let target = null;
let targetPoint = null;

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

const enter = (field) => {
    const box = field.getBoundingClientRect();
    target = field;
    targetPoint = [box.left + box.width / 2, box.top + box.height / 2];
};

const isTouched = (time) => time - touchedAt <= 1000;

const onMouseUp = (event) => {
    if (!isTouched(event.timeStamp)) return;

    const field = findField(event.target);
    if (field) openKeyboard(field);
};

const openKeyboard = (field) => {
    field.scrollIntoView({ block: "nearest" });
    enter(field);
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

const onFocusIn = (event) => {
    const field = findField(event.target);
    if (!field) return;
    enter(field);
    notify("OnFieldEntered");
};

const onFocusOut = (event) => {
    // When the window loses the focus, the field in it stays the active one.
    if (!findField(event.target) || event.target === document.activeElement) return;

    // Going from one field to the next keeps the keyboard open.
    if (findField(event.relatedTarget)) return;
    target = null;
    targetPoint = null;
    notify("OnFieldLeft");
};

/*
 * For a field that shows up after a tap on something else, like a search button.
 */
const enterNewField = (element) => {
    const field = findField(element);
    if (!field) return;
    field.focus({ preventScroll: true });
    if (isTouched(performance.now())) openKeyboard(field);
};

/*
 * For a field that is about to go away. The browser says nothing about that.
 */
const leaveField = () => {
    document.activeElement?.blur();
    if (!target) return;
    target = null;
    targetPoint = null;
    notify("OnFieldLeft");
};

/*
 * Typing with the on-screen keyboard changes the field directly, like pasting does. Keys sent through the desktop only
 * arrive while the page has the focus, which it can lose when the keyboard is touched.
 */
const findTarget = () => {
    if (target?.isConnected) return target;

    // A field that was drawn anew is still in the same place.
    const field = (targetPoint && findField(document.elementFromPoint(...targetPoint))) ?? findField(document.activeElement);
    if (field) enter(field);
    return field;
};

const prepareField = (field) => {
    if (document.activeElement !== field) field.focus({ preventScroll: true });
    if (!field.isContentEditable) return;

    // An empty field shows its placeholder as regular text. Its focus handler takes that away and selects everything.
    const isEmpty = field.dataset.placeholder && field.textContent === field.dataset.placeholder;
    if (isEmpty) field.dispatchEvent(new FocusEvent("focus"));

    const selection = getSelection();
    if (field.contains(selection.anchorNode)) return;
    selection.selectAllChildren(field);
    selection.collapseToEnd();
};

const pressEnter = (field) => {
    const options = { key: "Enter", code: "Enter", bubbles: true, cancelable: true };
    if (field.dispatchEvent(new KeyboardEvent("keydown", options))) {
        if (field.tagName === "INPUT") {
            field.dispatchEvent(new Event("change", { bubbles: true }));
            field.form?.requestSubmit();
        } else {
            document.execCommand(field.tagName === "TEXTAREA" ? "insertText" : "insertLineBreak", false, "\n");
        }
    }

    field.dispatchEvent(new KeyboardEvent("keyup", options));
};

const arrows = {
    ArrowLeft: ["backward", "character"],
    ArrowRight: ["forward", "character"],
    ArrowUp: ["backward", "line"],
    ArrowDown: ["forward", "line"],
};

const type = (action, text) => {
    if (action === "Done") {
        leaveField();
        return;
    }

    const field = findTarget();
    if (!field) return;

    prepareField(field);
    switch (action) {
        case "text": document.execCommand("insertText", false, text); break;
        case "Backspace": document.execCommand("delete"); break;
        case "Clear": selectAll(field); document.execCommand("delete"); break;
        case "Enter": pressEnter(field); break;
        default: if (arrows[action]) getSelection().modify("move", ...arrows[action]);
    }
};

/*
 * The mouse wheel changes the number below it. A sliding finger arrives as hundreds of small wheel steps, so a slide that starts on a number
 * would change it by that much, and the page wouldn't move. This runs before anything else hears about the wheel, so the page just scrolls.
 */
const numberFields = "input[type='number'], .range, .sockets";
const longestSlide = 10000;

const onWheel = (event) => {
    if (!enabled && event.timeStamp - touchedAt > longestSlide) return;
    if (event.target.closest?.(numberFields)) event.stopImmediatePropagation();
};

window.addEventListener("wheel", onWheel, { capture: true, passive: true });
window.addEventListener("touchstart", (event) => touchedAt = event.timeStamp, { capture: true, passive: true });
window.addEventListener("mouseup", onMouseUp, { capture: true });
window.addEventListener("focusin", onFocusIn, { capture: true });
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
    type,
    enterNewField,
    leaveField,
};
