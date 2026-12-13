# Pack What Sells

**Shows what a settlement buys, and for how much, while you're still packing the caravan.**

Choose your route in the form caravan window like you normally would. If it ends at a settlement you can trade with, the item list shows what they'd pay for each thing and greys out whatever they don't want.

![A route is chosen, prices appear, and the total grows as items are packed](docs/media/hero.gif)

## Features

### Only show what they buy
The item list gets long, so there's a checkbox that hides everything the settlement won't take.

![The checkbox hides the grey items](docs/media/filter.gif)

### What your load is worth
The window adds up what you'd get for the items you've packed, and warns you if some of them won't sell. Hover the total to see what each item brings in. If several kinds won't sell, hover the warning to see which. People, animals and travel supplies aren't counted.

![Unsellable items are packed, and hovering lists them and the earnings](docs/media/total.gif)

### The same prices as the trade window
Prices depend on who does the trading, so they're worked out for the best trader you're sending. Hover a price to see what goes into it.

![Price breakdown for components](docs/media/price.jpg)

### Places that won't trade
If the settlement is hostile, or nobody there trades, the window tells you.

![The lines for a hostile settlement and a place with no trader](docs/media/destinations.jpg)

## Compatibility

I've tested it on RimWorld 1.6 and 1.7, and on 1.7 with Hardcore SK and about 490 mods.

It works with [TradeHelper](https://steamcommunity.com/sharedfiles/filedetails/?id=2113372560) and [Caravan Item Selection Enhanced](https://steamcommunity.com/sharedfiles/filedetails/?id=2854310627). With the second one, prices show on all of its item tabs.

You can add or remove it in the middle of a save.

## Needs

[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077).

## Install

It isn't on the Steam Workshop yet. Until it is, see [Developing](docs/DEVELOPING.md) to build it yourself.

[Developing](docs/DEVELOPING.md) · [Changelog](CHANGELOG.md) · [Licence (MIT)](LICENSE)
