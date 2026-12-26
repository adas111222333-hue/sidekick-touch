namespace Sidekick.Builds.Import;

/// <summary>
/// The script that reads the page of a character on Mobalytics in the in-app browser.
/// </summary>
internal static class MobalyticsCharacterScript
{
    /// <summary>
    /// Returns a promise of a JSON text. "character" is what the page shows as text. "items" is what it shows when the mouse points at the gear: the script
    /// points at each item of both weapon sets and notes the text that appears, along with the place of the item. "props" is the data the page made its gear
    /// and passive tree from, "lists" everything in it that could be a list of passives, and "state" the data that came with the page.
    /// </summary>
    public const string Text = """
                               (async function () {
                                 var sleep = function (ms) { return new Promise(function (done) { setTimeout(done, ms); }); };
                                 var lines = function (e) { return ((e && e.innerText) || '').split('\n').map(function (x) { return x.trim(); }).filter(Boolean); };
                                 var heading = document.querySelector('h1');
                                 var navigation = performance.getEntriesByType('navigation')[0];
                                 var result = {
                                   sidekick: 1,
                                   url: location.href,
                                   loaded: navigation ? navigation.name : null,
                                   title: heading ? heading.textContent.trim() : document.title,
                                   character: null, items: [], props: [], lists: [], problems: [], state: null
                                 };
                                 var attempt = async function (name, action) { try { return await action(); } catch (e) { result.problems.push(name + ': ' + e); } };

                                 // The part of the page below a heading: the first box around it that is a good deal bigger than the heading itself.
                                 var findSection = function (title) {
                                   var start = Array.prototype.find.call(document.querySelectorAll('h2, h3'), function (x) { return x.textContent.trim().toLowerCase() === title; });
                                   for (var e = start && start.parentElement; e && e !== document.body; e = e.parentElement) {
                                     if (e.getBoundingClientRect().height > start.getBoundingClientRect().height + 120) return e;
                                   }
                                   return null;
                                 };

                                 var readText = function () {
                                   var character = { header: lines(heading && heading.parentElement).slice(0, 20), stats: {}, gems: [] };
                                   document.querySelectorAll('dt, [role=term]').forEach(function (e) {
                                     var name = lines(e)[0];
                                     if (name && e.nextElementSibling && !character.stats[name]) character.stats[name] = lines(e.nextElementSibling).join(' ');
                                   });
                                   document.querySelectorAll('button, [role=button]').forEach(function (e) {
                                     var card = lines(e);
                                     if (card.length < 2 || !/^\d{1,2}$/.test(card[0]) || character.gems.length >= 40) return;
                                     var supports = Array.prototype.map.call(e.querySelectorAll('img[alt]'), function (x) { return x.alt; }).filter(function (x) { return x && x !== 'presentation'; });
                                     character.gems.push({ name: card[1], supports: supports });
                                   });
                                   result.character = character;
                                 };

                                 // The boxes of the items. They have a picture and no text, and the runes are smaller pictures on top.
                                 var findSlots = function (section) {
                                   var jewels = Array.prototype.find.call(section.querySelectorAll('*'), function (x) { return !x.children.length && x.textContent.trim() === 'Jewels'; });
                                   var found = [];
                                   Array.prototype.map.call(section.querySelectorAll('*'), function (e) { return { e: e, r: e.getBoundingClientRect() }; })
                                     .filter(function (x) { return x.r.width >= 28 && x.r.height >= 28 && x.r.width <= 280 && x.r.height <= 340 && !x.e.innerText; })
                                     .filter(function (x) { return !jewels || !(jewels.compareDocumentPosition(x.e) & Node.DOCUMENT_POSITION_FOLLOWING); })
                                     .filter(function (x) { return x.e.tagName === 'IMG' || getComputedStyle(x.e).backgroundImage !== 'none'; })
                                     .sort(function (a, b) { return b.r.width * b.r.height - a.r.width * a.r.height; })
                                     .forEach(function (x) {
                                       var cx = x.r.left + x.r.width / 2, cy = x.r.top + x.r.height / 2;
                                       if (!found.some(function (y) { return cx >= y.r.left && cx <= y.r.right && cy >= y.r.top && cy <= y.r.bottom; })) found.push(x);
                                     });
                                   return found.slice(0, 24).map(function (x) {
                                     var pictures = x.e.tagName === 'IMG' ? [x.e] : Array.prototype.slice.call(x.e.querySelectorAll('img'));
                                     var target = pictures.sort(function (a, b) { return b.clientWidth * b.clientHeight - a.clientWidth * a.clientHeight; })[0] || x.e;
                                     return { target: target, x: Math.round(x.r.left + x.r.width / 2 + scrollX), y: Math.round(x.r.top + x.r.height / 2 + scrollY) };
                                   });
                                 };

                                 var point = function (section, target, isOver) {
                                   var r = target.getBoundingClientRect();
                                   var options = function (bubbles) {
                                     return { bubbles: bubbles, cancelable: true, view: window, clientX: r.left + r.width / 2, clientY: r.top + r.height / 2, pointerType: 'mouse', isPrimary: true, relatedTarget: document.body };
                                   };
                                   var parents = [];
                                   for (var e = target; e && e !== section; e = e.parentElement) parents.push(e);
                                   if (isOver) parents.reverse();
                                   target.dispatchEvent(new PointerEvent(isOver ? 'pointerover' : 'pointerout', options(true)));
                                   parents.forEach(function (x) { x.dispatchEvent(new PointerEvent(isOver ? 'pointerenter' : 'pointerleave', options(false))); });
                                   target.dispatchEvent(new MouseEvent(isOver ? 'mouseover' : 'mouseout', options(true)));
                                   parents.forEach(function (x) { x.dispatchEvent(new MouseEvent(isOver ? 'mouseenter' : 'mouseleave', options(false))); });
                                   if (isOver) {
                                     target.dispatchEvent(new PointerEvent('pointermove', options(true)));
                                     target.dispatchEvent(new MouseEvent('mousemove', options(true)));
                                   }
                                 };

                                 // Points at an item and returns the texts that appear.
                                 var hover = async function (section, target, patience) {
                                   var changed = new Set();
                                   var observer = new MutationObserver(function (list) {
                                     list.forEach(function (x) {
                                       if (x.type === 'characterData') changed.add(x.target.parentElement);
                                       else x.addedNodes.forEach(function (node) { changed.add(node.nodeType === 1 ? node : node.parentElement); });
                                     });
                                   });
                                   observer.observe(document.body, { childList: true, subtree: true, characterData: true });
                                   point(section, target, true);
                                   var texts = [], before = '';
                                   for (var waited = 0; waited < patience; waited += 40) {
                                     await sleep(40);
                                     var boxes = new Set();
                                     changed.forEach(function (e) {
                                       if (!e || !e.isConnected || e.contains(target)) return;
                                       while (e.parentElement && e.parentElement !== document.body && !e.parentElement.contains(target)) e = e.parentElement;
                                       boxes.add(e);
                                     });
                                     texts = Array.from(boxes).map(function (x) { return (x.innerText || '').trim(); }).filter(function (x) { return x.length < 4000 && x.split('\n').length > 2; });
                                     var now = texts.join('|');
                                     if (now && now === before) break;
                                     before = now;
                                   }
                                   observer.disconnect();
                                   point(section, target, false);
                                   await sleep(30);
                                   return texts;
                                 };

                                 var choose = function (section, name) {
                                   var label = Array.prototype.filter.call(section.querySelectorAll('*'), function (x) { return x.textContent.trim() === name; }).pop();
                                   var control = label && (label.closest('label, [role=radio], button') || label);
                                   if (control) control.click();
                                   return !!control;
                                 };

                                 var readItems = async function () {
                                   var end = Date.now() + 16000;

                                   // Right after loading, the page is only a picture of itself. When it comes to life a lot appears, not only what belongs to the
                                   // item, so nothing of that is used.
                                   for (var isAwake = false; !isAwake; ) {
                                     var section = findSection('equipment');
                                     var first = section && findSlots(section);
                                     if (!first || !first.length || Date.now() > end - 9000) return;
                                     for (var i = 0; i < Math.min(first.length, 3) && !isAwake; i++) isAwake = (await hover(section, first[i].target, 400)).length > 0;
                                   }
                                   await sleep(400);

                                   section = findSection('equipment');
                                   if (!section) return;
                                   for (var set = 1; set <= 3 && Date.now() < end; set++) {
                                     if (choose(section, 'Set ' + set)) await sleep(250);
                                     else if (set > 1) break;

                                     var slots = findSlots(section);
                                     for (var k = 0; k < slots.length && Date.now() < end; k++) {
                                       var texts = await hover(section, slots[k].target, 500);
                                       if (texts.length) result.items.push({ set: set, x: slots[k].x, y: slots[k].y, texts: texts });
                                     }
                                   }
                                   choose(section, 'Set 1');
                                 };

                                 // The tree is only made when it comes into view.
                                 var wakeTree = async function () {
                                   var title = Array.prototype.find.call(document.querySelectorAll('h2, h3'), function (x) { return x.textContent.trim().toLowerCase() === 'passive tree'; });
                                   if (!title) return;
                                   for (var waited = 0; waited < 7000; waited += 200) {
                                     title.scrollIntoView({ block: 'start' });
                                     await sleep(200);
                                     var section = findSection('passive tree');
                                     if (section && section.querySelector('canvas')) break;
                                   }
                                   await sleep(800);
                                 };

                                 // Everything the tree was made from that could be a list of passives. What the site calls them isn't known.
                                 var readLists = function (path, x, depth, seen) {
                                   if (!x || typeof x !== 'object' || x.$$typeof || x.nodeType || depth > 7 || seen.has(x) || result.lists.length >= 80) return;
                                   seen.add(x);
                                   var isList = Array.isArray(x) || x instanceof Set || x instanceof Map;
                                   if (isList) {
                                     var items = x instanceof Map ? Array.from(x.keys()) : Array.from(x);
                                     if (!items.length || items.length > 400) return;
                                     var ids = items.map(function (y) { return y && typeof y === 'object' ? [y.slug, y.nodeSlug, y.id, y.nodeId, y.skill, y.hash].find(function (z) { return z != null; }) : y; });
                                     if (ids.every(function (y) { return typeof y === 'string' || typeof y === 'number'; })) result.lists.push({ path: path, ids: ids });
                                     if (!(x instanceof Set) && items.length <= 60) items.forEach(function (y) { readLists(path + '[]', y, depth + 1, seen); });
                                     return;
                                   }
                                   if ([Object.prototype, null].indexOf(Object.getPrototypeOf(x)) < 0) return;
                                   var keys = Object.keys(x);
                                   if (keys.length > 1 && keys.length <= 400 && keys.every(function (key) { return /^(node-)?\d+$/.test(key); })) result.lists.push({ path: path, ids: keys.filter(function (key) { return x[key]; }) });
                                   keys.slice(0, 80).forEach(function (key) { if (key !== 'children') readLists(path + '.' + key, x[key], depth + 1, seen); });
                                 };

                                 // React keeps what a part of the page was made from right at its elements.
                                 var readProps = function () {
                                   var names = ['equipment', 'passiveTree', 'skillGems', 'passives', 'mainTree', 'selectedSlugs', 'mainHand'];
                                   var isPlain = function (x) { return !!x && typeof x === 'object' && !x.$$typeof && !x.nodeType && (Array.isArray(x) || [Object.prototype, null].indexOf(Object.getPrototypeOf(x)) >= 0); };
                                   var seen = new Set();
                                   var seenInLists = new Set();
                                   var budget = 80000;
                                   var copy = function (x, depth) {
                                     if (x === null || ['string', 'number', 'boolean'].indexOf(typeof x) >= 0) return x;
                                     if (!isPlain(x) || depth > 14 || budget-- < 0) return undefined;
                                     if (Array.isArray(x)) return x.slice(0, 600).map(function (y) { var z = copy(y, depth + 1); return z === undefined ? null : z; });
                                     var target = {};
                                     Object.keys(x).slice(0, 300).forEach(function (key) { target[key] = copy(x[key], depth + 1); });
                                     return target;
                                   };
                                   var look = function (name, x, depth) {
                                     if (!isPlain(x) || seen.has(x) || result.props.length >= 16) return;
                                     seen.add(x);
                                     if (names.indexOf(name) >= 0 || names.some(function (key) { return isPlain(x[key]); })) {
                                       var found = {};
                                       found[name] = copy(x, 0);
                                       result.props.push(found);
                                       return;
                                     }
                                     if (depth < 4) Object.keys(x).slice(0, 60).forEach(function (key) { if (key !== 'children') look(key, x[key], depth + 1); });
                                   };
                                   ['passive tree', 'equipment', 'skill gems'].forEach(function (title) {
                                     var section = findSection(title);
                                     var element = section && [section].concat(Array.prototype.slice.call(section.querySelectorAll('*'), 0, 400)).reverse();
                                     (element || []).forEach(function (e) {
                                       var key = Object.keys(e).find(function (x) { return x.indexOf('__reactFiber$') === 0; });
                                       var fiber = key && e[key];
                                       for (var level = 0; fiber && level < (e === section ? 30 : 4); level++, fiber = fiber.return) {
                                         if (seen.has(fiber)) break;
                                         seen.add(fiber);
                                         look('data', fiber.memoizedProps, 0);
                                         var isTree = title === 'passive tree' && level < 12;
                                         if (isTree) readLists('props', fiber.memoizedProps, 0, seenInLists);
                                         var hook = fiber.memoizedState;
                                         for (var i = 0; hook && typeof hook === 'object' && 'next' in hook && i < 30; i++, hook = hook.next) {
                                           look('data', hook.memoizedState, 1);
                                           if (isTree) readLists('state', hook.memoizedState, 1, seenInLists);
                                         }
                                       }
                                     });
                                   });
                                 };

                                 readText();

                                 // Nothing to wait for yet when the page is still loading.
                                 if (heading && result.character.gems.length) {
                                   await attempt('items', readItems);
                                   await attempt('tree', wakeTree);
                                   await attempt('props', readProps);

                                   // More of the names are there once the page is awake.
                                   await attempt('text', readText);
                                   scrollTo(0, 0);
                                 }

                                 result.state = window.__PRELOADED_STATE__ || null;
                                 return JSON.stringify(result);
                               })()
                               """;
}
