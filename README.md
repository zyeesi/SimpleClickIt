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

The Controls tab is a flow chart of everything below. Each setting is in the step that it changes.

SimpleClickIt is made for WASD movement. You move, and it clicks what comes within range of your character, without a hotkey.

There are two ranges under Controls, both measured from your character:

| Range | Default | What it is for |
|---|---|---|
| **Interact Range** | 24 | picking up, opening and using things |
| **Currency Button Range** | 72 | the currency buttons on labels, which the game lets you use from further away |

The game ignores most clicks from further away than that. A mechanic can have its own range: press **Edit** on it and tick **Own Interact Range**.

During a ritual, only what is inside of its circle is clicked, which is within 92 of the altar. Labels outside of it still show, but the game doesn't let you click them until the ritual is over.

### Only near your mouse

Turn on **Click Near Mouse** to choose with your mouse what gets clicked. A label or object is then only clicked once it is near your mouse as well as within range of your character. It is off by default.

| Setting | Default | What it does |
|---|---|---|
| **Mouse Radius** | 15 | how far from your mouse it can be, in the same units as the ranges above |
| **Show Preview** | off | draws the radius around your mouse |

**Click the Closest Part of a Label** is something else: it only sets where a label is clicked. The mouse goes to the part that is closest to it, instead of travelling across the whole label. It is on by default.

### Putting the mouse back

After a click, the mouse goes back to where you had it, plus what you moved it in the meantime. With several things to click, **Go Straight to the Next Target** takes it from one to the next and only puts it back after the last one. Turn that off to have it put back after each click. Both are on by default.

**Stay After a Click** (20 ms) is how long the mouse stays on what it clicked before it goes anywhere, so that the game notices the click.

While your character is busy with one thing, the game remembers one more click, and another one would replace it. So in a pile of items, the mouse already goes to the next one, but only clicks it once your character starts on the one before it.

### Smooth mouse movement

With **Smooth Mouse Movement** on, the mouse glides to what it clicks and back, and adds what you move it in the meantime. It is on by default. When off, the mouse jumps there and back, which keeps it away from where you aim for a little less time.

| Setting | Default | What it does |
|---|---|---|
| **Move Time** | 40 ms | how long the way to a far target takes. Short ways take down to half of it. |
| **Smooth Mouse Return Time** | 40 ms | the same for the way back. It is next to **Put the Mouse Back**. |
| **Curve** | 6% | how much the way can bend to the side |
| **Overshoot** | 0% | how far it goes past the target before it comes back to it |

Either way, the mouse stays on what it is about to click, also while you run.

### Keys

| Key | What it does |
|---|---|
| `F3` | Turns clicking off and on |
| `Left Alt` | Pauses while held |

### What stops it

Nothing is clicked while you are dead, in towns and hideouts, while the game is paused, loading or not in front, or while the chat or the game's options are open.

Step 2 under Controls lists everything else that can pause it, in two columns. The arrows move something from one to the other.

| Pause | Default | When |
|---|---|---|
| **Panel Open** | pauses | any other panel or dialog is open |
| **Mouse Outside the Game** | pauses | your mouse is not in the game window |
| **Left Mouse Button Held**, **Right Mouse Button Held** | doesn't pause | you hold that button |
| **Using a Skill** | pauses | you use any skill, which includes dodge rolling |
| **Sprinting** | pauses | you sprint |
| **Grace Period** | pauses | after you enter an area, until you do something |
| **Locked Chest on Screen** | pauses | a chest that needs a key is on screen. This pauses everything instead of only skipping that chest. It comes from the previous plugin, and I'm too lazy to fix it for now. |
| **Monsters Nearby** | pauses | enough normal, magic, rare or unique monsters are close. By default, only a unique one counts. |
| **Low Life, ES or Mana** | pauses | one of them is below a limit you set. By default, that is 40% for life and energy shield, and off for mana. |

Click one of the last two to change its limits. An entry can ignore them: press **Edit** on its mechanic and tick **Bypass Monsters Nearby** or **Bypass Life, ES and Mana** under How to click.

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

The Priority tab sets what is clicked first. Everything that can be clicked at that moment goes by this list, and within one mechanic the closest comes first.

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
- `config/SimpleClickIt/logs`: logs of every click

`Numpad 3` starts and stops logging, such as for one map. You can change the key under Controls. It writes down every click: what was clicked and from how far away, what your character did then, and whether it worked. It is only there to find out why something isn't clicked well.

If there is no `mechanics` folder, it is created with the defaults.

## Building

You only need this to work on the plugin. It takes the .NET 10 SDK, and the `exileCore2Package` environment variable has to point to your ExileCore2 folder.

```
dotnet build SimpleClickIt.csproj -c Release
dotnet test Tests/SimpleClickIt.Tests.csproj
```

A Release build goes to `Plugins/Compiled/SimpleClickIt`. ExileCore2 uses that instead of the source while it exists, so build again after each change, or delete that folder.
