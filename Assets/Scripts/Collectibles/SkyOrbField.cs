using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 녹색 Sky Flight 오브 배치 데이터 — CoinField 패턴과 동일.
    // 순수 C# 클래스(MonoBehaviour 없음), canvas 좌표계.
    public class SkyOrbField
    {
        public struct OrbEntry
        {
            public float WorldX;
            public float Offset; // 지면 위 높이 (canvas-space, groundY에서 뺌)
            public bool  Taken;
        }

        private const float IslandLength = 25000f;
        private const float MinSpacing   = 6000f;
        private const float MaxSpacing   = 10000f;

        private readonly System.Random rng;
        private readonly List<OrbEntry> entries = new List<OrbEntry>();
        private float lastOrbX;

        public IReadOnlyList<OrbEntry> Entries => entries;

        public SkyOrbField(int seed, float startX)
        {
            rng     = new System.Random(seed);
            lastOrbX = Mathf.Max(startX, IslandLength); // Island 1에는 배치 없음
        }

        public void EnsureCoverage(float uptoWorldX)
        {
            while (lastOrbX < uptoWorldX)
            {
                float spacing = MinSpacing + (float)(rng.NextDouble() * (MaxSpacing - MinSpacing));
                lastOrbX += spacing;

                entries.Add(new OrbEntry
                {
                    WorldX = lastOrbX,
                    Offset = 28f + (float)(rng.NextDouble() * 26f), // 스피드코인과 동일 높이 범위
                    Taken  = false,
                });
            }
        }

        public void MarkTaken(int index)
        {
            var e = entries[index];
            e.Taken = true;
            entries[index] = e;
        }

        public void Reset(float startX)
        {
            entries.Clear();
            lastOrbX = Mathf.Max(startX, IslandLength);
        }
    }
}
