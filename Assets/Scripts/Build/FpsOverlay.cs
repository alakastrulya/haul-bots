#if HAULBOTS_FPS
using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Build
{
    /// <summary>
    /// Frame-rate readout for performance tests on phones. It is compiled only into the
    /// "Build Android APK (test)" build (HAULBOTS_FPS define), never into the signed release.
    /// Shows the current FPS, the average and the worst one-second FPS over the last 10 seconds.
    /// </summary>
    public sealed class FpsOverlay : MonoBehaviour
    {
        const float Window = 10f;      // seconds kept for avg / min
        const float Refresh = .5f;     // how often the numbers on screen change

        readonly Queue<float> frames = new Queue<float>();   // unscaled frame times
        float windowTime, nextRefresh, current, average, worst;
        GUIStyle style;
        string text = "FPS …";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("Haul Bots FPS");
            DontDestroyOnLoad(go);
            go.AddComponent<FpsOverlay>();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            frames.Enqueue(dt);
            windowTime += dt;
            while (windowTime > Window && frames.Count > 1) windowTime -= frames.Dequeue();

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + Refresh;
            current = 1f / dt;
            average = frames.Count / windowTime;
            worst = WorstSecond();
            text = $"FPS {current:0}  ·  avg {average:0}  ·  min {worst:0}  (10 s)\n" +
                   $"{SystemInfo.deviceModel}  ·  target {Application.targetFrameRate}  ·  " +
                   $"{QualitySettings.names[QualitySettings.GetQualityLevel()]}";
        }

        // Lowest FPS of any whole second inside the window: shows stutters the average hides.
        float WorstSecond()
        {
            float lowest = float.MaxValue, bucket = 0f;
            int count = 0;
            foreach (float dt in frames)
            {
                bucket += dt; count++;
                if (bucket < 1f) continue;
                lowest = Mathf.Min(lowest, count / bucket);
                bucket = 0f; count = 0;
            }
            return lowest == float.MaxValue ? average : lowest;
        }

        void OnGUI()
        {
            if (style == null)
            {
                float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
                style = new GUIStyle(GUI.skin.box)
                {
                    fontSize = Mathf.RoundToInt(dpi / 160f * 11f),
                    alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(8, 8, 4, 4)
                };
                style.normal.textColor = Color.white;
            }
            Rect safe = Screen.safeArea;
            Vector2 size = style.CalcSize(new GUIContent(text));
            // GUI y goes down from the top; safeArea y goes up from the bottom.
            GUI.Box(new Rect(safe.xMin + 8, Screen.height - safe.yMax + 8, size.x, size.y), text, style);
        }
    }
}
#endif
