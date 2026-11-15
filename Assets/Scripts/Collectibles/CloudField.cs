using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 구름 배치 — hilly-wings.html의 ensureClouds()에서 이식.
    // 구름은 고정된 canvas-Y 밴드에 위치한다(지면 높이와 무관).
    // 순수 데이터 — CloudSpawner가 풀링 비주얼과 충돌을 담당. canvas 좌표계.
    public class CloudField
    {
        public struct CloudEntry
        {
            public float WorldX;
            public float CanvasY;
            public float Scale;
            public bool Touched;
        }

        private readonly System.Random rng;
        private readonly List<CloudEntry> entries = new List<CloudEntry>();
        private readonly float viewHeight;
        private readonly float startX;

        public IReadOnlyList<CloudEntry> Entries => entries;

        public CloudField(int seed, float viewHeightValue, float startXValue)
        {
            rng = new System.Random(seed);
            viewHeight = viewHeightValue;
            startX = startXValue;
        }

        public void EnsureCoverage(float uptoWorldX)
        {
            while (entries.Count == 0 || entries[entries.Count - 1].WorldX < uptoWorldX)
            {
                float baseX = entries.Count > 0 ? entries[entries.Count - 1].WorldX : startX;
                float wx = baseX + 380f + (float)rng.NextDouble() * 420f;
                float y = viewHeight * 0.08f + (float)rng.NextDouble() * viewHeight * 0.16f;
                float s = 1.4f + (float)rng.NextDouble() * 1.0f;
                entries.Add(new CloudEntry { WorldX = wx, CanvasY = y, Scale = s, Touched = false });
            }
        }

        public void MarkTouched(int index)
        {
            var e = entries[index];
            e.Touched = true;
            entries[index] = e;
        }
    }
}
