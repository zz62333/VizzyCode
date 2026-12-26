namespace Assets.Scripts
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using ModApi;
    using ModApi.Common;
    using ModApi.Mods;
    using UnityEngine;
    using Assets.Scripts.Vizzy;

    /// <summary>
    /// A singleton object representing this mod that is instantiated and initialize when the mod is loaded.
    /// </summary>
    public class Mod : ModApi.Mods.GameMod
    {
        /// <summary>
        /// Prevents a default instance of the <see cref="Mod"/> class from being created.
        /// </summary>
        private Mod() : base()
        {
        }

        /// <summary>
        /// Gets the singleton instance of the mod object.
        /// </summary>
        /// <value>The singleton instance of the mod object.</value>
        public static Mod Instance { get; } = GetModInstance<Mod>();

        public override void OnModLoaded()
        {
            base.OnModLoaded();

            try
            {
                Vizzy.Launch.LaunchController.Install();
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Flight panel registration failed: " + ex);
            }

            try
            {
                VizzyBlockRegistration.Register();
                VizzyToolboxPatch.Apply();
                Debug.Log("[VZCode] C# expression blocks registered.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to register C# expression blocks: " + ex);
            }
        }
    }
}
