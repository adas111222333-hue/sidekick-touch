# Notices of the build helper

`Sidekick.Builds` holds data that comes from other projects. How it is made is described in [.touch/build-data](../../.touch/build-data/README.md).

## Path of Building for PoE 2

Gems, passives, items and areas in `Resources` are made from the data of [Path of Building for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2). The addresses for shared builds (pobb.in and others) are the ones it uses too.

The packaged app also holds its calculations, unchanged, in the folder `engine`. They work out the real damage and toughness numbers. Which version it is says [scripts/engine-version](../../scripts/engine-version), and its license with all notices is packaged next to it.

> Copyright (c) 2016 David Gowor

## LuaJIT

Runs these calculations. It is built from [LuaJIT](https://github.com/LuaJIT/LuaJIT), its license is packaged as `engine/LUAJIT-LICENSE`.

> Copyright (C) 2005-2026 Mike Pall

## RePoE for PoE 2

Names of runes, a few gems, and the names of classes and item classes in other languages are from [repoe-fork/poe2](https://github.com/repoe-fork/poe2). Its license file names no copyright holder.

## Pictures

The passive tree in `Sidekick.Common.Ui/wwwroot/images/passive-tree` is made from the tree files of Path of Building. Pictures of items and gems are not in this repository, the app loads them from [repoe-fork.github.io/poe2](https://repoe-fork.github.io/poe2/) when it shows them. All of these pictures belong to Grinding Gear Games, the license below doesn't cover them.

## MIT license

All of them are under this license:

> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Emoji

[Twemoji](https://github.com/twitter/twemoji) by Twitter and others (graphics licensed under [CC-BY 4.0](https://creativecommons.org/licenses/by/4.0/)), as the font [twemoji-colr](https://github.com/mozilla/twemoji-colr) by Mozilla in the version of [twemoji-colr-font](https://www.npmjs.com/package/twemoji-colr-font). Its license is next to the font in `src/Sidekick.Avalonia/EmojiFont`.

## Thanks

How Mobalytics pages and `.build` files are made up was learned from [guide2pob](https://github.com/maxrenke/guide2pob), [Poe2-Build-Overlay](https://github.com/AlexOnGidhup/Poe2-Build-Overlay) and [poe2-build-overlay](https://github.com/Inlandhysteria/poe2-build-overlay). No code of them is used.

The names, numbers, texts and pictures of the game belong to Grinding Gear Games. This project is not affiliated with or endorsed by Grinding Gear Games, Mobalytics or the projects above.
