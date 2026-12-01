# MonsterCompendium

Open the bestiary from the claw-marked book in the inventory toolbar.

The bestiary lists creatures your character has seen, including sightings saved by earlier versions of the mod. Search those creatures by their in-game name. The preset menu filters by biomes you have seen creatures in, factions you have identified, or proven taming ability. Select a creature to see the observations recorded for it.

- See a creature to record its level, current biome and faction. The biome records the sighting, including creatures that wandered or were moved there.
- See a creature launch an attack to learn that move. The book checks that the creature is in view and clear of obstacles. Observed moves show their damage types in parentheses when the game data identifies them.
- Hit a creature to record its response to each damage type applied by that hit. The book identifies weak-spot hits separately.
- See a tamed creature or look at one with taming progress to learn that it can be tamed.

New observations are highlighted on the page. A line counts as read when it is fully in view. Its highlight lasts for the current visit to the page, and the creature stays marked in the list while any of its observations are still unread. Valheim saves the journal with the character.

## Screenshots

![Greydwarf selected in the bestiary with the Black Forest filter active and its observed levels, biomes, faction, attacks, and damage responses visible](https://raw.githubusercontent.com/romaindurand/MonsterCompendium/main/docs/screenshots/greydwarf-entry.png)

*Greydwarf entry with the Black Forest filter active.*

![Open filter menu with All sighted creatures, Biomes, Factions, and Tameable options below the name search](https://raw.githubusercontent.com/romaindurand/MonsterCompendium/main/docs/screenshots/creature-filters.png)

*Creature search and filter menu.*

![Claw-marked MonsterCompendium book at the right end of the Valheim inventory toolbar](https://raw.githubusercontent.com/romaindurand/MonsterCompendium/main/docs/screenshots/inventory-toolbar.png)

*The claw-marked book opens the bestiary.*

## Compatibility

MonsterCompendium works on its own. With [CraftingBook](https://thunderstore.io/c/valheim/p/romaindurand/CraftingBook/) 1.2.1 or later and MonsterCompendium 1.2.0 or later in the same profile, click the CraftingBook inventory icon and select the **Monster Compendium** tab.

## Installation

Install BepInExPack Valheim and add the archive through your mod manager, or place the DLL under the active profile's `BepInEx/plugins/MonsterCompendium/` directory. Restart Valheim after installing the DLL.

Each player who wants a journal needs the mod on their client. When another peer owns a creature, its owner needs the mod to report the resolved damage responses. For full coverage in multiplayer, install it on the host or dedicated server and on each player client.

The interface supports French and English. Creature and biome names follow the game's language.

## Publishing

Run `make publish` with `tcli` installed and your Thunderstore service account token set as `TCLI_AUTH_TOKEN`. The command builds, verifies, and uploads the ZIP using the destinations in `thunderstore.toml`. [Thunderstore CLI authentication](https://github.com/thunderstore-io/thunderstore-cli/wiki#authentication)
