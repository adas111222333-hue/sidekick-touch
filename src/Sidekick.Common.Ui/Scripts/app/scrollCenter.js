/**
 * Scrolls an element so that a point of its content is in the middle.
 */
const scrollCenter = (elementId, x, y) => {
    const element = document.getElementById(elementId);
    if (element) element.scrollTo(x - element.clientWidth / 2, y - element.clientHeight / 2);
};

/**
 * Keeps the middle in the middle while the content is about to grow or shrink.
 */
scrollCenter.keep = (elementId, factor) => {
    const element = document.getElementById(elementId);
    if (!element) return;

    const x = (element.scrollLeft + element.clientWidth / 2) * factor;
    const y = (element.scrollTop + element.clientHeight / 2) * factor;
    requestAnimationFrame(() => requestAnimationFrame(() => scrollCenter(elementId, x, y)));
};

export default scrollCenter;
