# Rogue Toolbox

A cooldown overlay for Rogue Lineage on Windows, written in C# (.NET 10, WPF). It watches which keys and
mouse buttons you press and draws timers over your hotbar. The tracker only watches. The one part that presses
keys and clicks for you is **macros, the auto clicker, running and the day farm**, which are off until you turn
them on.

**The bots (day farm, quiz bot, potion maker, auto blacksmith) are experimental.** Don't trust them, or anything else
automated here, 100%: check on them.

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
