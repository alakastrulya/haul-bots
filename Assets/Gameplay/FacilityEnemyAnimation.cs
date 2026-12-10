using System;
using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    internal enum EnemyPose { Idle, Walk, Chase, Windup, Attack, Recover, Escape, Armed, Explosion, Steal }

    internal sealed class FacilityEnemyAnimation
    {
        [Serializable]
        internal struct Strip
        {
            public EnemyPose pose;
            public Rect area;
            [Min(1)] public int frameCount;
            [Min(1f)] public float framesPerSecond;
            public bool loop;
        }

        internal sealed class Clip
        {
            private readonly Sprite[] frames;
            private readonly float framesPerSecond;
            private readonly bool loop;

            public Clip(Texture2D sheet, float pixelsPerUnit, int inset, Strip strip, List<Sprite> ownedSprites)
            {
                framesPerSecond = strip.framesPerSecond;
                loop = strip.loop;
                frames = new Sprite[strip.frameCount];

                for (int i = 0; i < frames.Length; i++)
                {
                    int left = Mathf.RoundToInt(strip.area.x + strip.area.width * i / frames.Length);
                    int right = Mathf.RoundToInt(strip.area.x + strip.area.width * (i + 1) / frames.Length);
                    var frame = new Rect(left + inset, strip.area.y + inset,
                        right - left - 2 * inset, strip.area.height - 2 * inset);
                    Sprite sprite = Sprite.Create(sheet, frame, Vector2.one * 0.5f, pixelsPerUnit,
                        0, SpriteMeshType.FullRect);
                    sprite.name = $"{sheet.name} {strip.pose} {i + 1}";
                    ownedSprites.Add(sprite);
                    frames[i] = sprite;
                }
            }

            public float Duration => frames.Length / framesPerSecond;

            public Sprite FrameAt(float elapsed)
            {
                int frame = Mathf.FloorToInt(Mathf.Max(0f, elapsed) * framesPerSecond);
                return frames[loop ? frame % frames.Length : Mathf.Min(frame, frames.Length - 1)];
            }
        }

        private readonly Dictionary<EnemyPose, Clip> clips = new Dictionary<EnemyPose, Clip>();

        public FacilityEnemyAnimation(Texture2D sheet, float pixelsPerUnit, int inset, Strip[] strips,
            List<Sprite> ownedSprites)
        {
            foreach (Strip strip in strips)
                clips.Add(strip.pose, new Clip(sheet, pixelsPerUnit, inset, strip, ownedSprites));
        }

        public Clip Get(EnemyPose pose)
        {
            if (clips.TryGetValue(pose, out Clip clip))
                return clip;

            if (pose == EnemyPose.Chase && clips.TryGetValue(EnemyPose.Walk, out clip))
                return clip;

            return clips[EnemyPose.Idle];
        }
    }
}
