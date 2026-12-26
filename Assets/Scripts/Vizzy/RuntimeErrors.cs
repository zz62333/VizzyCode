namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;

    // Only store presentation data. Exceptions, tasks and thread contexts can keep
    // an entire flight alive after the player returns to the designer.
    internal sealed class RuntimeError
    {
        public string ClassName;
        public int Line;
        public string SourceKey;
        public string Reason;
        public int Count = 1;
        public DateTime Time;

        public string Location => ClassName + ".cs  ·  " +
            (Line > 0 ? L.T("第 " + Line + " 行", "Line " + Line) : L.T("行号未知", "Line unavailable"));
    }

    internal static class RuntimeErrors
    {
        internal const int Capacity = 50;
        private static readonly List<RuntimeError> history = new List<RuntimeError>();
        public static IReadOnlyList<RuntimeError> History => history;
        public static int Version { get; private set; }

        public static void Clear()
        {
            history.Clear();
            Version++;
        }

        // Called on the game thread, just like the Vizzy log.
        public static void Report(Exception error, string entryClass)
        {
            if (error == null || Vz.IsWaitException(error)) return;
            try
            {
                while (error.InnerException != null &&
                    (error is TargetInvocationException || error is TypeInitializationException ||
                     (error is AggregateException aggregate && aggregate.InnerExceptions.Count == 1)))
                    error = error.InnerException;

                string file = null, key = null;
                int line = 0;
                try { CSharpExpressionCompiler.TryLocate(error, out file, out line, out key); }
                catch (Exception) { /* A native frame may not expose IL metadata. */ }
                file = file ?? entryClass ?? "C#";
                string reason = error.GetType().Name + ": " + error.Message;
                if (reason.Length > 2048) reason = reason.Substring(0, 2048) + "…";

                int index = history.FindIndex(e => e.ClassName == file && e.Line == line &&
                    e.Reason == reason && e.SourceKey == key);
                RuntimeError item;
                if (index >= 0)
                {
                    item = history[index];
                    history.RemoveAt(index);
                    item.Count++;
                }
                else
                {
                    item = new RuntimeError { ClassName = file, Line = line, SourceKey = key, Reason = reason };
                    if (history.Count == Capacity) history.RemoveAt(Capacity - 1);
                }
                item.Time = DateTime.Now;
                history.Insert(0, item);
                Version++;
                RuntimeErrorPanel.Notify(item, index < 0);
            }
            catch (Exception ex)
            {
                // Diagnostics must never replace the original exception in the flight log.
                UnityEngine.Debug.LogWarning("[VZCode] Runtime error display failed: " + ex.Message);
            }
        }
    }
}
