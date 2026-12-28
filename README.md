# SimpleClickIt

ExileCore2 plugin for Path of Exile 2. It clicks things for you: items, chests, strongboxes, shrines, essences, doors and more. You decide what gets clicked and in which order.

It is a rework of [ClickIt](https://github.com/Barragek0/ClickIt) by Barragek0, for PoE2 only. It just clicks: there is no pricing, pathfinding or decision making.

## Install

1. Put this repository in `Plugins/Source/SimpleClickIt`:

   ```
   git clone https://github.com/zyeesi/SimpleClickIt.git
   ```

2. Start ExileCore2, which compiles the plugin, and turn on SimpleClickIt in the plugin list.

**Lazy mode is on by default**, so it starts clicking by itself as soon as you enable the plugin. To click with a hotkey instead, turn off Lazy Mode under Controls > Lazy.

## Ways to click

| Mode | What it does | Default key |
|---|---|---|
| Lazy | Clicks by itself until something pauses it. | `F3` pauses and resumes, `Left Alt` pauses while held |
| Hotkey | Clicks while you hold the key, or press once to start and again to stop. Only works while lazy mode is off. | `F1` |

With lazy mode off, **Click What the Mouse Is On** can also click whatever you point at, without a hotkey.

### What stops it

Nothing is clicked in towns and hideouts, while the game is paused, while the chat is open, or while the game is not in front. **Stop While a Panel Is Open** adds every other panel, and is on by default.

Lazy mode also pauses:

- while you are dead, during the grace period after entering an area, while sprinting or dodge rolling, during a ritual, and while a locked chest is on screen
- while you hold the left or right mouse button (optional)
- while you use a skill (optional)
- when enough normal, magic, rare or unique monsters are nearby
- when your life, energy shield or mana is below a limit you set (off by default)

While lazy mode is on, the top of the screen shows whether it is running or why it is paused.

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

The Priority tab sets what is clicked first. Each place down the list counts as extra distance from your character, so something close by can still come before something higher up but far away. **Priority Distance Penalty** sets how much. **Ignore Distance** puts a mechanic ahead of everything below it.

## Essences

By default, essences are simply opened. With **[EssenceHelper](https://github.com/zyeesi/EssenceHelper)** installed, you can turn on the EssenceHelper bridge in the Mechanics tab. SimpleClickIt then follows its advice, and you choose which of it in the Click and Don't Click columns:

| | When EssenceHelper says so |
|---|---|
| **Exalt Monolith** | Uses an Exalted Orb |
| **Vaal Monolith** | Uses a Vaal Orb |
| **Release Monster** | Releases the monster |

An essence whose next step is in Don't Click is left to you. These three replace what is listed under Essences while the bridge is on, and that comes back unchanged when it is off.

The bridge needs EssenceHelper to be enabled and running, and turns itself off after 3 seconds without it. Both plugins have to be up to date: this version works with version 2 of EssenceHelper's bridge.

## Files

Settings are saved in the `config` folder of ExileCore2:

- `config/global/SimpleClickIt_settings.json`: everything except the mechanics
- `config/SimpleClickIt/mechanics`: one JSON file for each mechanic
- `config/SimpleClickIt/profiles`: saved profiles
- `config/SimpleClickIt/filters`: your `.ifl` files

If there is no `mechanics` folder, it is created with the defaults.

## Building

You only need this to work on the plugin. It takes the .NET 10 SDK, and the `exileCore2Package` environment variable has to point to your ExileCore2 folder.

```
dotnet build SimpleClickIt.csproj -c Release
dotnet test Tests/SimpleClickIt.Tests.csproj
```

A Release build goes to `Plugins/Compiled/SimpleClickIt`. ExileCore2 uses that instead of the source while it exists, so build again after each change, or delete that folder.
