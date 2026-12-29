export default (elementId, dotNetRef) => {

    const element = document.getElementById(elementId);

    const input = () => {
        let value = (element.innerHTML ?? '').trim();
        if (value === '<br>') value = '';

        dotNetRef.invokeMethodAsync("Update", value);
    };
    element.addEventListener("input", input);

    // Select all text when the contenteditable element is focused
    const focus = () => {
        if (element.innerHTML === element.dataset.placeholder) {
            element.innerHTML = '';
            element.classList.remove('text-xs');
        }

        const range = document.createRange();
        const selection = window.getSelection();
        range.selectNodeContents(element); // Select all the content
        selection.removeAllRanges();       // Clear any existing selection
        selection.addRange(range);         // Apply the new range as the selection
    };
    element.addEventListener("focus", focus);

    const blur = () => {
        const value = (element.innerHTML ?? '').trim();
        if (value === '' || value === '<br>') {
            element.innerHTML = element.dataset.placeholder;
            element.classList.add('text-xs');
        }
    };
    element.addEventListener("blur", blur);

    // A new line is no part of a number, and would make it unreadable.
    const keydown = (event) => {
        if (event.key !== "Enter") return;
        event.preventDefault();
        element.blur();
    };
    element.addEventListener("keydown", keydown);

    const setValue = (value) => {
        const element = document.getElementById(elementId);
        element.innerHTML = value;
        if (value === '' || value === null) {
            // While typing, the placeholder would become part of the value. It comes back once the element is left.
            if (element === document.activeElement) {
                element.innerHTML = '';
                return;
            }

            element.innerHTML = element.dataset.placeholder;
            element.classList.add('text-xs');
        } else {
            element.classList.remove('text-xs');
        }
    }

    /**
     * Prevent scrolling the page when using the mouse wheel.
     */
    const wheel = (event) => {
        event.preventDefault();
    };
    element.addEventListener("wheel", wheel, { passive: false });

    const dispose = () => {
        element.removeEventListener("input", input);
        element.removeEventListener("focus", focus);
        element.removeEventListener("blur", blur);
        element.removeEventListener("keydown", keydown);
        element.removeEventListener("wheel", wheel);
    }

    return {
        setValue,
        dispose,
    };
}
