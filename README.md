# Nana's Performance

Optional performance improvements for RimWorld 1.7 and its mods.

## How to use

1. Install **Harmony**, **IrisMenus**, and **Nana's Performance**. If installing manually, place the `nanas_performance` folder in RimWorld's `Mods` directory.
2. Enable Harmony and IrisMenus before Nana's Performance in the mod list. You only need the target mods you already play with.
3. Open **Nana's Performance** from RimWorld's **Mod Settings** and enable the options you want. Close the settings window to save, then restart RimWorld.

All options are off by default. Core game options are shown alongside options for loaded mods and their required companions. If an option cannot be applied to your installed version, the target mod runs as usual.

## What it optimizes

| Mod | Optimization |
| --- | --- |
| Core game | Speeds up drawing and hauling checks for crowded storage, finding stacks to merge, and looking up objects in large map lists. There is also an option to display just one stack per crowded shelf tile. |
| Outerrealm Tech | Spreads bursts of unique-item returns to their home vaults over several ticks. |
| Wolfein Race | Reduces the work needed to update facial expressions on corpses. |
| Milira Race | Speeds up wing checks for flight. |
| Milira Imperium | Reduces the overhead of Blood shield checks when unshielded characters take damage. |
| Kiiro Ear and Tail Animation+ | Reduces the cost of drawing ear and tail animations. |
| Kiiro Schizonepeta Gum | Reduces the overhead of checking whether an injured animal should look for chewing gum. |
| Humanoid Alien Races | Reduces the cost of drawing, showing, and updating race-specific features, and of checking racial food restrictions. |
| Facial Animation | Reduces the cost of drawing expressions, checking which thoughts trigger them, and preparing facial animations. |
| Ancot Library | Reduces the work of rebuilding race-specific graphics with Humanoid Alien Races. |
| Toddlers Addon | Skips carried-sleep checks when no one is being held. Requires RimTalk - Expand Toddlers (Continue). |


The storage improvements originated in **Save Your Storage and Tick Every Minute (S.Y.S.T.E.M.)**. Enable only one of the two mods. If both are forced to load, S.Y.S.T.E.M. keeps control of the overlapping optimizations. To use the Nana's Performance options instead, disable S.Y.S.T.E.M., restart the game, and enable the options you want. Core storage optimizations and the Outerrealm option are separately configurable.


**Show one stack in crowded storage** is a separate display option. Supported shelf tiles at the configured threshold show one representative stack. The map no longer shows every item on those tiles, but map search and available contents lists still let you find specific items. Storage and hauling work as usual.
