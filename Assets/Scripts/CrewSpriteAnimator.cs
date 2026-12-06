using System;
using UnityEngine;
using UnityEngine.UI;

namespace HaulBots
{
    [DisallowMultipleComponent]
    public sealed class CrewSpriteAnimator : MonoBehaviour
    {
        public enum Action { Idle, Walk, Run, PickUp, Hold, Carry, PutDown }

        static readonly string[] Models = { "Round/Indigo", "Round/Copper", "Round/Ochre", "Round/Plum" };
        static readonly Sprite[][] Sheets = new Sprite[Models.Length][];
        static readonly int[][] Frames =
        {
            new[] { 0, 0, 0, 1, 2, 3, 0, 0 },
            new[] { 4, 5, 6, 7 },
            new[] { 8, 9, 10, 11 },
            new[] { 12, 13, 14 },
            new[] { 14 },
            new[] { 14, 15 },
            new[] { 14, 13, 12 }
        };
        static readonly float[] Rates = { 4, 7, 11, 7, 1, 5, 7 };

        [SerializeField, Range(0, 3)] int slot;
        [SerializeField] Action action;
        Image portrait;
        SpriteRenderer world;
        Sprite[] sheet;
        float elapsed;

        void Awake()
        {
            portrait = GetComponent<Image>();
            world = GetComponent<SpriteRenderer>();
            SetSlot(slot);
        }

        public void SetSlot(int index)
        {
            slot = Mathf.Clamp(index, 0, Models.Length - 1);
            if (Sheets[slot] == null)
            {
                var sprites = Resources.LoadAll<Sprite>("Crew/" + Models[slot]);
                Array.Sort(sprites, (a, b) => string.CompareOrdinal(a.name, b.name));
                if (sprites.Length != 16)
                {
                    Debug.LogError("Incomplete crew sprite sheet: " + Models[slot], this);
                    return;
                }
                Sheets[slot] = sprites;
            }
            sheet = Sheets[slot];
            elapsed = 0;
            Draw();
        }

        public void Play(Action next)
        {
            if (action == next) return;
            action = next;
            elapsed = 0;
            Draw();
        }

        void Update()
        {
            elapsed += portrait ? Time.unscaledDeltaTime : Time.deltaTime;
            Draw();
        }

        void Draw()
        {
            if (sheet == null) return;
            var frames = Frames[(int)action];
            int step = Mathf.FloorToInt(elapsed * Rates[(int)action]);
            if (step >= frames.Length && (action == Action.PickUp || action == Action.PutDown))
            {
                Play(action == Action.PickUp ? Action.Hold : Action.Idle);
                return;
            }
            var sprite = sheet[frames[step % frames.Length]];
            if (portrait && portrait.sprite != sprite) portrait.sprite = sprite;
            if (world && world.sprite != sprite) world.sprite = sprite;
        }
    }
}
