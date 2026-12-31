# SimpleClickIt

ExileCore2 plugin for Path of Exile 2. It clicks things for you: items, chests, strongboxes, shrines, essences, doors and more. You decide what gets clicked and in which order.

It is a rework of [ClickIt](https://github.com/Barragek0/ClickIt) by Barragek0, for PoE2 only. It just clicks: there is no pricing, pathfinding or decision making.

## Install

1. Put this repository in `Plugins/Source/SimpleClickIt`:

   ```
   git clone https://github.com/zyeesi/SimpleClickIt.git
   ```

2. Start ExileCore2, which compiles the plugin, and turn on SimpleClickIt in the plugin list.

It starts clicking by itself as soon as you enable the plugin.

## Clicking

SimpleClickIt is made for WASD movement. You move, and it clicks what comes within range of your character, without a hotkey.

There are two ranges under Controls:

| Range | Default | What it is for |
|---|---|---|
| **Click Range** | 24 | picking up, opening and using things |
| **Currency Range** | 72 | the currency buttons on labels, which the game lets you use from further away |

The game ignores most clicks from further away than that. A mechanic can have its own click range: press **Edit** on it and tick **Own Click Range**.

| Key | What it does |
|---|---|
| `F3` | Turns clicking off and on |
| `Left Alt` | Pauses while held |

### What stops it

Nothing is clicked in towns and hideouts, while the game is paused, while the chat is open, or while the game is not in front. **Stop While a Panel Is Open** adds every other panel, and is on by default.

It also pauses:

- while you are dead, during the grace period after entering an area, while sprinting, during a ritual, and while a locked chest is on screen
- while you hold the left or right mouse button (optional, off by default)
- while you use a skill, which includes dodge rolling (optional)
- when enough normal, magic, rare or unique monsters are nearby. By default, only a unique one counts.
- when your life, energy shield or mana is below a limit you set. By default, that is 40% for life and energy shield, and off for mana.

An entry can ignore the last two: press **Edit** on its mechanic and tick **Bypass Monsters Nearby** or **Bypass Life, ES and Mana** under How to click.

A status on screen shows whether it is running or why it is paused. Under Controls you can hide it or move it.

### Currency buttons

Some essences, strongboxes and chests have buttons on their label that use up currency, such as a Scroll of Wisdom or an Exalted Orb. A click to open something stays away from them, also for mechanics that you add yourself.

> **Note:** The buttons only show when **Currency Quick UI** is on in the game, under Options > UI. SimpleClickIt cannot tell whether it is, and assumes that it is on. With it off, things are opened without using any currency.

To use them, press **Edit** on a mechanic and tick what you want under **Currency to use first** for each entry. The order is always Scroll of Wisdom, Orb of Alchemy, Exalted Orbs until it is full, and then a Vaal Orb. It is opened once none of the ticked ones can be used any more. By default, Orb of Alchemy is ticked for the Cartographer and Researcher's strongboxes, and the two orbs for essences, see [Essences](#essences).

**Leave Alone Without the Currency** decides what happens while you have none of a ticked currency that is needed. It is off by default. For example, with only Orb of Alchemy ticked for a strongbox:

| Strongbox | Off | On |
|---|---|---|
| Normal, and you have an Orb of Alchemy | uses the orb, then opens it | uses the orb, then opens it |
| Normal, and you have none | opened right away | left alone, with a warning |
| Magic or Rare, unidentified | opened right away | opened right away |
| Rare | opened right away | opened right away |

For essences this only applies while the EssenceHelper bridge is off. See [Essences](#essences).

## Mechanics

Everything that can be clicked belongs to a mechanic, such as Items, Strongboxes or Doors. The Mechanics tab lists them in two columns, **Click** and **Don't Click**. The arrows move a whole mechanic, a section or a single entry from one to the other.

### Adding your own

1. Press **Add Mechanic**, or **Edit** on an existing one.
2. Stand near the thing you want to click and open **Add from what is on screen**. Press **Add** next to it.
3. Change the entry if it should match more or less than that.

Everything you fill in for an entry has to match. The main conditions are:

- **Paths:** metadata paths, one per line. One matching line is enough.
- **Item Filter:** an [ItemFilterLibrary](https://github.com/exApiTools/ItemFilter) query, or the name of an `.ifl` file in the filters folder.
- **Rarity**, and under **More conditions** the entity type, component, label text, in-game name and area level.

Under **How to click**, **Wait for Interaction to Finish** only clicks an entry once your character is done with the last thing, and clicks nothing else until your character is done with this one. It is on for levers. Currency buttons always wait like this.

A path line can be any part of the path, and upper or lower case does not matter:

| Write | Meaning |
|---|---|
| `Chests & Abyss` | contains both |
| `!Final` | does not contain it |
| `^Metadata/Chests` | starts with it |
| `Strongbox$` | ends with it |

For example, `Chests & Abyss & !Final` matches paths that contain both `Chests` and `Abyss`, but not `Final`. A line needs at least one part without `!`.

### Profiles

Under **Profiles** you can save all your mechanics under a name, load them again, and share them as JSON through the clipboard. Loading a profile keeps what you had before as "Before last load".

## Priority

The Priority tab sets what is clicked first. Everything within range goes by this list, and within one mechanic the closest comes first.

## Essences

**[EssenceHelper](https://github.com/zyeesi/EssenceHelper)** can decide which orbs are worth using on an essence. Under **Essences** in the Mechanics tab, **Use EssenceHelper Bridge** sets whether SimpleClickIt follows its advice. It is on by default. The currency that you tick under **Edit** means something else then:

| Bridge | Ticked currency |
|---|---|
| **On** | is used when EssenceHelper says so. The monster is released once EssenceHelper says that no orb is worth using. |
| **Off** | is always used first, on every essence. Then the monster is released. |

> **Warning:** Exalted Orb and Vaal Orb are both ticked by default. Untick what you do not want to use on every essence before you turn the bridge off.

With the bridge on, an essence is left to you when EssenceHelper wants to use an orb that is not ticked, or that you do not have. Everything else under **Edit** works the same either way.

The bridge needs EssenceHelper to be enabled and running. Without it, essences are left alone and a warning is shown, until EssenceHelper is back or you turn the bridge off. Both plugins have to be up to date: this version works with version 2 of EssenceHelper's bridge.

## Files

Settings are saved in the `config` folder of ExileCore2:

- `config/global/SimpleClickIt_settings.json`: everything except the mechanics
- `config/SimpleClickIt/mechanics`: one JSON file for each mechanic
- `config/SimpleClickIt/profiles`: saved profiles
- `config/SimpleClickIt/filters`: your `.ifl` files
- `config/SimpleClickIt/logs`: reach logs

`Numpad 3` starts and stops a reach log. You can change the key under Controls. It writes down how far away things are when they are clicked, and is only there for work on the plugin.

If there is no `mechanics` folder, it is created with the defaults.

## Building

You only need this to work on the plugin. It takes the .NET 10 SDK, and the `exileCore2Package` environment variable has to point to your ExileCore2 folder.

```
dotnet build SimpleClickIt.csproj -c Release
dotnet test Tests/SimpleClickIt.Tests.csproj
```

A Release build goes to `Plugins/Compiled/SimpleClickIt`. ExileCore2 uses that instead of the source while it exists, so build again after each change, or delete that folder.
