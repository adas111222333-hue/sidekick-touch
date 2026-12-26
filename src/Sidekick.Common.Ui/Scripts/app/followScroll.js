/*
 * Brings a page back to where it was scrolled to, and tells its component about every new place.
 * The part that scrolls is somewhere around the given element.
 */
export default {
    start(element, dotNetRef, top) {
        const page = findScrolled(element);
        if (!page) return;

        page.scrollTop = top;
        let timer;
        let last = page.scrollTop;
        page.onscroll = () => {
            clearTimeout(timer);
            timer = setTimeout(() => {
                if (page.scrollTop === last) return;
                last = page.scrollTop;
                dotNetRef.invokeMethodAsync("OnScrolled", last).catch(() => {});
            }, 150);
        };
    },
};

function findScrolled(element) {
    for (let parent = element?.parentElement; parent; parent = parent.parentElement) {
        if (/auto|scroll/.test(getComputedStyle(parent).overflowY)) return parent;
    }

    return null;
}
