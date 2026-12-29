using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Zorro.Core;

namespace PeakLayers
{
    /// <summary>
    /// Loads the mod, or leaves the game as if it were not installed. After a PEAK update it is better to have no layers
    /// than a broken game. All patches go through <see cref="Run"/>.
    /// </summary>
    internal static class Startup
    {
        /// <summary>Other versions only get a warning in the log. Most updates change nothing that matters here.</summary>
        private const string TestedVersion = "3.2.0";

        /// <summary>Without what follows the number: 3.2.0 calls itself "3.2.0--logFile".</summary>
        private static readonly string GameVersion = Application.version.Split('-')[0];

        private static readonly Harmony Harmony = new Harmony(Plugin.Id);
        private static readonly Loading Loading = new Loading(Stop);
        private static bool _inPatch;

        public static void Begin(string modPath)
        {
            if (GameVersion != TestedVersion)
            {
                Plugin.Log.LogWarning($"Made for PEAK {TestedVersion}, but this is {GameVersion}. Trying anyway");
            }
            Loading.Patch(() =>
            {
                Stopwatch time = Stopwatch.StartNew();
                CheckReferences(modPath);
                long checkedAt = time.ElapsedMilliseconds;
                LocalLayers.Load(Path.Combine(Paths.ConfigPath, "PeakLayers.json"));
                Harmony.PatchAll(typeof(Plugin).Assembly);
                Plugin.Log.LogInfo($"Patched the game in {time.ElapsedMilliseconds} ms, of which {checkedAt} ms for checking it");
            });
        }

        /// <summary>
        /// Does the work of a patch, if the mod has loaded. Never throws, because it runs inside the game's own methods.
        /// </summary>
        /// <param name="head">A head to look at if loading still has to finish. May give null.</param>
        public static void Run(string what, Func<CustomizationRefs> head, Action action)
        {
            bool outer = _inPatch;
            _inPatch = true;
            try
            {
                if (Loading.Finish(() => CheckCosmetics(head), Start)) action();
            }
            catch (Exception e) { Plugin.Log.LogError("Failed to " + what + ": " + e); }
            finally { _inPatch = outer; }
        }

        // ---- Checks ----

        private static void CheckReferences(string modPath)
        {
#if FAIL_PATCHING
            throw new IncompatibleException("test of a failure before patching", new[] { "Nothing, this is a test build" });
#else
            List<string> problems = GameReferences.FindProblems(modPath, Paths.ManagedPath);
            if (problems.Count > 0) throw new IncompatibleException(Changed(problems), problems);
            typeof(Plugin).Assembly.GetTypes(); // Throws if a type does not fit, such as when an interface got new methods.
#endif
        }

        /// <summary>
        /// Only what the game itself brings. Items that are unknown here or come from cosmetic packs are no reason to stop.
        /// </summary>
        private static bool CheckCosmetics(Func<CustomizationRefs> givenHead)
        {
            if (Singleton<Customization>.Instance == null) return false;
            // The passport's scout first: nothing in the game changes its materials for a while, as it does on characters.
            PassportManager passport = PassportManager.instance;
            CustomizationRefs head = passport != null && passport.dummy != null ? passport.dummy.refs : givenHead();
            if (head == null) return false;

#if FAIL_COSMETICS
            throw new IncompatibleException("test of a failure with the cosmetics", new[] { "Nothing, this is a test build" });
#else
            var problems = new List<string>();
            foreach (LayerType type in Catalog.Supported)
            {
                CustomizationOption[] options = Catalog.Options(type);
                if (options == null || options.Length == 0) problems.Add("items of type " + type);
                else if (type == LayerType.Accessory && (options[0] == null || options[0].name != "Accessory_None")) problems.Add("Accessory_None");
            }
            // On characters the third eye is one of these too. It has the same properties.
            Renderer[] eyes = head.EyeRenderers ?? new Renderer[0];
            if (!eyes.Any(eye => eye != null)) problems.Add("eyes on the head");
            foreach (Renderer eye in eyes.Where(eye => eye != null)) LayerRig.CheckMaterial(problems, "eyes", eye, LayerRig.EyeProperties);
            LayerRig.CheckMaterial(problems, "mouth", head.mouthRenderer, LayerRig.MouthProperties);
            LayerRig.CheckMaterial(problems, "accessory", head.accessoryRenderer, LayerRig.AccessoryProperties);
            if (problems.Count > 0) throw new IncompatibleException(Changed(problems), problems.Distinct().ToList());
            return true;
#endif
        }

        private static string Changed(List<string> problems)
        {
            return $"PEAK {GameVersion} changed {problems[0]}" + (problems.Count > 1 ? $" and {problems.Count - 1} more" : "");
        }

        // ---- The end of loading ----

        private static void Start()
        {
            // The passport can be older than the cosmetics. It cannot have been opened yet, which the editor needs.
            if (PassportManager.instance != null) Plugin.Guard("add the editor to the passport", () => PassportEditor.AddTo(PassportManager.instance));
            Plugin.Guard("start sync", LayerSync.Start);
            Plugin.Log.LogInfo($"PeakLayers loaded, with PEAK {GameVersion}");
            Plugin.Guard("show a message", () => Notice.Show("PeakLayers loaded", true, 5f));
        }

        /// <summary>Nothing of ours has been drawn, changed or sent at this point, so taking off the patches is enough.</summary>
        private static void Stop(Exception e)
        {
            string reason = e is IncompatibleException ? e.Message : $"it does not work with PEAK {GameVersion}";
            Plugin.Log.LogError($"PeakLayers not loaded: {reason}");
            if (e is IncompatibleException incompatible)
            {
                foreach (string problem in incompatible.Problems) Plugin.Log.LogError("Missing or changed: " + problem);
            }
            else Plugin.Log.LogError(e);

            // Do not take off a patch while it runs. Until then it does nothing, since loading has failed.
            SynchronizationContext later = SynchronizationContext.Current;
            if (!_inPatch) Unpatch();
            else if (later != null) later.Post(_ => Unpatch(), null);
            Plugin.Guard("show a message", () => Notice.Show("PeakLayers not loaded: " + reason, false, 15f));
        }

        private static void Unpatch() { Plugin.Guard("take off the patches", Harmony.UnpatchSelf); }
    }
}
