using System;
using UnityEngine;
using UnityEngine.UI;

namespace BubbleRide.Gameplay
{
    // A small reusable uGUI pool, on the existing HUD canvas (also follows its VR setup).
    public sealed class BubbleMissionCelebration : MonoBehaviour
    {
        public BubbleMissionRunner runner;
        public RectTransform area;
        public Sprite roundBubble, wobbleBubble, popBubble;
        public Image[] pool = Array.Empty<Image>();
        public int LastBurstCount { get; private set; }
        public int BurstSerial { get; private set; }
        public bool IsPlaying { get; private set; }
        public float Playhead { get; private set; }
        public int VisibleCount { get; private set; }
        struct Particle
        {
            public float birth, life, x, y, dx, dy, size, phase;
            public bool wobble;
        }
        readonly Particle[] particles = new Particle[36];
        const float Duration = 2.8f;

        public static int CountFor(MissionResultSnapshot result)
        {
            if (result.reason != MissionResultReason.Success) return 0;
            if (!result.timed) return 24;
            return result.medalRank >= 3 ? 36 : result.medalRank == 2 ? 24 : 14;
        }
        void OnEnable()
        {
            if (runner != null) runner.MissionFinished += PlayResult;
        }
        void OnDisable()
        {
            if (runner != null) runner.MissionFinished -= PlayResult;
            Clear();
        }
        public void PlayResult(MissionResultSnapshot result)
        {
            Clear();
            int count = CountFor(result);
            if (count == 0 || area == null || roundBubble == null || wobbleBubble == null || popBubble == null) return;
            LastBurstCount = Mathf.Min(count, pool.Length, particles.Length);
            if (LastBurstCount == 0) return;
            BurstSerial++;
            // Local RNG: celebratory art must never change gameplay random state.
            var random = new System.Random(10424);
            for (int i = 0; i < LastBurstCount; i++)
            {
                bool side = i % 2 == 0, left = i % 4 == 0;
                particles[i] = new Particle
                {
                    birth = .08f + (i / 2) * (.68f / (LastBurstCount / 2f)),
                    life = Range(random, 1.25f, 1.65f),
                    x = side ? (left ? -28 : 988) : Range(random, 180, 820),
                    y = Range(random, 490, 570),
                    dx = side ? Range(random, 230, 350) * (left ? 1 : -1) : Range(random, -85, 85),
                    dy = -Range(random, 350, 470),
                    size = Range(random, 72, 128),
                    phase = Range(random, 0, Mathf.PI * 2),
                    wobble = i % 3 == 0
                };
            }
            IsPlaying = true;
        }
        static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
        void Update()
        {
            if (!IsPlaying || Time.deltaTime <= 0) return;
            Playhead += Time.deltaTime;
            if (Playhead >= Duration) { Clear(); return; }
            DrawFrame();
        }
        void DrawFrame()
        {
            VisibleCount = 0;
            float w = area.rect.width, h = area.rect.height;
            float scale = Mathf.Min(w / 960f, h / 540f);
            for (int i = 0; i < LastBurstCount; i++)
            {
                var image = pool[i];
                var p = particles[i];
                float age = Playhead - p.birth;
                bool visible = age >= 0 && age <= p.life + .28f;
                image.enabled = visible;
                if (!visible) continue;
                VisibleCount++;
                float u = Mathf.Clamp01(age / p.life);
                float x = p.x + p.dx * u + Mathf.Sin(p.phase + u * Mathf.PI * 3.2f) * 7;
                float y = p.y + p.dy * u;
                float pop = Mathf.Clamp01((age - p.life) / .28f);
                bool popping = age > p.life;
                image.sprite = popping ? popBubble : p.wobble ? wobbleBubble : roundBubble;
                float grow = 1 - Mathf.Pow(1 - Mathf.Clamp01(age / .16f), 3);
                float size = p.size * (popping ? 1 + pop * .6f : grow) * scale;
                float pulse = popping ? 1 : 1 + Mathf.Sin(p.phase + age * 9) * .025f;
                var rect = image.rectTransform;
                rect.anchoredPosition = new Vector2((x / 960f - .5f) * w, (.5f - y / 540f) * h);
                rect.sizeDelta = new Vector2(size * pulse, size * image.sprite.rect.height / image.sprite.rect.width / pulse);
                rect.localRotation = Quaternion.Euler(0, 0, popping ? pop * 12 : Mathf.Sin(p.phase + age * 3) * 5);
                // Keep the result card readable in the top left, as in the selected preview.
                float clearance = y < 200 ? Mathf.Clamp01((x - 325) / 60) : 1;
                image.color = new Color(1, 1, 1, (popping ? 1 - pop : Mathf.Clamp01(age / .07f)) * clearance);
            }
        }
        public void Clear()
        {
            IsPlaying = false; Playhead = 0; VisibleCount = 0; LastBurstCount = 0;
            foreach (var image in pool) if (image != null) image.enabled = false;
        }
    }
}
