using UnityEngine;
using UnityEngine.UI;

namespace HaulBots.Networking
{
    public sealed partial class LobbyBootstrap
    {
        bool settingsOpen, confirmReset;
        int settingsTab;
        AudioSource uiAudio;
        AudioClip uiClick;
        AudioSource menuAudio;
        AudioClip menuMusic;

        void SetSettingsOpen(bool value)
        {
            settingsOpen = value; confirmReset = false; dirty = true;
            if (!value) GamePreferences.Save();
            // Opening settings never pauses the network or changes readiness.
        }
        void CreateUiAudio()
        {
            uiAudio = gameObject.AddComponent<AudioSource>();
            uiAudio.playOnAwake = false; uiAudio.spatialBlend = 0;
            uiClick = Resources.Load<AudioClip>("Audio/Foley/UiClick");
            menuMusic = Resources.Load<AudioClip>("Audio/Foley/MenuMusic");
            menuAudio = gameObject.AddComponent<AudioSource>();
            menuAudio.playOnAwake = false;
            menuAudio.loop = true;
            menuAudio.clip = menuMusic;
            GamePreferences.Changed += ApplyMenuVolume;
            ApplyMenuVolume();
            menuAudio.Play();
        }
        void ApplyMenuVolume()
        {
            menuAudio.volume = .26f * GamePreferences.BackgroundVolume;
        }

        void PlayUiClick()
        {
            if (uiAudio != null && uiClick != null && GamePreferences.UiVolume > 0)
                uiAudio.PlayOneShot(uiClick, GamePreferences.UiVolume);
        }
        void DrawSettings()
        {
            var backdrop = Box(root, "Settings blocker", 0, 0, root.sizeDelta.x, root.sizeDelta.y, new Color(0, 0, 0, .88f));
            backdrop.GetComponent<Image>().raycastTarget = true;
            float width = Portrait ? 856 : 1000;
            float height = Portrait ? 930 : 800;
            var panel = Frame(root, "Settings dialog", Portrait ? 20 : 200, Portrait ? 120 : 25, width, height);
            Label(panel, T("Настройки"), 32, 20, width - 190, 70, 42, White, true);
            Button(panel, "CloseSettings", "X", width - 96, 28, 64, 56, Muted, () => SetSettingsOpen(false));
            Label(panel, T("Изменения сохраняются автоматически"), 32, 91, width - 64, 35, 20, Muted);
            string[] tabs = { "Общее", "Звук", "Экран" };
            float tabWidth = (width - 88) / 3;
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                Button(panel, "SettingsTab" + i, T(tabs[i]), 32 + i * (tabWidth + 12), 140, tabWidth, 58,
                    tab == settingsTab ? Mint : Muted, () => { settingsTab = tab; dirty = true; });
            }
            float available = width - 64;
            if (settingsTab == 0)
            {
                Label(panel, T("Язык"), 32, 224, available, 34, 23, White, true);
                Options(panel, "Language", new[] { "Русский", "English", "Қазақша" }, (int)LobbyText.Language, 272, available,
                    value => { LobbyText.Set((LobbyLanguage)value); dirty = true; });
                SettingToggle(panel, "KeepAwake", "Не выключать экран", "Экран остаётся включённым во время игры", 382, available, GamePreferences.KeepAwake,
                    () => { GamePreferences.SetKeepAwake(!GamePreferences.KeepAwake); dirty = true; });
                Label(panel, T("Настройки сохраняются на время смены"), 32, 552, available, 64, 22, Muted);
            }
            else if (settingsTab == 1)
            {
                VolumeSlider(panel, "MasterVolume", "Общая громкость", 216, available, GamePreferences.MasterVolume, GamePreferences.SetMasterVolume);
                VolumeSlider(panel, "EffectsVolume", "Игровые эффекты", 314, available, GamePreferences.EffectsVolume, GamePreferences.SetEffectsVolume);
                VolumeSlider(panel, "BackgroundVolume", "Музыка и фон", 412, available, GamePreferences.BackgroundVolume, GamePreferences.SetBackgroundVolume);
                VolumeSlider(panel, "UiVolume", "Звуки интерфейса", 510, available, GamePreferences.UiVolume, GamePreferences.SetUiVolume);
                Button(panel, "PreviewSound", T("Проверить звук"), 32, 622, available, 56, Gold, () => { });
            }
            else
            {
                Label(panel, T("Частота кадров"), 32, 218, available, 32, 23, White, true);
                int fps = GamePreferences.FrameRate == 30 ? 0 : GamePreferences.FrameRate == 120 ? 2 : 1;
                Options(panel, "FrameRate", new[] { "30 FPS", "60 FPS", "120 FPS" }, fps, 258, available,
                    value => { GamePreferences.SetFrameRate(new[] { 30, 60, 120 }[value]); dirty = true; });
                Label(panel, T("Качество графики"), 32, 332, available, 32, 23, White, true);
                Options(panel, "Quality", new[] { T("Низкое"), T("Среднее"), T("Высокое") }, GamePreferences.QualityTier, 372, available,
                    value => { GamePreferences.SetQuality(value); dirty = true; });
                Label(panel, T("Размер текста"), 32, 446, available, 32, 23, White, true);
                int text = GamePreferences.TextScale < .95f ? 0 : GamePreferences.TextScale > 1.05f ? 2 : 1;
                Options(panel, "TextSize", new[] { "90%", "100%", "110%" }, text, 486, available,
                    value => { GamePreferences.SetTextScale(new[] { .9f, 1f, 1.1f }[value]); dirty = true; });
                SettingToggle(panel, "HighContrast", "Высокий контраст", "Более яркие подписи и границы панелей", 580, available, GamePreferences.HighContrast,
                    () => { GamePreferences.SetHighContrast(!GamePreferences.HighContrast); dirty = true; });
            }
            Button(panel, "ResetSettings", T("Сбросить настройки"), 32, height - 82, (available - 20) * .52f, 56, Muted,
                () => { confirmReset = true; dirty = true; });
            Button(panel, "DoneSettings", T("Готово"), 52 + (available - 20) * .52f, height - 82, (available - 20) * .48f, 56, Mint,
                () => SetSettingsOpen(false));
            if (confirmReset) DrawResetConfirmation(panel, width, height);
        }
        void Options(RectTransform p, string id, string[] labels, int selected, float y, float width, System.Action<int> choose)
        {
            float w = (width - 24) / 3;
            for (int i = 0; i < labels.Length; i++)
            {
                int value = i;
                Button(p, id + i, labels[i], 32 + i * (w + 12), y, w, 56, i == selected ? Mint : Muted, () => choose(value));
            }
        }
        void SettingToggle(RectTransform p, string id, string title, string description, float y, float width, bool enabled, UnityEngine.Events.UnityAction action)
        {
            Label(p, T(title), 32, y, width - 190, 36, 23, White, true);
            Label(p, T(description), 32, y + 40, width - 190, 56, 20, Muted);
            Button(p, id, T(enabled ? "Вкл." : "Выкл."), 32 + width - 168, y + 8, 168, 60, enabled ? Mint : Muted, action);
        }
        void VolumeSlider(RectTransform p, string id, string title, float y, float width, float value, UnityEngine.Events.UnityAction<float> changed)
        {
            Label(p, T(title), 32, y, width - 130, 36, 24, White, true);
            var number = Label(p, Mathf.RoundToInt(value * 100) + "%", width - 78, y, 110, 36, 24, Mint, true);
            number.alignment = TextAnchor.MiddleRight;
            var r = Box(p, id, 32, y + 36, width, 60, new Color(0, 0, 0, 0));
            r.GetComponent<Image>().raycastTarget = true;
            var slider = r.gameObject.AddComponent<Slider>();
            Box(r, "Track", 0, 24, width, 12, Ink);
            var fillArea = Rect(r, "Fill area", 14, 24, width - 28, 12);
            var fill = Box(fillArea, "Fill", 0, 0, width - 28, 12, Mint);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var handleArea = Rect(r, "Handle area", 14, 0, width - 28, 60);
            var handle = Box(handleArea, "Handle", 0, 0, 28, 48, White);
            // Slider stretches the handle vertically; subtract padding from its height.
            handle.sizeDelta = new Vector2(28, -12);
            handle.anchorMin = handle.anchorMax = new Vector2(0, .5f); handle.pivot = new Vector2(.5f, .5f); handle.anchoredPosition = Vector2.zero;
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight; slider.minValue = 0; slider.maxValue = 1;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => { changed(v); number.text = Mathf.RoundToInt(v * 100) + "%"; });
        }
        void DrawResetConfirmation(RectTransform p, float width, float height)
        {
            var block = Box(p, "Reset blocker", 0, 0, width, height, new Color(0, 0, 0, .94f));
            block.GetComponent<Image>().raycastTarget = true;
            Label(p, T("Сбросить настройки?"), 40, height * .3f, width - 80, 80, 36, White, true);
            Label(p, T("Язык, звук и экран вернутся к исходным значениям. Комната сохранится."), 40, height * .3f + 100, width - 80, 100, 23, Muted);
            Button(p, "CancelReset", T("Отмена"), 40, height * .3f + 230, (width - 96) / 2, 68, Muted, () => { confirmReset = false; dirty = true; });
            Button(p, "ConfirmReset", T("Сбросить"), 56 + (width - 96) / 2, height * .3f + 230, (width - 96) / 2, 68, Gold,
                () => { GamePreferences.Reset(); confirmReset = false; dirty = true; });
        }
    }
}
