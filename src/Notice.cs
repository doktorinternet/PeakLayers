using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PeakLayers
{
    /// <summary>A line of text in the top right of the screen that goes away by itself and never takes clicks.</summary>
    internal sealed class Notice : MonoBehaviour
    {
        private const float FadeTime = 0.5f;
        // In units of a screen that is 720 high.
        private const float Margin = 14f;
        private const float MaxTextWidth = 520f; // Longer reasons wrap.
        private const float FontSize = 20f;
        private const float Outline = 0.08f; // Part of what the font allows.
        private const float LongestFrame = 0.1f; // So that it does not run out while a scene loads.

        private static readonly Color Good = new Color(0.08f, 0.6f, 0.2f);
        private static readonly Color Bad = new Color(0.85f, 0.1f, 0.1f);

        private CanvasGroup _group;
        private float _left;

        public static void Show(string message, bool good, float seconds)
        {
            if (CanShow(SceneManager.GetActiveScene()))
            {
                Create(message, good, seconds);
                return;
            }
            SceneManager.sceneLoaded += OnSceneLoaded;

            void OnSceneLoaded(Scene scene, LoadSceneMode mode)
            {
                if (!CanShow(scene)) return;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                Plugin.Guard("show a message", () => Create(message, good, seconds));
            }
        }

        /// <summary>Not while mods load, nor during the logos.</summary>
        private static bool CanShow(Scene scene) { return scene.isLoaded && !string.IsNullOrEmpty(scene.name) && scene.name != "Pretitle"; }

        private static void Create(string message, bool good, float seconds)
        {
            var root = new GameObject("PeakLayers message");
            try
            {
                DontDestroyOnLoad(root);
                Canvas canvas = root.AddComponent<Canvas>(); // Without a raycaster, so clicks go through.
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30000;
                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                scaler.matchWidthOrHeight = 1f; // Always 720 units high, like the passport.

                var line = new GameObject("Text", typeof(RectTransform));
                line.transform.SetParent(root.transform, false);
                TextMeshProUGUI text = line.AddComponent<TextMeshProUGUI>();
                TMP_FontAsset font = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().FirstOrDefault(f => f.name == "DarumaDropOne-Regular SDF");
                if (font != null) text.font = font;
                text.richText = false;
                text.raycastTarget = false;
                text.fontSize = FontSize;
                text.color = good ? Good : Bad;
                // An outline covers the edge of the letters on both sides, which fills up the game's thin font. Growing the
                // letters by as much puts all of it outside them.
                text.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, Outline);
                text.outlineColor = new Color32(255, 255, 255, 255);
                text.outlineWidth = Outline;
                text.UpdateMeshPadding();
                text.alignment = TextAlignmentOptions.TopRight;
                text.text = message;
                RectTransform rect = text.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-Margin, -Margin);
                rect.sizeDelta = new Vector2(MaxTextWidth, 100f);

                Notice notice = root.AddComponent<Notice>();
                notice._group = root.AddComponent<CanvasGroup>();
                notice._group.blocksRaycasts = notice._group.interactable = false;
                notice._left = seconds;
            }
            catch
            {
                Destroy(root);
                throw;
            }
        }

        private void Update()
        {
            _left -= Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            _group.alpha = Mathf.Clamp01(_left / FadeTime);
            if (_left <= 0f) Destroy(gameObject);
        }
    }
}
