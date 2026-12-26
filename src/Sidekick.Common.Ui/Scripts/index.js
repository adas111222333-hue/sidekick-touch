import intersectionObserver from "./app/intersectionObserver";
import navigationManager from "./app/navigationManager";
import scrollCenter from "./app/scrollCenter";
import scrollToBottom from "./app/scrollToBottom";
import touchMode from "./app/touchMode";
import zoomHandler from "./app/zoomHandler";

import keybindRecorder from "./forms/keybindRecorder.js";
import contentEditable from "./forms/contentEditable";
import setIndeterminate from "./forms/setIndeterminate.js";
import numberInputWheel from "./forms/numberInputWheel.js";

import modal from "./flowbite/modal";
import popover from "./flowbite/popover";
import tooltip from "./flowbite/tooltip";

window.sidekick = {
    app: {
        intersectionObserver,
        navigationManager,
        scrollCenter,
        scrollToBottom,
        touchMode,
        zoomHandler,
    },
    flowbite: {
        modal,
        popover,
        tooltip,
    },
    forms: {
        contentEditable,
        keybindRecorder,
        setIndeterminate,
        numberInputWheel,
    },
};
