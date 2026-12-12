# C# custom expression 闁?definition / call / compile test

This experiment follows the game's own **Custom Expression** model and compiles the
entered C# with Mono.CSharp:

- a definition block on the canvas stores the name, class name, entry method and the
  **complete C# source file**;
- the sidebar exposes a matching call block;
- deleting the definition first removes every call block that references it, then removes
  the definition;
- clicking the definition block opens a full-screen editor that can be reopened;
- the editor has Tab completion, a vertical scrollbar and a Compile button;
- definitions are compiled at flight start, and the call block executes the entry method.

## Editor

- **Code area**: full file, from the first `using` to the final `}`; no hidden wrapper.
- **Enter**: the code input uses `lineType="MultiLineNewline"`, so Enter inserts a newline
  instead of submitting/closing the dialog.
- **Vertical scrolling**: the code area has a vertical scrollbar and supports the mouse
  wheel, so long files scroll without resizing the dialog.
- **Tab completion**: type a prefix and press Tab. Examples:
  - `Vz.G` 闁?`Vz.Get(ctx, "name")`
  - `Vz.S` 闁?`Vz.Set(ctx, "name", 0.0)`
  - `ctx.C` 闁?`ctx.Craft`
  - `ctx.Craft.T` 闁?`ctx.Craft.TimeSinceLaunch`
  - `Math.S` 闁?`Math.Sin(`
  - `Vector3.D` 闁?`Vector3.Distance(`
  The suggestion is shown in the line under the code area. `Ctrl+Space` refreshes it.
  This is a lightweight prefix completion, not full IntelliSense.
- **Compile**: compiles the current source and shows the first diagnostic in the status
  line; the full diagnostic log goes to `Player.log`.

## VZ variables

`Vz` is in `Assets/Plugins/VizzyApi.dll` and is referenced by the compiled code. The
template already contains `using Assets.Scripts.Vizzy;`.

```csharp
// Local first, global fallback.
double x = Vz.Get(ctx, "myVar");
Vz.Set(ctx, "myVar", x + 1.0);

string text = Vz.GetText(ctx, "label");
Vz.SetText(ctx, "label", "hello");

Vector3d vector = Vz.GetVector(ctx, "target");
Vz.SetVector(ctx, "target", vector);

// Explicit global variable.
double g = Vz.GetGlobal(ctx, "globalVar");
Vz.SetGlobal(ctx, "globalVar", 5.0);

// Inspect the underlying Variable object.
Variable variable = Vz.GetVariable(ctx, "myVar");
```

Local variables are searched through the current call stack first. If no local variable
with that name exists, the global variable is used/created.

## Other blocks / classes

- **Another Custom Expression definition** (native or C#) can be evaluated by name:

```csharp
double value = Vz.CallNumber(ctx, "Other Expression Name");
ExpressionResult result = Vz.Call(ctx, "Other Expression Name");
```

  This uses `ctx.GetCustomExpression(name)` and does not require a C# type reference.

- **Native Vizzy instructions** are not C# classes; they cannot be instantiated from C#.
  Read the variables they set, or use the equivalent `ctx.Craft` APIs.

- **Classes defined in another C# expression definition of the same flight program** are
  available when the definitions are compiled together: `Fin.FinRun(ctx)`, `new Helper()`,
  and static members work. The compiler collects every C# definition of the program the
  running thread belongs to and compiles them into one dynamic assembly.

  A craft has **one flight program per part**, so this only works inside the same program:
  a definition of another part is invisible. Each program keeps its own compilation,
  keyed by the program that owns the thread context (`ThreadContext._flightProgram`).

  If the cross-definition compile fails (for example because the code lives in another
  part's program), the definition falls back to a single-definition compile and reports
  `error CS0103: The name '...' does not exist in the current context`. In that case use
  `Vz.Call(ctx, "Other Name")`, move the helper class into the same definition's source
  file, or move the definition into the same flight program.

- **Game classes** are available normally because the compiler references the game
  assemblies, for example `ctx.Craft`, `ctx.Craft.CraftScript`, `FlightProgram`,
  `PartData`, and `UnityEngine` types. Use their namespaces in `using` directives.

## Entry-point convention

```csharp
using System;
using System.Collections.Generic;
using Assets.Scripts.Vizzy;
using ModApi.Craft.Program;
using UnityEngine;

public sealed class MyExpression
{
    public double Evaluate(IThreadContext ctx)
    {
        return Vz.Get(ctx, "myVar");
    }
}
```

- **Class** = `MyExpression`, **Method** = `Evaluate`.
- The full source is compiled exactly as entered; no usings, namespace, class or method
  are added by the mod.
- The entry method must be public, take one `IThreadContext` parameter and return a value
  (`double` is normal; `ExpressionResult` also works).
- Mono.CSharp's language level is older than Roslyn's; simple C# 6/7 code is the target.

## Why Mono.CSharp

Roslyn 4.8 worked offline, but its `System.Memory` dependency was replaced by Unity's
framework facades and was not packaged; the game then failed while scanning
`Microsoft.CodeAnalysis`. The final mod uses one `Mono.CSharp.dll` (about 1.35 MB) instead.

Final mod assemblies:

- `0Harmony.dll`
- `Mono.CSharp.dll`
- `VizzyApi.dll`
- `Test.dll`

## Verified

- In-game compiler self-test (temporary code, removed afterwards):
  `[Test] C# compiler self-test = 42`.
- Vz API offline: `checkError=<null>`, `number=5`.
- Final package loads:
  `[Test] Custom Vizzy block 'MyVizzyBlock' registered.`
  and `Mod Loaded: Test`, with no Roslyn/type-scan errors.

## In-game test

1. In Unity, press **Ctrl+R** and wait for compilation.
2. Mod Builder 闁?**Save Mod (Windows/MacOS)** to overwrite
   `%USERPROFILE%\AppData\LocalLow\Jundroo\SimpleRockets 2\Mods\Test.sr2-mod`.
3. Relaunch Juno.
4. VAB 闁?Vizzy 闁?**My C# Expressions** 闁?**CREATE**.
5. The full-screen editor opens with the completion line and a complete template.
6. Type a prefix such as `Vz.G` and press **Tab**; Enter in the code area must add a newline.
7. Change the code, click **Compile**; status should say `Compile OK`.
8. Click **OK**; a definition block and call block appear.
9. Put the call block into a numeric slot; launch.
10. Delete the definition by dragging it to the trashcan; all calls should disappear first.

## Editor performance (large paste)

- `TMP_InputField` implements Ctrl+V with `Append(string)`, which in TMP 3.0.7 inserts the
  clipboard **one character at a time**: every character rebuilds the whole text string,
  raises `onValueChanged` and refreshes the label. Doing line splitting, syntax
  highlighting and TMP layout inside `onValueChanged` made a 1000-line paste quadratic
  (tens of minutes / an apparent freeze).
- `TmpInputFieldPastePatch` (bottom of `CodeEditorControl.cs`) intercepts multi-character
  `Append` calls for the code editor and inserts the whole clipboard with one
  `ReplaceRange` (`CodeEditorControl.InsertPastedText`); pasted tabs are expanded to four
  spaces and CRLF is normalized there.
- `HandleInputChanged` now only marks the text dirty; `FlushPendingTextChange` runs the
  line splitting / highlight / layout once per frame from `LateUpdate`. `GetLineColumn`
  flushes the same way so the status bar never shows a stale line.
- `GetHorizontalScrollable` skips `TMP_Text.preferredWidth` (a full TMP layout pass) when
  the longest line clearly fits the viewport; that call used to run on every keystroke.

## Coroutines (resumable waits)

An entry method can also return `IEnumerable<double>`. The mod keeps the iterator and calls
`MoveNext` once per frame, so `yield return` suspends and resumes at the same place: code
before the yield does not run again and local variables are preserved.

```csharp
using System.Collections.Generic;

public sealed class Flight
{
    public IEnumerable<double> Evaluate(IThreadContext ctx)
    {
        Launch();                 // once
        while (Agl < 60000.0)
        {
            Turn();               // once per frame
            yield return 0;       // wait one frame (yield return 2.0 = 2 seconds)
        }
        ctx.Craft.Inputs.Throttle = 0f;
    }
}
```

Use coroutine expressions in the square call block; do not mix `Vz.WaitUntil` into them.

## C# equivalents of native Vizzy blocks

`VizzyApi.dll` now also wraps the native blocks that used to be impossible from C#:

```csharp
// "Set craft [pitch/heading] to (degrees)" - nav sphere angles, player craft only.
Vz.SetNavPitch(ctx, 60.0);              // keep current heading
Vz.SetNavHeading(ctx, 90.0);            // keep current pitch
Vz.LockHeadingAngles(ctx, 60.0, 90.0);  // both at once

// One-line waits: when the condition is not met, the expression aborts at that line
// (an internal wait signal), the square call block stops the thread for this frame and
// re-runs the expression next frame. Code below the wait runs only after it is satisfied.
Vz.WaitUntil(ctx, ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0);

// Wait one frame / n seconds (0 = one frame).
Vz.WaitFrame(ctx);
Vz.WaitSeconds(ctx, 2.0);

While waiting, the whole `Evaluate` re-runs from the top, so code before the wait runs
every frame. Guard one-time work with `Vz.Once` (or a global variable), and do not wrap
waits in try/catch:

```csharp
if (Vz.Once(ctx, "launch")) { Launch(); }   // exactly once per program thread
Vz.WaitUntil(ctx, cond);                    // stop here until cond
AfterWait();                                // runs only once cond is true
Vz.ResetOnce(ctx, "launch");                // allow the one-time work again
```

## PID gains and PCI coordinates

The craft's attitude PID and the engine's PCI/coordinate conversions are wrapped by
`VizzyApi.dll`:

```csharp
// Active command pod attitude PID, the same data as the autopilot sliders.
// x = P, y = I, z = D. The game exposes pitch and roll only (there is no yaw setter).
Vz.SetPidPitch(ctx, 1.5, 0.2, 0.8);
Vz.SetPidRoll(ctx, 1.0, 0.1, 0.5);
Vector3d pitch = Vz.GetPidPitch(ctx);      // zero without an active command pod

// lat/lon (degrees) + altitude (m) <-> PCI position on the craft's parent planet
Vector3d pci = Vz.LatLongToPci(ctx, 45.0, 90.0, 1000.0);       // AGL
Vector3d pci2 = Vz.LatLongAslToPci(ctx, 45.0, 90.0, 1200.0);   // ASL
Vector3d ll = Vz.PciToLatLong(ctx, ctx.Craft.Data.Position);   // (lat, lon, AGL)

// craft-local <-> PCI. The vector versions only rotate; the point versions add or
// remove the craft's center-of-mass position.
Vector3d dir = Vz.LocalVectorToPci(ctx, Vector3.forward);
Vector3 local = Vz.PciVectorToLocal(ctx, dir);
Vector3d point = Vz.LocalPointToPci(ctx, Vector3.zero);
Vector3 back = Vz.PciPointToLocal(ctx, point);
```

The PID setters silently do nothing when the craft has no active command pod (verified in
`CraftService.SetPidGainsPitch/Roll`); the latitude/longitude conversions use
`CraftNode.Parent`, i.e. the planet the craft currently orbits.

## Known limitations

- No breakpoints/stepping; compile diagnostics + runtime exception logs only.
- Tab completion is a small fixed prefix list, not full IntelliSense; no syntax highlighting and no line numbers.
- Mono.CSharp compiles on the main thread; first compile can take a few hundred ms.
- Mono.CSharp dynamic assemblies cannot be unloaded; distinct source versions consume
  memory.
- `VizzyApi.dll` is built separately from `_tools/VizzyApi/Vz.cs`; rebuild it if `Vz` changes.
- User code is fully trusted: it can access `System.IO`, reflection, etc.
