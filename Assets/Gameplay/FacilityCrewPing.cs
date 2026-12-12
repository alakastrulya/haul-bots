using HaulBots.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityCrewPing : MonoBehaviour
    {
        internal const float PanelHeight = 78f;
        private const float ButtonHeight = 46f;
        private const float ButtonGap = 4f;
        private LobbyService lobby;
        private FacilitySound sound;
        private Text notice;
        private readonly Button[] buttons = new Button[3];
        private float noticeUntil;
        private float readyAt;

        internal void Initialize(RectTransform panel, FacilitySound audio)
        {
            sound = audio;
            lobby = LobbyBootstrap.Lobby;
            if (lobby != null)
                lobby.CrewPingReceived += OnReceived;

            float width = (panel.rect.width - 2f * ButtonGap) / 3f;
            CreateButton(panel, CrewPingKind.ComeHere, 0f, width);
            CreateButton(panel, CrewPingKind.Danger, width + ButtonGap, width);
            CreateButton(panel, CrewPingKind.NeedHelp, 2f * (width + ButtonGap), width);

            notice = CreateLabel(panel, "Crew ping notice", 11);
            notice.rectTransform.anchorMin = new Vector2(0f, 1f);
            notice.rectTransform.anchorMax = new Vector2(1f, 1f);
            notice.rectTransform.pivot = new Vector2(.5f, 1f);
            notice.rectTransform.offsetMin = new Vector2(0f, -PanelHeight + 3f);
            notice.rectTransform.offsetMax = new Vector2(0f, -ButtonHeight - 2f);
        }

        private void CreateButton(Transform parent, CrewPingKind kind, float x, float width)
        {
            var buttonObject = new GameObject("Crew ping " + kind, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)buttonObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(width, ButtonHeight);
            var image = buttonObject.GetComponent<Image>();
            image.color = new Color(.15f, .22f, .31f, .96f);
            var button = buttonObject.GetComponent<Button>();
            buttons[(int)kind] = button;
            button.targetGraphic = image;
            button.onClick.AddListener(() => Send(kind));
            var label = CreateLabel(rect, "Ping label", 12);
            label.text = PingLabel(kind);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(2f, 2f);
            label.rectTransform.offsetMax = new Vector2(-2f, -2f);
        }

        private static Text CreateLabel(Transform parent, string name, int size)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.supportRichText = false;
            return label;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f6Key.wasPressedThisFrame)
                    Send(CrewPingKind.ComeHere);
                else if (keyboard.f7Key.wasPressedThisFrame)
                    Send(CrewPingKind.Danger);
                else if (keyboard.f8Key.wasPressedThisFrame)
                    Send(CrewPingKind.NeedHelp);
            }
            if (notice.text.Length > 0 && Time.unscaledTime >= noticeUntil)
                notice.text = "";
            foreach (Button button in buttons)
                button.interactable = Time.unscaledTime >= readyAt;
        }

        private void Send(CrewPingKind kind)
        {
            if (Time.unscaledTime < readyAt)
                return;
            readyAt = Time.unscaledTime + 1.5f;

            if (lobby != null && !lobby.SendCrewPing(kind))
            {
                Show(Localize("Нет связи с экипажем", "Crew disconnected", "Экипажбен байланыс жоқ"));
                return;
            }

            sound.PlayPing(kind);
            string label = PingLabel(kind);
            Show(lobby == null ? label : Localize("Отправлено", "Sent", "Жіберілді") + " · " + label);
        }

        private void OnReceived(string sender, CrewPingKind kind)
        {
            sound.PlayPing(kind);
            Show(sender + " · " + PingLabel(kind));
        }

        private void Show(string message)
        {
            notice.text = message;
            noticeUntil = Time.unscaledTime + 2.5f;
        }

        private static string PingLabel(CrewPingKind kind) => kind switch
        {
            CrewPingKind.Danger => Localize("Опасность", "Danger", "Қауіп"),
            CrewPingKind.NeedHelp => Localize("Помощь", "Need help", "Көмек керек"),
            _ => Localize("Сюда", "Come here", "Мұнда")
        };

        private static string Localize(string russian, string english, string kazakh) =>
            LobbyText.Language switch
            {
                LobbyLanguage.English => english,
                LobbyLanguage.Kazakh => kazakh,
                _ => russian
            };

        private void OnDestroy()
        {
            if (lobby != null)
                lobby.CrewPingReceived -= OnReceived;
        }
    }
}
