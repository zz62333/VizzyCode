namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;

    internal sealed class VzSnippet
    {
        public readonly string Trigger;
        public readonly string Insert;

        public VzSnippet(string trigger, string insert)
        {
            Trigger = trigger;
            Insert = insert;
        }
    }

    /// <summary>
    /// The small API catalog shown in the sidebar and used by the editor's completion
    /// popup. Everything here can be inserted directly into the expression source.
    /// </summary>
    internal static class VzApiSnippets
    {
        public static readonly VzSnippet[] All =
        {
            new VzSnippet("Vz.GetVariable", "Vz.GetVariable(ctx, \"name\")"),
            new VzSnippet("Vz.Get", "Vz.Get(ctx, \"name\")"),
            new VzSnippet("Vz.Set", "Vz.Set(ctx, \"name\", 0.0)"),
            new VzSnippet("Vz.GetText", "Vz.GetText(ctx, \"name\")"),
            new VzSnippet("Vz.SetText", "Vz.SetText(ctx, \"name\", \"text\")"),
            new VzSnippet("Vz.GetVector", "Vz.GetVector(ctx, \"name\")"),
            new VzSnippet("Vz.SetVector", "Vz.SetVector(ctx, \"name\", new Vector3d(0.0, 0.0, 1.0))"),
            new VzSnippet("Vz.GetList", "Vz.GetList(ctx, \"name\")"),
            new VzSnippet("Vz.GetMutableList", "Vz.GetMutableList(ctx, \"name\")"),
            new VzSnippet("Vz.MarkListModified", "Vz.MarkListModified(ctx, \"name\")"),
            new VzSnippet("Vz.GetListCount", "Vz.GetListCount(ctx, \"name\")"),
            new VzSnippet("Vz.GetListItem", "Vz.GetListItem(ctx, \"name\", 0)"),
            new VzSnippet("Vz.AddListItem", "Vz.AddListItem(ctx, \"name\", 0.0)"),
            new VzSnippet("Vz.InsertListItem", "Vz.InsertListItem(ctx, \"name\", 0, 0.0)"),
            new VzSnippet("Vz.SetListItem", "Vz.SetListItem(ctx, \"name\", 0, 0.0)"),
            new VzSnippet("Vz.RemoveListItemAt", "Vz.RemoveListItemAt(ctx, \"name\", 0)"),
            new VzSnippet("Vz.ClearList", "Vz.ClearList(ctx, \"name\")"),
            new VzSnippet("Vz.SetList", "Vz.SetList(ctx, \"name\", values)"),
            new VzSnippet("Vz.Call", "Vz.Call(ctx, \"name\")"),
            new VzSnippet("Vz.CallNumber", "Vz.CallNumber(ctx, \"name\")"),
            new VzSnippet("Vz.GetGlobal", "Vz.GetGlobal(ctx, \"name\")"),
            new VzSnippet("Vz.SetGlobal", "Vz.SetGlobal(ctx, \"name\", 0.0)"),
            new VzSnippet("Vz.GetGlobalText", "Vz.GetGlobalText(ctx, \"name\")"),
            new VzSnippet("Vz.SetGlobalText", "Vz.SetGlobalText(ctx, \"name\", \"text\")"),
            new VzSnippet("Vz.SetTargetNode", "Vz.SetTargetNode(ctx, \"name\")"),
            new VzSnippet("Vz.SetTargetVector", "Vz.SetTargetVector(ctx, new Vector3d(0.0, 0.0, 0.0))"),
            new VzSnippet("Vz.LockHeading", "Vz.LockHeading(ctx, new Vector3d(0.0, 0.0, 1.0))"),
            new VzSnippet("Vz.LockHeadingToward", "Vz.LockHeadingToward(ctx, new Vector3d(0.0, 0.0, 0.0))"),
            new VzSnippet("Vz.LockCurrentHeading", "Vz.LockCurrentHeading(ctx)"),
            new VzSnippet("Vz.UnlockHeading", "Vz.UnlockHeading(ctx)"),
            new VzSnippet("Vz.SetNavPitch", "Vz.SetNavPitch(ctx, 45.0)"),
            new VzSnippet("Vz.SetNavHeading", "Vz.SetNavHeading(ctx, 90.0)"),
            new VzSnippet("Vz.LockHeadingAngles", "Vz.LockHeadingAngles(ctx, 45.0, 90.0)"),
            new VzSnippet("Vz.GetPidPitch", "Vz.GetPidPitch(ctx)"),
            new VzSnippet("Vz.GetPidRoll", "Vz.GetPidRoll(ctx)"),
            new VzSnippet("Vz.SetPidPitch", "Vz.SetPidPitch(ctx, 1.0, 0.0, 0.1)"),
            new VzSnippet("Vz.SetPidRoll", "Vz.SetPidRoll(ctx, 1.0, 0.0, 0.1)"),
            new VzSnippet("Vz.LatLongToPci", "Vz.LatLongToPci(ctx, 0.0, 0.0, 1000.0)"),
            new VzSnippet("Vz.LatLongAslToPci", "Vz.LatLongAslToPci(ctx, 0.0, 0.0, 1000.0)"),
            new VzSnippet("Vz.PciToLatLong", "Vz.PciToLatLong(ctx, ctx.Craft.Data.Position)"),
            new VzSnippet("Vz.PciToLatLongAsl", "Vz.PciToLatLongAsl(ctx, ctx.Craft.Data.Position)"),
            new VzSnippet("Vz.LocalVectorToPci", "Vz.LocalVectorToPci(ctx, Vector3.forward)"),
            new VzSnippet("Vz.PciVectorToLocal", "Vz.PciVectorToLocal(ctx, Vector3d.zero)"),
            new VzSnippet("Vz.LocalPointToPci", "Vz.LocalPointToPci(ctx, Vector3.zero)"),
            new VzSnippet("Vz.PciPointToLocal", "Vz.PciPointToLocal(ctx, ctx.Craft.Data.Position)"),
            new VzSnippet("Vz.WaitUntil", "Vz.WaitUntil(ctx, ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0)"),
            new VzSnippet("Vz.WaitFrame", "Vz.WaitFrame(ctx)"),
            new VzSnippet("Vz.WaitSeconds", "Vz.WaitSeconds(ctx, 2.0)"),
            new VzSnippet("Vz.Once", "Vz.Once(ctx, \"key\")"),
            new VzSnippet("Vz.ResetOnce", "Vz.ResetOnce(ctx, \"key\")"),
            new VzSnippet("Vz.ResetAllOnce", "Vz.ResetAllOnce(ctx)"),
            new VzSnippet("Vz.DisplayMessage", "Vz.DisplayMessage(ctx, \"text\", 2.0)"),
            new VzSnippet("Vz.LogMessage", "Vz.LogMessage(ctx, \"text\")"),
            new VzSnippet("Vz.LogFlight", "Vz.LogFlight(ctx, \"text\")"),
            new VzSnippet("Vz.LogFlightUpdate", "Vz.LogFlightUpdate(ctx, \"key\", \"text\")"),
            new VzSnippet("ctx.Craft", "ctx.Craft"),
            new VzSnippet("ctx.DeltaTime", "ctx.DeltaTime"),
            new VzSnippet("ctx.Log", "ctx.Log"),
            new VzSnippet("ctx.GetLocalVariable", "ctx.GetLocalVariable(\"name\")"),
            new VzSnippet("ctx.GetOrCreateGlobalVariable", "ctx.GetOrCreateGlobalVariable(\"name\")"),
            new VzSnippet("ctx.Craft.TotalTime", "ctx.Craft.TotalTime"),
            new VzSnippet("ctx.Craft.TimeSinceLaunch", "ctx.Craft.TimeSinceLaunch"),
            new VzSnippet("ctx.Craft.Inputs", "ctx.Craft.Inputs"),
            new VzSnippet("ctx.Craft.ExecutingPart", "ctx.Craft.ExecutingPart"),
            new VzSnippet("ctx.Craft.DisplayMessage", "ctx.Craft.DisplayMessage(\"text\", 2f)"),
            new VzSnippet("Math.Abs", "Math.Abs("),
            new VzSnippet("Math.Sin", "Math.Sin("),
            new VzSnippet("Math.Cos", "Math.Cos("),
            new VzSnippet("Math.Tan", "Math.Tan("),
            new VzSnippet("Math.Sqrt", "Math.Sqrt("),
            new VzSnippet("Math.Min", "Math.Min("),
            new VzSnippet("Math.Max", "Math.Max("),
            new VzSnippet("Math.PI", "Math.PI"),
            new VzSnippet("Vector3.zero", "Vector3.zero"),
            new VzSnippet("Vector3.up", "Vector3.up"),
            new VzSnippet("Vector3.forward", "Vector3.forward"),
            new VzSnippet("Vector3.Distance", "Vector3.Distance("),
            new VzSnippet("double.TryParse", "double.TryParse("),
            new VzSnippet("String.Format", "String.Format(")
        };

        public static List<VzSnippet> Find(string token, int maximum)
        {
            List<VzSnippet> results = new List<VzSnippet>();
            if (string.IsNullOrEmpty(token) || token.Length < 2)
            {
                return results;
            }

            foreach (VzSnippet snippet in All)
            {
                if (snippet.Trigger.StartsWith(token, StringComparison.OrdinalIgnoreCase) ||
                    token.StartsWith(snippet.Trigger, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(snippet);
                }
            }

            results.Sort((a, b) =>
            {
                bool aStarts = a.Trigger.StartsWith(token, StringComparison.OrdinalIgnoreCase);
                bool bStarts = b.Trigger.StartsWith(token, StringComparison.OrdinalIgnoreCase);
                if (aStarts != bStarts)
                {
                    return aStarts ? -1 : 1;
                }

                return a.Trigger.Length.CompareTo(b.Trigger.Length);
            });

            if (results.Count > maximum)
            {
                results.RemoveRange(maximum, results.Count - maximum);
            }

            return results;
        }
    }
}
