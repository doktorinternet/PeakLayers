using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace PeakLayers
{
    [BepInPlugin(Id, "PeakLayers", "0.2.0")]
    [BepInIncompatibility("com.github.Spider-XD-Gaming.Multi-Cosmetic")] // Rewrites the same accessory renderer.
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "peaklayers";

        internal static ManualLogSource Log { get; private set; }

        private void Awake()
        {
            Log = Logger;
            LocalLayers.Load(Path.Combine(Paths.ConfigPath, "PeakLayers.json"));
            new Harmony(Id).PatchAll(typeof(Plugin).Assembly);
            // Photon creates scene objects when first touched, so wait until a scene exists.
            SceneManager.sceneLoaded += OnFirstScene;
            Log.LogInfo("PeakLayers loaded");
        }

        private static void OnFirstScene(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnFirstScene;
            Guard("start sync", LayerSync.Start);
        }

        /// <summary>Our code runs inside the game's own methods; a failure here must never break them.</summary>
        internal static void Guard(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Log.LogError("Failed to " + what + ": " + e); }
        }
    }
}
