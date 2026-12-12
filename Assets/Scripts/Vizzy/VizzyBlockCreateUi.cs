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
    /// Fills the "VizzyCode C# Expressions" category with call blocks for every C# expression
    /// definition in the program, and shows the CREATE button in that category.
    /// </summary>
    [HarmonyPatch(typeof(VizzyUIController), "UpdateCategory", new Type[] { typeof(string) })]
    internal static class VizzyBlockCategoryPatch
    {
        internal static bool IsCustomCategoryActive { get; private set; }

        private static void Prefix(VizzyUIController __instance, string categoryId)
        {
            IsCustomCategoryActive = categoryId == VizzyBlockRegistration.CSharpExpressionCategoryName;
            if (!IsCustomCategoryActive)
            {
                return;
            }

            try
            {
                PopulateCategory(__instance);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VizzyCode] Failed to populate the C# expression category: " + ex);
            }
        }

        private static void Postfix(VizzyUIController __instance, string categoryId)
        {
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
                Debug.LogError("[VizzyCode] Failed to show the C# expression create button: " + ex);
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

            List<CustomCSharpExpression> definitions = controller.VizzyUI.FlightProgram.CustomExpressions
                .OfType<CustomCSharpExpression>()
                .OrderBy(x => x.Name)
                .ToList();

            // One generic square block with an empty slot. Drop the desired round class
            // block into the slot.
            category.Nodes.Add(new CallCSharpExpressionInstruction());

            foreach (CustomCSharpExpression definition in definitions)
            {
                CallCustomExpression call = new CallCustomExpression
                {
                    Call = definition.Name,
                    Style = "vizzycode-csharp-call"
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
                dialog.MessageText = "C# 表达式名称";
                dialog.InputPlaceholderText = "我的 C# 表达式";
                dialog.InputText = VizzyBlockRegistration.CSharpExpressionDefaultName;
                dialog.OkayButtonText = "创建";
                dialog.CancelButtonText = "取消";
                dialog.MaxLength = 64;
                dialog.OkayClicked += delegate(ModApi.Ui.InputDialogScript d)
                {
                    string name = string.IsNullOrWhiteSpace(d.InputText)
                        ? VizzyBlockRegistration.CSharpExpressionDefaultName
                        : d.InputText.Trim();
                    string className = VizzyBlockCreateUi.MakeUniqueClassName(vizzyUI, name);
                    string code = CustomExpressionDialog.BuildDefaultCode(className, "Evaluate");
                    VizzyBlockCreateUi.CreateDefinition(vizzyUI, name, className, "Evaluate", code);
                    d.Close();
                };
            }
            catch (Exception ex)
            {
                Debug.LogError("[VizzyCode] Failed to show the expression name dialog: " + ex);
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

            CustomCSharpExpression definition = element.Expression as CustomCSharpExpression;
            if (definition == null)
            {
                return;
            }

            if (!element.RectTransform.IsChildOf(element.VizzyUI.ProgramTransform))
            {
                return;
            }

            CustomExpressionDialog.Show(
                definition,
                delegate(string name, string className, string methodName, string code)
                {
                    VizzyBlockCreateUi.ApplyDefinition(element, definition, name, className, methodName, code);
                },
                element.VizzyUI.ProgramTransform.root,
                element.VizzyUI.FlightProgram);
        }
    }

    /// <summary>
    /// The game normally refuses to delete a CustomExpression while call blocks use it.
    /// For C# expression definitions the calls are removed by the DragEnd prefix, so the
    /// remaining "in use" message for a selection made only of our definitions is cleared.
    /// </summary>
    [HarmonyPatch(typeof(VizzyUIScript), "CanDeleteSelection", new Type[] { typeof(DragSelection) })]
    internal static class VizzyDefinitionDeleteAllowPatch
    {
        private static bool Prefix(DragSelection dragSelection, ref string __result)
        {
            if (dragSelection == null || dragSelection.Blocks.Count == 0)
            {
                return true;
            }

            foreach (BlockElementScript block in dragSelection.Blocks)
            {
                if (block.Node is CustomCSharpExpression)
                {
                    __result = string.Empty;
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Deleting a C# expression definition removes every call block that references it,
    /// then lets the game's normal CustomExpression deletion run.
    /// </summary>
    [HarmonyPatch(typeof(VizzyUIScript), "DragEnd", new Type[] { typeof(Vector2) })]
    internal static class VizzyDefinitionDeletePatch
    {
        private static void Prefix(VizzyUIScript __instance)
        {
            if (__instance.DragSelection == null)
            {
                return;
            }

            VizzyUIController controller = VizzyBlockCreateUi.GetController(__instance);
            if (controller == null || controller.TrashCanDropZone == null || !controller.TrashCanDropZone.Selected)
            {
                return;
            }

            List<string> names = new List<string>();
            HashSet<BlockElementScript> selected = new HashSet<BlockElementScript>(__instance.DragSelection.Blocks);
            foreach (BlockElementScript block in __instance.DragSelection.Blocks)
            {
                CustomCSharpExpression definition = block.Node as CustomCSharpExpression;
                if (definition != null && !string.IsNullOrEmpty(definition.Name))
                {
                    names.Add(definition.Name);
                }
            }

            if (names.Count == 0)
            {
                return;
            }

            List<BlockElementScript> calls = new List<BlockElementScript>();
            foreach (BlockElementScript block in __instance.ProgramTransform.GetComponentsInChildren<BlockElementScript>())
            {
                if (selected.Contains(block))
                {
                    continue;
                }

                ExpressionElementScript element = block as ExpressionElementScript;
                CallCustomExpression call = element == null ? null : element.Expression as CallCustomExpression;
                if (call != null && names.Contains(call.Call))
                {
                    calls.Add(block);
                }
            }

            foreach (BlockElementScript call in calls)
            {
                call.gameObject.SetActive(false);
                call.Destroy();
            }
        }
    }

    /// <summary>
    /// Creates and edits C# expression definitions.
    /// </summary>
    internal static class VizzyBlockCreateUi
    {
        private static int _spawnIndex;

        public static void CreateDefinition(VizzyUIScript vizzyUI, string requestedName, string className, string methodName, string code)
        {
            string name = MakeUnique(vizzyUI, Sanitize(requestedName), null);

            CustomCSharpExpression definition = new CustomCSharpExpression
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
        }

        public static void ApplyDefinition(
            ExpressionElementScript element,
            CustomCSharpExpression definition,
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
            if (vizzyUI == null)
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

            element.Format = newName;
            element.VizzyUI.NodeBuilder.RebuildChildren(element);
            element.LayoutElement();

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
                callElement.VizzyUI.NodeBuilder.RebuildChildren(callElement);
                callElement.LayoutElement();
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
                    CustomCSharpExpression csharp = definition as CustomCSharpExpression;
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

            char[] invalid = "()[]{}|".ToCharArray();
            string cleaned = new string(name.Where(c => Array.IndexOf(invalid, c) < 0).ToArray()).Trim();
            if (cleaned.Length > 40)
            {
                cleaned = cleaned.Substring(0, 40);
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


