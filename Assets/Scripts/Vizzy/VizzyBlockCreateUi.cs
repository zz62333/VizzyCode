namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Text;
    using Assets.Scripts.Vizzy.UI;
    using Assets.Scripts.Vizzy.UI.Elements;
    using HarmonyLib;
    using ModApi;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;
    using ModApi.Ui;
    using UnityEngine;
    using UnityEngine.EventSystems;

    /// <summary>
    /// Fills the "VZCode C# Expressions" category with call blocks for every C# expression
    /// definition in the program, shows the CREATE button in that category, and hides C#
    /// definitions from the game's built-in "Custom Expressions" category.
    /// </summary>
    [HarmonyPatch(typeof(VizzyUIController), "UpdateCategory", new Type[] { typeof(string) })]
    internal static class VizzyBlockCategoryPatch
    {
        private static readonly FieldInfo CustomExpressionsField = typeof(FlightProgram).GetField(
            "_customExpressions",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private sealed class HiddenExpressionsState
        {
            public FlightProgram Program;
            public List<CustomExpression> Saved;
        }

        internal static bool IsCustomCategoryActive { get; private set; }

        private static void Prefix(
            VizzyUIController __instance,
            string categoryId,
            out HiddenExpressionsState __state)
        {
            __state = null;
            IsCustomCategoryActive = categoryId == VizzyBlockRegistration.CSharpExpressionCategoryName;
            if (IsCustomCategoryActive)
            {
                try
                {
                    PopulateCategory(__instance);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[VZCode] Failed to populate the C# expression category: " + ex);
                }

                return;
            }

            if (categoryId == VizzyBlockRegistration.NativeCustomExpressionsCategoryName)
            {
                try
                {
                    __state = HideCSharpExpressionsFromNativeCategory(__instance);
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        "[VZCode] Failed to hide C# expressions from the native category: " + ex);
                }
            }
        }

        private static void Postfix(
            VizzyUIController __instance,
            string categoryId,
            HiddenExpressionsState __state)
        {
            if (categoryId == VizzyBlockRegistration.NativeCustomExpressionsCategoryName)
            {
                RestoreNativeCustomExpressions(__state);
                return;
            }

            if (!IsCustomCategoryActive)
            {
                return;
            }

            try
            {
                ShowCreateButton(__instance);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to show the C# expression create button: " + ex);
            }
        }

        /// <summary>
        /// Restores the program's expression list even if the game's UpdateCategory throws.
        /// </summary>
        private static Exception Finalizer(
            Exception __exception,
            HiddenExpressionsState __state)
        {
            RestoreNativeCustomExpressions(__state);
            return __exception;
        }

        /// <summary>
        /// Temporarily removes C# definitions from FlightProgram.CustomExpressions while the
        /// native Custom Expressions category is rebuilt, so only native custom expressions
        /// are listed there. The original list instance is restored in the postfix/finalizer.
        /// </summary>
        private static HiddenExpressionsState HideCSharpExpressionsFromNativeCategory(
            VizzyUIController controller)
        {
            if (CustomExpressionsField == null)
            {
                return null;
            }

            VizzyUIScript vizzyUI = controller == null ? null : controller.VizzyUI;
            FlightProgram program = vizzyUI == null ? null : vizzyUI.FlightProgram;
            return HideCSharpExpressions(program);
        }

        /// <summary>
        /// Replaces the backing expression list with a copy that excludes C# definitions.
        /// </summary>
        private static HiddenExpressionsState HideCSharpExpressions(FlightProgram program)
        {
            if (CustomExpressionsField == null || program == null)
            {
                return null;
            }

            List<CustomExpression> current =
                CustomExpressionsField.GetValue(program) as List<CustomExpression>;
            if (current == null || !current.Any(x => x is VZCodeCSharpExpression))
            {
                return null;
            }

            HiddenExpressionsState state = new HiddenExpressionsState
            {
                Program = program,
                Saved = current
            };
            CustomExpressionsField.SetValue(
                program,
                current.Where(x => !(x is VZCodeCSharpExpression)).ToList());
            return state;
        }

        private static void RestoreNativeCustomExpressions(HiddenExpressionsState state)
        {
            if (state == null ||
                state.Program == null ||
                state.Saved == null ||
                CustomExpressionsField == null)
            {
                return;
            }

            try
            {
                CustomExpressionsField.SetValue(state.Program, state.Saved);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to restore the custom expression list: " + ex);
            }
        }

        private static void PopulateCategory(VizzyUIController controller)
        {
            VizzyToolbox.NodeCategory category =
                controller.VizzyUI.Toolbox.GetCategory(VizzyBlockRegistration.CSharpExpressionCategoryName);
            if (category == null)
            {
                return;
            }

            category.Nodes.Clear();

            List<VZCodeCSharpExpression> definitions = controller.VizzyUI.FlightProgram.CustomExpressions
                .OfType<VZCodeCSharpExpression>()
                .OrderBy(x => x.Name)
                .ToList();

            // One generic square block with an empty slot. Drop the desired round class
            // block into the slot.
            category.Nodes.Add(new VZCodeCSharpCall());

            foreach (VZCodeCSharpExpression definition in definitions)
            {
                CallCustomExpression call = new CallCustomExpression
                {
                    Call = definition.Name,
                    Style = VizzyBlockRegistration.CSharpCallBlockStyleId
                };
                call.InitializeExpressions(new ProgramExpression[0]);
                category.Nodes.Add(call);
            }
        }

        private static void ShowCreateButton(VizzyUIController controller)
        {
            PropertyInfo property = typeof(VizzyUIController).GetProperty(
                "CreateType",
                BindingFlags.Instance | BindingFlags.NonPublic);

            if (property == null)
            {
                return;
            }

            object instructionType = Enum.Parse(property.PropertyType, "Instruction");
            property.SetValue(controller, instructionType, null);
        }
    }

    /// <summary>
    /// Opens the C# expression definition window from the category's CREATE button.
    /// </summary>
    [HarmonyPatch(typeof(VizzyUIController), "OnButtonCreateClicked", new Type[0])]
    internal static class VizzyBlockCreateButtonPatch
    {
        private static bool Prefix(VizzyUIController __instance)
        {
            if (!VizzyBlockCategoryPatch.IsCustomCategoryActive)
            {
                return true;
            }

            VizzyUIScript vizzyUI = __instance.VizzyUI;
            try
            {
                ModApi.Ui.InputDialogScript dialog =
                    Game.Instance.UserInterface.CreateInputDialog(vizzyUI.ProgramTransform.root);
                dialog.MessageText = L.T("C# 表达式名称", "C# expression name");
                dialog.InputPlaceholderText = L.T("我的 C# 表达式", "My C# Expression");
                dialog.InputText = VizzyBlockRegistration.CSharpExpressionDefaultName;
                dialog.OkayButtonText = L.T("创建", "Create");
                dialog.CancelButtonText = L.T("取消", "Cancel");
                dialog.MaxLength = 64;
                dialog.InvalidCharacters.AddRange(VizzyBlockCreateUi.InvalidNameCharacters);
                dialog.OkayClicked += delegate(ModApi.Ui.InputDialogScript d)
                {
                    VZCodeCSharpExpression created = VizzyBlockCreateUi.CreateDefinition(
                        vizzyUI, d.InputText, out bool nameExists);
                    if (nameExists)
                    {
                        Game.Instance.UserInterface.CreateMessageDialog().MessageText =
                            Locale.GetString("Vizzy.UI.CreateCustomExpression.NameExists");
                    }
                    else if (created != null)
                    {
                        d.Close();
                    }
                };
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to show the expression name dialog: " + ex);
            }

            return false;
        }
    }

    /// <summary>
    /// Clicking a C# expression definition block (without dragging) opens its editor.
    /// Calls are ordinary CallCustomExpression blocks and are not affected.
    /// </summary>
    [HarmonyPatch(typeof(BlockElementScript), "OnPointerClick")]
    internal static class VizzyExpressionClickPatch
    {
        private static void Postfix(BlockElementScript __instance, PointerEventData eventData)
        {
            Vector2 delta = eventData.position - eventData.pressPosition;
            if (delta.magnitude > 10f)
            {
                return;
            }

            ExpressionElementScript element = __instance as ExpressionElementScript;
            if (element == null)
            {
                return;
            }

            VZCodeCSharpExpression definition = element.Expression as VZCodeCSharpExpression;
            if (definition == null)
            {
                return;
            }

            if (!element.RectTransform.IsChildOf(element.VizzyUI.ProgramTransform))
            {
                return;
            }

            VizzyUIScript vizzyUI = element.VizzyUI as VizzyUIScript;
            CustomExpressionDialog.Show(
                definition,
                delegate(string name, string className, string methodName, string code)
                {
                    VizzyBlockCreateUi.ApplyDefinition(element, definition, name, className, methodName, code);
                },
                element.VizzyUI.ProgramTransform.root,
                element.VizzyUI.FlightProgram,
                delegate(
                    VZCodeCSharpExpression target,
                    string name,
                    string className,
                    string methodName,
                    string code)
                {
                    VizzyBlockCreateUi.ApplyDefinition(
                        vizzyUI,
                        target,
                        name,
                        className,
                        methodName,
                        code);
                },
                delegate(string name, string className, string methodName, string code)
                {
                    return VizzyBlockCreateUi.CreateDefinition(
                        vizzyUI, name, out _, className, methodName, code);
                },
                delegate(VZCodeCSharpExpression target)
                {
                    return VizzyBlockCreateUi.DeleteDefinition(vizzyUI, target);
                });
        }
    }

    /// <summary>
    /// Creates and edits C# expression definitions.
    /// </summary>
    internal static class VizzyBlockCreateUi
    {
        internal const string InvalidNameCharacters = "()[]{}|";
        internal const int MaxNameLength = 40;
        private static int _spawnIndex;

        public static VZCodeCSharpExpression CreateDefinition(
            VizzyUIScript vizzyUI,
            string requestedName,
            out bool nameExists,
            string className = null,
            string methodName = "Evaluate",
            string code = null)
        {
            nameExists = false;
            if (vizzyUI == null || vizzyUI.FlightProgram == null)
            {
                return null;
            }

            string input = requestedName?.Trim();
            string name = Sanitize(input);
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            // Older blocks can have names that would be shortened or filtered today.
            var comparer = StringComparer.CurrentCultureIgnoreCase;
            nameExists = vizzyUI.FlightProgram.CustomExpressions.Any(expression =>
                comparer.Equals(expression.Name, name) || (input != name && comparer.Equals(expression.Name, input)));
            if (nameExists)
            {
                return null;
            }

            if (className == null)
            {
                className = MakeUniqueClassName(vizzyUI, input);
                code = CustomExpressionDialog.BuildDefaultCode(className, methodName);
            }

            VZCodeCSharpExpression definition = new VZCodeCSharpExpression
            {
                Name = name,
                Format = name,
                CallFormat = name,
                ClassName = NormalizeIdentifier(className, "MyExpression"),
                MethodName = NormalizeMethodName(methodName),
                Code = code ?? string.Empty
            };

            vizzyUI.FlightProgram.AddCustomExpression(definition);

            BlockElementScript block = vizzyUI.CreateElementForNode(definition);
            block.RectTransform.anchoredPosition = NextPosition(vizzyUI);
            block.OnChildSizeChanged();
            vizzyUI.CreateUndoStep("create-csharp-expression");
            Refresh(vizzyUI);
            CSharpExpressionCompiler.SetProgram(vizzyUI.FlightProgram);
            return definition;
        }

        /// <summary>
        /// Removes a C# expression definition and its block. Returns null on success or a
        /// user-facing error message (for example when call blocks still reference it).
        /// </summary>
        public static string DeleteDefinition(
            VizzyUIScript vizzyUI,
            VZCodeCSharpExpression definition)
        {
            if (vizzyUI == null || definition == null || vizzyUI.FlightProgram == null)
            {
                return L.T("找不到要删除的表达式。", "Expression not found.");
            }

            if (vizzyUI.FlightProgram.CustomExpressions.Count <= 1)
            {
                return L.T("至少保留一个 C# 表达式。", "Keep at least one C# expression.");
            }

            if (vizzyUI.ProgramTransform != null)
            {
                foreach (BlockElementScript block in vizzyUI.ProgramTransform.GetComponentsInChildren<BlockElementScript>())
                {
                    ExpressionElementScript callElement = block as ExpressionElementScript;
                    CallCustomExpression call = callElement == null
                        ? null
                        : callElement.Expression as CallCustomExpression;
                    if (call != null &&
                        string.Equals(call.Call, definition.Name, StringComparison.Ordinal))
                    {
                        return L.T("该表达式正在被调用（", "Remove the calls to ") + definition.Name + L.T("），请先删除调用块。", " before deleting it.");
                    }
                }
            }

            ExpressionElementScript element = FindDefinitionElement(vizzyUI, definition);
            vizzyUI.FlightProgram.RemoveCustomExpression(definition);
            if (element != null)
            {
                element.Destroy();
            }

            vizzyUI.CreateUndoStep("delete-csharp-expression");
            Refresh(vizzyUI);
            CSharpExpressionCompiler.SetProgram(vizzyUI.FlightProgram);
            return null;
        }

        public static void ApplyDefinition(
            ExpressionElementScript element,
            VZCodeCSharpExpression definition,
            string requestedName,
            string className,
            string methodName,
            string code)
        {
            if (element == null || definition == null)
            {
                return;
            }

            VizzyUIScript vizzyUI = element.VizzyUI as VizzyUIScript;
            ApplyDefinition(
                vizzyUI,
                element,
                definition,
                requestedName,
                className,
                methodName,
                code);
        }

        /// <summary>
        /// Applies edits to any C# definition of the program, resolving its block element if
        /// it is currently in the Vizzy editor. Used by the editor's class switcher so that
        /// several classes can be edited before Save.
        /// </summary>
        public static void ApplyDefinition(
            VizzyUIScript vizzyUI,
            VZCodeCSharpExpression definition,
            string requestedName,
            string className,
            string methodName,
            string code)
        {
            if (vizzyUI == null || definition == null)
            {
                return;
            }

            ApplyDefinition(
                vizzyUI,
                FindDefinitionElement(vizzyUI, definition),
                definition,
                requestedName,
                className,
                methodName,
                code);
        }

        public static ExpressionElementScript FindDefinitionElement(
            VizzyUIScript vizzyUI,
            VZCodeCSharpExpression definition)
        {
            if (vizzyUI == null || vizzyUI.ProgramTransform == null || definition == null)
            {
                return null;
            }

            foreach (BlockElementScript block in vizzyUI.ProgramTransform.GetComponentsInChildren<BlockElementScript>())
            {
                ExpressionElementScript element = block as ExpressionElementScript;
                if (element != null && ReferenceEquals(element.Expression, definition))
                {
                    return element;
                }
            }

            return null;
        }

        private static void ApplyDefinition(
            VizzyUIScript vizzyUI,
            ExpressionElementScript element,
            VZCodeCSharpExpression definition,
            string requestedName,
            string className,
            string methodName,
            string code)
        {
            if (vizzyUI == null || definition == null)
            {
                return;
            }

            string oldName = definition.Name;
            string newName = MakeUnique(vizzyUI, Sanitize(requestedName), oldName);

            definition.Name = newName;
            definition.Format = newName;
            definition.CallFormat = newName;
            definition.ClassName = NormalizeIdentifier(className, "MyExpression");
            definition.MethodName = NormalizeMethodName(methodName);
            definition.Code = code ?? string.Empty;

            if (element != null)
            {
                element.Format = newName;
                vizzyUI.NodeBuilder.RebuildChildren(element);
                element.LayoutElement();
            }

            if (vizzyUI.ProgramTransform != null)
            {
                foreach (BlockElementScript block in vizzyUI.ProgramTransform.GetComponentsInChildren<BlockElementScript>())
                {
                    ExpressionElementScript callElement = block as ExpressionElementScript;
                    CallCustomExpression call = callElement == null ? null : callElement.Expression as CallCustomExpression;
                    if (call == null || call.Call != oldName)
                    {
                        continue;
                    }

                    call.Call = newName;
                    callElement.Format = newName;
                    vizzyUI.NodeBuilder.RebuildChildren(callElement);
                    callElement.LayoutElement();
                }
            }

            vizzyUI.CreateUndoStep("edit-csharp-expression");
            Refresh(vizzyUI);
            CSharpExpressionCompiler.SetProgram(vizzyUI.FlightProgram);
        }

        private static string NormalizeMethodName(string methodName)
        {
            return string.IsNullOrWhiteSpace(methodName)
                ? string.Empty
                : NormalizeIdentifier(methodName, "Evaluate");
        }

        public static string NormalizeIdentifier(string value, string fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            StringBuilder builder = new StringBuilder();
            foreach (char c in value.Trim())
            {
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    builder.Append(c);
                }
            }

            if (builder.Length == 0)
            {
                return fallback;
            }

            if (!char.IsLetter(builder[0]) && builder[0] != '_')
            {
                builder.Insert(0, '_');
            }

            string result = builder.ToString();
            return result.Length > 64 ? result.Substring(0, 64) : result;
        }

        /// <summary>
        /// Creates a class name for a new expression that does not collide with any
        /// existing C# expression definition. The generated name is a valid C# identifier.
        /// </summary>
        public static string MakeUniqueClassName(VizzyUIScript vizzyUI, string requestedName)
        {
            string baseName = NormalizeIdentifier(requestedName, "MyExpression");
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (vizzyUI != null && vizzyUI.FlightProgram != null)
            {
                foreach (CustomExpression definition in vizzyUI.FlightProgram.CustomExpressions)
                {
                    VZCodeCSharpExpression csharp = definition as VZCodeCSharpExpression;
                    if (csharp != null && !string.IsNullOrEmpty(csharp.ClassName))
                    {
                        names.Add(csharp.ClassName);
                    }
                }
            }

            if (!names.Contains(baseName))
            {
                return baseName;
            }

            for (int i = 2; i < 1000; i++)
            {
                string candidate = baseName + i;
                if (!names.Contains(candidate))
                {
                    return candidate;
                }
            }

            return baseName + Guid.NewGuid().ToString("N").Substring(0, 4);
        }

        public static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            string cleaned = new string(name.Where(c => InvalidNameCharacters.IndexOf(c) < 0).ToArray()).Trim();
            if (cleaned.Length > MaxNameLength)
            {
                cleaned = cleaned.Substring(0, MaxNameLength).TrimEnd();
            }

            return cleaned;
        }

        public static VizzyUIController GetController(VizzyUIScript vizzyUI)
        {
            FieldInfo field = typeof(VizzyUIScript).GetField(
                "_controller",
                BindingFlags.Instance | BindingFlags.NonPublic);

            return field == null ? null : field.GetValue(vizzyUI) as VizzyUIController;
        }

        private static string MakeUnique(VizzyUIScript vizzyUI, string name, string currentName)
        {
            if (string.IsNullOrEmpty(name))
            {
                name = VizzyBlockRegistration.CSharpExpressionDefaultName;
            }

            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CustomExpression definition in vizzyUI.FlightProgram.CustomExpressions)
            {
                if (!string.IsNullOrEmpty(definition.Name) &&
                    !string.Equals(definition.Name, currentName, StringComparison.OrdinalIgnoreCase))
                {
                    names.Add(definition.Name);
                }
            }

            if (!names.Contains(name))
            {
                return name;
            }

            for (int i = 2; i < 1000; i++)
            {
                string candidate = name + " (" + i + ")";
                if (!names.Contains(candidate))
                {
                    return candidate;
                }
            }

            return name + " (" + Guid.NewGuid().ToString("N").Substring(0, 4) + ")";
        }

        private static Vector2 NextPosition(VizzyUIScript vizzyUI)
        {
            BlockElementScript selected = vizzyUI.SelectedElement;
            if (selected != null && selected.RectTransform.parent == vizzyUI.ProgramTransform)
            {
                return selected.RectTransform.anchoredPosition + new Vector2(40f, -60f);
            }

            Vector2 position = new Vector2(40f + (_spawnIndex % 5) * 20f, -40f - (_spawnIndex % 5) * 20f);
            _spawnIndex++;
            return position;
        }

        private static void Refresh(VizzyUIScript vizzyUI)
        {
            VizzyUIController controller = GetController(vizzyUI);
            if (controller != null)
            {
                controller.RefreshUI();
            }
        }
    }
}
