/*
 * Notices when a page crashed or doesn't answer any more. Without this, the last page would just stay there and ignore every tap.
 * Nothing in here needs the page itself.
 */
const helpAddress = "/build-help";
const interval = 3000;
const patience = 12000;

let ask = null;
let waitingSince = null;
let banner = null;

const show = (text) => {
    if (banner) return;

    banner = document.createElement("div");
    banner.style.cssText = "position:fixed;inset:0;z-index:99999;display:flex;align-items:center;justify-content:center;background:rgb(12 10 9 / .85);color:#fff;font:18px fontin,sans-serif";
    const box = document.createElement("div");
    box.style.cssText = "max-width:28rem;margin:1rem;padding:1.5rem;border-radius:1rem;background:#1c1917;border:1px solid #57534e;text-align:center";
    const message = document.createElement("div");
    message.textContent = text;
    const button = document.createElement("button");
    button.textContent = "Fix it";
    button.style.cssText = "margin-top:1.25rem;height:3.25rem;padding:0 2rem;border-radius:.75rem;background:#6d28d9;color:#fff;font-size:1.1rem";
    button.onclick = () => location.href = helpAddress;
    box.append(message, button);
    banner.append(box);
    document.body.append(banner);
};

const hide = () => {
    banner?.remove();
    banner = null;
};

const check = () => {
    if (!ask || location.pathname === helpAddress) return;

    const now = performance.now();
    if (waitingSince !== null) {
        if (now - waitingSince > patience) show("Sidekick stopped answering on this page.");
        return;
    }

    // While the window is hidden or the device sleeps, no answer means nothing.
    if (document.hidden) return;

    waitingSince = now;
    ask().then(() => {
        waitingSince = null;
        hide();
    }, () => {});
};

document.addEventListener("visibilitychange", () => waitingSince = waitingSince === null ? null : performance.now());

// Blazor shows an element with this id after a crash, when there is one.
const errorElement = document.createElement("div");
errorElement.id = "blazor-error-ui";
errorElement.style.display = "none";
document.body.append(errorElement);
new MutationObserver(() => {
    if (errorElement.style.display === "none") return;
    errorElement.style.display = "none";
    ask = null;
    hide();
    show("This page crashed.");
}).observe(errorElement, { attributes: true, attributeFilter: ["style"] });

setInterval(check, interval);

export default {
    /* "question" asks the app something, and is answered as long as it works. */
    watch(question) {
        ask = question;
        waitingSince = null;
    },
};
