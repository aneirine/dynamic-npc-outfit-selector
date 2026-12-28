# Changelog

## 1.1.3

A Reset button for each character, and outfits that no longer flip between two picks at random.
Nothing to do when updating: the format of `config.json` hasn't changed, and updating changes or
removes nothing in it. Going back to 1.1.2 is safe and keeps every pick.

**Behaviour change: ties are settled (read this if you edit `config.json` by hand)**
- Two picks for one character that apply at exactly the same time used to be handed to the game
  together, and the game picked one of them at random each day. Now the mod picks one, always the
  same: a named category wins over `Other`, then the key spelled the way the menu writes it, then
  the one first in alphabetical order. The other pick stays in `config.json`, and the SMAPI log
  names it once per session so you can clear the one you don't want.
- This only affects characters with such a tie: two custom categories narrowed the same way (for
  example `Casual` and `Wedding`, or `Casual` and `Other`), or one key typed twice in different
  upper/lower case (`winter` and `Winter`). Ties are the only thing this rule touches.
- If you liked the daily coin flip between two custom categories, that's what changes. Random
  outfits are still planned for a later version.
- Going back to 1.1.2 brings the coin flip back.

**The menu**
- New "Reset <name>" button under each character's name: clears every outfit picked for that one
  character, in every condition, and doesn't touch anyone else. It only takes effect when you press
  Save (the page says so), Cancel undoes it, and it's greyed out when there's nothing to reset.
  Saving makes the same `config.backup.json` as any other save.
- Keys you typed in lower case now show up on the page. `winter::weather_snowing` used to work in
  game but looked unset in the menu, and picking an outfit there added a second key that tied with
  it. Now the menu treats upper and lower case as the same, shows your pick, updates your key (in
  your spelling) when you pick another outfit, and clearing the slot removes every spelling of it.
  A hand-typed `Event: <id>` is the one exception: the game matches its id exactly.

**Outfits that didn't apply**
- Weather and Where now follow the character, as the README always said. The rules checked the
  weather and place where *you* were, so `Summer::Where_Beach` dressed Alex for the beach while you
  stood on it, and not when he did. If you set such picks, you will see them at different times now.
- Custom PNGs for characters added by Content Patcher mods apply from the start, and the SMAPI log
  no longer calls their files unknown.
- "Default" works for Leo, Mister Qi and Old Mariner, whose texture files are named differently.
- A place or weather with spaces in its name now matches.
- Picks also apply when another pack edits the same characters with `Late` priority.
- If `config.json` had a field name typed in another case (`selectedoutfits`), new picks could be
  saved next to it and ignored. They now go into the field you typed.

**Fixes on the menu page**
- Clicking Save, Cancel or Default no longer also ticks an outfit scrolled under the buttons.
- Outfits and buttons react to clicks in split-screen, and each player has their own page. If both
  edit at once, the last Save wins.
- They also keep working after you press Default on a page opened with the hotkey.
- A new hotkey isn't forgotten when you search before saving, or kept when you press Cancel.
- Saving GMCM's keybinds page keeps picks you typed into `config.json` while the game was running.
- The dropdowns start at the current season each time you open the page.
- Krobus and Dwarf previews no longer show a strip of the next animation row.
- An outfit whose pack gave it no id is shown but can't be ticked; it never applied.
- `outfit_dump` and `outfit_categories` accept names with spaces, in any case.

**Small fixes**
- The mod's description no longer says "Beach" for Ginger Island outfits.
- `assets/README.txt` points at xnb.pillow.rocks for turning an old XNB mod into PNGs.
- The README no longer claims that two keys can never tie, and the festival example is spelled
  `Feast of the Winter Star`.

## 1.1.2

Makes `config.json` safe: the mod no longer loses picks when the file is broken, empty or reset.
Nothing to do when updating, your picks carry over. Going back to 1.1.1 or 1.1.0 later is safe
too and keeps the same outfits (but not to 1.0.1, which already misread 1.1.x configs).

**Your settings file**
- Reading `config.json` no longer rewrites it. The mod used to write the file back every time it
  read it (at launch, every day, every time the menu opened), which deleted anything it didn't
  recognise. Now it writes only when you press Save or Default, and fields it doesn't know are
  kept. Comments in the file are still dropped when it saves.
- A `config.json` that can't be read (a typo, or another program holding it open) is never
  replaced. It used to be treated as empty, and the next Save wrote over it, losing every pick.
  Now a red notice at the top of the mod's page says so, Save and Default are refused until the
  file is fixed, and the SMAPI log has the error and the file's path. When a backup exists, the
  notice and the log say how to go back to it.
- New backups next to `config.json`: `config.backup.json` (the file before the mod first saves
  it in a game session) and `config.before-reset.json` (the file before you press Default). A
  backup is only replaced by a file that has something in it (a picked outfit or your own
  hotkey), so pressing Default twice, or a save cut off by a crash, can't wipe the last good copy.
- If `config.json` turns up empty while `config.backup.json` still has picks (for example after a
  crash during a save), the page says so and points at the backup instead of quietly starting
  over.
- `config.json` is still created with the default settings on first launch, as before, and is
  never recreated over a file that exists.
- A read-only `config.json` is now read and applied (1.1.1 started from scratch instead).
  Saving to it fails with a message in the log, and the read-only flag is no longer copied onto
  the backups, where it used to block every later save.
- Setting all picks, or one character's, to `null` by hand no longer crashes the mod. A `null`
  anywhere in the picks counts as nothing picked.

**The menu**
- Cancel really cancels. Outfits ticked and then cancelled could still show up on NPCs after the
  next reload, or be saved by GMCM's keybinds page.
- Searching (Enter or the clear button) keeps outfits you ticked but haven't saved yet.
- Saving on GMCM's keybinds page saves only this mod's hotkey, not unsaved outfit picks.
- Pressing Enter on another mod's GMCM page no longer jumps to this mod's page, which threw away
  the other mod's unsaved changes.
- Picking an outfit for a slot that a hand-typed key already fills updates that key (keeping your
  spelling) instead of adding a second one.
- `outfit_categories` shows what's saved, not ticks you haven't saved yet.

**Old configs**
- Updating an old config now only renames a lone 1.0.1 `Beach` category to `Island`. Every key
  used to be rebuilt from its parts, so hand-typed keys could lose parts (`Weather_Sunny::Spring`
  became `Weather_Sunny`) and a value could be dropped when two keys collided. Hand-typed keys now
  stay in the file as written and apply exactly as in 1.1.1. When two keys set the same slot,
  both are kept, the one 1.1.1 used still applies, and the SMAPI log names the other.
- 1.0.1 picks of your own PNGs with a weather or place in the file name (such as
  `Haley_Winter_Snowing_Outdoor.png`) work again. They had silently stopped applying in 1.1.0.
  Such a pick is now found by the character and the file name.

## 1.1.1

- Fixed: outfit checkboxes didn't respond to clicks when the game's Zoom Level and UI Scale were
  set to different values.
