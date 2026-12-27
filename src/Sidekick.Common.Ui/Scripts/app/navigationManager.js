import crashGuard from "./crashGuard";

let dotNetRef = null;

export default {
    register(ref){
        dotNetRef = ref;
        crashGuard.watch(() => ref.invokeMethodAsync("Ping"));
    },
    // Only a page that still works can answer.
    isAlive: () => true,
    navigateTo(url) {
        dotNetRef.invokeMethodAsync("NavigateTo", url);
    }
};
