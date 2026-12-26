namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using Assets.Scripts.Design;
    using HarmonyLib;
    using ModApi.Common;
    using ModApi.Craft;
    using ModApi.Craft.Parts;
    using ModApi.Craft.Program;
    using UnityEngine;

    // Vizzy's editor owns a copy of the program without a link back to its part.
    // Remember the part passed by the designer, including when selection changes.
    [HarmonyPatch(typeof(DesignerUiScript), "EditFlightProgram", new Type[] { typeof(PartData) })]
    internal static class DraftOwner
    {
        private static WeakReference<PartData> _editingPart;
        private static readonly ConditionalWeakTable<FlightProgram, string> SessionKeys =
            new ConditionalWeakTable<FlightProgram, string>();

        private static void Prefix(PartData __0)
        {
            _editingPart = new WeakReference<PartData>(__0);
        }

        public static string GetScope(FlightProgram program)
        {
            if (program == null) return null;
            try
            {
                var designer = Game.Instance?.Designer;
                var craft = designer?.CraftScript?.Data;
                if (craft?.Assembly != null)
                {
                    PartData part;
                    if (_editingPart == null || !_editingPart.TryGetTarget(out part))
                        part = designer.SelectedPart?.Data;
                    if (part != null)
                    {
                        foreach (var candidate in craft.Assembly.Parts)
                            if (ReferenceEquals(part, candidate)) return ForCraft(craft, part, program);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VZCode] Unable to identify draft owner: " + ex.Message);
            }

            // Unattached programs must never inherit another program's backup.
            return SessionKeys.GetValue(program, _ => Guid.NewGuid().ToString("N"));
        }

        private static string ForCraft(CraftData craft, PartData owner, FlightProgram program)
        {
            // The game exposes no persistent craft GUID. Include the design's parts
            // so two differently built craft with the same display name stay separate.
            var parts = new List<string>();
            foreach (PartData part in craft.Assembly.Parts)
            {
                // Part IDs are local to a craft. Include the saved placement and tag
                // to distinguish designs made from the same parts in different layouts.
                parts.Add(part.Id.ToString(CultureInfo.InvariantCulture) + "/" + part.PartType?.Id +
                    "/" + part.Position.ToString("F3", CultureInfo.InvariantCulture) + "/" + part.Tag);
            }
            parts.Sort(StringComparer.Ordinal);
            return ScopeKey(craft.Name, craft.ParentAncestryId, EditorDraftStore.Key(parts.ToArray()),
                owner.Id, program);
        }

        internal static string ScopeKey(string craftName, string parent, string design, int partId,
            FlightProgram program)
        {
            var definitions = new List<string>();
            foreach (var expression in program.CustomExpressions)
            {
                if (expression is VZCodeCSharpExpression source)
                    definitions.Add(EditorDraftStore.Key(source.Name, source.ClassName, source.MethodName, source.Code));
            }
            definitions.Sort(StringComparer.Ordinal);
            return EditorDraftStore.Key(craftName, parent, design, partId.ToString(CultureInfo.InvariantCulture),
                program.Name, EditorDraftStore.Key(definitions.ToArray()));
        }
    }
}
