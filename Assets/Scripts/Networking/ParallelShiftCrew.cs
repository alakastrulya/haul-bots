using System.Collections.Generic;
using System.Text;
using HaulBots.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace HaulBots.Networking
{
    /// <summary>
    /// Parallel shift: every phone plays the same floor on its own. This component reports the local
    /// robot to the room, draws the other crew members as translucent "ghosts" and shows a live scoreboard.
    /// Loot and the bank are shared by CoopShift; monsters stay local to each phone.
    /// </summary>
    public sealed class ParallelShiftCrew : MonoBehaviour
    {
        const float SendInterval = .125f;   // 8 updates per second
        const float GhostAlpha = .55f;
        const float StaleSeconds = 3f;      // no update for this long: the ghost fades out
        static readonly Color Ink = new Color32(0x12, 0x16, 0x22, 0xE6);
        static readonly Color Mint = new Color32(0x79, 0xE2, 0xCA, 0xFF);
        static readonly Color Gold = new Color32(0xF8, 0xC9, 0x71, 0xFF);
        static readonly Color Paper = new Color32(0xF1, 0xF5, 0xFA, 0xFF);
        static readonly Color Muted = new Color32(0xA9, 0xB6, 0xC9, 0xFF);

        sealed class Ghost
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public CrewSpriteAnimator Animator;
            public TextMesh Label;
            public Vector2 Shown;
            public bool Placed;
        }

        readonly Dictionary<int, Ghost> ghosts = new Dictionary<int, Ghost>();
        LobbyService lobby;
        FacilityRun run;
        SpriteRenderer template;
        Vector3 bodyOffset;
        Font font;
        float nextSend;
        RectTransform board;
        Text boardTitle;
        Text boardRows;
        string firstOut = "";

        void Start()
        {
            lobby = LobbyBootstrap.Lobby;
            run = FindFirstObjectByType<FacilityRun>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildBoard();
        }

        void Update()
        {
            if (lobby == null || !lobby.Started || run == null) { Destroy(gameObject); return; }
            CrewHealth me = run.ViewedPlayer;
            if (me == null || run.Economy == null) return;
            if (template == null) FindTemplate(me);

            if (Time.unscaledTime >= nextSend)
            {
                nextSend = Time.unscaledTime + SendInterval;
                // Down as soon as this phone's crew is down, even while teammates keep playing.
                var state = run.Economy.Extracted ? CrewState.Extracted : run.Lost || !LocalCrewAlive() ? CrewState.Down : CrewState.Playing;
                lobby.SendCrewStatus(me.Position, run.Economy.Banked, state);
            }
            UpdateGhosts();
            UpdateBoard();
        }

        bool LocalCrewAlive()
        {
            foreach (CrewHealth member in run.Crew)
                if (member != null && member.IsAlive) return true;
            return false;
        }

        void FindTemplate(CrewHealth me)
        {
            var animator = me.GetComponentInChildren<CrewSpriteAnimator>();
            template = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
            // Each crew member keeps the colour of their lobby slot, on their own phone and as a ghost on the others.
            if (animator != null) animator.SetSlot(SlotOf(lobby.LocalId));
            if (template != null) bodyOffset = template.transform.position - (Vector3)me.Position;
        }

        void UpdateGhosts()
        {
            var seen = new HashSet<int>();
            foreach (var pair in lobby.Crew)
            {
                if (pair.Key == lobby.LocalId) continue;
                seen.Add(pair.Key);
                if (!ghosts.TryGetValue(pair.Key, out var ghost))
                {
                    ghost = CreateGhost(pair.Key);
                    ghosts[pair.Key] = ghost;
                }
                Move(pair.Key, ghost, pair.Value);
            }
            var gone = new List<int>();
            foreach (var pair in ghosts) if (!seen.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (int id in gone) { Destroy(ghosts[id].Root); ghosts.Remove(id); }
        }

        Ghost CreateGhost(int id)
        {
            var ghost = new Ghost { Root = new GameObject("Crew ghost " + id) };
            ghost.Root.transform.SetParent(transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(ghost.Root.transform, false);
            body.transform.localPosition = bodyOffset;
            // The SpriteRenderer must exist before CrewSpriteAnimator wakes up and looks for it.
            ghost.Body = body.AddComponent<SpriteRenderer>();
            if (template != null)
            {
                ghost.Body.sortingLayerID = template.sortingLayerID;
                ghost.Body.sortingOrder = template.sortingOrder - 1;
                body.transform.localScale = template.transform.lossyScale;
            }
            ghost.Animator = body.AddComponent<CrewSpriteAnimator>();
            ghost.Animator.SetSlot(SlotOf(id));

            var label = new GameObject("Name");
            label.transform.SetParent(ghost.Root.transform, false);
            float height = template != null && template.sprite != null ? template.bounds.size.y : 1.2f;
            label.transform.localPosition = bodyOffset + Vector3.up * (height * .55f);
            ghost.Label = label.AddComponent<TextMesh>();
            ghost.Label.font = font;
            ghost.Label.fontSize = 48;
            ghost.Label.characterSize = .05f;
            ghost.Label.anchor = TextAnchor.LowerCenter;
            ghost.Label.alignment = TextAlignment.Center;
            var labelRenderer = label.GetComponent<MeshRenderer>();
            labelRenderer.sharedMaterial = font.material;
            if (template != null) labelRenderer.sortingLayerID = template.sortingLayerID;
            labelRenderer.sortingOrder = 1000;
            return ghost;
        }

        void Move(int id, Ghost ghost, CrewStatus status)
        {
            bool stale = Time.unscaledTime - status.ReceivedAt > StaleSeconds;
            bool visible = status.State != CrewState.Extracted && !stale;
            ghost.Root.SetActive(visible);
            if (!visible) return;

            Vector2 previous = ghost.Shown;
            if (!ghost.Placed || Vector2.Distance(ghost.Shown, status.Position) > 4f)
            {
                ghost.Shown = status.Position;   // first update or a jump (pit, revive): no slide
                ghost.Placed = true;
            }
            else
            {
                // Smoothly follow the last reported position between network updates.
                ghost.Shown = Vector2.Lerp(ghost.Shown, status.Position, 1f - Mathf.Exp(-12f * Time.deltaTime));
            }
            ghost.Root.transform.position = ghost.Shown;

            float speed = Time.deltaTime > 0f ? (ghost.Shown - previous).magnitude / Time.deltaTime : 0f;
            ghost.Animator.Play(speed > .3f ? CrewSpriteAnimator.Action.Walk : CrewSpriteAnimator.Action.Idle);
            float dx = ghost.Shown.x - previous.x;
            if (Mathf.Abs(dx) > .001f) ghost.Body.flipX = dx < 0f;

            bool down = status.State == CrewState.Down;
            ghost.Body.color = new Color(1f, 1f, 1f, down ? GhostAlpha * .45f : GhostAlpha);
            ghost.Label.text = NameOf(id, status);
            ghost.Label.color = down ? Muted : Mint;
        }

        string NameOf(int id, CrewStatus status)
        {
            var player = lobby.Players.Find(p => p.Id == id);
            string name = player != null ? player.Name : "?";
            return status.State == CrewState.Down ? name + " · " + LobbyText.Get("выбыл") : name;
        }

        int SlotOf(int id)
        {
            int index = lobby.Players.FindIndex(p => p.Id == id);
            return Mathf.Clamp(index < 0 ? 0 : index, 0, 3);
        }

        void BuildBoard()
        {
            var canvasObject = new GameObject("Parallel shift board", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20; // under the HUD (30), so pause, shop and result windows cover it
            float dpi = Screen.dpi > 0 ? Screen.dpi : 160f * Screen.height / 720f;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = Mathf.Max(1f, dpi / 160f);

            board = new GameObject("Board", typeof(RectTransform)).GetComponent<RectTransform>();
            board.SetParent(canvasObject.transform, false);
            // Top centre, below the place reserved for the pause button.
            board.anchorMin = board.anchorMax = board.pivot = new Vector2(.5f, 1f);
            Rect safe = Screen.safeArea;
            float topInset = (Screen.height - safe.yMax) / scaler.scaleFactor;
            board.anchoredPosition = new Vector2(0f, -(topInset + 64f));
            board.sizeDelta = new Vector2(240f, 30f);
            board.gameObject.AddComponent<Image>().color = Ink;
            var layout = board.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 6, 8);
            layout.spacing = 2f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            board.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            boardTitle = BoardText("Title", 12, Gold, FontStyle.Bold);
            boardRows = BoardText("Rows", 12, Paper, FontStyle.Normal);
        }

        Text BoardText(string name, int size, Color color, FontStyle style)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(board, false);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        void UpdateBoard()
        {
            if (boardTitle == null) return;
            int quota = run.Economy.Quota;
            if (firstOut.Length == 0)
                foreach (var pair in lobby.Crew)
                    if (pair.Value.State == CrewState.Extracted)
                    {
                        var player = lobby.Players.Find(p => p.Id == pair.Key);
                        firstOut = player != null ? player.Name : "?";
                        break;
                    }
            // With shared loot the whole crew fills one bank, so the title shows it instead of per-player money.
            bool shared = CoopShift.IsActive;
            string watched = !LocalCrewAlive() && !run.Economy.Extracted ? CoopShift.SpectatedName : null;
            boardTitle.text = watched != null ? LobbyText.Format("Робот выбыл · смотришь за {0}", watched)
                : firstOut.Length > 0
                ? LobbyText.Format("{0} эвакуировался первым!", firstOut)
                : shared ? LobbyText.Format("Общая смена · ${0:N0} из ${1:N0}", run.Economy.Banked, quota)
                : LobbyText.Format("Параллельная смена · квота ${0:N0}", quota);

            var rows = new StringBuilder();
            foreach (var player in lobby.Players)
            {
                string state;
                int banked;
                if (player.Id == lobby.LocalId)
                {
                    banked = run.Economy.Banked;
                    state = run.Economy.Extracted ? LobbyText.Get("эвакуирован") : run.Lost || !LocalCrewAlive() ? LobbyText.Get("выбыл") : LobbyText.Get("в смене");
                }
                else if (lobby.Crew.TryGetValue(player.Id, out var status))
                {
                    banked = status.Banked;
                    state = status.State == CrewState.Extracted ? LobbyText.Get("эвакуирован") :
                        status.State == CrewState.Down ? LobbyText.Get("выбыл") :
                        Time.unscaledTime - status.ReceivedAt > StaleSeconds ? LobbyText.Get("нет связи") : LobbyText.Get("в смене");
                }
                else { banked = 0; state = LobbyText.Get("загружается"); }
                if (rows.Length > 0) rows.Append('\n');
                rows.Append(player.Name);
                if (!shared) rows.Append("   $").Append(banked.ToString("N0"));
                rows.Append("   ").Append(state);
            }
            boardRows.text = rows.ToString();
        }
    }
}
