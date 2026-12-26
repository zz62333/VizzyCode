namespace Assets.Scripts.Vizzy
{
    using System.Collections;
    using Assets.Scripts.Vizzy.CodeUi;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public partial class CustomExpressionDialog
    {
        private Button _activeLessonTab;
        private RectTransform _activeLesson;

        private void BuildTutorialPage()
        {
            RectTransform menu = UiFactory.CreateImage(_tutorialPage, "Chapters", VsCodeTheme.SidebarBackground).rectTransform;
            menu.anchorMax = Vector2.up;
            menu.offsetMin = Vector2.zero;
            menu.offsetMax = new Vector2(180f, -52f);

            AddLesson(menu, L.T("第一次运行", "First run"), L.T("让第一条消息出现在飞行画面上", "Show a message in flight"),
                L.T("在 Vizzy 的「我的 C# 表达式」里点创建，取名「起飞提示」。点击画布上的定义块打开编辑器。已经在编辑器里了？也可以点资源管理器里的「新建」，保留自动生成的类名和入口方法。\n\n", "In Vizzy, open My C# Expressions and create a block named Launch. Click its definition on the canvas to open the editor. If you are already here, click New in Explorer. Keep the generated class and method names.\n\n") +
                L.T("复制下面的代码，按 Esc 返回编辑器。找到 Evaluate，只替换它的大括号里的内容，包括原来的 return 0.0;。保留文件开头的 using、类名和方法声明。", "Copy the example below and press Esc. In Evaluate, replace everything inside the braces, including return 0.0;. Keep the using directives, class and method declaration."),
                L.T("Vz.DisplayMessage(ctx, \"飞行程序已启动\", 3.0);\nreturn 1.0;", "Vz.DisplayMessage(ctx, \"Flight program started\", 3.0);\nreturn 1.0;"),
                L.T("编译、保存、接线", "Compile, save and connect"),
                L.T("1. 按 Ctrl + Enter 编译。看到「编译成功」后按 Ctrl + S，保存所有文件并回到 Vizzy。\n", "1. Press Ctrl + Enter. When compilation succeeds, press Ctrl + S to save all files and return to Vizzy.\n") +
                L.T("2. 从「我的 C# 表达式」拖出方形「执行」块，接在飞行开始事件下面。把同名的圆形表达式块拖进它的空槽。\n", "2. Drag the square Run block below the flight start event. Drop the matching round expression in its slot.\n") +
                L.T("3. 进入飞行。屏幕上方应出现「飞行程序已启动」，持续 3 秒。试着改掉引号里的文字，再飞一次。\n\n", "3. Start a flight. You should see “Flight program started” for three seconds. Change the message and try again.\n\n") +
                L.T("定义块保存代码。程序走到「执行」块时才会调用它。后面几章的示例也都用同样的方法替换 Evaluate 的内容。", "The definition stores your code. The Run block executes it. The next examples also replace the body of Evaluate."));

            AddLesson(menu, L.T("高度与返回值", "Altitude and results"), L.T("读取离地高度，返回一个数字", "Return altitude as a number"),
                L.T("把这个例子放进默认的 Evaluate 方法。ctx 是这次调用的上下文，ctx.Craft 可以访问当前载具。下面的代码读取离地高度，先显示整数米，再把原始数值交给 Vizzy。", "Paste this into Evaluate. The ctx parameter holds the current context. Use ctx.Craft to access the vehicle. This example displays rounded altitude above ground and returns the original value to Vizzy."),
                "double h = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                L.T("Vz.DisplayMessage(ctx, \"离地 \" + h.ToString(\"F0\") + \" 米\", 3.0);\n", "Vz.DisplayMessage(ctx, \"AGL \" + h.ToString(\"F0\") + \" m\", 3.0);\n") +
                "return h;",
                L.T("显示一次，还是拿它做计算？", "Display or calculate?"),
                L.T("只想看提示，就继续用方形「执行」块。要保留返回值，把圆形块放进 Vizzy 的数字赋值槽，再用这个变量做比较。每次求值都会重新运行这段代码。只要数值时，可以删掉显示消息的那一行。\n\n", "Use Run to see the message. To use the result, drop the round block into a numeric assignment and compare that variable. Each evaluation runs the code again. Remove the message line if you only need the number.\n\n") +
                L.T("离地高度会随地形变化。想读海拔，把 AltitudeAboveGroundLevel 换成 AltitudeAboveSeaLevel。也可以展开「代码片段 → 载具信息 → 高度」，点选需要的字段插到光标处。", "Ground altitude follows the terrain. Use AltitudeAboveSeaLevel for sea level. Open Snippets → Craft information → Altitude and click a field to insert it."));

            AddLesson(menu, L.T("变量与列表", "Variables and lists"), L.T("让两次调用共用一个计数器", "Share a counter between calls"),
                L.T("在 Vizzy 中把全局数字变量 demoCount 设为 0，然后连续执行两次这个表达式。每次调用都会读出上次的数字，加一，再写回原变量。", "Set the global number demoCount to 0 in Vizzy and run this expression twice. Each call reads the previous count, adds one and writes the new value."),
                "double n = Vz.GetGlobal(ctx, \"demoCount\") + 1.0;\n" +
                "Vz.SetGlobal(ctx, \"demoCount\", n);\n" +
                L.T("Vz.LogMessage(ctx, \"调用次数 \" + n);\n", "Vz.LogMessage(ctx, \"Call count \" + n);\n") +
                "return n;",
                L.T("第二次执行后，demoCount 应为 2", "After two runs demoCount should be 2"),
                L.T("方法里的 n 只在当前调用中使用。Vz.Get 与 Vz.Set 优先访问同名局部变量，找不到时才访问全局变量。需要明确读写全局值时，使用示例中的 GetGlobal 和 SetGlobal。\n\n", "The variable n lives for one call. Vz.Get and Vz.Set check locals before globals. Use GetGlobal and SetGlobal when you specifically want a global variable.\n\n") +
                L.T("要保留每次采样，可以先在 Vizzy 建一个空列表 samples，在 return 前加入 Vz.AddListItem(ctx, \"samples\", n);。用 Vz.GetListCount(ctx, \"samples\") 检查长度，长度大于 0 时才能用 Vz.GetListItem(ctx, \"samples\", 0) 读取第一项。", "To keep every sample, create an empty Vizzy list called samples. Add Vz.AddListItem(ctx, \"samples\", n); before return. Check Vz.GetListCount(ctx, \"samples\") is positive before reading Vz.GetListItem(ctx, \"samples\", 0)."));

            AddLesson(menu, L.T("等待与循环", "Waits and loops"), L.T("每隔一秒更新一次倒计时", "Update a countdown once a second"),
                L.T("保留默认的 public async Task<double> Evaluate(IThreadContext ctx) 声明，把圆形块放进「执行」块。下面的循环会依次显示 3、2、1，然后显示「完成」，再继续执行下一条 Vizzy 指令。", "Keep public async Task<double> Evaluate(IThreadContext ctx) and drop the round block into Run. The loop displays 3, 2, 1 and then “Done” before Vizzy continues."),
                "for (int i = 3; i > 0; i--)\n" +
                "{\n" +
                "    Vz.DisplayMessage(ctx, i.ToString(), 1.0);\n" +
                "    await 1.0;\n" +
                "}\n" +
                L.T("Vz.DisplayMessage(ctx, \"完成\", 2.0);\n", "Vz.DisplayMessage(ctx, \"Done\", 2.0);\n") +
                "return 0.0;",
                L.T("什么时候继续执行", "When does execution resume?"),
                L.T("await 0; 等到下一帧。await 1.0; 等待一秒游戏时间。要等到离地 100 米，可以写 await Vz.Until(() => ctx.Craft.Data.AltitudeAboveGroundLevel >= 100.0);。括号里的函数每帧重新读取高度。\n\n", "Use await 0; for the next frame and await 1.0; for one second of game time. To wait for 100 m above ground, use await Vz.Until(() => ctx.Craft.Data.AltitudeAboveGroundLevel >= 100.0);. This checks altitude every frame.\n\n") +
                L.T("如果载具一直达不到目标，下一条指令也会一直等待。需要超时退出时，把时间上限写进循环条件，并在循环内用 await 0; 让游戏继续更新。", "If the craft never reaches the target, execution will keep waiting. For a timeout, include a time limit in the loop condition and use await 0; inside the loop to let the game update."));

            AddLesson(menu, L.T("类与文件", "Classes and files"), L.T("整理一个包含多个类的程序", "Organize a program with multiple classes"),
                L.T("「块名称」决定 Vizzy 里显示的名字。「类名」要和源码中的 class 声明一致。「入口方法」默认是 Evaluate。共享计算可以放进工具类，把它的入口方法留空，再从其他类调用它的 public static 方法。\n\n", "Block name is the name in Vizzy. Class name must match the class declaration. The default entry method is Evaluate. For shared calculations, leave the helper class entry blank and call its public static methods from other classes.\n\n") +
                L.T("在「资源管理器」点「模板」可用示例新建一个类。点「复制」可另建一份再试改动。新建、复制、导入和删除会立即改变 Vizzy 画布，需要撤回时用 Vizzy 的撤销。正在被调用的类要先移除调用块，编辑器也会保留最后一个类。", "In Explorer, use Templates for an example or Copy to try changes in another file. Creating, copying, importing or deleting a class changes the canvas immediately. Undo these actions in Vizzy. Remove calls before deleting a class. Keep at least one class."),
                null, L.T("保存、备份与导出", "Save, back up and export"),
                L.T("标签上的圆点表示有修改。Ctrl + Tab 在文件间切换，Ctrl + S 一次保存全部修改并关闭。取消退出会放弃未保存的文字。意外中断后，打开同一载具、部件和程序，编辑器会尝试恢复与原代码匹配的草稿。\n\n", "A dot on a tab marks unsaved changes. Ctrl + Tab switches files. Ctrl + S saves all edits and closes the editor. Cancel discards edits on exit. After a crash, reopen the same craft, part and program to recover matching drafts.\n\n") +
                L.T("「导出」把当前文件连同未保存的编辑写成 .cs 文件。「批量导入」只读取所选文件夹这一层的 .cs 文件。按 Ctrl + Shift + P 搜索「打开 VZCode 数据文件夹」，可以找到草稿和记录模板写出的 CSV 文件。", "Export writes the current .cs file with unsaved edits. Import folder reads .cs files directly in the chosen folder. Press Ctrl + Shift + P and search for Open VZCode data folder to find drafts and CSV logs."));

            AddLesson(menu, L.T("编辑与导航", "Editing and navigation"), L.T("从一处调用找到代码的定义", "Find a definition from a call"),
                L.T("按 Ctrl + P，输入类名或方法名并回车。只想浏览当前文件，可以点代码上方的路径或按 Ctrl + Shift + O。把光标放到标识符上按 F12，或按住 Ctrl 单击它。找到多个声明时，用方向键选择，再按回车。\n\n", "Press Ctrl + P, type a class or method and press Enter. Click the path above the code or press Ctrl + Shift + O to browse this file. Press F12 on an identifier or Ctrl + click it. Choose among matches with the arrow keys and Enter.\n\n") +
                L.T("Ctrl + F 查找当前文件，Ctrl + H 展开替换。按 Ctrl + Shift + F 可搜索所有类。替换前先检查搜索范围和匹配结果，跨文件的修改也会随 Ctrl + S 一起保存。", "Ctrl + F finds text in this file. Ctrl + H shows Replace. Ctrl + Shift + F searches all classes. Check the scope and matches before replacing. Ctrl + S also saves edits in other files."),
                null, L.T("补全、折叠与设置", "Suggestions, folding and settings"),
                L.T("输入 Vz. 后按 Ctrl + 空格，使用上下方向键选择，按 Tab 接受。行号旁的箭头可以折叠代码。复制整个折叠块仍会带上隐藏内容。Shift + Alt + F 可整理缩进。\n\n", "Type Vz. and press Ctrl + Space. Use the arrow keys and Tab to accept a suggestion. Fold code with the arrows beside line numbers. Copying a folded block includes hidden text. Shift + Alt + F formats indentation.\n\n") +
                L.T("左侧齿轮可以调整字号、滚轮行数、输入辅助、自动编译和草稿间隔。自动编译每做 128 次新检查就会暂停。按 Ctrl + Enter 可手动编译，点底部状态栏可重新开启自动编译或切换自动换行。按 F1 可按键名或功能搜索快捷键。", "The gear opens settings for text size, scrolling, typing, compilation and draft backups. Automatic compilation pauses after 128 new builds. Press Ctrl + Enter to compile manually. Use the status bar to resume or toggle wrapping. Press F1 to search shortcuts."));

            AddLesson(menu, L.T("编译与排错", "Troubleshooting"), L.T("从第一条错误开始修复", "Start with the first error"),
                L.T("按 Ctrl + Enter 检查整个程序，包括其他标签中还没保存的代码。点击「问题」面板里的第一条错误，编辑器会跳到对应文件和位置。先看该行及上一行是否漏了分号、引号或右括号，再重新编译。Ctrl + Shift + M 可以收起或展开面板。\n\n", "Ctrl + Enter checks all files, including unsaved edits. Click the first error in Problems to jump to the source. Check that line and the previous one for a missing semicolon, quote or bracket. Compile again. Ctrl + Shift + M toggles Problems.\n\n") +
                L.T("提示「类不存在」时，对照左侧类名和 class 后面的名字，检查大小写。提示「方法不存在」时，确认入口方法是 public，接收一个 IThreadContext 参数，并且有返回值。使用 await 时保留 async 和 Task<double>。", "For a missing class, match the class name and capitalization. The entry method must be public, accept one IThreadContext and return a value. Keep async and Task<double> when using await."),
                null, L.T("编译成功，飞行时却没看到消息", "Compiled but no message in flight?"),
                L.T("先点状态栏的「运行错误」查看飞行中的异常。检查修改是否已保存，再从事件沿指令向下看，确认「执行」槽中放的是正确的圆形块。可以在 Evaluate 第一行加上 Vz.LogMessage(ctx, \"进入入口方法\");，到当前程序的日志里查看。\n\n", "Open Runtime in the status bar to check for exceptions. Confirm that you saved your edits and connected the right expression to Run. Add Vz.LogMessage(ctx, \"Entry reached\"); at the start of Evaluate and check the program log.\n\n") +
                L.T("如果能看到入口日志，在等待语句前后各加一条不同的日志。只有前一条出现时，检查等待条件是否能满足，以及条件里读到的变量是不是预期的那个。", "If the entry appears, log a different message before and after the wait. If only the first appears, check the condition and the variable it reads."));

            AddLesson(menu, L.T("Vz 接口速查", "Vz quick reference"), L.T("从 Vizzy 数据到 C#", "From Vizzy data to C#"),
                L.T("数字用 Vz.Get / Set，文本用 GetText / SetText，向量用 GetVector / SetVector。第一个参数传 ctx，第二个传变量名，写入时再传新值。全局文本用 GetGlobalText / SetGlobalText。\n\n", "Use Vz.Get / Set for numbers, GetText / SetText for text and GetVector / SetVector for vectors. Pass ctx first, then the variable name and any new value. Use GetGlobalText / SetGlobalText for global text.\n\n") +
                L.T("GetList 适合只读遍历。AddListItem、SetListItem、RemoveListItemAt 和 ClearList 会通知 Vizzy 列表已变。用 GetMutableList 直接修改列表后，记得调用 MarkListModified。\n\n", "Use GetList for reading. AddListItem, SetListItem, RemoveListItemAt and ClearList notify Vizzy of changes. Call MarkListModified after direct edits with GetMutableList.\n\n") +
                L.T("Vz.CallNumber(ctx, \"高度\") 通过块名称调用一个立即返回数字的表达式。Vz.Call 可取得完整结果。避免让表达式直接或间接调用自己。", "Vz.CallNumber(ctx, \"Altitude\") calls a block by name for an immediate numeric result. Vz.Call returns the full result. Avoid direct or indirect recursion."),
                null, L.T("飞行、坐标与日志", "Flight, coordinates and logging"),
                L.T("DisplayMessage 在屏幕显示消息。LogMessage 写入当前程序日志。LogFlight 追加飞行日志。LogFlightUpdate 用同一个键更新已有条目，适合重复采样。\n\n", "DisplayMessage shows a message. LogMessage writes to the program log. LogFlight adds a flight log entry. LogFlightUpdate reuses a key to update an entry for repeated samples.\n\n") +
                L.T("LockHeading 接收方向，LockHeadingToward 接收目标位置。UnlockHeading 解除锁定。LatLongToPci 与 PciToLatLong 使用离地高度，带 Asl 的版本使用海拔。转换位置用 LocalPointToPci，转换方向用 LocalVectorToPci。\n\n", "LockHeading takes a direction, LockHeadingToward a position. UnlockHeading releases the lock. LatLongToPci and PciToLatLong use altitude above ground. Asl variants use sea level. Use LocalPointToPci for positions and LocalVectorToPci for directions.\n\n") +
                L.T("在「代码片段」展开对应分类可插入调用写法。数学计算和优化示例分别在 MathNet 和 ALGLIB 分组下，插入后把示例变量换成自己的数据。", "Expand a group under Snippets to insert an example. Look under MathNet for calculations and ALGLIB for optimization. Replace the sample variables with your data."));
        }

        private void AddLesson(RectTransform menu, string name, string title, string intro, string code,
            string subheading, string notes)
        {
            int index = menu.childCount;
            var tab = UiFactory.CreateButton(menu, name, name, VsCodeTheme.UiFont, 13f,
                Transparent, VsCodeTheme.HoverBackground, VsCodeTheme.TextPrimary, null);
            SetTopLeft((RectTransform)tab.transform, 8f, 10f + index * 42f, 164f, 38f);
            var label = tab.GetComponentInChildren<TMP_Text>(true);
            label.fontSizeMax = 16f;
            label.alignment = TextAlignmentOptions.Left;
            label.text = (index + 1).ToString("00") + "   " + name;

            // Keep each chapter's scroll position and only build its contents on first use.
            RectTransform lesson = null;
            void Open()
            {
                if (_activeLessonTab == tab) return;
                if (_activeLessonTab != null)
                {
                    SelectReferenceTab(_activeLessonTab, false);
                    _activeLesson.gameObject.SetActive(false);
                }
                if (lesson == null)
                {
                    lesson = UiFactory.CreateRect(name, _tutorialPage);
                    lesson.offsetMin = new Vector2(180f, 0f);
                    RectTransform content;
                    var scroll = CreateScrollArea(lesson, 52f, 6f, out content);
                    scroll.verticalScrollbar = CreateListScrollbar(lesson, 52f, 6f, Scrollbar.Direction.BottomToTop);
                    scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                    scroll.scrollSensitivity = 54f;
                    scroll.inertia = false;
                    var layout = content.GetComponent<VerticalLayoutGroup>();
                    layout.padding = new RectOffset(24, 32, 22, 24);
                    layout.spacing = 14f;
                    AddLessonText(content, title, 23f, VsCodeTheme.TextBright);
                    AddLessonText(content, intro, 16f, VsCodeTheme.TextPrimary);
                    if (code != null) AddLessonExample(content, code);
                    AddLessonText(content, subheading, 19f, VsCodeTheme.CodeVariable);
                    AddLessonText(content, notes, 16f, VsCodeTheme.TextPrimary);
                }
                _activeLesson = lesson;
                _activeLessonTab = tab;
                lesson.gameObject.SetActive(true);
                SelectReferenceTab(tab, true);
            }
            tab.onClick.AddListener(Open);
            if (index == 0) Open();
        }

        private static void AddLessonText(RectTransform content, string text, float size, Color color)
        {
            var label = UiFactory.CreateText(content, "Lesson Text", text, VsCodeTheme.UiFont, size,
                color, TextAlignmentOptions.TopLeft, false);
            label.richText = false;
            label.enableWordWrapping = true;
            label.lineSpacing = 6f;
        }

        private void AddLessonExample(RectTransform content, string code)
        {
            var header = UiFactory.CreateRect("Example", content);
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
            var caption = UiFactory.CreateText(header, "Caption", L.T("C#   /   Evaluate 方法体", "C#   /   Evaluate body"), VsCodeTheme.UiFont,
                15f, VsCodeTheme.CodeVariable, TextAlignmentOptions.Left, false);
            caption.rectTransform.offsetMax = new Vector2(-120f, 0f);
            Button copy = UiFactory.CreateButton(header, "Copy", L.T("复制代码", "Copy code"), VsCodeTheme.UiFont, 12f,
                VsCodeTheme.SelectedBackground, VsCodeTheme.Accent, VsCodeTheme.TextBright, null);
            PlaceRight((RectTransform)copy.transform, 0f, 0f, 108f, 32f);
            copy.onClick.AddListener(() => StartCoroutine(CopyLessonExample(copy, code)));

            var background = UiFactory.CreateImage(content, "Code Block", VsCodeTheme.SidebarBackground);
            var layout = background.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            var example = UiFactory.CreateText(background.transform, "Code", CSharpHighlighter.Highlight(code),
                VsCodeTheme.CodeFont, 16f, VsCodeTheme.CodeText, TextAlignmentOptions.TopLeft, false);
            example.enableWordWrapping = true;
        }

        private static IEnumerator CopyLessonExample(Button copy, string code)
        {
            GUIUtility.systemCopyBuffer = code;
            var label = copy.GetComponentInChildren<TMP_Text>(true);
            label.text = L.T("已复制", "Copied");
            yield return new WaitForSecondsRealtime(1.5f);
            label.text = L.T("复制代码", "Copy code");
        }
    }
}
