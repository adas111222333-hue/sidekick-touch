namespace Sidekick.Builds.Import;

/// <summary>
/// The script that reads a Mobalytics page in the in-app browser.
/// </summary>
internal static class MobalyticsPageScript
{
    /// <summary>
    /// Returns the data the site itself put into the page, and the names on the tabs of the build. "loaded" is the address the page was loaded with:
    /// the site changes pages without loading them again, and then the data is still the one of the first page. "cards" are the weapon sets shown on the
    /// skills of the open tab, in case the data has them in a form this app doesn't know.
    /// </summary>
    public const string Text = """
                               (function () {
                                 try {
                                   var tabs = {};
                                   var tabOrder = [];
                                   document.querySelectorAll('[data-key]').forEach(function (e) {
                                     var key = e.getAttribute('data-key');
                                     var text = (e.innerText || e.textContent || '').trim().split('\n')[0].trim();
                                     if (key && text && text.length <= 80 && !tabs[key]) {
                                       tabs[key] = text;
                                       tabOrder.push(key);
                                     }
                                   });
                                   var cards = [];
                                   document.querySelectorAll('button, [role=button]').forEach(function (e) {
                                     var lines = (e.innerText || '').split('\n').map(function (x) { return x.trim(); }).filter(Boolean);
                                     var set = lines.slice(2, 7).join(' ').match(/(?:^|\s)Set ([1-3])(?:\s|$)/);
                                     if (set && /^\d{1,2}$/.test(lines[0]) && cards.length < 40) cards.push({ name: lines[1], set: +set[1] });
                                   });
                                   var navigation = performance.getEntriesByType('navigation')[0];
                                   var heading = document.querySelector('h1');
                                   return JSON.stringify({
                                     sidekick: 1,
                                     url: location.href,
                                     loaded: navigation ? navigation.name : null,
                                     title: heading ? heading.textContent.trim() : document.title,
                                     tabs: tabs,
                                     tabOrder: tabOrder,
                                     cards: cards,
                                     state: window.__PRELOADED_STATE__ || null
                                   });
                                 } catch (e) {
                                   return JSON.stringify({ sidekick: 1, url: location.href, error: String(e) });
                                 }
                               })()
                               """;
}
