import crashGuard from "./crashGuard";

let dotNetRef = null;

export default {
    register(ref){
        dotNetRef = ref;
        crashGuard.watch(() => ref.invokeMethodAsync("Ping"));
    },
    navigateTo(url) {
        dotNetRef.invokeMethodAsync("NavigateTo", url);
    }
};
