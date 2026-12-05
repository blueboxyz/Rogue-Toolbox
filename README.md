# Rogue Toolbox

A cooldown overlay for Rogue Lineage on Windows, written in C# (.NET 10, WPF). It watches which keys and
mouse buttons you press and draws timers over your hotbar. The tracker only watches. The one part that presses
keys and clicks for you is **macros, the auto clicker and running**, which are off until you turn them on.

## Setup

**You need**

- Windows 10 (version 2004 or newer) or Windows 11
- The [.NET 10 SDK](https://dotnet.microsoft.com/download)
- A Windows OCR language (installed with most Windows languages)

**Just want to use it?** Download `RogueToolbox.exe` from the
[latest release](https://github.com/blueboxyz/Rogue-Toolbox/releases/latest) and run it. It needs no .NET install and
checks for a newer release each time it starts. It is not signed, so Windows may warn about it. Put it in a folder you
can write to (not Program Files), or it can't update itself. Only an exe released from this repository, matching
the SHA-256 GitHub lists for it, is installed.

**Run it from the source:** double-click `RogueToolbox.cmd`. A small window checks git for newer files, builds and starts the app.
An update is only taken when it can't overwrite anything of yours: with your own changes or commits in the folder,
or offline, it says so and starts what you have. It needs a `git clone` of the project, not a downloaded zip.
Updating runs whatever has been pushed to the repository.

Or from the project folder, without the update check:

```powershell
dotnet run
```

Close the app before running it again after a code or data change, or the build cannot replace the running file.

If nothing reacts in game and Roblox is running as administrator, run Rogue Toolbox as administrator too.

## Using it

Everything is in one window, with the pages listed down the left side:

| Page | What is on it |
|---|---|
| Hotbar | Profiles, which move is on which key, and the moves with your own cooldowns |
| Timers | Which timers are drawn, and the optional ones |
| Class and race | Switches for what only one race or class has |
| Macros | Your macros, the inventory and Shiftlock keys, and the pause between steps |
| Combat helpers | Auto menu, running, G tapping, anti backfire, the mana shield and auto bard |
| Auto clicker | The auto clicker |
| Sharing | Roblox instances and health sharing |
| App | Only in Rogue Lineage, Gaia or Khei by hand, the window's own settings, the overlay's box position and performance |
| Changes | What each version changed, from `CHANGELOG.md` |

The bar at the bottom shows the last message, the detected place and which of the parts that press keys or click
are switched on. **Dark mode**, under the page list, switches between the plain and the dark look; the overlay on
the game stays as it is. Pages scroll, so the window can be made small.

1. Start Rogue Toolbox and join Gaia or Khei.
2. Should the app not detect which of the two you are in, tick **Gaia** or **Khei** on the App page. A tick overrules the detection
   until you remove it.
3. The hotbar is read automatically, up to 60 times a second while Roblox is focused. It does not need to be full.
4. Check the **Hotbar** page. Pick any unrecognised move by hand.
5. Play. Press a slot key, then click.

| Input | Does |
|---|---|
| 1 2 3 4 5 6 7 8 9 0 - = | Equip that slot (press again to unequip) |
| Left click | Use the move |
| Right click or R | M2, or snap cast for spells |
| Enter | Starts Gate's cooldown |
| F2 | Read every slot again from scratch |
| F4 | Reset all timers |
| Q, F | Dash and perfect block cooldowns (a backwards dash, with only S held, is 2.5s). Optional |
| Right click, nothing equipped, Shiftlock on | Fist M2 cooldown |
| Space twice | Double jump (Whisperer switched on) |

While F is held you are blocking, so clicks, R, Q and Space start no cooldowns. Only the perfect block timer does.
Slot keys still equip.

The overlay is only drawn while Roblox is focused.

**Settings** (Timers page): "Show seconds on the timers" writes the time left on the bars. "Cooldown timers" and "Snap timers"
hide either kind (they are still tracked). "One snap timer" shows the shared snap
cooldown once, as a tag above the hotbar, instead of on every spell. A snap with its own cooldown stays on its slot.

**Potions:** drinking takes 2 seconds (grey), then the cooldown starts. Pressing a slot key or clicking an
inventory card during the drinking cancels it, with no cooldown.

**Unknown snaps:** some snaps have no known cooldown and start no timer. You can tick "Assume a cooldown for
snaps with no known value" and set the seconds; those timers are marked with `?` because they are guesses.

**Demon Flip's** right click is always tracked, whatever the M2 setting says.

**Optional timers:** the dash timer, the perfect block timer and M2 timers (right click on
weapons, moves and fists) are separate settings, off until you tick them in the app. They are not guaranteed to
be accurate: they are guessed from key presses and clicks, so they can start when the game did nothing. Snap
casts are always tracked.

**Your own cooldowns:** leave `Your M1` and `M2/snap` blank to use the database, or type a number to override it.
Do this for moves that show `snap ?`, such as Tenebris.

**No hotbar, no tracking:** in menus and loading screens nothing is drawn and no cooldown starts. Timers already
running keep counting and show again when the hotbar returns.

**Box position:** the boxes follow the slots found on screen. The numbers under "Overlay box position" (App page) only place the
line-up outlines before the hotbar has been found.

**Mana bar:** with a spell equipped, a frame goes over your mana bar with its casting ranges: light blue for a
normal cast, dark blue for a snap cast. Where the two overlap, normal is on the left and snap on the right.
"Casting ranges on the mana bar" on the Timers page hides it; anti backfire still uses the ranges.

**Reading the timers:** a bar drains over the slot as time runs out. Red is a cooldown, grey a move that is
still starting up (Hyper Body, 1.5s), green an effect that is still running, amber an M2 cooldown, and blue
stripes are a snap cooldown. Timers above the hotbar are small bars that empty from right to left.

**Inventory:** while it is open, its cards are read and show the same timers. Clicking a card counts as equipping
that item, and the enlarged card is taken to be the equipped one. Other clicks inside the inventory are ignored.
The tracker does not open the inventory or click anything; only a macro you made does.

## Class and race

The switches are saved with each profile. A move's timer also needs the move on your hotbar or in the inventory.

| Race or class | Switch | Starts |
|---|---|---|
| Dzin | Awakened: 25.5 s, then 60 s. Clicking it again switches it off | On |
| Dzin | Count Awakened's 10 dodges from the "Dodges:" text; none left ends it | Off |
| Fischeran | 5 dodges counted from the "Dodges:" text; 60 s to regenerate from the first | Off |
| Dinakeri, Wraith Knight | Soul Rip | On |
| Vind | Tempest Soul | On |
| Rigan | Flood: 30 s, 15 s Flood Finite, then 6000 s | On |
| Construct | Galvanize: starts after 1.8 s, 60 s, then 6000 s | On |
| Haseldan | Bloodline: 30 s, 5 s Red Veil, then 6000 s | On |
| Metascroom, Scroom | Decompose | On |
| Desendra | Ink Blot | On |
| Whisperer | Double jump: 4.1 s, 2.1 s while Enshroud lasts | Off |
| Cadence | Songs | On |
| Lapidarist | Shards | On |
| Dragon Sage, Faceless | Five mana dashes, 5.2 s each: a dash with mana, or just after G, takes one. Bane lasts 20 s. The "Dash 5/5" tag above the hotbar stays while this is ticked | Off |

The rules and values are Super Gaian's. The dodge counters, mana dashes and the three 6000 s cooldowns have not
been checked in game. Not copied from that tool: Bloodline's passive and its low health requirement, Flood being
ready again after rejoining, Ctrl+Q forcing an ordinary dash, and the song meters.

## Macros

Open the **Macros** page, tick **Enable macros**, make a macro, give it a key and switch to the game. A new
macro starts as: open inventory, left click "Sigil Helmet", close inventory.

| Step | Does |
|---|---|
| Open / Close inventory | Presses the inventory key, only if it is not already open or closed |
| Left / Right click item | Waits for that item in the open inventory and clicks it |
| Press hotbar key | 1 to 9, 0, - or = |
| Press other key | A letter, Space, Tab, Shift or Ctrl |
| Left / Right click in game | Clicks where the mouse was when the macro started |
| Wait | Pauses for the given milliseconds |
| Turn 180° | Turns the camera around by moving the mouse sideways, with Shiftlock switched on for it if it was off |
| Click Menu button | Finds the game's "Menu" button (top right) by reading it, and clicks it |

**Turn 180°** has a number: how far the mouse is moved, 360 to begin with. That is half a turn at Roblox's mouse
sensitivity 1. If it turns too little, raise it; too far, lower it.

**Menu on a key** is not a macro any more: see **Auto menu** below. "Click Menu button" is still a step for your
own macros.

- One key press runs the steps once. Nothing repeats by itself.
- Item steps go as fast as the screen shows them: no fixed pause after the inventory opens. Just before clicking,
  the card is looked at once more; if it has moved, the mouse follows it.
- A name the app knows never clicks a different known item, however close the spelling (Ice Charge, Fire Charge).
- While a macro still has a card or the Menu button to click, your own mouse movement is ignored, so it can't be
  pushed onto something else. Never for more than 3 seconds, and Escape lets go at once. Clicks and keys are not held.
- The log (`diagnostics.log`) says how long each macro took.
- It only runs with Roblox in front, the hotbar showing and chat closed. It stops if the game loses focus, an item
  is not there, or you press Escape.
- With Shiftlock on, it is switched off to reach a card and back on afterwards. The mouse goes back where it was.
- Set **Inventory key** and **Shiftlock key** to what your game uses.
- Keys, the middle button and the mouse side buttons can start macros.
- The key also reaches the game unless **Block this key from the game** is ticked. It is only blocked while the
  macro could run: in menus and chat it works as usual.
- **Exact timing** drops the app's own pauses, so only your Wait steps count, like an AutoHotkey script.
- Close any AutoHotkey script using the same keys, or both will act.
- The inventory is not scrolled: the item has to be visible.
- **Games can forbid macros and ban for them.** Check the rules before using this.

Macros are saved in `%APPDATA%\RogueToolbox\macros.json`. Earlier versions of the list are kept in
`%APPDATA%\RogueToolbox\macro-backups` (copy one over `macros.json` while the app is closed). Only one copy of
the app can run at a time.

## Auto menu

On the **Combat helpers** page: tick it and set a key. Pressing the key in Roblox clicks the game's Menu button,
once. It works with macros off, needs the hotbar showing and chat closed, and can block the key from the game.
A macro you had that only clicked Menu is moved here by itself.

## Auto clicker

Open the **Auto clicker** page and tick **Enable**. It has its own switch and works with macros off.

- **On/off key (optional):** set one to switch the auto clicker on and off while in Roblox. "Clicker on" or
  "Clicker off" shows in the bottom right corner. The key also reaches the game, and does nothing in chat.

- Hold the left mouse button and it clicks repeatedly until you let go. It starts after you have held for 200ms
  (adjustable), so a normal click stays one click.
- 1 to 100 clicks per second, 30 to begin with. The game may not register very high speeds.
- Only while Roblox is in front and the mouse is over the game's picture. Any Roblox game.
- Not on the open inventory (except with Shiftlock), so you can drag items.
- Losing focus or pressing Escape stops it until you press the button again. "Auto click" shows in the bottom
  right corner while it is clicking.
- It waits while a macro is running.
- The cooldown tracker sees its clicks as yours. Games can forbid auto clickers and ban for them.

**Recordings:** the overlay shows when you record or share your whole screen, not when you capture only the
Roblox window. The app reads the game through Windows Graphics Capture; if that fails, it copies the screen
instead and hides the overlay from recordings.

## Running

On the **Combat helpers** page, under "Running". The helpers are off until you tick them and work with macros off.

- **Double tap A, S or D to run that way.** While it runs you can change direction with WASD; letting go of all of
  them stops. Letting go of W while running, with another direction held, carries on that way. Q (dash) and G end it.
- **Keep running when you block:** press F while running and you block without losing the run.
- **Keep running when you cast:** the same for a left click with a spell in hand (not on the hotbar or inventory).
- **Keep running when you attack (movestacking):** the same for a left click with no spell in hand.
- **Also when walking:** the three above then act whenever W is held, and start a run.
- **Tap G between M1s** (dsage, druid, necro): from an attack until 0.6 s after your last one, G is tapped over and
  over, every 100 ms to begin with. It waits while you run, block or hold G yourself, since G would end that (running
  is only noticed while one of the helpers above is on).
- **Switch off while climbing:** on to begin with. Climbing is guessed from Space twice and then the mana falling
  slowly (about 6.5% a second); Space again, empty mana or a steady bar ends it.
- **Double tap within:** how close two presses of A, S or D must be, 250ms to begin with.

How: the game only runs forward, so W is held for you and the arrow keys steer. The method is the one in
Super Gaian's tool. It starts only with the hotbar showing, and stops when Roblox loses focus, chat opens or you
press Escape. Close any AutoHotkey script that does
the same. Games can forbid this and ban for it.

## Mana shield

After a snap of Ignis or Snarvindur (right click or R) the app taps G and holds F for you. It is on to begin with. The G tap
and both times are set on the **Combat helpers** page, where it can also be switched off. Nothing happens while a snap cooldown is running or while you hold
F yourself. It presses keys for you; games can forbid that and ban for it.

## Anti backfire

Off to begin with; switched on under **Combat helpers**. With a spell in hand, a cast is kept from the game when the
mana bar is clearly outside that spell's range (the ranges marked on the mana bar, `castMana` and `snapMana` in
`moves.json`): left click for a normal cast, and right click or R for a snap ("Snap casts too"). The status line says
which cast was kept and why. The release of a kept press is kept too, so the game never sees half of one.

It only steps in when everything is known: the mana bar found and read within the last 0.2 s (about 60 times a
second while a spell is in hand), more than 2 % outside the range, a real new cast (not ending a running snap, not
on a hotbar slot, inventory closed, chat closed), and for snaps a snap that is ready. Spells that send orbs
(Tenebris) are never stopped from snapping, because sending an orb can't always be told from a new snap.

**The mana at the moment of the click.** Charging (G) adds about 60 % a second and letting go of G drains about
28 % a second (measured from a recording), so a picture even a frame old can be 4 % off. `Core/Casting/ManaTrend.cs`
carries the last reading along the trend of the last 0.2 s, at most 0.1 s ahead. Right after G is let go of, the
trend overshoots for a moment, so a cast is only kept when both the last picture and the trend are outside the
range.

**Ending or cancelling a cast.** Once a cast has gone through, the next click always goes through too, because it
ends or cancels that cast. This is counted, not guessed from the mana bar, which falls by itself after letting go
of G and falls slowly while some spells last. The cast counts as over after that click, a hotbar key or a click on
a hotbar slot, another spell in hand, or charging again (the mana rising 25 % a second or more), after which clicks
are checked again (`Core/Casting/CastWatch.cs`).

Whether a cast would be kept is worked out every frame; R's keyboard hook (`KeepKey`) and the click filter only
read that answer, never waiting for the window. Each decision is written to `diagnostics.log` ("anti backfire,
snap: KEPT: mana 39 %, Ignis needs 50-60 %").

**Clicks need the Interception driver.** A keyboard hook can keep R from the game, but a mouse hook can't keep a
click: Roblox reads the mouse directly (raw input), below the hooks. So clicks are held back by the Interception
driver, a signed filter on Windows' own mouse driver that works for every mouse. Without it, only R snaps are
held back, and clicks go through as usual. The Helpers page says which it is.

The driver comes with the app (`Drivers/`: Interception v1.0.1's installer and library, unchanged; licence in
`THIRD-PARTY-LICENSES.md`). **Install click blocking** on the Helpers page runs its installer: Windows asks you to
allow it, and the driver starts after a restart. **Uninstall click blocking** takes it off again, also after a
restart, after warning that other programs using Interception stop working too. Several macro tools install
Interception, so a PC may have it already: the page then says click blocking is ready and that the driver was not
installed from the app, and `diagnostics.log` records the driver file and its date. Both files are checked against SHA-256 fingerprints written into the app (`Platform/DriverSetup.cs`)
before the installer is run or the library loaded; a changed file is refused. A new Interception version needs
new fingerprints there.

Only left and right button presses pass through the app (`Input/ClickFilter.cs`, library calls in
`Platform/Interception.cs`), never mouse movement, and only while anti backfire is on. An error, the window being
too busy to work out an answer, or the app closing or crashing lets clicks through as usual. Roblox's anti-cheat
can see that the driver is installed; whether it minds is not known.

## Auto bard

Off to begin with; switched on under **Combat helpers**. While Roblox is in front, the app looks at the whole game
window about 60 times a second for the bard song's notes (a light disk with a number, a dark rim, and a thin white
ring shrinking onto it) and clicks each one when its ring reaches the rim. The mouse is moved onto the note for the
click, so leave Shiftlock off while playing. **Click earlier (-) or later (+) by** moves every click by up to
300 ms; the game's error meter shows how close the clicks are.

- **Only while holding:** a key or mouse button to hold for it to play. Without one it plays whenever a song is on
  screen. Notes keep being followed while the key is up, so pressing it mid-song clicks the next note on time.
- **Humanise** (`Core/Bard/BardHumaniser.cs`): a second thread is the hand. About a quarter of a second after a
  note appears (or a moment after the last click, if later) it sets off towards it at a relaxed pace (Fitts's law,
  0.1 to 0.65 s). About half the time it gets there early and rests: perfectly still, or creeping a pixel or three
  smoothly, one whole pixel at a time. Otherwise it times the glide to end just before the beat. The beat keeps getting
  more exact while it goes. Each glide either leaves quicker and slows down gently onto the note (ease-out, about 70 %
  and every short hop), or goes 5 to 40 px past
  and comes back over 100 to 200 ms, slowing down onto the note (only when the glide has time for it). Short of
  time, a glide still takes at least 80 ms rather than jumping; the click is then a little late. Glides curve, mostly to the same side as a wrist does, the more the longer and
  steeper the move: a short, nearly level one is almost straight. A small smooth 8–12 Hz shake rides on them, and
  their steps come unevenly, 6 to 10 ms apart. The click lands on the inner half of the disk, mostly near the middle,
  holds the button 28 to 95 ms, and is a little early or late: a slow drift plus a small difference per note, about
  7 ms either way typically and never more than 25 ms, well inside what the game accepts (a note only counts as missed about 180 ms after the ring
  reaches the rim). `Tests bard <out.png> glides` draws a chain of them.

How: `Scanning/BardNoteFinder.cs` finds the notes by their rims, at any window size, and measures each ring.
`Core/Bard/BardTimer.cs` follows each note from look to look and, after three readings of a shrinking ring, works out
when it meets the rim: the ring shrinks steadily (about 0.6 of the note's size a second, measured from a recording), and close to
the rim it can no longer be told apart. `Macros/BardPlayer.cs` runs this on a thread of its own and waits to the
millisecond for each click. `Tests bard <folder of frames>` replays frames pulled from a recording. It clicks for
you; games can forbid that and ban for it.

## Instances and health sharing

Open the **Sharing** page.

**Instances:** every running Roblox is listed, with its place. Tick the ones to use; with none ticked, all are
used. The tracker, macros and auto clicker only react to a ticked one. **Show** brings that window to the front.
Ticks are not saved: they are for the Roblox running now.

**Health sharing:** players with the app see each other's health, as small bars at the left of the game.

1. Give a room code and your name. The server address is already filled in (change it to use your own server). One of you presses **New code** and sends it to
   the others privately. A password is only needed if the server has one.
2. Tick **Share my health** and press **Apply**.

- **Whoever has your room code can see your group**, if they are in the same game server. Don't post it.
- You see each other with the **same room code** in the **same game server**, in Gaia or Khei. The game server is
  read from Roblox's log.
- Health is read from the bar above your hotbar, in each observed Roblox window, even when another is in front.
  A minimized window can't be read and shows as `?`.
- Each observed instance counts as a player of its own (the second is named with a 2), so one PC with two Roblox
  windows shows each the other.
- Sent to the server: your name, health in percent and a scrambled room id. Only over https.
- The password is kept in `config.json` as plain text. Use one made for this alone.
- To set up a server, see [Server/README.md](Server/README.md).

## The app's window

It stays on top of other windows, the game included. **Keep on top of other windows** on the App page switches that
off. Don't leave it over the game while playing: a macro's click on something it covers lands on the app instead.

**F8** brings it to the front from any program, also when it is minimized. Change or remove the key on the same
page. The key also reaches the program you were in, and does nothing while you type in game chat. If a macro, Auto
menu or the auto clicker already used F8, no key is set.

## Performance

The **App** page shows how much of the processor Rogue Toolbox itself uses, as a share of all cores like Task
Manager: **now** (the last second), **average since start**, and **average in game** (only while the game is in
front and being tracked). Looking at the window takes the game out of focus, so the last one is the figure for
playing. Nothing is saved: it starts over with the app.

Under it are two graphs of the last 5 minutes, a point every quarter second, so spikes show:

- **CPU used by Rogue Toolbox.**
- **Longest wait for the app to respond:** how long the window's own thread took to get to something. A high point
  means the app froze for that long.

The stretches where the game was in front are shaded. Point at a graph to read that moment. They are about this app
only, not the game's frame rate or the rest of the PC.

## Project layout

| Folder | What is in it |
|---|---|
| `Core/` | Moves, profiles, the move database and name matching |
| `Core/Tracking/` | The cooldown rules. No Windows or UI code |
| `Core/Movement/` | The rules for running in any direction and while blocking |
| `Core/Bard/` | When to click each of the bard song's notes |
| `Core/Performance/` | The processor use percentages and the readings behind the graphs |
| `Data/` | `moves.json`, the move database |
| `Fonts/` | Cinzel Bold and its license |
| `Game/` | Which Rogue Lineage place and game server each Roblox is in |
| `Server/` | The health sharing server, its own program for Linux |
| `Shared/` | What the app and the server both use: messages, rooms, keys. No Windows or UI code |
| `Sharing/` | The app's side of health sharing |
| `Input/` | Keyboard and mouse hooks, what each input means, and sending input for macros |
| `Macros/` | What a macro is and how it runs |
| `Overlay/` | The see-through window: layout (`OverlayBoxes`), style (`OverlayTheme`), drawing |
| `Platform/` | Windows API declarations, finding the Roblox window, and what happens on an error |
| `Scanning/` | Screen capture, locating slots by their number tabs, OCR (once per slot picture) and assigning moves. Captures are `Picture`s in reused memory; a WPF picture is only made to read text |
| `Storage/` | Saved settings |
| `UI/` | The app's window: `Pages/` holds one page each, `Themes/` the plain and dark looks |
| `Updates/` | How the downloaded exe updates itself |
| `Launcher/` | The update check and start window behind `RogueToolbox.cmd` (`tests\launcher.ps1` tests it) |


## How the parts connect

```
InputHooks -> GameInput -> CooldownTracker -> OverlayBoxes -> OverlayWindow
                                 ^
                           MoveDatabase (Data/moves.json)

Up to 60/s -> HotbarScanService: ScreenCapture -> SlotLocator -> SlotTextCache (OCR) -> HotbarAssigner -> Profile

Every 0.4s -> HealthShare: HealthReader -> HealthBarFinder -> ShareClient -> Server (RoomBoard) -> AllyBoxes
```

`UI/MainWindow.xaml.cs` creates these and wires them together.

**Threads.** The keyboard and mouse hooks run on a thread of their own (`Input/InputHooks.cs`), because Windows
waits for them on every key press and mouse move on the PC. They raise their events on the UI thread, in order,
and ask the UI thread whether to keep a key from the game (`Platform/UiQuestion.cs`); if it is too busy to start
on that within 150 ms the key goes on unchanged. Mouse movement never waits for the UI thread. The auto clicker,
running keys and auto bard also have their own threads; everything else runs on the UI thread, with screen searches in
`Task.Run`. The UI thread never calls `SendInput` itself: Windows holds the caller until the hooks have seen the
input, and the hooks may be waiting for the UI thread. What it sends goes from a thread of its own
(`Input/InputSender.cs`).

**Errors.** An error nothing else caught goes to `Platform/CrashGuard.cs` (set up in `App.xaml.cs`): it lets go of
every key and button the app is holding (`InputSender.ReleaseAll`, which `Input/HeldInput.cs` keeps track for),
writes the error to `diagnostics.log`, shows it in the status line and carries on. Five within 10 seconds close the
app with a message instead.

## Adding or changing a move

Edit `Data/moves.json`, then restart with `dotnet run`. Names must be unique.

```json
{ "name": "Pommel Strike", "cooldown": 15.5, "verified": true }
```

| Field | Meaning |
|---|---|
| `name` | The name as the hotbar shows it |
| `cooldown` | Left click cooldown in seconds |
| `m2` | Right click cooldown |
| `m2Always` | That cooldown is tracked even with M2 timers off |
| `split` | M1 and M2 have separate timers (normally shared) |
| `startup` | Seconds before the effect begins |
| `cancelOnUnequip` | Putting it away during `startup` cancels it, with no cooldown (potions) |
| `lasts` | Effect duration before the cooldown starts |
| `verified` | `false` or missing shows "(unverified)" in the app |
| `spell` | It is a spell |
| `snap`, `snapCooldown` | Snap castable, and the shared cooldown it causes |
| `snapSeparate` | This snap has its own cooldown |
| `snapRuns`, `snapEndsOnRelease` | The snap keeps running until a left click, or until you let go |
| `snapWaitsForEnter` | Cooldown starts on Enter, or after this many seconds |
| `snapOrbs`, `orbDelay` | Orbs to send before cooling down, and the wait before the first |
| `locksSnaps` | Left clicking it puts all snaps on cooldown |
| `stanceMax`, `stanceLock`, `cooldownDelay` | Stance moves: longest duration, earliest exit, delay before cooldown |
| `charge`, `chargeLasts` | A charge move and how long the charge stays |
| `chargeCooldowns` | A move with one cooldown per charge |
| `freesAxeM2` | Axes have no M2 cooldown while it lasts |
| `group` | Moves with the same group share a left click cooldown |
| `m2Lasts` | Right click effect duration before its cooldown starts |
| `azureLasts`, `azureCooldown` | How long Azure stays on, and a move's cooldown while it is |
| `toggleLock`, `m2NeedsToggle` | A state switched by left click, and an M2 that needs it |
| `castMana`, `snapMana` | Mana percentages (lowest, highest) for a normal and a snap cast |
| `khei` | Values that differ in Khei: `cooldown`, `snapCooldown`, `snapEndsOnRelease` |

A completely new kind of rule goes in `Core/Tracking/`. A new charge also needs a diamond colour in
`Overlay/OverlayBoxes.cs`.

## Settings and files

- Your settings are saved in `%APPDATA%\RogueToolbox\config.json`.
- The app was called RogueHelper before. Its first start copies `%APPDATA%\RogueHelper` over and leaves it there.
- A settings file that cannot be read is renamed to `config.json.broken-<date>`, not overwritten.
- The current place is read from Roblox's logs in `%LOCALAPPDATA%\Roblox\logs`. This is not an official
  interface; if it stops working, the app tracks in any Roblox game. The folder keeps hundreds of files, so it is
  listed at most every 2 seconds; each Roblox's own log is found once and then only read for new lines.

## When something stops working

`%APPDATA%\RogueToolbox\diagnostics.log` records, whenever it changes, the game window's size, whether the
hotbar is seen and where the overlay window is, and every error the app ran into (lines starting `PROBLEM`). It
holds nothing from the game or about you.

## Switches in the code

`Game/RogueLineage.cs`: `KheiSpellCastCooldownEnabled` (off) turns on the shared spell cast cooldown in Khei,
and `KheiSpellCastCooldown` sets its length.

## Not done yet

- Right clicking to turn the camera counts as a cast.
- Many cooldowns are unconfirmed in game.
- Turning a buff off early, or dying, does not shorten or reset timers (use F4).
- Health reading has only been checked on pictures with a full bar.
- The credits page.

## Credits and licenses

To be finished before sharing the app:

- Cooldown values, rules, and the slot and number tab detection follow the
  [Rogue Lineage Assist Tool](https://github.com/rtcsim244144-hash/Rogue-Lineage-Assist-Tool), MIT License,
  Copyright (c) 2026 Super Gaian. The license text is in `THIRD-PARTY-LICENSES.md`. The running method is from it
  too.
- Some values come from [rogue_overlay](https://github.com/abrahampo1/rogue_overlay), which has no license
  file. Ask its author before sharing.
- Other values come from the Rogue Lineage fan wiki.
- Cinzel font: SIL Open Font License, see `Fonts/Cinzel-OFL.txt`.
