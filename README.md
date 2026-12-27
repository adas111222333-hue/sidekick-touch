# Sidekick Touch

[Sidekick](https://github.com/Sidekick-Poe/Sidekick), the price checker for Path of Exile 1 and 2, with a button for touchscreens and a helper that follows your PoE 2 build. Made for the Legion Go on Bazzite, and it should work on other Linux handhelds with KDE.

**[Download the latest version](../../releases/latest)** (`SidekickTouch-linux-x64.AppImage`)

## How to use it

1. In **Desktop Mode**, make the file executable (right click > Properties > Permissions) and open it.
2. Pick your league, then start Path of Exile 2 from Steam. The purple button shows up while the game is open.
3. Tap the button, then tap an item. Or slide from the button to the item in one go: a frame shows what you aim at, the game shows the item, and letting go checks it.
4. Tap next to the prices, or on the red button, to close them. The purple button below it goes straight to the next item.

**Hold** the button until its ring turns orange, then drag it to move it, or let go for its settings (size, visibility, keyboard).

### With a mouse

Without a touchscreen there are no buttons on the screen. Point at an item and press **Ctrl+D**, then close the window with its X, with Space, or with a click next to it. The small build panel stays; the tick in Settings > Touch for it takes it away. The same page has **Show the buttons while playing** if you want the buttons anyway, or never.

### Prices

- The price of a rare or magic item shows up by itself: the app picks the stats that make it valuable and looks for items like it, and asks for less when there are none. Change the stats on the left and tap **Search** to look closer, or tap **Price it** to go back. You can turn this off in Settings > Touch.
- **Tiers**: the line below the price says how many prefixes and suffixes an item has, how well they rolled and whether there is room for more. Tap it to see the tier of each mod and what it could have been.
- **Craft** next to the prices says what runes or orbs would do for the item, what a good mod costs on average, and if buying a finished one is cheaper. The game keeps the real odds secret, so they are rough.
- **Waystones** say if they are safe to run. Tap the mods your build can't handle, and every waystone with one of them is marked from then on.
- **Checked lately** at the bottom has your last 30 price checks.
- Every price is also shown in the other orbs: divine, chaos and exalted. In the Shop, **Prices in ...** at the bottom picks the one that comes first.
- **Sign in for more searches** at the bottom (also in the Shop) opens the trade site in the app. The trade site usually allows more and bigger searches then. Next to it is how many searches are left now; the count goes up again by itself. You don't need it: prices and upgrades work without it. When the security check of the site doesn't accept the browser in the app, it offers to use your own browser instead. The sign-in stays on your device.

### Keyboard

- Tap a number, like the minimum of a stat, and a number pad opens next to it. Other text fields open a full keyboard with a number row.
- The small button below the purple one opens the keyboard at any time. It types in the game too, like in the stash search. **Paste** puts in what you copied last.
- Drag the bar at its top to move it. Tap Shift or Ctrl once for the next key, or Shift twice to lock it.

### Tools

- **Search** writes the text for the search box of the stash and of vendors, which nobody wants to type with a finger. Tap what you look for, like boots with movement speed, waystones without the mods that kill you, or tablets with more loot. **Search in the game** puts it into the box that is open. Save your own searches, or start with a ready-made one. It works with the game in English.
- **Chat** has buttons for commands like your hideout, and the last players who wrote to you: invite them, trade, or say thanks. One tap sends one message.
- **Notes** is a page to write on. The time and the battery are at the top, since the game covers the taskbar.
- Do you use them a lot? Settings > Touchscreen has a small button for them.

### Follow a build (PoE 2)

1. Tap the small build button below the purple one, or **Build** in the menu.
2. **Find a build on Mobalytics** opens the site in the app. Open a build and tap **Follow this build**. You can also copy a link in any browser and open the Build page, paste a link or a Path of Building code (pobb.in works too), or open a downloaded `.build` file.
3. Play. A small panel in the game shows what to do next. Tick things off, drag it by its top, or tap the top to fold it.

What it knows:

- **Your level and area**, from the log file the game writes. The stage of the build changes with it, or pick one yourself.
- **Gems**: what to cut next, which supports go in, and which weapon set each skill belongs to. They look like in the game: full sockets are what you have, blue ones are missing. The check ticks a whole row, and tapping a gem says what it does.
- **Spirit**: what your build reserves, and when the next spirit reward comes.
- **Passives**: the whole tree as it looks in the game. Pinch to zoom, drag to move, tap a passive to see what it does, or tap one in the list to fly to it. It shows the next points in order, what you have, weapon set points and refunds. The magnifying glass finds passives by name or stat.
- **Gear** for both weapon sets, with the stats to look for. Price checks also say if an item is good for your build and better than what you wear.
- **Upgrades**: tap **Find better** next to a slot in the Gear tab and pick what you want to spend. It looks on the trade site for the stats your build wants there and compares every item with yours, best for the price first. Under **Customize** you choose what counts: skip a stat, nice to have, or a must with the least you want. Search for any stat of the trade site there, like "+2 melee skills". It also has filters for corrupted items, sockets and the item level, and when the guide wants a unique you can look for a rare one instead. Each item shows everything that is on it, the level it needs, what its passives do, and your resistances with it. Resistances only count up to 75%, and losing one you need costs points. **Buy** opens the item in your own browser and brings it to the front.
- **Real numbers**: how much damage and toughness you gain or lose with an item, in the price check, on the pages with offers and in the Upgrade plan. They come from the calculations of Path of Building, with your own character. Load or update your character once for it (Build > Builds). Conditions like being on low life are off, so compare the numbers with each other and not with the game.
- **What your build needs**: upgrades only show what keeps the build working. That is the kind of weapon for your skills and passives, for each hand of both weapon sets, the stat or skill that comes with the base of the guide ("Extracts an additional Impale on Hit"), armour, evasion or energy shield, and the spirit your persistent skills use. Untick one of them on the page to do without it.
- **The author's words**: everything the guide says about a slot, a gem or a notable is right there, under "... says". **Read** in the list of builds opens the whole text.
- **Stages**: tap the name of the stage at the top for a list of all of them, with how much of each you have. Luxury stages like 💀Overkill only show up when you pick them. **Compare** shows what another stage needs that you don't have yet.
- **Guide** has the author's texts, links and loot filters. Search texts for vendors go into the game with one tap.
- **Weapon sets**: the Tree tab shows passives that are in the wrong weapon set, and whether the right weapons are in each set. The Gems tab lists which skill belongs to which set. The game doesn't show apps how skills are bound, so you tick those yourself.
- The build pages open where you left them, also the same part of the passive tree.
- When a page crashes or stops answering, Sidekick says so and helps you out of it. **Settings → Reset** removes your builds, or resets the whole app. The old files stay in a backup folder. The build page no longer crashes on emoji in the name of a stage, like 💀Overkill: Sidekick brings its own emoji font. A page whose browser froze is restarted within seconds, and **Save a report** puts the logs and builds into one file.
- **Crash log**: what went wrong is written down, also when Sidekick was gone at once. **Help → Logs** lists the crashes, and **Copy Logs** takes them along for a bug report.
- The floating buttons stay where you put them, and the windows of Sidekick open next to them.
- A minimized game stays away when another window opens, like an on-screen keyboard.
- Mobalytics opens in your own browser. Save the page there, and Sidekick picks the build up from your downloads.
- **Campaign rewards** that are permanent. Those of finished acts count as done until you say that you skipped one.
- Tap any step to jump to its passive, gem or slot. Ticked the wrong one? **Undo** stays there for a few seconds.
- It also puts the build into the game's own Build Planner, so the game marks your passives and gems.

**Load your character**: tap **Load my character** in the Builds tab. It opens [poe.ninja](https://poe.ninja/account) in your normal browser. Type in your account name once (or copy a link to your page there), then **Update my character** goes straight to your character. Tap the update button there if it shows old gear, because poe.ninja doesn't let apps do that for you.

1. Only the first time: tap **Connect** and log in to Path of Exile like you always do. Your profile there is public at first, you can change that in its settings.
2. Open your character and tap the copy button at **Import code for Path of Building**.

The app notices the code by itself and shows up again with your gear, gems and passives. Do the same to update it later. Other ways: a page of your character on Mobalytics (its security check often doesn't accept browsers inside of apps), the Path of Building code of your character from anywhere else, or **Read my gear** and a tap on each item you wear.

### Shop (PoE 2)

**Shop** in the menu helps you to spend your currency well:

- **My build** lists everything your build wants that can be bought, the most important first: gear, lineage gems, jewels, runes, flasks, charms and gems to cut. Each has a price, and at the top is what is still missing. What you wear is left out, tick the rest when you have it. Tap the name of the stage to shop for another one, like the expensive last one, and to see what each of them still costs. The build you follow stays as it is.
- **Upgrade**: type in what you have. It looks at your weakest slots one by one and shows what helps the most for that money, and what to buy together. When the unique of the guide costs too much, it looks for a rare one instead. That takes a few minutes, because the trade site only allows a few searches at a time. Stop it whenever you like, what was found stays.
- **Sell**: go through your stash item by item, with taps or with Ctrl+D. Then you get one list with what everything is worth, the best first, and what is probably junk. Currency, gems and uniques have their price at once, rare items with good mods need a search each.
- **Prices**: what any currency, unique, gem, rune or essence is worth, and whether it goes up or down. Search by name or look through a kind.
- **Currency** converts between currencies and says which of two prices is cheaper.
- **Saved**: tap the bookmark on an offer, a search or a price. One tap checks later if it is still there, and if it costs less.

Usual prices are estimates of [poe.ninja](https://poe.ninja/poe2/economy) and at most two hours old when there is a connection. Rare items have no usual price, so those need a search. It never buys anything by itself.

### Get out of the game

The small button with the two arrows minimizes the game. On the desktop, the purple button brings it back. The game keeps running, so pause it or go to town first.

## Good to know

- It works in Desktop Mode. Gaming Mode shows overlays in a different way, so the button won't appear there.
- On KDE Plasma 6, taps on the buttons, the keyboard, the pages of the app and the item never reach the game, also while it locks the mouse to itself. Nothing gets picked up or dropped by accident.
- If you play with a controller, tapping the button moves the mouse, which switches the game to mouse controls. Pick the item after the screen has changed. Touch the controller to switch back.
- It works on items in your inventory, your stash and in shops. The game doesn't let apps read items on the ground.
- It keeps its own settings, but copies those of the original Sidekick on the first start. Don't run both at the same time.
- Sidekick Touch updates itself from this page. Once a day it also picks up new versions of the original Sidekick.

## Build it yourself

`./build.sh` makes `dist/SidekickTouch.AppImage`. It only needs Podman or Docker.

## Credits

All the price checking is the work of the [Sidekick team](https://github.com/Sidekick-Poe/Sidekick). Problems with the touch button or the build helper belong here, not with them. MIT license, like the original.

The real damage numbers are calculated by [Path of Building for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2), which is part of the app. Thank you!

The build helper uses gem, passive and item data of [Path of Building for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2) and others, see [NOTICE.md](src/Sidekick.Builds/NOTICE.md). Pictures of items and gems are the game's own. They are loaded from [repoe-fork](https://repoe-fork.github.io/poe2/) the first time they are shown and kept after that. Builds belong to their authors, the app only reads the one page you open. Not affiliated with Grinding Gear Games or Mobalytics.
