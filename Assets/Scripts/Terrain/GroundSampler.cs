using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 랜덤 완만한 언덕 지형: 무작위 x 간격(언덕 폭)과 무작위 y 오프셋(언덕 높이)을 가진
    // 컨트롤 포인트 시퀀스, 사이를 코사인 보간(각 피크/밸리에서 경사 정확히 0 — 물리가
    // 걸릴 꺾임 없음). 플레이테스트 피드백으로 기존 고정 사인파 지형을 대체 —
    // 이제 언덕이 한 주기를 반복하는 대신 폭과 높이 모두 변함.
    //
    // Canvas-space 규약: y가 아래로 증가. 상태/시드 기반(런마다 결정적) —
    // 인스턴스, 정적 클래스 아님. GameManager가 단일 인스턴스 소유.
    // TerrainGenerator와 BirdPhysics 양쪽이 같은 인스턴스를 조회하여 화면 언덕과
    // 물리 지면선이 절대 어긋나지 않음.
    public class GroundSampler
    {
        private struct ControlPoint
        {
            public float X;
            public float Y;
        }

        private readonly System.Random rng;
        private readonly List<ControlPoint> points = new List<ControlPoint>();
        private readonly float baseY;
        private readonly float viewHeight; // 전환 구간 진폭 계산용
        private float lastDirection = -1f;
        private int lastTransitionedBoundary; // 마지막으로 전환 구간을 삽입한 섬 경계 인덱스

        // 초반 (Island 1) 파라미터 — 좁은 범위, 일정한 리듬
        private readonly float easyMinHalfWave;
        private readonly float easyMaxHalfWave;
        private readonly float easyMinAmp;
        private readonly float easyMaxAmp;
        // 후반 (Island 6+) 파라미터 — 넓은 범위, 예측 불가
        private readonly float hardMinHalfWave;
        private readonly float hardMaxHalfWave;
        private readonly float hardMinAmp;
        private readonly float hardMaxAmp;

        // 이 섬 수만큼 지나면 최고 난이도 도달 (0-indexed 기준: 5 = Island 6 이후 완전 최고)
        private const float MaxDifficultyIslands = 5f;
        // GameManager.IslandLength / CoinField.IslandLength 와 반드시 동기화 유지
        private const float IslandLength = 25000f;

        // 섬 끝 전환 구간 파라미터 — 긴 하강 → 골짜기(가속) → 발사대 → 화면 아래 갭 → 착지 언덕.
        // 순서: 하강 고점 → 골짜기 → 낮은 발사대 → (경계 통과) → 화면 밖 딥 → 다음 섬 착지 언덕
        // 발사 후 지형이 화면 아래로 사라지고, 새는 그 위를 날아 다음 섬 초반에 착지한다.
        private const float TransitionTriggerDist    = 5500f;  // 경계 앞 이 거리에 들어오면 삽입 시작
        private const float TransitionDescentOffset  = 4800f;  // 경계 앞: 긴 하강 시작 고점
        private const float TransitionValleyOffset   = 1300f;  // 경계 앞: 골짜기 바닥
        private const float TransitionPeakOffset     = 350f;   // 경계 앞: 발사대 정점
        private const float TransitionDropOffset     = 450f;   // 경계 뒤: 화면 아래 딥 (지형 소실 구간)
        private const float TransitionLandingOffset  = 2500f;  // 경계 뒤: 다음 섬 착지 언덕 정점 (갭 길게)
        private const float TransitionDescentAmpRatio = 0.28f; // 하강 시작 고점 높이
        private const float TransitionValleyAmpRatio  = 0.30f; // 골짜기 깊이 (화면 내 유지)
        private const float TransitionPeakAmpRatio    = 0.23f; // 발사대 높이 (기존 대비 1/3 낮춤)
        private const float TransitionDropAmpRatio    = 0.65f; // 화면 아래 딥 깊이 (baseY+0.65H, 화면 하단 아래)
        private const float TransitionLandingAmpRatio = 0.15f; // 착지 언덕 높이 (baseline 근처, 약간 더 높게)

        public float BaseY => baseY;
        // 색상 그라디언트 기준은 최고 난이도 진폭 — 전체 런에서 일관된 색 밴딩
        public float MaxAmplitude => hardMaxAmp;

        // nestWorldX > 0 이면 해당 X에 첫 언덕 정상을 강제 삽입 —
        // 새 출발 위치와 일치시켜 Tiny Wings 스타일로 둥지에서 출발하게 함.
        public GroundSampler(int seed, float viewHeight, float nestWorldX = 0f)
        {
            rng = new System.Random(seed);
            this.viewHeight = viewHeight;
            baseY = viewHeight * 0.66f;

            // Island 1-3: Tiny Wings 스타일 큰 언덕 — 화면 1/3 이상을 차지하는 넓고 높은 굴곡
            // easyMinHalfWave = viewHeight * 0.68f;
            // easyMaxHalfWave = viewHeight * 0.95f;
            // easyMinAmp      = viewHeight * 0.15f;
            // easyMaxAmp      = viewHeight * 0.22f;

            // Island 6+: 넓은 범위 → 짧고 가파른 언덕과 길고 완만한 언덕이 혼재
            // hardMinHalfWave = viewHeight * 0.28f;
            // hardMaxHalfWave = viewHeight * 0.65f;
            // hardMinAmp      = viewHeight * 0.11f;
            // hardMaxAmp      = viewHeight * 0.27f;

            // Island 1-2: Tiny Wings 스타일 큰 언덕 — 화면 20~26% 높이, 명확한 오르내림
            easyMinHalfWave = viewHeight * 0.55f;
            easyMaxHalfWave = viewHeight * 0.75f;
            easyMinAmp      = viewHeight * 0.18f;
            easyMaxAmp      = viewHeight * 0.26f;

            // Island 6+: 넓은 범위 → 짧고 가파른 언덕과 길고 완만한 언덕이 혼재
            hardMinHalfWave = viewHeight * 0.24f;
            hardMaxHalfWave = viewHeight * 0.65f;
            hardMinAmp      = viewHeight * 0.12f;
            hardMaxAmp      = viewHeight * 0.28f;
            
            
            float startMaxHalf = easyMaxHalfWave;

            if (nestWorldX > 0f)
            {
                // 평지 → 얕은 골짜기 → 첫 언덕 정상(nestWorldX) 순서로 삽입.
                // 새가 정상(둥지)에서 출발해 자연스럽게 내리막으로 미끄러짐 (Tiny Wings 스타일).
                float valleyX   = nestWorldX * 0.45f;
                float valleyAmp = easyMinAmp * 0.7f;
                float peakAmp   = Mathf.Lerp(easyMinAmp, easyMaxAmp, 0.4f);
                points.Add(new ControlPoint { X = -startMaxHalf * 2f, Y = baseY });
                points.Add(new ControlPoint { X = 0f,          Y = baseY });
                points.Add(new ControlPoint { X = valleyX,     Y = baseY + valleyAmp });
                points.Add(new ControlPoint { X = nestWorldX,  Y = baseY - peakAmp });
                lastDirection = +1f;  // 정상 다음은 골짜기 방향
            }
            else
            {
                // nestWorldX 미지정: 기존 평지 출발
                points.Add(new ControlPoint { X = -startMaxHalf * 2f, Y = baseY });
                points.Add(new ControlPoint { X = 0f, Y = baseY });
            }

            EnsureCoverage(Mathf.Max(nestWorldX, 0f) + startMaxHalf * 4f);
        }

        public float GroundY(float worldX)
        {
            EnsureCoverage(worldX + hardMaxHalfWave);
            int i = FindSegment(worldX);
            ControlPoint a = points[i];
            ControlPoint b = points[i + 1];
            float t = Mathf.InverseLerp(a.X, b.X, worldX);
            float eased = (1f - Mathf.Cos(t * Mathf.PI)) * 0.5f;
            return Mathf.Lerp(a.Y, b.Y, eased);
        }

        public float GroundSlope(float worldX)
        {
            const float d = 2f;
            return (GroundY(worldX + d) - GroundY(worldX - d)) / (2f * d);
        }

        private void EnsureCoverage(float upToX)
        {
            while (points[points.Count - 1].X < upToX)
            {
                float curX = points[points.Count - 1].X;

                // 섬 경계 앞 전환 구간 감지 — 긴 하강 고점 → 깊은 골짜기 → 가파른 발사대 → 착지 언덕.
                // 새는 긴 내리막에서 속도를 쌓고 골짜기 바닥(코인 구간)을 지나 가파른 발사대에서
                // 포물선을 그리며 다음 섬 초반 착지 언덕에 내려앉는다.
                int nextBIdx = Mathf.Max(1, Mathf.CeilToInt(curX / IslandLength));
                float nextBX = nextBIdx * IslandLength;
                if (lastTransitionedBoundary < nextBIdx && nextBX - curX < TransitionTriggerDist)
                {
                    float descentX  = nextBX - TransitionDescentOffset;
                    float valleyX   = nextBX - TransitionValleyOffset;
                    float peakX     = nextBX - TransitionPeakOffset;
                    float dropX     = nextBX + TransitionDropOffset;   // 경계 통과 후 화면 아래로 내려감
                    float landingX  = nextBX + TransitionLandingOffset; // 다음 섬 첫 언덕 정상

                    if (descentX > curX)
                    {
                        // 하강 고점 → 골짜기(가속) → 낮은 발사대 → (경계 통과, 지형 화면 아래) → 착지 언덕
                        points.Add(new ControlPoint { X = descentX, Y = baseY - TransitionDescentAmpRatio * viewHeight });
                        points.Add(new ControlPoint { X = valleyX,  Y = baseY + TransitionValleyAmpRatio  * viewHeight });
                        points.Add(new ControlPoint { X = peakX,    Y = baseY - TransitionPeakAmpRatio    * viewHeight });
                        points.Add(new ControlPoint { X = dropX,    Y = baseY + TransitionDropAmpRatio    * viewHeight });
                        points.Add(new ControlPoint { X = landingX, Y = baseY - TransitionLandingAmpRatio * viewHeight });
                    }
                    else if (valleyX > curX)
                    {
                        // 하강 시작점이 이미 지난 경우 — 골짜기부터 삽입
                        points.Add(new ControlPoint { X = valleyX,  Y = baseY + TransitionValleyAmpRatio  * viewHeight });
                        points.Add(new ControlPoint { X = peakX,    Y = baseY - TransitionPeakAmpRatio    * viewHeight });
                        points.Add(new ControlPoint { X = dropX,    Y = baseY + TransitionDropAmpRatio    * viewHeight });
                        points.Add(new ControlPoint { X = landingX, Y = baseY - TransitionLandingAmpRatio * viewHeight });
                    }
                    // 착지 언덕 이후 다음 포인트는 내리막(골짜기)으로 연결 — 자연스러운 섬 시작
                    lastDirection = 1f;
                    lastTransitionedBoundary = nextBIdx;
                    continue;
                }

                // 현재 생성 위치를 섬 번호로 환산해 난이도 보간
                // (GameManager 의존 없이 X 좌표에서 직접 계산)
                float islandIdx = Mathf.Max(0f, curX / IslandLength);
                float t = Mathf.Clamp01(islandIdx / MaxDifficultyIslands);

                float curMinHalfWave = Mathf.Lerp(easyMinHalfWave, hardMinHalfWave, t);
                float curMaxHalfWave = Mathf.Lerp(easyMaxHalfWave, hardMaxHalfWave, t);
                float curMinAmp      = Mathf.Lerp(easyMinAmp,      hardMinAmp,      t);
                float curMaxAmp      = Mathf.Lerp(easyMaxAmp,      hardMaxAmp,      t);

                float halfWave = Mathf.Lerp(curMinHalfWave, curMaxHalfWave, (float)rng.NextDouble());
                float amp      = Mathf.Lerp(curMinAmp,      curMaxAmp,      (float)rng.NextDouble());
                lastDirection *= -1f;
                float nextX = curX + halfWave;
                float nextY = baseY + lastDirection * amp;
                points.Add(new ControlPoint { X = nextX, Y = nextY });
            }
        }

        private int FindSegment(float worldX)
        {
            int lo = 0, hi = points.Count - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (points[mid].X <= worldX) lo = mid; else hi = mid - 1;
            }
            return lo;
        }
    }
}
