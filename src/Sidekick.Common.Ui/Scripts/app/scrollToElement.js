/* Brings an element of a long page into view: in the "center" of it, or at its "start". "top" does the same as "start", but only when the top can't be seen. */
export default (element, place = "center") => {
    if (!element) return;

    if (place === "top") {
        const page = element.closest(".overflow-y-auto")?.getBoundingClientRect().top ?? 0;
        if (element.getBoundingClientRect().top >= page + (parseFloat(getComputedStyle(element).scrollMarginTop) || 0) - 1) return;
        place = "start";
    }

    element.scrollIntoView({ block: place });
};
