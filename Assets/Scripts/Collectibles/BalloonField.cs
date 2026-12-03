using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 풍선 배치 — 순수 데이터 (MonoBehaviour 없음).
    // 각 섬 경계 앞 오르막 발사대 구간에만 풍선을 배치한다.
    // 골짜기(ValleyOffset)에서 정점(PeakOffset) 사이를 BalloonsPerRamp개 균등 배치.
    // GroundSampler의 TransitionValleyOffset / TransitionPeakOffset 과 반드시 동기화.
    public class BalloonField
    {
        public struct BalloonEntry
        {
            public float WorldX;
            public float FloatHeight; // 지면 위 높이 (canvas-space, groundY에서 뺌)
            public float Radius;      // 시각/충돌 반지름
            public bool  Popped;
        }

        // GroundSampler TransitionValleyOffset / TransitionPeakOffset 과 동기화
        private const float IslandLength    = 25000f;
        private const float ValleyOffset    = 2500f;  // 경계 앞 골짜기 거리 (GroundSampler.TransitionValleyOffset 과 동기화)
        private const float PeakOffset      = 250f;   // 경계 앞 정점 거리 (GroundSampler.TransitionPeakOffset 과 동기화)
        private const int   BalloonsPerRamp = 7;      // 오르막 구간당 풍선 수
        private const float BalloonRadius   = 24f;

        private readonly List<BalloonEntry> entries = new List<BalloonEntry>();
        private int lastFilledBoundary = 0;

        public IReadOnlyList<BalloonEntry> Entries => entries;

        public void EnsureCoverage(float uptoWorldX)
        {
            int targetBoundary = Mathf.Max(0, Mathf.FloorToInt(uptoWorldX / IslandLength));

            for (int b = lastFilledBoundary + 1; b <= targetBoundary; b++)
            {
                float boundaryX = b * IslandLength;
                float valleyX   = boundaryX - ValleyOffset;
                float peakX     = boundaryX - PeakOffset;

                // Island 1 의 전환 구간(b=1)은 Island 1 내부라 아이템 없음
                if (b >= 2)
                {
                    for (int i = 0; i < BalloonsPerRamp; i++)
                    {
                        float t  = (i + 1f) / (BalloonsPerRamp + 1f);
                        float wx = Mathf.Lerp(valleyX, peakX, t);
                        // 오르막을 따라 조금씩 높아지는 풍선 배치
                        float fh = 45f + t * 55f;
                        entries.Add(new BalloonEntry { WorldX = wx, FloatHeight = fh, Radius = BalloonRadius });
                    }
                }

                lastFilledBoundary = b;
            }
        }

        public void MarkPopped(int index)
        {
            var e    = entries[index];
            e.Popped = true;
            entries[index] = e;
        }
    }
}
