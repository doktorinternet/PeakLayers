using System;
using BepInEx;
using BepInEx.Logging;

namespace PeakLayers
{
    [BepInPlugin(Id, "PeakLayers", "1.1.0")]
    [BepInIncompatibility("com.github.Spider-XD-Gaming.Multi-Cosmetic")] // Rewrites the same accessory renderer.
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "peaklayers";

        internal static ManualLogSource Log { get; private set; }

        private void Awake()
        {
            Log = Logger;
            Guard("load", () => Startup.Begin(Info.Location));
        }

        /// <summary>For things that may fail without stopping the rest. Patches use <see cref="Startup.Run"/> instead.</summary>
        internal static void Guard(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Log.LogError("Failed to " + what + ": " + e); }
        }
    }
}
