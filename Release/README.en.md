# VZCode for Juno: New Origins

**Only load craft and programs you trust.** C# scripts compile when a flight program starts and run when called. They have the game's permissions, including access to local files and system APIs. There is no sandbox or approval prompt. Inspect scripts and back up your saves before use.

## Install on Windows (64-bit)

1. Exit the game. Back up your saves and move older copies of VZCode or VizzyCode out of the Mods folder.
2. Copy only `VZCode.sr2-mod` into `%USERPROFILE%\AppData\LocalLow\Jundroo\SimpleRockets 2\Mods`. Keep the other files with the download.
3. Start the game and enable VZCode. Test older designs on copies before saving them with this version.

## Choose a language

Use **Settings → Mods → VZCode → 语言 / Language** or click **English** or **中文** in the editor title bar. The editor keeps your current text and selection. Reopen Vizzy to refresh toolbox labels.

## Run your first script

Open **My C# Expressions** in Vizzy, create an expression and click its definition. Open **Tutorial → First run** in the editor. Paste the example inside `Evaluate`, then press **Ctrl+Enter** to compile and **Ctrl+S** to save all files. Connect a square **Run** block below the flight start event and put the matching round expression in its slot.

## Find a failure

The flight card shows the class, source line and exception. Click its header to collapse it or **×** to dismiss it. Open **Runtime** in the editor status bar for the last 50 distinct errors in this game session. Repeated failures share a counter. Click an entry to jump to the matching source. If a line is unavailable or the source has changed, check the program log and the exception message. **Clear** removes the history.

For compilation errors, press **Ctrl+Shift+M** to toggle **Problems**. Press **F1** in the code area for shortcuts.

When waiting for a flight condition in a loop, use `await 0;` in the default async method to let the game advance. A `continue` that repeatedly skips the wait can freeze the game. Add a timeout if the target may never be reached.

## Source and license

VZCode © 2026 zz6. You may redistribute and modify VZCode under the [GNU GPL version 3 or any later version](../LICENSE) of your choice (`GPL-3.0-or-later`). VZCode comes without any warranty.

[VZCode source and build instructions](https://github.com/zz62333/VizzyCode) · [Third-party notices and ALGLIB sources](../ThirdParty/README.md)
