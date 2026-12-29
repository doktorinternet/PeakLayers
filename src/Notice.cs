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
        private const float PaddingX = 12f;
        private const float PaddingY = 7f;
        private const float MaxTextWidth = 420f; // Longer reasons wrap.
        private const float LongestFrame = 0.1f; // So that it does not run out while a scene loads.

        private CanvasGroup _group;
        private float _left;

        public static void Show(string message, float seconds)
        {
            if (CanShow(SceneManager.GetActiveScene()))
            {
                Create(message, seconds);
                return;
            }
            SceneManager.sceneLoaded += OnSceneLoaded;

            void OnSceneLoaded(Scene scene, LoadSceneMode mode)
            {
                if (!CanShow(scene)) return;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                Plugin.Guard("show a message", () => Create(message, seconds));
            }
        }

        /// <summary>Not while mods load, nor during the logos.</summary>
        private static bool CanShow(Scene scene) { return scene.isLoaded && !string.IsNullOrEmpty(scene.name) && scene.name != "Pretitle"; }

        private static void Create(string message, float seconds)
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

                // A dark background instead of an outline, which fills up the thin letters of the game's font.
                Image box = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
                box.transform.SetParent(root.transform, false);
                box.color = new Color(0f, 0f, 0f, 0.65f);
                box.raycastTarget = false;

                var line = new GameObject("Text", typeof(RectTransform));
                line.transform.SetParent(box.transform, false);
                TextMeshProUGUI text = line.AddComponent<TextMeshProUGUI>();
                TMP_FontAsset font = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().FirstOrDefault(f => f.name == "DarumaDropOne-Regular SDF");
                if (font != null) text.font = font;
                text.richText = false;
                text.raycastTarget = false;
                text.fontSize = 16f;
                text.color = Color.white;
                text.alignment = TextAlignmentOptions.Center;
                text.text = message;
                Vector2 size = text.GetPreferredValues(message, MaxTextWidth, 0f);
                size = new Vector2(Mathf.Min(Mathf.Ceil(size.x) + 1f, MaxTextWidth), Mathf.Ceil(size.y));
                text.rectTransform.sizeDelta = size;
                RectTransform rect = box.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-Margin, -Margin);
                rect.sizeDelta = size + 2f * new Vector2(PaddingX, PaddingY);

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
