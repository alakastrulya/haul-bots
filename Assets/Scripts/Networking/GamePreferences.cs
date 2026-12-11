using System;
using UnityEngine;

namespace HaulBots.Networking
{
    /// <summary>Player preferences shared by lobby and gameplay. Values apply immediately.</summary>
    public static class GamePreferences
    {
        const string Prefix = "HaulBots.Settings.";
        public static event Action Changed;
        public static float MasterVolume { get; private set; }
        public static float UiVolume { get; private set; }
        public static float EffectsVolume { get; private set; } = 1f;
        public static float BackgroundVolume { get; private set; } = 1f;
        public static float TextScale { get; private set; }
        public static int FrameRate { get; private set; }
        public static int QualityTier { get; private set; }
        public static bool KeepAwake { get; private set; }
        public static bool HighContrast { get; private set; }
        static bool pendingSave;
        static float lastChange;

        public static void Load()
        {
            MasterVolume = ReadFloat("MasterVolume", .8f, 0, 1);
            UiVolume = ReadFloat("UiVolume", .65f, 0, 1);
            EffectsVolume = ReadFloat("EffectsVolume", 1f, 0, 1);
            BackgroundVolume = ReadFloat("BackgroundVolume", 1f, 0, 1);
            TextScale = ReadFloat("TextScale", 1, .9f, 1.1f);
            int fps = PlayerPrefs.GetInt(Prefix + "FrameRate", 60);
            FrameRate = fps == 30 || fps == 120 ? fps : 60;
            QualityTier = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "QualityTier", 1), 0, 2);
            KeepAwake = PlayerPrefs.GetInt(Prefix + "KeepAwake", 1) == 1;
            HighContrast = PlayerPrefs.GetInt(Prefix + "HighContrast", 0) == 1;
            ApplyAll();
        }
        static float ReadFloat(string key, float fallback, float min, float max)
        {
            float value = PlayerPrefs.GetFloat(Prefix + key, fallback);
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
        }
        public static void SetMasterVolume(float value) { MasterVolume = Mathf.Clamp01(value); AudioListener.volume = MasterVolume; Store(); }
        public static void SetUiVolume(float value) { UiVolume = Mathf.Clamp01(value); Store(); }
        public static void SetEffectsVolume(float value) { EffectsVolume = Mathf.Clamp01(value); Store(); }
        public static void SetBackgroundVolume(float value) { BackgroundVolume = Mathf.Clamp01(value); Store(); }
        public static void SetTextScale(float value) { TextScale = Mathf.Clamp(value, .9f, 1.1f); Store(); }
        public static void SetFrameRate(int value) { FrameRate = value == 30 || value == 120 ? value : 60; ApplyFrameRate(); Store(); }
        public static void SetQuality(int tier) { QualityTier = Mathf.Clamp(tier, 0, 2); ApplyQuality(); Store(); }
        public static void SetKeepAwake(bool value) { KeepAwake = value; ApplySleep(); Store(); }
        public static void SetHighContrast(bool value) { HighContrast = value; Store(); }
        public static int QualityIndex(int tier)
        {
            int last = Mathf.Max(0, QualitySettings.names.Length - 1);
            return tier == 0 ? 0 : tier == 1 ? last / 2 : last;
        }
        static void ApplyQuality() { QualitySettings.SetQualityLevel(QualityIndex(QualityTier), true); ApplyFrameRate(); }
        static void ApplyFrameRate() { QualitySettings.vSyncCount = 0; Application.targetFrameRate = FrameRate; }
        static void ApplySleep() { Screen.sleepTimeout = KeepAwake ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting; }
        static void ApplyAll() { AudioListener.volume = MasterVolume; ApplyQuality(); ApplySleep(); }
        public static void Reset()
        {
            MasterVolume = .8f; UiVolume = .65f; EffectsVolume = 1f; BackgroundVolume = 1f; TextScale = 1; FrameRate = 60;
            QualityTier = 1; KeepAwake = true; HighContrast = false;
            LobbyText.Set(LobbyLanguage.Russian);
            ApplyAll(); Store(); Save();
        }
        static void Store()
        {
            PlayerPrefs.SetFloat(Prefix + "MasterVolume", MasterVolume);
            PlayerPrefs.SetFloat(Prefix + "UiVolume", UiVolume);
            PlayerPrefs.SetFloat(Prefix + "EffectsVolume", EffectsVolume);
            PlayerPrefs.SetFloat(Prefix + "BackgroundVolume", BackgroundVolume);
            PlayerPrefs.SetFloat(Prefix + "TextScale", TextScale);
            PlayerPrefs.SetInt(Prefix + "FrameRate", FrameRate);
            PlayerPrefs.SetInt(Prefix + "QualityTier", QualityTier);
            PlayerPrefs.SetInt(Prefix + "KeepAwake", KeepAwake ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "HighContrast", HighContrast ? 1 : 0);
            pendingSave = true; lastChange = Time.unscaledTime;
            Changed?.Invoke();
        }
        public static void Tick() { if (pendingSave && Time.unscaledTime - lastChange > .5f) Save(); }
        public static void Save() { if (pendingSave) { PlayerPrefs.Save(); pendingSave = false; } }
    }
}
