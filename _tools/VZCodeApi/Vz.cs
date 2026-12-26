using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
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
    /// The small C#-friendly wrapper around Vizzy variables used by the VZCode mod.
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

        /// <summary>Locks the executing craft to a PCI direction vector.</summary>
        public static void LockHeading(IThreadContext context, Vector3d direction)
        {
            ICraftNode node = GetHeadingNode(context);
            double lengthSquared = direction.sqrMagnitude;
            if (node == null || !(lengthSquared > 0.0) || double.IsInfinity(lengthSquared))
            {
                return;
            }

            if (node.IsPlayer)
            {
                context.Craft.NavSphere?.LockHeading(direction);
                return;
            }

            // Even LockCraftHeading uses the player's nav frame and borrows the
            // player's heading above 85 degrees. Resolve the vector locally instead.
            ICraftFlightData data = context.Craft.Data;
            if (data == null || data.North.sqrMagnitude == 0.0)
            {
                // At a pole there is no local north, but a PCI vector is still valid.
                node.Controls.TargetHeading = Quaterniond.FromQuaternion(
                    Quaternion.FromToRotation(Vector3.up, (direction / Math.Sqrt(lengthSquared)).ToVector3()));
                return;
            }

            double east = Vector3d.Dot(direction, data.East);
            double north = Vector3d.Dot(direction, data.North);
            double up = Vector3d.Dot(direction, data.PositionNormalized);
            double horizontal = Math.Sqrt(east * east + north * north);
            double pitch = Math.Atan2(up, horizontal) * (180.0 / Math.PI);
            double? heading = horizontal > Math.Abs(up) * 1e-10
                ? Math.Atan2(east, north) * (180.0 / Math.PI)
                : (double?)null;
            LockBackgroundAngles(node.Controls, data, pitch, heading);
        }

        /// <summary>
        /// Locks the executing craft toward a PCI point. Recompute and call this every
        /// frame if the point should stay fixed while the craft moves.
        /// </summary>
        public static void LockHeadingToward(IThreadContext context, Vector3d targetPosition)
        {
            if (context == null)
            {
                throw new ArgumentNullException("context");
            }

            ICraftFlightData data = context.Craft?.CraftScript?.FlightData;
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

        /// <summary>Locks the executing craft to its current attitude.</summary>
        public static void LockCurrentHeading(IThreadContext context)
        {
            ICraftNode node = GetHeadingNode(context);
            if (node == null) return;
            if (node.IsPlayer)
            {
                context.Craft.NavSphere?.LockCurrentHeading();
            }
            else
            {
                ICraftFlightData data = context.Craft.Data;
                if (data != null) LockHeading(context, data.CraftForward);
            }
        }

        /// <summary>Releases only the executing craft's heading lock.</summary>
        public static void UnlockHeading(IThreadContext context)
        {
            ICraftNode node = GetHeadingNode(context);
            if (node == null) return;
            if (node.IsPlayer)
            {
                context.Craft.NavSphere?.UnlockHeading();
            }
            else
            {
                node.Controls.TargetHeading = null;
            }
        }

        /// <summary>
        /// Locks the nav sphere pitch angle (degrees, same as the game's
        /// "set craft [pitch] to" block) and keeps the current heading angle.
        /// </summary>
        public static void SetNavPitch(IThreadContext context, double degrees)
        {
            SetNavAngles(context, degrees, null);
        }

        /// <summary>
        /// Locks the nav sphere heading angle (degrees) and keeps the current pitch angle.
        /// </summary>
        public static void SetNavHeading(IThreadContext context, double degrees)
        {
            SetNavAngles(context, null, degrees);
        }

        /// <summary>Locks both nav sphere angles at once (degrees).</summary>
        public static void LockHeadingAngles(
            IThreadContext context,
            double pitchDegrees,
            double headingDegrees)
        {
            SetNavAngles(context, pitchDegrees, headingDegrees);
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
        /// Awaits until <paramref name="condition"/> returns true, checking it once per
        /// frame. Use inside an async C# expression:
        /// <c>await Vz.Until(() =&gt; condition);</c>. The lambda is needed because the
        /// condition has to be evaluated again on every frame.
        /// </summary>
        public static VzWaitAwaitable Until(Func<bool> condition)
        {
            VzAsyncScheduler scheduler = VzAsyncScheduler.Active;
            if (scheduler == null)
            {
                throw new InvalidOperationException(
                    "Vz.Until can only be used inside an async C# expression method.");
            }

            return scheduler.Until(condition);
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

        // Staging can move the program to a new node between two calls. The scene
        // has a single NavSphere, so only its player node may use the UI methods.
        private static ICraftNode GetHeadingNode(IThreadContext context)
        {
            if (context == null) throw new ArgumentNullException("context");
            ICraftNode node = context.Craft?.CraftScript?.CraftNode;
            return node?.Controls == null ? null : node;
        }

        private static void SetNavAngles(IThreadContext context, double? pitch, double? heading)
        {
            ICraftNode node = GetHeadingNode(context);
            if (node == null) return;
            if (node.IsPlayer)
            {
                INavSphere nav = context.Craft.NavSphere;
                nav?.LockHeading((float)(pitch ?? nav.Pitch), (float)(heading ?? nav.Heading));
                return;
            }

            LockBackgroundAngles(node.Controls, context.Craft.Data, pitch, heading);
        }

        private static void LockBackgroundAngles(
            CraftControls controls, ICraftFlightData data, double? pitch, double? heading)
        {
            if (data == null || data.PositionNormalized.sqrMagnitude == 0.0 ||
                data.North.sqrMagnitude == 0.0) return;

            // Match the game's nav sphere axes in this craft's local horizon.
            // TargetDirection is TargetHeading * Vector3d.up.
            Quaternion horizon = Quaternion.LookRotation(
                data.PositionNormalized.ToVector3(), data.North.ToVector3());
            Quaterniond? target = controls.TargetHeading;
            if (target.HasValue && (!pitch.HasValue || !heading.HasValue))
            {
                // The right axis retains the azimuth even at vertical pitch.
                Quaternion local = Quaternion.Inverse(horizon) * target.Value.ToQuaternion();
                Vector3 right = local * Vector3.right;
                heading = heading ?? Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg;
                pitch = pitch ?? Mathf.Atan2(
                    (local * Vector3.up).z, (local * Vector3.forward).z) * Mathf.Rad2Deg;
            }

            controls.TargetHeading = Quaterniond.FromQuaternion(horizon
                * Quaternion.AngleAxis((float)(heading ?? data.Heading), Vector3.forward)
                * Quaternion.AngleAxis((float)(pitch ?? data.Pitch), Vector3.right));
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

    /// <summary>
    /// Per-expression scheduler for async/await. It owns the waiters and the captured
    /// continuations, and resumes them on the Unity main thread when the MOD evaluates the
    /// expression again on the next frame.
    /// </summary>
    internal sealed class VzAsyncScheduler : SynchronizationContext
    {
        [ThreadStatic]
        private static VzAsyncScheduler _current;

        private readonly object _gate = new object();
        private readonly Queue<Action> _posted = new Queue<Action>();
        private readonly List<Waiter> _waiters = new List<Waiter>();
        private SynchronizationContext _previousContext;
        private VzAsyncScheduler _previousScheduler;
        private int _ownerThreadId;

        internal static VzAsyncScheduler Active
        {
            get { return _current; }
        }

        internal static VzAsyncScheduler RequireCurrent()
        {
            VzAsyncScheduler scheduler = _current;
            if (scheduler == null)
            {
                throw new InvalidOperationException(
                    "This wait can only be used inside an async C# expression method.");
            }

            return scheduler;
        }

        internal void Enter()
        {
            _previousContext = SynchronizationContext.Current;
            _previousScheduler = _current;
            _ownerThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
            _current = this;
            SynchronizationContext.SetSynchronizationContext(this);
        }

        internal void Leave()
        {
            _current = _previousScheduler;
            SynchronizationContext.SetSynchronizationContext(_previousContext);
            _previousContext = null;
            _previousScheduler = null;
        }

        public override void Post(SendOrPostCallback d, object state)
        {
            if (d == null)
            {
                return;
            }

            lock (_gate)
            {
                _posted.Enqueue(delegate { d(state); });
            }
        }

        public override void Send(SendOrPostCallback d, object state)
        {
            if (d == null)
            {
                return;
            }

            if (ReferenceEquals(_current, this) ||
                _ownerThreadId == System.Threading.Thread.CurrentThread.ManagedThreadId)
            {
                d(state);
                return;
            }

            Exception error = null;
            using (ManualResetEventSlim completed = new ManualResetEventSlim(false))
            {
                Action action = delegate
                {
                    try
                    {
                        d(state);
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                    }
                    finally
                    {
                        completed.Set();
                    }
                };

                lock (_gate)
                {
                    _posted.Enqueue(action);
                }

                completed.Wait();
            }

            if (error != null)
            {
                throw new InvalidOperationException("Synchronization callback failed.", error);
            }
        }

        public override SynchronizationContext CreateCopy()
        {
            return this;
        }

        internal VzWaitAwaiter Wait(double seconds)
        {
            VzWaitAwaiter awaiter = new VzWaitAwaiter();
            awaiter.Scheduler = this;
            if (double.IsNaN(seconds) || seconds <= 0.0)
            {
                awaiter.FrameWait = true;
            }
            else
            {
                awaiter.Seconds = seconds;
            }

            return awaiter;
        }

        internal VzWaitAwaitable Until(Func<bool> condition)
        {
            if (condition == null)
            {
                throw new ArgumentNullException("condition");
            }

            VzWaitAwaitable awaitable = new VzWaitAwaitable();
            awaitable.Scheduler = this;
            awaitable.Condition = condition;
            return awaitable;
        }

        internal void Schedule(Action continuation, double seconds, bool frameWait, Func<bool> condition)
        {
            if (continuation == null)
            {
                throw new ArgumentNullException("continuation");
            }

            Waiter waiter = new Waiter();
            waiter.Continuation = continuation;
            waiter.Seconds = seconds;
            waiter.FrameWait = frameWait;
            waiter.Condition = condition;
            lock (_gate)
            {
                _waiters.Add(waiter);
            }
        }

        internal void Tick(double deltaTime)
        {
            if (double.IsNaN(deltaTime) || deltaTime < 0.0)
            {
                deltaTime = 0.0;
            }

            Enter();
            try
            {
                List<Waiter> snapshot;
                lock (_gate)
                {
                    snapshot = new List<Waiter>(_waiters);
                    _waiters.Clear();
                }

                List<Waiter> remaining = new List<Waiter>();
                List<Action> due = new List<Action>();
                foreach (Waiter waiter in snapshot)
                {
                    if (waiter.FrameWait)
                    {
                        due.Add(waiter.Continuation);
                    }
                    else if (waiter.Condition != null)
                    {
                        if (waiter.Condition())
                        {
                            due.Add(waiter.Continuation);
                        }
                        else
                        {
                            remaining.Add(waiter);
                        }
                    }
                    else
                    {
                        waiter.Seconds -= deltaTime;
                        if (waiter.Seconds <= 0.0)
                        {
                            due.Add(waiter.Continuation);
                        }
                        else
                        {
                            remaining.Add(waiter);
                        }
                    }
                }

                if (remaining.Count > 0)
                {
                    lock (_gate)
                    {
                        _waiters.AddRange(remaining);
                    }
                }

                foreach (Action action in due)
                {
                    action();
                    DrainPosted();
                }

                DrainPosted();
            }
            finally
            {
                Leave();
            }
        }

        private void DrainPosted()
        {
            while (true)
            {
                Action action;
                lock (_gate)
                {
                    if (_posted.Count == 0)
                    {
                        return;
                    }

                    action = _posted.Dequeue();
                }

                action();
            }
        }

        private sealed class Waiter
        {
            public Action Continuation;
            public double Seconds;
            public bool FrameWait;
            public Func<bool> Condition;
        }
    }

    /// <summary>
    /// Awaiter returned by the awaitable forms of the numeric wait extensions and
    /// <see cref="Vz.Until"/>. C# discovers these through the awaitable pattern.
    /// </summary>
    public struct VzWaitAwaiter : INotifyCompletion
    {
        internal VzAsyncScheduler Scheduler;
        internal double Seconds;
        internal bool FrameWait;
        internal Func<bool> Condition;

        public bool IsCompleted
        {
            get
            {
                return Condition != null && Condition();
            }
        }

        public void OnCompleted(Action continuation)
        {
            VzAsyncScheduler scheduler = Scheduler;
            if (scheduler == null)
            {
                throw new InvalidOperationException(
                    "This wait can only be used inside an async C# expression method.");
            }

            scheduler.Schedule(continuation, Seconds, FrameWait, Condition);
        }

        public void GetResult()
        {
        }
    }

    /// <summary>
    /// Awaitable returned by <see cref="Vz.Until"/>.
    /// </summary>
    public struct VzWaitAwaitable
    {
        internal VzAsyncScheduler Scheduler;
        internal Func<bool> Condition;

        public VzWaitAwaiter GetAwaiter()
        {
            VzWaitAwaiter awaiter = new VzWaitAwaiter();
            awaiter.Scheduler = Scheduler;
            awaiter.Condition = Condition;
            return awaiter;
        }
    }

    /// <summary>
    /// Drives one async C# expression: starts it, advances its waits on every frame and
    /// retrieves the result when the returned <see cref="Task"/> completes.
    /// </summary>
    public sealed class VzAsyncOperation
    {
        private readonly VzAsyncScheduler _scheduler = new VzAsyncScheduler();
        private Task _task;

        private VzAsyncOperation()
        {
        }

        public bool IsCompleted
        {
            get { return _task != null && _task.IsCompleted; }
        }

        /// <summary>
        /// Invokes an entry method under this operation's scheduler. When the entry method
        /// returns a <see cref="Task"/>, the operation is returned and
        /// <paramref name="immediateResult"/> is set to null. Otherwise the operation is not
        /// started and <paramref name="immediateResult"/> is the method's return value.
        /// </summary>
        public static VzAsyncOperation Start(Func<object> invoke, out object immediateResult)
        {
            if (invoke == null)
            {
                throw new ArgumentNullException("invoke");
            }

            VzAsyncOperation operation = new VzAsyncOperation();
            Task task;
            operation._scheduler.Enter();
            try
            {
                immediateResult = invoke();
                task = immediateResult as Task;
                operation._task = task;
            }
            finally
            {
                operation._scheduler.Leave();
            }

            if (task == null)
            {
                return null;
            }

            immediateResult = null;
            return operation;
        }

        public void Tick(double deltaTime)
        {
            _scheduler.Tick(deltaTime);
        }

        public object GetResult()
        {
            Task task = _task;
            if (task == null)
            {
                return null;
            }

            if (task.IsFaulted)
            {
                AggregateException aggregate = task.Exception;
                if (aggregate != null && aggregate.InnerExceptions.Count == 1)
                {
                    // Preserve the script frame and IL offset across the scheduler boundary.
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(aggregate.InnerExceptions[0]).Throw();
                }

                throw aggregate;
            }

            if (task.IsCanceled)
            {
                throw new OperationCanceledException();
            }

            Type type = task.GetType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                Type resultType = type.GetGenericArguments()[0];
                if (resultType.FullName == "System.Threading.Tasks.VoidTaskResult")
                {
                    return null;
                }

                PropertyInfo resultProperty = type.GetProperty("Result");
                if (resultProperty != null)
                {
                    return resultProperty.GetValue(task, null);
                }
            }

            return null;
        }
    }
}

/// <summary>
/// Makes numeric literals awaitable: <c>await 0</c> waits one frame and
/// <c>await 2.0</c> waits that many seconds of game time. These extension methods live in
/// the global namespace so every compiled expression can use them without an extra using.
/// </summary>
public static class VzNumberAwaitExtensions
{
    public static Assets.Scripts.Vizzy.VzWaitAwaiter GetAwaiter(this int seconds)
    {
        return Assets.Scripts.Vizzy.VzAsyncScheduler.RequireCurrent().Wait(seconds);
    }

    public static Assets.Scripts.Vizzy.VzWaitAwaiter GetAwaiter(this float seconds)
    {
        return Assets.Scripts.Vizzy.VzAsyncScheduler.RequireCurrent().Wait(seconds);
    }

    public static Assets.Scripts.Vizzy.VzWaitAwaiter GetAwaiter(this double seconds)
    {
        return Assets.Scripts.Vizzy.VzAsyncScheduler.RequireCurrent().Wait(seconds);
    }
}
