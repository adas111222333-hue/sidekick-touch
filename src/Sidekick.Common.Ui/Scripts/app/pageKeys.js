/*
 * What the keys inside a window do. The keyboard hook in .NET says which key was pressed. The page only has to know what is on it: it presses the same
 * buttons a player would click, so nothing here has to know the pages.
 */
const typingFields = "input:not([type='checkbox'], [type='radio'], [type='range'], [type='button']), textarea, select, [contenteditable='true']";

const isVisible = (element) => {
    if (!element || element.disabled) return false;
    const box = element.getBoundingClientRect();
    return box.width > 0 && box.height > 0 && getComputedStyle(element).visibility !== "hidden";
};

const find = (selector) => [...document.querySelectorAll(selector)].find(isVisible) ?? null;

const getField = () => {
    const field = document.activeElement;
    return field?.matches?.(typingFields) ? field : null;
};

const click = (element) => {
    if (!element) return false;
    element.click();
    return true;
};

/*
 * The tabs of a page are at its top. Further down, the same kind of buttons are choices, which a key must not change.
 */
const findTabs = () => {
    const marked = find("[data-key-tabs]");
    if (marked) return [...marked.querySelectorAll("button")].filter(isVisible);

    const rows = [...document.querySelectorAll(".segments, ul.border-b")].filter((row) => isVisible(row) && row.getBoundingClientRect().top < innerHeight * 0.4);
    return rows.map((row) => [...row.querySelectorAll("button")].filter(isVisible)).find((buttons) => buttons.length > 1 && buttons.some(isOn)) ?? [];
};

const isOn = (button) => button.classList.contains("is-on") || button.classList.contains("active") || button.getAttribute("aria-current") === "page" || button.getAttribute("aria-selected") === "true";

const changeTab = (step) => {
    const tabs = findTabs();
    const index = tabs.findIndex(isOn);
    if (tabs.length === 0) return false;
    return click(tabs[(index + step + tabs.length) % tabs.length]);
};

const enterSearch = () => {
    const field = find("[data-key='search'], input[type='search'], main input[type='text'], input[type='text']");
    if (field?.matches(typingFields)) {
        field.focus();
        field.select?.();
        field.scrollIntoView({ block: "nearest" });
        return true;
    }

    // On the tree, the field shows up after a click, and takes the caret by itself.
    return click(field ?? find("button[aria-label='Search']"));
};

const isRefresh = (button) => /^(refresh|check again|look again|update)\b/i.test((button.getAttribute("aria-label") ?? button.textContent).trim());

const refresh = () => click(find("[data-key='refresh']") ?? [...document.querySelectorAll("button")].find((button) => isVisible(button) && isRefresh(button)));

const goBack = () => {
    const field = getField();
    if (field) {
        field.blur();
        return true;
    }

    return click(find("[data-key='back'], button[aria-label^='Back']"));
};

export default {
    /**
     * Only a mouse gets the styles for hovering. After a tap, they would stay on the button.
     */
    update: (hasMouse) => document.documentElement.classList.toggle("sidekick-mouse", hasMouse),

    isTyping: () => getField() !== null,

    /**
     * @param {string} key The key, like "Q" or "Ctrl+F". It is named by its place on an English keyboard.
     * @returns {boolean} Whether the page had something to do for it.
     */
    press: (key) => {
        if (key === "Esc") return goBack();
        if (key === "Ctrl+F") return enterSearch();
        if (getField()) return false;

        if (/^[1-9]$/.test(key)) return click(document.querySelectorAll("[data-key-menu]")[Number(key) - 1]);
        switch (key) {
            case "Q":
            case "Ctrl+Shift+Tab": return changeTab(-1);
            case "E":
            case "Ctrl+Tab": return changeTab(1);
            case "/": return enterSearch();
            case "R": return refresh();
            default: return false;
        }
    },
};
