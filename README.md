# Sidekick Touch

[Sidekick](https://github.com/Sidekick-Poe/Sidekick), the price checker for Path of Exile 1 and 2, with a button for touchscreens. Made for the Legion Go on Bazzite, and it should work on other Linux handhelds with KDE.

**[Download the latest version](../../releases/latest)** (`SidekickTouch-linux-x64.AppImage`)

## How to use it

1. In **Desktop Mode**, make the file executable (right click > Properties > Permissions) and open it.
2. Pick your league, then start Path of Exile 2 from Steam. The purple button shows up while the game is open.
3. Tap the button, then tap an item. Or slide from the button to the item in one go: a frame shows what you aim at, the game shows the item, and letting go checks it.
4. Tap next to the prices, or on the red button, to close them. The purple button below it goes straight to the next item.

**Hold** the button until its ring turns orange, then drag it to move it, or let go for its settings (size, visibility, keyboard).

### Keyboard

- Tap a number, like the minimum of a stat, and a number pad opens next to it. Other text fields open a full keyboard with a number row.
- The small button below the purple one opens the keyboard at any time. It types in the game too, like in the stash search.
- Drag the bar at its top to move it. Tap Shift or Ctrl once for the next key, or Shift twice to lock it.

## Good to know

- It works in Desktop Mode. Gaming Mode shows overlays in a different way, so the button won't appear there.
- On KDE Plasma 6, taps on the buttons, the keyboard and the item never reach the game, also while it locks the mouse to itself. Nothing gets picked up or dropped by accident.
- If you play with a controller, tapping the button moves the mouse, which switches the game to mouse controls. Pick the item after the screen has changed. Touch the controller to switch back.
- It works on items in your inventory, your stash and in shops. The game doesn't let apps read items on the ground.
- It keeps its own settings, but copies those of the original Sidekick on the first start. Don't run both at the same time.
- Sidekick Touch updates itself from this page. Once a day it also picks up new versions of the original Sidekick.

## Build it yourself

`./build.sh` makes `dist/SidekickTouch.AppImage`. It only needs Podman or Docker.

## Credits

All the price checking is the work of the [Sidekick team](https://github.com/Sidekick-Poe/Sidekick). Problems with the touch button belong here, not with them. MIT license, like the original.
