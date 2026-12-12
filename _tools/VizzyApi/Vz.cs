using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ModApi.Common;
using ModApi.Craft;
using ModApi.Craft.Program;
using ModApi.Craft.Program.Craft;
using ModApi.Craft.Program.Expressions;
using ModApi.Flight;
using ModApi.Flight.UI;
using UnityEngine;

namespace Assets.Scripts.Vizzy
{
    /// <summary>
    /// Thrown by <see cref="Vz.WaitUntil"/> (and the other wait helpers) when the wait is
    /// not finished yet. The mod's square call block catches it, stops the program thread
    /// for this frame and re-runs the expression next frame. Do not catch it in user code.
    /// </summary>
    [Serializable]
    public sealed class VizzyWaitException : Exception
    {
        public VizzyWaitException() : base("Vizzy wait") { }
    }

    /// <summary>
    /// The small C#-friendly wrapper around Vizzy variables used by the VizzyCode mod.
    /// Lists are exposed as <see cref="IReadOnlyList{T}"/> by <see cref="GetList"/>;
    /// use <see cref="GetMutableList"/> (or the Add/Set/Remove helpers) to edit them.
    /// </summary>
    public static class Vz
    {
        /// <summary>
        /// Set by <see cref="WaitUntil"/> when the condition is false. The mod's square
        /// C# call block consumes it and waits one frame instead of advancing.
        /// </summary>
        [ThreadStatic]
        private static IThreadContext _waitRequestContext;

        private sealed class WaitSecondsState
        {
            public bool Active;
            public double Elapsed;
        }

        private sealed class ContextReferenceComparer : IEqualityComparer<IThreadContext>
        {
            public static readonly ContextReferenceComparer Instance =
                new ContextReferenceComparer();

            public bool Equals(IThreadContext x, IThreadContext y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(IThreadContext obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }

        [ThreadStatic]
        private static Dictionary<IThreadContext, WaitSecondsState> _waitSecondsStates;

        [ThreadStatic]
        private static Dictionary<IThreadContext, HashSet<string>> _onceKeys;

        /// <summary>
        /// Flight-log entry ids used by <see cref="LogFlightUpdate"/>, keyed by the key
        /// passed by the caller. Reset when the flight scene (and its log) changes.
        /// </summary>
        private static IFlightLog _flightLogOwner;
        private static readonly Dictionary<string, int> FlightLogEntries =
            new Dictionary<string, int>(StringComparer.Ordinal);

        public static Variable GetVariable(IThreadContext context, string name)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            Variable localVariable = context.GetLocalVariable(name);
            return localVariable ?? context.GetOrCreateGlobalVariable(name);
        }

        public static double Get(IThreadContext context, string name)
        {
            return GetVariable(context, name).Value.NumberValue;
        }

        public static void Set(IThreadContext context, string name, double value)
        {
            GetVariable(context, name).Value.NumberValue = value;
        }

        public static string GetText(IThreadContext context, string name)
        {
            return GetVariable(context, name).Value.TextValue;
        }

        public static void SetText(IThreadContext context, string name, string value)
        {
            GetVariable(context, name).Value.TextValue = value;
        }

        public static Vector3d GetVector(IThreadContext context, string name)
        {
            return GetVariable(context, name).Value.VectorValue;
        }

        public static void SetVector(IThreadContext context, string name, Vector3d value)
        {
            GetVariable(context, name).Value.VectorValue = value;
        }

        /// <summary>Read-only view of a list variable.</summary>
        public static IReadOnlyList<ExpressionListItem> GetList(IThreadContext context, string name)
        {
            return GetVariable(context, name).Value.ListValue;
        }

        /// <summary>
        /// Returns the live, mutable list. Edit it, then call <see cref="MarkListModified"/>
        /// (or use the Add/Insert/Set/Remove/Clear helpers, which mark it automatically).
        /// </summary>
        public static List<ExpressionListItem> GetMutableList(IThreadContext context, string name)
        {
            return GetVariable(context, name).Value.GetListForModification();
        }

        /// <summary>Invalidates the cached text/number/vector views after in-place edits.</summary>
        public static void MarkListModified(IThreadContext context, string name)
        {
            GetVariable(context, name).Value.OnListModified();
        }

        public static int GetListCount(IThreadContext context, string name)
        {
            return GetVariable(context, name).Value.ListValue.Count;
        }

        public static ExpressionListItem GetListItem(IThreadContext context, string name, int index)
        {
            return GetVariable(context, name).Value.ListValue[index];
        }

        public static void AddListItem(IThreadContext context, string name, ExpressionListItem item)
        {
            ExpressionResult value = GetVariable(context, name).Value;
            value.GetListForModification().Add(item);
            value.OnListModified();
        }

        public static void InsertListItem(
            IThreadContext context,
            string name,
            int index,
            ExpressionListItem item)
        {
            ExpressionResult value = GetVariable(context, name).Value;
            value.GetListForModification().Insert(index, item);
            value.OnListModified();
        }

        public static void SetListItem(
            IThreadContext context,
            string name,
            int index,
            ExpressionListItem item)
        {
            ExpressionResult value = GetVariable(context, name).Value;
            value.GetListForModification()[index] = item;
            value.OnListModified();
        }

        public static void RemoveListItemAt(IThreadContext context, string name, int index)
        {
            ExpressionResult value = GetVariable(context, name).Value;
            value.GetListForModification().RemoveAt(index);
            value.OnListModified();
        }

        public static void ClearList(IThreadContext context, string name)
        {
            ExpressionResult value = GetVariable(context, name).Value;
            value.GetListForModification().Clear();
            value.OnListModified();
        }

        public static void SetList(
            IThreadContext context,
            string name,
            IEnumerable<ExpressionListItem> values)
        {
            Variable variable = GetVariable(context, name);
            List<ExpressionListItem> listForModification = variable.Value.GetListForModification();
            listForModification.Clear();
            if (values != null)
            {
                listForModification.AddRange(values);
            }

            variable.Value.OnListModified();
        }

        /// <summary>Sets the navigation target by the target's name.</summary>
        public static void SetTargetNode(IThreadContext context, string name)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            context.Craft.SetTargetNode(name);
        }

        /// <summary>Sets the navigation target to a PCI position vector.</summary>
        public static void SetTargetVector(IThreadContext context, Vector3d position)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            context.Craft.SetTargetVector(position);
        }

        /// <summary>Locks the nav sphere heading to a PCI direction vector.</summary>
        public static void LockHeading(IThreadContext context, Vector3d direction)
        {
            INavSphere nav = GetNavSphere(context);
            if (nav != null)
            {
                nav.LockHeading(direction);
            }
        }

        /// <summary>
        /// Locks the nav sphere heading toward a PCI point. Recompute and call this every
        /// frame if the point should stay fixed while the craft moves.
        /// </summary>
        public static void LockHeadingToward(IThreadContext context, Vector3d targetPosition)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            ICraftFlightData data = context.Craft == null ? null : context.Craft.Data;
            if (data == null)
            {
                return;
            }

            Vector3d direction = targetPosition - data.Position;
            if (direction.magnitude > 1e-6)
            {
                LockHeading(context, direction.normalized);
            }
        }

        /// <summary>Locks the nav sphere heading to the craft's current attitude.</summary>
        public static void LockCurrentHeading(IThreadContext context)
        {
            INavSphere nav = GetNavSphere(context);
            if (nav != null)
            {
                nav.LockCurrentHeading();
            }
        }

        /// <summary>Releases the nav sphere heading lock.</summary>
        public static void UnlockHeading(IThreadContext context)
        {
            INavSphere nav = GetNavSphere(context);
            if (nav != null)
            {
                nav.UnlockHeading();
            }
        }

        /// <summary>
        /// Locks the nav sphere pitch angle (degrees, same as the game's
        /// "set craft [pitch] to" block) and keeps the current heading angle.
        /// </summary>
        public static void SetNavPitch(IThreadContext context, double degrees)
        {
            INavSphere nav = GetNavSphere(context);
            if (nav == null || !CanLockNavSphere(context, "SetNavPitch"))
            {
                return;
            }

            nav.LockHeading((float)degrees, nav.Heading);
        }

        /// <summary>
        /// Locks the nav sphere heading angle (degrees) and keeps the current pitch angle.
        /// </summary>
        public static void SetNavHeading(IThreadContext context, double degrees)
        {
            INavSphere nav = GetNavSphere(context);
            if (nav == null || !CanLockNavSphere(context, "SetNavHeading"))
            {
                return;
            }

            nav.LockHeading(nav.Pitch, (float)degrees);
        }

        /// <summary>Locks both nav sphere angles at once (degrees).</summary>
        public static void LockHeadingAngles(
            IThreadContext context,
            double pitchDegrees,
            double headingDegrees)
        {
            INavSphere nav = GetNavSphere(context);
            if (nav == null || !CanLockNavSphere(context, "LockHeadingAngles"))
            {
                return;
            }

            nav.LockHeading((float)pitchDegrees, (float)headingDegrees);
        }

        /// <summary>
        /// Gets the pitch PID gains of the executing craft's active command pod, the same
        /// values the autopilot's pitch PID sliders edit (x = proportional, y = integral,
        /// z = derivative). Returns zero when the craft has no active command pod.
        /// </summary>
        public static Vector3d GetPidPitch(IThreadContext context)
        {
            if (context == null || context.Craft == null)
            {
                return Vector3d.zero;
            }

            return context.Craft.PidGainsPitch;
        }

        /// <summary>
        /// Gets the roll PID gains of the executing craft's active command pod
        /// (x = proportional, y = integral, z = derivative). Returns zero when the craft
        /// has no active command pod.
        /// </summary>
        public static Vector3d GetPidRoll(IThreadContext context)
        {
            if (context == null || context.Craft == null)
            {
                return Vector3d.zero;
            }

            return context.Craft.PidGainsRoll;
        }

        /// <summary>
        /// Sets the pitch PID gains (P, I, D) of the executing craft's active command pod.
        /// The game only exposes the pitch and roll axes for writing; there is no yaw
        /// setter. Does nothing when the craft has no active command pod.
        /// </summary>
        public static void SetPidPitch(IThreadContext context, double p, double i, double d)
        {
            if (context == null || context.Craft == null)
            {
                return;
            }

            context.Craft.SetPidGainsPitch(new Vector3((float)p, (float)i, (float)d));
        }

        /// <summary>Sets the pitch PID gains from a (P, I, D) vector.</summary>
        public static void SetPidPitch(IThreadContext context, Vector3d gains)
        {
            if (context == null || context.Craft == null)
            {
                return;
            }

            context.Craft.SetPidGainsPitch(new Vector3(
                (float)gains.x, (float)gains.y, (float)gains.z));
        }

        /// <summary>
        /// Sets the roll PID gains (P, I, D) of the executing craft's active command pod.
        /// Does nothing when the craft has no active command pod.
        /// </summary>
        public static void SetPidRoll(IThreadContext context, double p, double i, double d)
        {
            if (context == null || context.Craft == null)
            {
                return;
            }

            context.Craft.SetPidGainsRoll(new Vector3((float)p, (float)i, (float)d));
        }

        /// <summary>Sets the roll PID gains from a (P, I, D) vector.</summary>
        public static void SetPidRoll(IThreadContext context, Vector3d gains)
        {
            if (context == null || context.Craft == null)
            {
                return;
            }

            context.Craft.SetPidGainsRoll(new Vector3(
                (float)gains.x, (float)gains.y, (float)gains.z));
        }

        /// <summary>
        /// Converts latitude, longitude (degrees) and altitude above ground (meters) to a
        /// PCI position on the executing craft's parent planet, i.e. the game's
        /// "lat/long/AGL to PCI position" conversion.
        /// </summary>
        public static Vector3d LatLongToPci(
            IThreadContext context,
            double latitude,
            double longitude,
            double agl)
        {
            return GetCraft(context).ConvertLatLongAglToPlanetPosition(
                new Vector3d(latitude, longitude, agl));
        }

        /// <summary>
        /// Converts latitude, longitude (degrees) and altitude above sea level (meters) to
        /// a PCI position on the executing craft's parent planet.
        /// </summary>
        public static Vector3d LatLongAslToPci(
            IThreadContext context,
            double latitude,
            double longitude,
            double asl)
        {
            return GetCraft(context).ConvertLatLongAslToPlanetPosition(
                new Vector3d(latitude, longitude, asl));
        }

        /// <summary>
        /// Converts a PCI position to latitude, longitude (degrees) and altitude above
        /// ground (meters): returns (x = latitude, y = longitude, z = AGL).
        /// </summary>
        public static Vector3d PciToLatLong(IThreadContext context, Vector3d pci)
        {
            return GetCraft(context).ConvertPlanetPositionToLatLongAgl(pci);
        }

        /// <summary>
        /// Converts a PCI position to latitude, longitude (degrees) and altitude above sea
        /// level (meters): returns (x = latitude, y = longitude, z = ASL).
        /// </summary>
        public static Vector3d PciToLatLongAsl(IThreadContext context, Vector3d pci)
        {
            return GetCraft(context).ConvertPlanetPositionToLatLongAsl(pci);
        }

        /// <summary>
        /// Rotates a direction from the executing craft's local frame to PCI. This is a
        /// direction-only conversion: the craft's position is not added. Use
        /// <see cref="LocalPointToPci"/> to convert a local point.
        /// </summary>
        public static Vector3d LocalVectorToPci(IThreadContext context, Vector3 local)
        {
            return GetCraft(context).ConvertLocalToPCI(null, local);
        }

        /// <summary>
        /// Rotates a PCI direction into the executing craft's local frame. This is a
        /// direction-only conversion; use <see cref="PciPointToLocal"/> for a point.
        /// </summary>
        public static Vector3 PciVectorToLocal(IThreadContext context, Vector3d pci)
        {
            return GetCraft(context).ConvertPCIToLocal(null, pci);
        }

        /// <summary>
        /// Converts a point in the executing craft's local frame (origin at the craft's
        /// center of mass) to a PCI position: craft position + rotated local point.
        /// </summary>
        public static Vector3d LocalPointToPci(IThreadContext context, Vector3 localPoint)
        {
            ICraftService craft = GetCraft(context);
            return craft.Data.Position + craft.ConvertLocalToPCI(null, localPoint);
        }

        /// <summary>
        /// Converts a PCI position to a point in the executing craft's local frame (origin
        /// at the craft's center of mass).
        /// </summary>
        public static Vector3 PciPointToLocal(IThreadContext context, Vector3d pciPoint)
        {
            ICraftService craft = GetCraft(context);
            return craft.ConvertPCIToLocal(null, pciPoint - craft.Data.Position);
        }

        /// <summary>
        /// Shows a short message at the top of the screen (the game's "display" block).
        /// </summary>
        public static void DisplayMessage(IThreadContext context, string text, double seconds)
        {
            if (context == null || context.Craft == null)
            {
                return;
            }

            context.Craft.DisplayMessage(text, (float)seconds);
        }

        /// <summary>
        /// Writes a message to the executing part's local log (the game's "log" block).
        /// </summary>
        public static void LogMessage(IThreadContext context, string text)
        {
            if (context == null || context.Log == null)
            {
                return;
            }

            context.Log.Log(text, context);
        }

        /// <summary>
        /// Adds a new entry to the flight log (the game's "flight log" block with
        /// overwrite = false).
        /// </summary>
        public static void LogFlight(IThreadContext context, string text)
        {
            IFlightLog log = GetFlightLog();
            if (log == null)
            {
                return;
            }

            log.AddLog(text, FlightLogEntryCategory.Vizzy);
        }

        /// <summary>
        /// Adds or updates a flight-log entry identified by <paramref name="key"/>: the
        /// first call adds a new entry, later calls update it in place (the game's
        /// "flight log" block with overwrite = true).
        /// </summary>
        public static void LogFlightUpdate(IThreadContext context, string key, string text)
        {
            IFlightLog log = GetFlightLog();
            if (log == null || string.IsNullOrEmpty(key))
            {
                return;
            }

            if (!ReferenceEquals(_flightLogOwner, log))
            {
                FlightLogEntries.Clear();
                _flightLogOwner = log;
            }

            int id;
            if (FlightLogEntries.TryGetValue(key, out id) && IsDynamicEntry(log, id))
            {
                log.UpdateLogEntry(id, text);
                return;
            }

            FlightLogEntry entry = log.AddLog(text, FlightLogEntryCategory.Vizzy, true);
            FlightLogEntries[key] = entry.Id;
        }

        /// <summary>
        /// Returns true when <paramref name="condition"/> is true. When it is false the
        /// surrounding square C# call block waits one frame and runs the expression again,
        /// i.e. this is the C# version of Vizzy's "wait until" block. Use it as:
        /// <c>if (!Vz.WaitUntil(ctx, cond)) return 0.0;</c>
        /// </summary>
        public static bool WaitUntil(IThreadContext context, bool condition)
        {
            if (condition)
            {
                _waitRequestContext = null;
                return true;
            }

            _waitRequestContext = context;
            throw new VizzyWaitException();
        }

        /// <summary>
        /// Returns true when <paramref name="exception"/> is (or wraps) a
        /// <see cref="VizzyWaitException"/>. Used by the mod's call block.
        /// </summary>
        public static bool IsWaitException(Exception exception)
        {
            while (exception != null)
            {
                if (exception is VizzyWaitException)
                {
                    return true;
                }

                exception = exception.InnerException;
            }

            return false;
        }

        /// <summary>
        /// C# version of the game's "wait (0) seconds" block. Keeps the square call block
        /// waiting for that many seconds and then continues; 0 waits exactly one frame,
        /// which is how a Vizzy loop yields to the game. The expression is re-run from the
        /// top every frame while it waits.
        /// </summary>
        public static bool WaitSeconds(IThreadContext context, double seconds)
        {
            if (context == null)
            {
                return true;
            }

            WaitSecondsState state = GetWaitSecondsState(context);
            bool firstFrame = !state.Active;
            if (firstFrame)
            {
                state.Active = true;
                state.Elapsed = 0.0;
            }

            state.Elapsed += context.DeltaTime;
            if (firstFrame || state.Elapsed < seconds)
            {
                _waitRequestContext = context;
                throw new VizzyWaitException();
            }

            state.Active = false;
            state.Elapsed = 0.0;
            return true;
        }

        private static WaitSecondsState GetWaitSecondsState(IThreadContext context)
        {
            if (_waitSecondsStates == null)
            {
                _waitSecondsStates = new Dictionary<IThreadContext, WaitSecondsState>(
                    ContextReferenceComparer.Instance);
            }

            WaitSecondsState state;
            if (!_waitSecondsStates.TryGetValue(context, out state))
            {
                state = new WaitSecondsState();
                _waitSecondsStates[context] = state;
            }

            return state;
        }

        /// <summary>
        /// Waits exactly one frame (the game's "wait 0 seconds" block). Stops the current
        /// expression; the call block re-runs it next frame.
        /// </summary>
        public static bool WaitFrame(IThreadContext context)
        {
            return WaitSeconds(context, 0.0);
        }

        /// <summary>
        /// Returns true only the first time it is called with this key for the current
        /// program thread. Use it for one-time side effects in expressions that are
        /// re-executed every frame while they wait:
        /// <c>if (Vz.Once(ctx, "legs")) { DeployLegs(); }</c>
        /// </summary>
        public static bool Once(IThreadContext context, string key)
        {
            if (context == null || string.IsNullOrEmpty(key))
            {
                return false;
            }

            return GetOnceKeys(context).Add(key);
        }

        /// <summary>Forgets a key registered by <see cref="Once"/>.</summary>
        public static void ResetOnce(IThreadContext context, string key)
        {
            if (context == null || string.IsNullOrEmpty(key) || _onceKeys == null)
            {
                return;
            }

            HashSet<string> keys;
            if (_onceKeys.TryGetValue(context, out keys))
            {
                keys.Remove(key);
            }
        }

        /// <summary>Forgets every key registered by <see cref="Once"/>.</summary>
        public static void ResetAllOnce(IThreadContext context)
        {
            if (context == null || _onceKeys == null)
            {
                return;
            }

            HashSet<string> keys;
            if (_onceKeys.TryGetValue(context, out keys))
            {
                keys.Clear();
            }
        }

        private static HashSet<string> GetOnceKeys(IThreadContext context)
        {
            if (_onceKeys == null)
            {
                _onceKeys = new Dictionary<IThreadContext, HashSet<string>>(
                    ContextReferenceComparer.Instance);
            }

            HashSet<string> keys;
            if (!_onceKeys.TryGetValue(context, out keys))
            {
                keys = new HashSet<string>(StringComparer.Ordinal);
                _onceKeys[context] = keys;
            }

            return keys;
        }

        /// <summary>
        /// Marks this frame as a wait for the given thread. Used by the mod's coroutine
        /// support; Do not call this from user expressions.
        /// </summary>
        public static void RequestWait(IThreadContext context)
        {
            _waitRequestContext = context;
        }

        /// <summary>
        /// Used by the mod's call block: returns true when the expression that just ran
        /// asked to wait. Do not call this from user expressions.
        /// </summary>
        public static bool ConsumeWaitRequest(IThreadContext context)
        {
            if (_waitRequestContext == null || !ReferenceEquals(_waitRequestContext, context))
            {
                return false;
            }

            _waitRequestContext = null;
            return true;
        }

        private static bool CanLockNavSphere(IThreadContext context, string functionName)
        {
            ICraftScript script = context.Craft == null ? null : context.Craft.CraftScript;
            ICraftNode craft = script == null ? null : script.CraftNode;

            // The game's own "set heading" block refuses non-player craft: the nav sphere
            // lock only drives the player's autopilot.
            if (craft != null && !craft.IsPlayer)
            {
                if (context.Log != null)
                {
                    context.Log.LogError(
                        "Vz." + functionName + " only works on the player's craft.",
                        context);
                }

                return false;
            }

            return true;
        }

        private static IFlightLog GetFlightLog()
        {
            try
            {
                if (!Game.InFlightScene)
                {
                    return null;
                }

                IFlightScene scene = Game.Instance == null ? null : Game.Instance.FlightScene;
                if (scene == null || scene.FlightSceneUI == null)
                {
                    return null;
                }

                return scene.FlightSceneUI.FlightLog;
            }
            catch (Exception)
            {
                // The flight scene may be shutting down while a program still runs.
                return null;
            }
        }

        private static bool IsDynamicEntry(IFlightLog log, int id)
        {
            IReadOnlyList<FlightLogEntry> entries = log.LogEntries;
            return id >= 0 && id < entries.Count && entries[id].IsDynamic;
        }

        private static INavSphere GetNavSphere(IThreadContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            return context.Craft == null ? null : context.Craft.NavSphere;
        }

        private static ICraftService GetCraft(IThreadContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            ICraftService craft = context.Craft;
            if (craft == null)
            {
                throw new InvalidOperationException(
                    "No craft is available; the expression is not running on a craft.");
            }

            return craft;
        }

        public static ExpressionResult Call(IThreadContext context, string name)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            CustomExpression customExpression = context.GetCustomExpression(name);
            if (customExpression == null)
            {
                throw new ArgumentException("Custom expression was not found: " + name, "name");
            }

            return ((ProgramExpression)customExpression).Evaluate(context);
        }

        public static double CallNumber(IThreadContext context, string name)
        {
            return Call(context, name).NumberValue;
        }

        public static double GetGlobal(IThreadContext context, string name)
        {
            return context.GetOrCreateGlobalVariable(name).Value.NumberValue;
        }

        public static void SetGlobal(IThreadContext context, string name, double value)
        {
            context.GetOrCreateGlobalVariable(name).Value.NumberValue = value;
        }

        public static string GetGlobalText(IThreadContext context, string name)
        {
            return context.GetOrCreateGlobalVariable(name).Value.TextValue;
        }

        public static void SetGlobalText(IThreadContext context, string name, string value)
        {
            context.GetOrCreateGlobalVariable(name).Value.TextValue = value;
        }
    }
}
