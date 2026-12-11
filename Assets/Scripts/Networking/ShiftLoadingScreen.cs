using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HaulBots.Networking
{
    /// <summary>
    /// Covers the screen while the shift scene loads and builds its first floor,
    /// so the player sees a loading screen instead of an empty camera.
    /// </summary>
    public sealed class ShiftLoadingScreen : MonoBehaviour
    {
        const float MinimumSeconds = .6f;
        const float FadeSeconds = .25f;
        static readonly Color Ink = new Color32(0x12, 0x16, 0x22, 0xFF);
        static readonly Color Track = new Color32(0x20, 0x28, 0x38, 0xFF);
        static readonly Color Mint = new Color32(0x79, 0xE2, 0xCA, 0xFF);
        static readonly Color White = new Color32(0xF1, 0xF5, 0xFA, 0xFF);

        CanvasGroup group;
        RectTransform fill;

        public static void Show(string scene, string message)
        {
            var go = new GameObject("Shift loading screen");
            DontDestroyOnLoad(go);
            go.AddComponent<ShiftLoadingScreen>().Begin(scene, message);
        }

        void Begin(string scene, string message)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true;
            gameObject.AddComponent<GraphicRaycaster>();

            var background = Element("Background", transform, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            var backgroundRect = background.rectTransform;
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
            background.color = Ink;

            var bot = Element("Walking bot", transform, new Vector2(0, 120), new Vector2(260, 260)).gameObject;
            var portrait = bot.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            var animator = bot.AddComponent<CrewSpriteAnimator>();
            animator.SetSlot(Random.Range(0, 4));
            animator.Play(CrewSpriteAnimator.Action.Walk);

            var label = Element("Message", transform, new Vector2(0, -60), new Vector2(1200, 70)).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = message;
            label.fontSize = 44;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = White;
            label.raycastTarget = false;

            var bar = Element("Progress", transform, new Vector2(0, -140), new Vector2(640, 14)).gameObject.AddComponent<Image>();
            bar.color = Track;
            bar.raycastTarget = false;
            fill = Element("Progress fill", bar.transform, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0, 1);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = Mint;
            fillImage.raycastTarget = false;

            StartCoroutine(Load(scene));
        }

        IEnumerator Load(string scene)
        {
            float started = Time.unscaledTime;
            var operation = SceneManager.LoadSceneAsync(scene);
            while (!operation.isDone)
            {
                SetProgress(Mathf.Clamp01(operation.progress / .9f) * .8f);
                yield return null;
            }
            // The scene is loaded; its Start methods build the floor during the next frames.
            SetProgress(.9f);
            yield return null;
            yield return null;
            SetProgress(1f);
            while (Time.unscaledTime - started < MinimumSeconds) yield return null;

            group.blocksRaycasts = false;
            for (float t = 0; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / FadeSeconds;
                yield return null;
            }
            Destroy(gameObject);
        }

        void SetProgress(float value) => fill.anchorMax = new Vector2(value, 1);

        static RectTransform Element(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
