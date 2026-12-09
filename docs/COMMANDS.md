# Test commands

Hidden commands for testing the gamification and the shop. To run one, add it as a to-do (Today or Todo), then check it. The to-do goes away and the command runs. It gives no XP.

Case, extra spaces and a final `.`, `!` or `?` don't matter.

| Type this | What it does |
| --- | --- |
| `give me credit` · `give me money` · `show me the money` | +1000 gold. |
| `level up` | Gives the XP missing to reach the next level. Run it again to go up again. |
| `unlock everything` · `unlock all` | You own every item of the shop (color presets, themes, props), for free. Props still need to be turned on in the shop. |
| `new in shop` | Every item of the shop is new again: NEW! on the shop icon, New tags in the shop. Opening the shop clears them. |
| `reset shop` | Takes back everything bought, the extra gold and the extra XP. Goes back to "My colors". |

Gold and XP from these commands are kept apart from what you earn, so `reset shop` removes exactly what they gave.

The commands are in `ShopItems.Match` and `TrackerService.RunCommandAsync` (src/ActivityTracker.Core). Add a new one to this list.
