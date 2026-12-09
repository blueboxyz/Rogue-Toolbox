# Changelog

## 1.6.0

### Changed
- The bots (day farm, quiz bot, potion maker, auto blacksmith) are marked experimental. Don't trust them, or anything
  else automated here, 100%: check on them.

### Added
- Quiz bot (experimental, under Bots): finds the quiz NPC by clicking round your character, tells which creature the model is, answers the
  quiz, takes the left choice, and sits out the 5 minute wait after a wrong answer. Wrong answers are kept as pictures to
  learn from. It does not get every quiz right. Runs like the day farm (menu and back every 90 s, chair) until stopped, and
  sends the Day farm webhook a message when a scroll from the roulette list turns up in the inventory.
- Cursed Tag sells for 10 silver.
- Place the Dash, PB and Snap tags anywhere on the game with two sliders (Timers page), for example out of the way of
  the dialog box.
- Macros can press `,` and `.`, which turn the camera 45 degrees, as in AutoHotkey macros.

### Fixed
- Backwards run and block run no longer lag now and then (mostly just after alt-tabbing back into Roblox): your movement
  keys no longer wait for the app's window.

## 1.5.1

### Changed
- The app has its own icon: the seer symbol.

## 1.5.0

### Added
- Health sharing update speed (Roblox and sharing page): faster shows friends' health sooner, slower lets more Roblox
  accounts share from one internet connection.

## 1.4.0

### Added
- Auto blacksmith (its own page): pick a weapon and how many, click the anvil and the hammer, and it adds the bars and
  hammers, over and over.
- Crown Flower has a sell price (4 silver).
- Pick which Roblox the day farm or the potion maker runs on.
- Roblox windows are listed as "username : character name".

### Fixed
- Running: after something stopped your run while A, S or D was held, double tapping W did nothing until you let go
  of every key.

## 1.3.0

### Added
- Running: choose which of A, S and D start a run with a double tap.
- Appraise net worth (Timers page): what merchants and blacksmiths would pay for your things, in green beside the
  silver counter. You can add your own prices.
- Potion maker (its own page): pick one of eleven built-in potions, or write your own recipe, and how many, then click the cauldron's water and the
  stirring stick when the banner over the game asks. It adds the ingredients from the hotbar or inventory, empties its hand,
  stirs and repeats. It waits as little as it can between steps.
- Sizes (Settings page): the cooldown timers, health sharing bars, countdown and potion banner, and the app's window can
  each be made bigger or smaller. The auto clicker's tag has its own size on the Auto clicker page.

### Changed
- Uses less processor in game: draining timer bars are redrawn up to 30 times a second (new and ended timers still at
  once), the hotbar's overlay is only as wide as the hotbar needs, and looking for the hotbar and inventory takes less
  than half the work.
- Auto bard uses less processor: finding the notes takes less work, and between songs the game is looked at 20 times a
  second instead of 60.
- Auto bard no longer fills the input delay log with every step of the mouse, which pushed older entries out.
- Fewer short hold-ups of the app: Roblox's log folder and its windows are now listed in the background.

### Fixed
- The mana shield no longer ends your run: with a running helper on, the run is started again as the shield goes up.

## 1.2.0

### Added
- Day farm (its own page): joins, menus 1:30 into the forcefield and joins again until stopped, with an optional chair
  against being pushed. It works while you use other programs, bringing Roblox forward only to press keys, and shows
  a countdown on screen.
- Discord alert through a webhook when a day is gained, and when the day farm gives up.

### Changed
- New layout: pages grouped into Overlay, Combat, Automation and App; Combat helpers split into Casting, Movement,
  Auto menu and Auto bard; Performance has its own page.
- Features have on/off switches, with their options shown once they are on. Longer explanations moved behind "i"
  icons. A dot in the page list marks what is on.
- The mana shield is off to begin with. Settings you already saved stay as they are.
- Auto menu and the macros' menu step use Roblox UI navigation (\, Enter, \) instead of finding and clicking the Menu
  button.

## 1.1.0

### Added
- Auto bard: clicks the bard song's notes as their ring reaches the rim (Combat helpers page, off to begin with),
  with a setting to click earlier or later, an optional key to hold for it to play, and humanised clicking
  (gliding to each note in a curve, easing in or overshooting and coming back, clicking a little off the middle and the beat).

## 1.0.9

### Added
- A switch for the casting ranges on the mana bar ("Casting ranges on the mana bar" on the Timers page).

### Changed
- Click blocking says when the Interception driver was already on the PC rather than installed from the app
  (other programs install it too), and Uninstall warns that those programs stop working as well.

## 1.0.8

### Added
- A "Turn 180°" macro step that turns the camera around.
- The app's window stays on top of other windows. It can be switched off on the App page.
- A key that brings the window to the front from any program: F8, changeable on the App page.
- Two graphs on the App page showing the last 5 minutes: the app's CPU use and the longest it took to respond,
  with the time in game shaded.
- Anti backfire on Combat helpers (off to begin with): with a spell in hand, a cast is kept from the game while
  the mana bar is clearly outside its range. Snap casts (right click and R) too, unless switched off. The status
  line says when one was kept. Left and right clicks can only be held back with the Interception driver
  installed; without it, only R snaps are. The driver comes with the app: **Install click blocking** on the
  Helpers page sets it up (Windows asks first, and it starts after a restart), and **Uninstall** takes it off.
  Once a cast has gone through, the next click always goes through, so it can be ended or cancelled; a hotbar
  key or charging again counts as the cast being over.
  The mana is read 60 times a second and judged as it is at the moment of the click, from where it was heading,
  so charging or draining no longer makes it keep a good cast or miss a bad one.

### Fixed
- An unexpected error no longer closes the app without a word, and can't leave a key held in the game: everything
  the app was pressing is let go of, the error is written to `diagnostics.log` and shown in the status line, and the
  app carries on. Errors that keep coming close it with a message.
- The keyboard and mouse hooks have a thread of their own, so the app being busy (reading the inventory, for
  example) no longer makes the mouse or keys stutter in other programs, and Windows can't quietly switch the hooks
  off. A key the app is too busy to decide about within 150 ms goes to the game unchanged.
- A settings or macros file held open by another program (OneDrive or antivirus) at start no longer stops the app
  with an error: it waits up to 2 seconds, and if the file is still in use it says so and closes without changing
  anything, rather than starting from empty settings that would later be saved over yours.
- A broken line in Roblox's log can no longer crash the app.
- The self-update only installs an exe released from this app's own GitHub repository.
- Less work and fewer stutters in game: pictures of the game are kept in reused memory instead of a new picture
  60 times a second, which made a full garbage collection every few dozen pictures; and Roblox's log folder is
  listed at most every 2 seconds instead of up to 5 times a second.
- Small leaks: closed Roblox windows are forgotten, each auto clicker hold frees its Windows event, and a screen
  capture can no longer be started again after it was closed.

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
