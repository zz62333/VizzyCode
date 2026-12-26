# C# custom expression 闁?definition / call / compile test

This experiment follows the game's own **Custom Expression** model and compiles the
entered C# with Mono.CSharp:

- a definition block on the canvas stores the name, class name, entry method and the
  **complete C# source file**;
- the sidebar exposes a matching call block;
- deleting a definition that is still referenced by a call block is refused with the
  game's native "in use" message; the call blocks are kept. Delete the calls first;
- clicking the definition block opens a full-screen editor that can be reopened;
- the editor has Tab completion, a vertical scrollbar and a Compile button;
- definitions are compiled at flight start, and the call block executes the entry method.

## Toolbox categories

- The mod's own "我的 C# 表达式" category lists the C# call blocks and the CREATE button.
- C# definitions still live in `FlightProgram.CustomExpressions` (so the game's call and
  save logic is unchanged), but `VizzyUIController.UpdateCategory` is patched to
  temporarily omit `VZCodeCSharpExpression` entries while the built-in "自定义表达式"
  category is rebuilt. Native custom expressions are listed there as before; C#
  expressions are not.
- Deleting a C# definition follows the game's native rule: while any
  `CallCustomExpression` block references it, the game shows its "正在使用中" message and
  keeps everything. Delete the call blocks first, then delete the definition.

## Flight computer

Enable **Settings → MOD → VZCode → 轨道规划（测试内容）** to show the flight
computer at the bottom of the right-hand flight sidebar. It is off by default.
Closing the panel keeps guidance running. Applying the setting with the switch
off stops automatic launch and node execution, cancels any route search and
removes the button.

## Language and runtime errors

The title bar and **Settings → Mods → VZCode → 语言 / Language** control the mod language.
The first launch uses Chinese for a Chinese UI culture and English otherwise. Changing
language keeps the active editor, unsaved files, selection and undo state. Reopen Vizzy
to rebuild toolbox labels. Source, custom names and exception messages are preserved.

During flight the error card shows the source class, line and exception. Collapse its
header or dismiss it with ×. Click **Runtime** in the status bar to review or clear up
to 50 distinct errors from the current game session. A click jumps to the source if
the file still matches the compiled version. The compiler records statement offsets
while emitting flight assemblies. Frames without a usable offset show an unknown line.
Normal wait signals are ignored. Compiler problems remain in their own panel.

## Editor

The workbench uses a full-width status bar, a scrollable explorer and one tab for each
C# definition. The active tab has a blue top edge. A dot in a tab or explorer row marks
unsaved work. Switching tabs restores the selection, scroll offsets and undo history.
The title search box opens quick open when the window has room for it.
Use the mouse wheel or drag the vertical scrollbar to browse longer lists in quick
open and sidebar search. Quick open shows 12 rows at a time. Enter activates the
highlighted result, which stays in view when you scroll.

| Shortcut | Action |
| --- | --- |
| F1 | Open the searchable 快捷键 page from the code area |
| Ctrl+Tab / Ctrl+Shift+Tab | Cycle forward / backward through the program's C# files |
| Ctrl+B | Toggle the sidebar. Clicking the active explorer or search icon does the same |
| Ctrl+Shift+E | Show the explorer |
| Ctrl+Shift+O | Jump to a symbol in this file. Clicking the breadcrumb opens the same list |
| Ctrl+P | Search files, methods and commands. Start the query with `>` for commands |
| Ctrl+H | Open find with the replace row expanded |
| Ctrl+Shift+M | Toggle the last problem list |
| Ctrl+G | Go to a line. Clicking the status bar's line and column also works |
| Ctrl+Shift+[ / Ctrl+Shift+] | Fold / unfold the current code block |
| Alt+Z | Toggle word wrap |
| F12 / Ctrl+click | Go to the definition of an identifier |

Escape dismisses completion or find without restoring an earlier file's text.

Use the arrows next to line numbers to fold nested, multiline brace blocks. Click
the ellipsis in `{…}` to reopen one, or run **展开全部代码块** in the command
palette. Each tab keeps its own folds. Copying a whole block includes its hidden
code. Search and definition jumps expand the blocks that contain the target.

Open **快捷键** from the keyboard icon, the tutorial header or the command
palette. Search by key combination, group or action. Escape returns to the editor.

The **设置** gear and **Settings → MOD → VZCode** share the editor preferences.
The gear omits the flight computer option. Changes apply to the open editor and
are saved independently of the source files. Word wrap and automatic compilation
start enabled. Their status bar switches apply only to the open window.
Ctrl+Space and Tab still work when automatic suggestions are disabled.

Open **教程** from the activity bar or the command palette. The examples can be
copied into the body of the default Evaluate method.

Toggle word wrap with the status bar button or Alt+Z. It applies
to all tabs in the open editor. Wrapped lines retain their original line numbers
and saving or compiling preserves the source text.

Go to definition searches the current program's C# files, including unsaved
edits. It recognizes common declarations of types, methods, parameters, locals,
fields and properties. Choose among matching overloads with the arrow keys and
Enter. Lookup uses the editor's C# tokenizer. It cannot navigate into external
libraries and may miss complex types or chained member access.

- **Code area**: full file, from the first `using` to the final `}`; no hidden wrapper.
- **Enter / auto-indent**: inserts the selected completion while the suggestion popup is
  open; otherwise it inserts a newline and copies the current line's indentation. A line
  ending with `{`, `(` or `[` adds one 4-space level, Enter between an auto-paired `{}`,
  `()` or `[]` expands into a two-line block, and typing `}`, `)` or `]` on a
  whitespace-only line removes one level and reuses the matching closer instead of adding
  a duplicate. When a line has code followed by `{` (including an auto-paired `{}`), Enter
  moves `{` to its own line (Allman style, e.g. `public void Run()` / `{` / indented body /
  `}`); `(` and `[` stay at the end of the previous line. On a `//` or `///` comment line
  with content, Enter continues the comment with `// ` / `/// ` (an empty comment line
  exits the comment). The code input uses `lineType="MultiLineNewline"`, so Enter never
  submits/closes the dialog. TMP's own literal newline insertion is blocked for the code
  editor because the editor performs the edit itself (and duplicate Enter key-down events
  are swallowed, so one press inserts exactly one newline).
- **Smart Backspace**: pressing Backspace between an empty auto-paired pair (`()`, `[]`,
  `{}`, `""` or `''`) removes both characters at once.
- **Ctrl + /**: toggles `// ` comments on the current line or on every line touched by the
  selection; a mixed selection comments only the uncommented lines, and a fully commented
  selection is uncommented.
- **Ctrl + D**: duplicates the current line directly below (keeping the caret column) or,
  with a selection, duplicates the selected text and selects the copy.
- **Undo / redo**: Ctrl+Z / Ctrl+Y (Ctrl+Shift+Z also redoes) plus the 撤销 / 重做 title
  buttons. TMP_InputField has no undo stack, so the editor keeps its own snapshot history
  (200 steps / 4 MiB cap). Continuous typing, Backspace and Delete edits are coalesced
  into one step while the caret stays continuous; every programmatic edit (paste,
  completion, auto-pair, Enter/Allman, smart Backspace, Tab/block indent, Ctrl+/,
  Ctrl+D, snippet insertion) is its own step. Undo/redo restores both the text and the
  selection. Loading a different text resets the history; the name/class/method fields
  are not part of the undo stack.
- **Cancel / exit confirmation**: clicking 取消 always opens the game's native
  Okay/Cancel message dialog (dirty state warns that unsaved changes will be lost;
  clean state asks a simple exit confirmation). 继续编辑 or Escape returns to the editor;
  only 退出 / 放弃并退出 discards and closes. 保存 still saves and closes without a
  second prompt. If the message dialog cannot be created, the editor stays open rather
  than risking data loss.
- **Find / replace**: the title bar's 查找 button (left of 撤销) or Ctrl+F opens the
  in-editor find bar. A ▶/▼ arrow at the left of the find input expands/collapses the
  replace row. Ctrl+H expands it directly. The find/replace inputs use the configured editor font size minus 2 (clamped
  11-30 px), with the count/buttons sized proportionally and the bar/input geometry
  derived from that font size. F3 / Shift+F3 step through matches; Enter in the find
  field finds the next match and Enter in the replace field replaces the current match.
  `Aa` toggles case sensitivity and `W` toggles whole-word matching. All matches are
  highlighted in the syntax overlay via TMP `<mark>` spans (amber; the current match is
  red so the two are clearly different); the matched range is scrolled into view.
  Replace All is one undo step.
- **Global search / replace**: the activity bar's 搜索 view (or Ctrl+Shift+F) searches the
  current file or all classes (current editor text + pending drafts + definitions);
  results are grouped by class and clicking one switches class and selects the match.
  `Aa`/`W` toggle case/whole-word; 全部替换 replaces in the current scope. Replacing in the
  current class is one undo step; replacements in other classes are stored in their
  drafts (Save applies them, Cancel discards them).
- **Quick open / command palette / go to line**: Ctrl+P opens an overlay listing classes,
  their methods (from `CodeOutline`) and commands; Ctrl+Shift+P opens commands first; typing
  filters, Up/Down/Tab select, Enter/click activates, Esc closes. Ctrl+G opens a native
  input dialog and jumps to a line. Templates use the same overlay in template mode.
- **Class switcher**: the explorer's "C# 表达式" folder lists every C# definition of the
  program as a `ClassName.cs` row (selected row = current class, dot = pending edit).
  Clicking a row loads that class without closing the dialog. Edits are kept as
  per-class drafts; switching preserves the Problems panel/diagnostics. Save applies all
  pending drafts (through `VizzyBlockCreateUi.ApplyDefinition`), Cancel discards all of
  them, and Compile checks all pending drafts (including other classes) through
  `CSharpExpressionCompiler.CheckSources`. Clicking an error for another class switches
  to that class and jumps to the error line/column. Undo history is captured per class
  before switching and restored when switching back.
- **Outline / current function**: the 大纲 section is rebuilt from the editor text by
  `CodeOutline.Parse` and lists classes/structs/interfaces plus their methods and
  constructors in source order (multiline signatures, expression-bodied methods and
  abstract/interface declarations included; nested classes are indented). Clicking a row
  jumps to the declaration and the method under the caret is bold. The breadcrumb above
  the code shows the method containing the caret (the method segment is omitted when the
  caret is outside every method) instead of always showing the entry method. Both update
  as the caret or text changes. Fields, properties, events, delegates and local functions
  are not outlined.
- **Class actions and files**. The first row under the class list contains 新建 / 模板 /
  复制 / 删除. The second contains 导入 / 导出 / 批量导入. New, duplicate, template
  and import create a C# definition and Vizzy block immediately through
  `VizzyBlockCreateUi`. Use Vizzy undo to reverse them. Deletion requires confirmation
  and is blocked if the definition is still referenced or is the last one.
  导入 opens a single `.cs` file. 导出 saves the complete current editor text, including
  unsaved changes and folded code. 批量导入 reads the selected folder's top-level
  `.cs` files in filename order, skips invalid files and reports the counts.
  `CodeTemplates` holds 8 starter classes (basic, CSV telemetry logger, PID + telemetry,
  ascent/gravity turn, hover, vertical landing, orbit circularizer, MathNet demo);
  `{{CLASS}}`/`{{METHOD}}` are replaced with a unique class name and `Evaluate`.
- **Draft recovery / undo state**. While dirty, each program backs up its changes in
  `Application.persistentDataPath/UserData/DesignerTools/VZCode/drafts/<scope>.txt`
  at the configured interval and on unexpected close. Save/Cancel clears only the current
  backup. The editor keeps separate undo/redo stacks for each class in memory.
- **Format / live check / auto compile**: Shift+Alt+F (or the command palette) runs
  `CodeFormatter.Format` (4-space re-indent, trailing whitespace cleanup, blank-line
  collapse) as one undo step. `CodeDiagnostics.Check` runs after a 250 ms debounce and
  shows 括号/引号/块注释 problems in the status bar (normal/passed state). The status bar's
  自动编译 toggle enables a silent `CheckSources` pass after the configured idle time
  (1.2 seconds by default). It reports "通过" or the error count in the status bar.
  Use Ctrl+Enter for the full diagnostics.
- **Data folder**. The native file and folder dialogs start in
  `...\UserData\DesignerTools\VZCode`. The editor creates this directory and
  `telemetry/` on open. Backups go in the drafts subdirectory. New panels
  (search, quick open, class actions, live check/auto compile) derive their font
  sizes from the configured editor font (primary ≈ editor−2, secondary ≈ 74%, small ≈
  64%) instead of fixed small sizes, and their layouts were resized to match.
- **Matching bracket highlight**: the pair around the caret (open/close, including
  auto-paired `()`, `[]`, `{}`) is marked in light blue. The matcher skips comments,
  regular/verbatim/interpolated strings and char literals.
- **Clicking past the end of a line**: places a collapsed caret at the end of the line
  instead of letting TMP's double-click fallback select the last character. Typing right
  after clicking there appends to the line.
- **Scrolling** works in both directions. Use the wheel to move vertically and
  Shift+wheel or a horizontal trackpad gesture to move sideways. The bottom scrollbar
  appears when a line extends beyond the viewport. The editor uses TMP's measured line
  ends, including trailing spaces, and keeps a manual scroll in place until the caret moves.
- **Tab completion**: type a prefix and press Tab. The automatic popup waits for two
  characters, but an explicit Tab press also completes a one-character prefix. The popup
  lists C# keywords (the compiler's supported subset), identifiers from the edited file
  and the other C# definitions of the program (fields, locals, parameters, class names,
  and dotted member paths such as `ctx.Craft.Data.AltitudeAboveGroundLevel`), and the Vz
  API catalog. It opens next to the caret and is clamped to the code area. Up/Down selects
  a row, Tab/Enter inserts it, Esc dismisses it, and Ctrl+Space opens the list (common
  keywords when there is no prefix). Accepted completions leave the caret at the end of
  the inserted text. If the typed token is already complete (for example `return` or
  `ctx.Craft`), the first Tab closes the popup; further Tabs at the end of a token do
  nothing, so a completed word never gains trailing spaces. Tab only inserts four spaces
  when the caret is in the leading whitespace of a line; with a selection, Tab indents
  every selected line by one level and Shift+Tab outdents the selected lines (or the
  current line when the caret is collapsed), without adding trailing spaces to empty
  lines. TMP's literal tab/newline insertion is blocked for the code editor so repeated
  Tab/Enter key events cannot add spaces or extra blank lines either.
  Examples:
  - `v` -> `var`
  - `n` -> `new`
  - `pub` -> `public`
  - `ret` -> `return`
  - `awa` -> `await`
  - `zem` -> `ZEM_K` / `ZEMZEV` (identifiers in the program)
  - `ct` -> `ctx`
  - `ctx.Craft.Data.A` -> `ctx.Craft.Data.AltitudeAboveGroundLevel`
  - `Vz.G` -> `Vz.Get(ctx, "name")`
  - `Math.S` -> `Math.Sin(`
  - `ctx.Craft.T` -> `ctx.Craft.TotalTime`
  This is lightweight prefix completion (keywords, identifiers and API), not full
  IntelliSense.
- **Compile**: compiles the current source together with the program's other C#
  definitions and shows the diagnostics in the Problems panel and badge. Every error is
  labelled with its class file, for example `ZEMZEV.cs(12,5): error CS1002: ...`; errors
  for the class currently open are listed first, and the full list is written to
  `Player.log`. The panel scrolls through the full list. Closing it keeps the error badge
  available until the next successful compile. Clicking a located error switches to its class and jumps to its
  line/column; the row for the active class is red, other classes are warning orange.
  Rows with no location (for example a missing entry method) are still shown but cannot
  jump.

## Explorer snippets

- The explorer's "代码片段" catalog follows the native Vizzy category order:
  程序流程 / 运算符 / 载具指令 / 载具信息 / 事件 / 变量 / 列表 / 多功能显示屏 /
  自定义表达式, followed by 数学计算（MathNet） and 优化（ALGLIB）.
- Top-level categories and nested subgroups are collapsible. Subgroups follow the native
  block groups; for example 载具信息 contains 高度（AGL/ASL/ASF）、轨道（7 项）、大气、
  性能、燃料、导航、速度、输入、杂项、时间、名称、激活组、坐标转换、地形与射线.
  Top-level categories start expanded; the small subgroups start collapsed.
- The ALGLIB groups start expanded and include complete QP (box constraints and general
  linear constraints) and L-BFGS examples, plus notes on `minqpsetlc`'s `ct` signs,
  solver selection and `terminationtype` codes.
- The MathNet group starts expanded and covers matrices/vectors, statistics, cubic spline
  interpolation, Simpson integration, Brent root finding, FFT and degree/radian
  conversion, plus notes about the `System.Numerics.Vector<T>` naming conflict, flight
  allocation costs and the MathNet/ALGLIB split.
- Full-class templates (basic, CSV telemetry logger, PID + telemetry, ascent/gravity
  turn, hover, vertical landing, orbit circularizer, MathNet demo) live in
  `CodeTemplates` and are created as new classes from the class actions 模板 button or
  the command palette; they are not inserted into the current class.

## VZ variables

`Vz` is in `Assets/Plugins/VZCodeApi.dll` and is referenced by the compiled code. The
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
using System.Threading.Tasks;
using Assets.Scripts.Vizzy;
using ModApi.Craft.Program;
using UnityEngine;

public sealed class MyExpression
{
    public async Task<double> Evaluate(IThreadContext ctx)
    {
        await 0;                     // wait one frame
        return Vz.Get(ctx, "myVar");
    }
}
```

- **Class** = `MyExpression`, **Method** = `Evaluate`.
- The full source is compiled exactly as entered; no usings, namespace, class or method
  are added by the mod.
- The entry method must be public, take one `IThreadContext` parameter and return a value
  (`double` is normal; `ExpressionResult` also works). Async entry methods return
  `Task`/`Task<T>`; the MOD drives the returned task across frames.
- Mono.CSharp's language level is older than Roslyn's; simple C# 6/7 code is the target.
  `async`/`await`, `Task`, and extension-based awaiters were verified with the bundled
  Mono.CSharp.

## Bundled numerical libraries

- **ALGLIB 4.08 Free Edition** (`alglib408gpl_net2.dll`, GPLv2+): convex QP and L-BFGS
  optimization. Run _tools/PackageRelease.py to pair the mod with the matching
  upstream source archive, license texts and notices. Review licensing for the complete
  distribution before publishing.
- **Math.NET Numerics 5.0.0** (`MathNet.Numerics.dll`, MIT): matrices/linear algebra,
  statistics, interpolation, integration, root finding, special functions and FFT.
  Bundled in `Assets/Plugins/MathNet.Numerics` using the **net48** build
  (`lib/net48`), because it only references mscorlib / System / System.Core /
  System.Numerics / System.Runtime.Serialization (all shipped with the game) instead of
  the netstandard facade chain. `LICENSE.txt` and `README.txt` travel with the DLL.
  `MathNet.Filtering` is not included: its 0.7.0 package still references
  MathNet.Numerics 4.9.1 and would need version pinning or a rebuild.
- `Assets/ModData.asset` must list every bundled assembly in `_assemblies` (it now
  contains `MathNet.Numerics.dll` next to ALGLIB, Harmony, Mono.CSharp, VZCodeApi and `VZCode.dll`);
  otherwise the bytes are packed under `_ModAssets_` but the mod loader never loads the
  assembly and expression references fail. The MathNet DLL is verified offline with the
  same Mono.CSharp + Unity Mono: a Matrix solve + Statistics.Mean probe compiled and ran.
- `CSharpExpressionCompiler.AddReferences` explicitly references `System.Numerics` and
  `System.Runtime.Serialization` for MathNet, whitelists `MathNet.Numerics` when it is
  already loaded, and falls back to `Assembly.Load("MathNet.Numerics")` if the plugin was
  not loaded yet. User expressions can use the namespaces directly; the tutorial section
  starts at 【24】 and the editor snippets cover the common APIs.
- MathNet's managed provider is used (no MKL/CUDA native providers). Avoid
  `using System.Numerics;` together with `using MathNet.Numerics.LinearAlgebra;` in one
  file because `Vector<T>` becomes ambiguous; use `System.Numerics.Complex` explicitly.

## Why Mono.CSharp

Roslyn 4.8 worked offline, but its `System.Memory` dependency was replaced by Unity's
framework facades and was not packaged; the game then failed while scanning
`Microsoft.CodeAnalysis`. The final mod uses one `Mono.CSharp.dll` (about 1.35 MB) instead.

Final mod assemblies:

- `0Harmony.dll`
- `Mono.CSharp.dll`
- `VZCodeApi.dll`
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
10. With a call block on the canvas, delete the definition by dragging it to the trashcan;
    the native "自定义表达式...正在程序中使用,无法删除(N处引用)" message should appear and
    the call must remain. Delete the call first, then the definition deletes normally.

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
- `TmpInputFieldCaretScrollPatch` consumes TMP's `m_forceRectTransformAdjustment` and
  `m_isLastKeyBackspace` flags whenever it skips `AdjustRectTransformRelativeToViewport`
  (the wheel/scrollbar handlers clear them too) and suppresses TMP's caret reveal while the
  caret has not moved since the user scrolled. Leaving those one-shot flags set, or letting
  a delayed focus/caret render run after a scroll, caused the first scroll after opening
  the editor to snap the text back to the caret at line 1.
- Undo/redo: before-edits are snapshotted by the `Append(char)` / `Insert(char)` patches
  (typing), the `KeyPressed` patch (Backspace / Delete / Ctrl+X, only when our key handler
  declines the key) and `ReplaceRange` (all programmatic edits). `HandleInputChanged`
  records TMP-native changes; `LateUpdate` drops unused snapshots and refreshes the
  fallback snapshot. Stack/coalescing rules live in `UndoHistory.cs` and are covered by
  `_scratch/completion_check`.
- Search/bracket highlights are injected only into the visible syntax-overlay lines:
  `CodeEditorDecorations` rebuilds a line's `<color>`/`<noparse>` tags with nested
  `<mark=#...>` spans (search all/current and bracket marks), so the base highlighter and
  virtualized rendering stay unchanged. `SetSearchHighlights` and
  `UpdateBracketHighlight` bump `_syntaxVersion`, which makes `UpdateVisibleSyntaxLines`
  re-render the visible lines.
- `CodeSearch.FindAll`/`ReplaceAll` and `CodeBracketMatcher.TryFindMatchingPair` are pure
  helpers; the find-bar UI and Problems row list live in `CustomExpressionDialog`. The
  Problems rows are clickable buttons in a masked scroll area and parse
  `Class.cs(line,col)` annotations; `CodeEditorControl.JumpToPosition`/`RevealRange`
  scrolls the target line/character into view (including horizontal scroll) and focuses
  the editor with the caret at the error column.
- Multi-class editing keeps an `ExpressionDraft` (name/class/method/code) per definition
  in `CustomExpressionDialog`; the explorer's class list is rebuilt from
  `FlightProgram.CustomExpressions`. Save applies every pending draft through the
  `onApplyDefinition` callback (`VizzyBlockCreateUi.ApplyDefinition` now has an overload
  that resolves the target definition's block and still updates fields/calls when the
  block is not found); Cancel discards all drafts. Compile builds an explicit source list
  from the program definitions plus the current inputs/drafts and calls
  `CSharpExpressionCompiler.CheckSources`, so pending edits in other classes are checked
  too. `RelayoutExplorer` accounts for the number of class rows.
- `CodeOutline.cs` is a pure, dependency-free C# outline parser: it tokenizes while
  skipping line/block comments, preprocessor lines, regular/verbatim/interpolated/raw
  strings and char literals, maps braces, finds class/struct/interface/record bodies and
  parses their member declarations. It returns `OutlineEntry` records with the declaration
  range (to find the method at the caret) and name offset (click-to-jump); the dialog
  rebuilds the explorer rows only when the outline structure changes and otherwise just
  updates the active-method highlight. `CodeOutline.Parse`/`FindMethodAt` are covered by
  `_scratch/completion_check`.
- `TmpInputFieldPointerDownPatch` is a Postfix on `OnPointerDown`: if the click maps past
  the last character of the nearest line, it collapses the selection to the line end
  (empty lines use their start). This overrides TMP's double-click fallback that selected
  the last character and made typing replace it.
- DraftOwner captures the part passed to EditFlightProgram. Each VZCODE_DRAFTS_2
  backup has its scope in its filename and header. Only a unique match on the original
  name, class, method and code can receive a pending edit, including a rename. Writes
  use a temporary file in the same directory followed by replacement. `UndoHistory.CaptureState`/`RestoreState`
  and `CodeEditorControl.CaptureUndoState`/`RestoreUndoState` keep a per-class undo stack
  in the dialog (`_undoStates`).
- Quick open / command palette / template picker share one overlay built by
  `BuildQuickOpenPanel`: a filtered pooled-row list (`QuickOpenItem`, 12 visible rows,
  prefix-first filtering, Up/Down/Tab/Enter/Esc/click). `OpenQuickOpen` builds classes
  (`GetDefinitionList`), their methods via `CodeOutline`, and commands; templates come from
  `CodeTemplates.All`. The SEARCH sidebar view is rebuilt with scope buttons
  (当前文件/所有类), Aa/W, replace input and 全部替换; all-class searches use the effective
  code of every definition (current editor text, drafts, definitions) and result rows
  switch classes via `SwitchToDefinition` before jumping.
- Class actions call `VizzyBlockCreateUi.CreateDefinition` (now returns the new
  definition) and `VizzyBlockCreateUi.DeleteDefinition` (refuses when call blocks
  reference the expression or it is the last definition; removes the definition and calls
  `element.Destroy()`, then creates a Vizzy undo step). `CodeTemplates.Render` substitutes
  `{{CLASS}}`/`{{METHOD}}`. The game's `SFB.StandaloneFileBrowser` supplies the native
  open, save and folder dialogs. `ImportClassFile` uses `CodeOutline.Parse`, resolves
  class name conflicts and calls `CreateClassInternal` for each valid file.
  `ExportCurrentClass` writes UTF-8 without a BOM. The Windows save dialog confirms
  overwrites. `ShowConfirmationDialog` is also used by `DeleteCurrentClass`. It clears
  `_confirmDialog` on all paths and restores editor/find focus on cancel or completion.
- `CodeFormatter.cs` re-indents without touching non-leading code (4 spaces, closing
  brace dedent, case/default handling, comments/strings/preprocessor aware); Shift+Alt+F
  runs it as one `ReplaceRange` undo step. `CodeDiagnostics.cs` performs fast delimiter/
  string/comment checks and feeds the status-bar 实时检查 label after a 250 ms debounce.
  自动编译 runs a silent `CheckSources` after the configured delay and updates that label.
- The activity bar contains 资源管理器 / 搜索 / 设置 / 教程 / 快捷键.

## Async/await waits

Async entry methods return `Task` or `Task<T>`. The MOD detects the task, ticks its
scheduler once per frame with `ctx.DeltaTime`, and signals the square call block to wait
through the normal `Vz.RequestWait`/`BreakExecutionType.Wait` path. Local variables are
preserved and code before an `await` does not run again.

```csharp
using System.Threading.Tasks;

public sealed class Flight
{
    public async Task<double> Evaluate(IThreadContext ctx)
    {
        await Launch(ctx);          // wait for sub-coroutine
        await 0;                    // wait one frame
        await 2.0;                  // wait two seconds of game time
        await Vz.Until(() => Agl > 1000.0);
        return ctx.Craft.Data.AltitudeAboveGroundLevel;
    }

    private async Task Launch(IThreadContext ctx)
    {
        ctx.Craft.ActivateNextStage();
        await 1.0;
    }
}
```

- `await 0` / `await 2.0` use the `VzNumberAwaitExtensions.GetAwaiter` extensions in the
  global namespace of `VZCodeApi.dll`, so they work without an extra `using`. Zero/negative
  means one frame; a positive number means game seconds.
- `Vz.Until(Func<bool>)` checks the condition while suspended and resumes when it returns
  true. A lambda (or method group) is required because the condition must be re-evaluated
  every frame.
- Any async helper can be awaited and can return a value via `Task<T>`.
- Task continuations run on the expression scheduler's `SynchronizationContext`; do not
  use `ConfigureAwait(false)` in expression code.
- Do not mix the old context-based waits (`Vz.WaitUntil(ctx, ...)`, `Vz.WaitFrame(ctx)`,
  `Vz.WaitSeconds(ctx, ...)`) into async methods.
- Legacy iterator coroutines (`IEnumerable<double>` with `yield return 0`) are still
  accepted, but an iterator cannot return a value; new code should use async/await.

## C# equivalents of native Vizzy blocks

`VZCodeApi.dll` now also wraps the native blocks that used to be impossible from C#:

```csharp
// Heading commands follow the executing craft across staging and player switches.
// ctx.Craft.NavSphere is shared by the scene and follows the player.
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
`VZCodeApi.dll`:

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

- Breakpoints and stepping are unavailable. Runtime errors identify the failing statement when Mono supplies an IL offset.
- Tab completion is a lightweight keyword/identifier/API prefix list (it does not inspect
  comments or strings for syntax context), not full IntelliSense.
- Auto-indent, Allman-brace rewriting, comment continuation and Ctrl+/ are line-based;
  they do not parse string literals or block comments (a `{` or `//` inside a string can
  still trigger them).
- Undo/redo covers the code text and selection; the block name, class name and entry
  method fields are not part of the undo history.
- Find/replace is plain-text search (no regex); the find bar searches the current file,
  while the 搜索 sidebar view can search all classes and replace across the selected scope.
  Highlighting/counting is capped at 5,000 (Replace All still replaces all matches). The
  find bar overlays the top-right of the code area.
- Diagnostics remain from the last compile until Compile is pressed again; clicking an
  error maps its `Class.cs` name to the current class, a pending draft or a program
  definition (if the class was renamed after compiling, the row reports that it cannot be
  located).
- Undo history is per class and preserved across switches, but only while the dialog is
  open; restored drafts start with an empty undo stack. Vizzy-level undo steps are created
  when Save applies the drafts. Save applies every pending draft; Cancel discards them.
- New / template / duplicate / import / batch import / delete actions modify the Vizzy
  program immediately (Vizzy undoable). Delete asks for confirmation first; Cancel only
  discards text/field edits, not these creations/deletions.
- Use one class per file. Each import creates a single definition for the first class
  and uses its first non-constructor method as the entry. Files from previous versions
  remain available by selecting the existing `classes` folder in the file dialogs.
- Draft recovery uses the craft name, ancestry, parts and layout, owner part ID, program
  name and original C# definitions. Identical clones with the same identifiers cannot
  be distinguished. Changing the design or original code may prevent automatic recovery.
  Unattached programs have session-only keys. Old unscoped drafts.txt files stay on disk.
- Global replace in other classes is stored in their drafts (only the current class's
  replacement is an individual editor undo step); Cancel discards it.
- The formatter only re-indents and cleans whitespace; it does not reflow lines, split
  Allman braces, or reformat spacing inside expressions. Live diagnostics check
  delimiters, strings and comments. Multi-line strings and block comments keep their
  internal indentation, whitespace and line endings. Continuation alignment outside
  those spans is still based on brace depth.
- Editor checks cache diagnostics for 64 complete source sets. Mono cannot unload
  dynamic assemblies individually. After 128 automatic cache misses, further automatic
  compilations pause until explicitly resumed from the status bar. Ctrl+Enter still
  compiles on demand. Manual checks and new flight programs can still allocate assemblies.
- VizzyCode and earlier custom XML names are read aliases only. Resaving a program uses
  VZCode names and styles. Back up old designs before converting.
- Quick open filtering is prefix/contains (not fuzzy); methods come from `CodeOutline`, so
  the outline parser limitations also apply to quick open and template picker.
- The bracket matcher skips comments and ordinary/verbatim/interpolated strings and char
  literals, but treats `$"..."` interpolation holes and raw strings as string content.
- The outline parser is a lightweight declaration scanner, not a full C# parser: fields,
  properties, events, delegates, local functions and operators are not listed; expression
  bodies that contain block lambdas with semicolons are an edge case. If no class can be
  parsed (for example while the code is temporarily broken), the outline falls back to a
  single class row using the class-name field. The breadcrumb's class segment comes from
  the class-name field, even when the caret is inside a nested class.
- Identifier completion scans the current file on each token change. This is well under
  1 ms for a few hundred lines, but is linear in file size (a few ms for a 10k+ line
  file); the other C# definitions of the program are cached while the dialog is open.
- Mono.CSharp compiles on the main thread; first compile can take a few hundred ms.
- Mono.CSharp dynamic assemblies cannot be unloaded; distinct source versions consume
  memory.
- `VZCodeApi.dll` is built separately from `_tools/VZCodeApi/Vz.cs`; rebuild it if `Vz` changes.
- User code is fully trusted: it can access `System.IO`, reflection, etc.
