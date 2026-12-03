# Changelog

## 1.0.7

### Renamed
- RogueHelper is now Rogue Toolbox. Your settings and macros are copied to `%APPDATA%\RogueToolbox` at the first
  start; the old folder is left as it was.
- The download is `RogueToolbox.exe`. Releases also carry it as `RogueHelper.exe`, so older copies still update.
- Running from the source: start `RogueToolbox.cmd` and point any shortcut to it. The old `RogueHelper.cmd` pulls
  this version, then fails to build it.

### Added
- Dark mode, switched under the page list.
- A "Changes" page listing what each version changed.
- An optional key that switches the auto clicker on and off.
- "Auto menu" on Combat helpers. A macro that only clicked Menu is moved there with its key, and "New menu macro" is gone.
- A "Class and race" page with a switch for each, saved per profile: dodge counters for Fischeran and Dzin, mana
  dashes for Dragon Sage and Faceless, Bloodline, and more. Whisperer's double jump is switched on there now.
- Galvanize and Flood now cool down for 6000 s, with the time they last.

### Changed
- One window with a page list instead of separate windows for macros and sharing. Running, G tapping and the mana
  shield are on "Combat helpers", and the bottom bar shows what is switched on.
- The window fits small and scaled screens, and every page scrolls.
- The usual pause between macro steps is 20 ms instead of 40. Another time you set yourself is kept.

## 1.0.6

### Changed
- The mana shield now comes 50 ms after the snap and holds F for 215 ms. Times you set yourself are kept.

## 1.0.5

### Fixed
- After a mana shield F stayed held, and the overlay stopped showing new timers.

## 1.0.4

### Added
- Movestacking: keep running when you attack (M1) while running. Off until ticked, under "Running".
- Tap G between M1s, for dsage, druid and necro, with a time you can set. Off until ticked.
- The mana shield after snap Ignis and Snarvindur can be switched off. It starts on.

### Changed
- Your mouse movement is ignored while a macro still has an item or the Menu button to click.
- Macros pick an item a little faster.

### Fixed
- Inventory cooldown timers no longer linger after closing the inventory with its key.
- The auto clicker now starts on a click that was held back to keep you running.

## 1.0.3

No changes: released to try the self-update.

## 1.0.1

- Mana shield after snap Ignis and snap Snarvindur.
