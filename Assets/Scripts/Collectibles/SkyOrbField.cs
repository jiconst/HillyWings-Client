using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 녹색 "Sky Flight" 오브 배치. 순수 데이터(MonoBehaviour 없음) —
    // SkyOrbSpawner가 풀링 비주얼과 픽업 감지를 담당하며 이 목록을 읽음.
    // CoinField/CloudField와 같은 분리 패턴. canvas 좌표계.
    //
    // 배치는 현재 의도적으로 단순/랜덤(피드백: 이 픽업은 Sky Flight 느낌을
    // 먼저 검증하는 테스트 빌드 — 간격/희소성/높이는 효과가 재미있다고
    // 확인되면 본격 리밸런싱 예정). 지면 위 높이는 CoinField의 파란 스피드
    // 코인과 동일한 offset 범위 사용(피드백: 파란 공 위치에 녹색 오브 배치) —
    // 고정 CanvasY 대신 Offset을 저장해서, SkyOrbSpawner가 매 프레임
    // 해당 WorldX의 현재 지면 높이로 canvasY를 재계산. CoinSpawner와 동일.
    public class SkyOrbField
    {
        public struct OrbEntry
        {
            public float WorldX;
            public float Offset; // 지면 위 높이, canvas-space (groundY에서 뺌)
            public bool Taken;
        }

        private readonly System.Random rng;
        private readonly List<OrbEntry> entries = new List<OrbEntry>();
        private readonly float startX;

        public IReadOnlyList<OrbEntry> Entries => entries;

        public SkyOrbField(int seed, float startXValue)
        {
            rng = new System.Random(seed);
            startX = startXValue;
        }

        // Island 1 에서는 아이템 없음 — 나머지 필드와 동일한 원칙
        private const float IslandLength = 25000f;

        public void EnsureCoverage(float uptoWorldX)
        {
            while (entries.Count == 0 || entries[entries.Count - 1].WorldX < uptoWorldX)
            {
                float baseX = entries.Count > 0 ? entries[entries.Count - 1].WorldX : startX;
                // 의도적으로 희소/랜덤 간격 — 클래스 주석 참조. Island 1 에는 배치 안 함.
                float wx = Mathf.Max(IslandLength, baseX + 6000f + (float)rng.NextDouble() * 4000f);
                // CoinField의 스피드 코인 offset과 동일한 범위 (동기화 유지 —
                // "언덕에 가급적 붙어 있었으면 좋겠어... 녹색공 파란색공 마찬가지"
                // 피드백으로 28~54 → 14~26으로 낮춤).
                float offset = 14f + (float)rng.NextDouble() * 12f;
                entries.Add(new OrbEntry { WorldX = wx, Offset = offset, Taken = false });
            }
        }

        public void MarkTaken(int index)
        {
            var e = entries[index];
            e.Taken = true;
            entries[index] = e;
        }
    }
}
