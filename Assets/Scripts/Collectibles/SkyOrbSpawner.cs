using System;
using UnityEngine;

namespace HillyWings
{
    // 풀링된 녹색 "Sky Flight" 오브 비주얼 + 픽업 감지.
    // CoinSpawner/CloudSpawner와 동일한 풀링 SpriteRenderer 패턴.
    // 픽업 시 실제 물리 기반 비행으로 전환(BirdController.StartSkyFlight →
    // BirdPhysics.StartSkyFlight) — 구름 위를 실제로 날아가게 되며,
    // CameraZoom은 별도 처리 없이 병아리의 실제 고도를 기준으로 자동 줌아웃.
    //
    // 배치(SkyOrbField)는 현재 단순 랜덤 테스트 빌드 — 피드백에 따라 간격/
    // 높이/희소성은 버프 자체가 재미있다고 확인된 뒤 본격 리밸런싱 예정.
    // 이 스포너는 "SkyOrbField가 주는 대로 읽는다"는 것 외에 튜닝 가정 없음.
    // 지면 위 높이는 매 프레임 현재 GroundY(worldX)로 재계산(필드에 저장 안 함) —
    // CoinSpawner가 파란 스피드 코인에 하는 것과 동일. CheckPickups/RenderVisible 참조.
    public class SkyOrbSpawner : MonoBehaviour
    {
        [SerializeField] private int poolSize = 8;
        [SerializeField] private float pickupRadius = 34f;
        [SerializeField] private float flightDuration = 5.5f; // "5,6초 동안 날으는 느낌" 피드백 -- BirdPhysics.StartSkyFlight's arc length
        // 발사 속도 배율: 1.0 = 대칭 포물선(매우 높음), 낮출수록 최고 높이가 줄어듦.
        // 높이 ∝ launchScale², 0.6 → 원래 높이의 약 36%
        [SerializeField] private float skyFlightLaunchScale = 0.6f;

        public event Action<Vector3, string, Color> OnPickupPopup;
        // 순수 도메인 이벤트(비주얼 페이로드 없음) — HUD 픽업 카운트 박스용.
        // CoinSpawner의 OnCoinCollected/OnSpeedCoinCollected와 동일한 패턴.
        public event Action OnOrbCollected;

        private static readonly Color OrbColor = new Color(0.3f, 0.9f, 0.45f);

        private SkyOrbField field;
        private BirdController bird;
        private Camera cam;
        private PickupBurst burst;

        private SpriteRenderer[] pool;
        private Sprite orbSprite;

        public void Configure(BirdController birdRef, Camera camera, PickupBurst burstRef, int seed)
        {
            bird = birdRef;
            cam = camera;
            burst = burstRef;
            field = new SkyOrbField(seed, GameManager.Instance.ScrollX);
        }

        private void Start()
        {
            GameManager.Instance.OnRunStart += HandleRunStart;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnRunStart -= HandleRunStart;
        }

        private void HandleRunStart()
        {
            field = new SkyOrbField(UnityEngine.Random.Range(1, int.MaxValue), GameManager.Instance.ScrollX);
            if (pool != null)
                foreach (var sr in pool) sr.enabled = false;
        }

        private void Awake()
        {
            orbSprite = ProceduralSprite.CreateCircle(22, OrbColor);

            pool = new SpriteRenderer[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"SkyOrb_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = orbSprite;
                sr.sortingOrder = 5;
                sr.enabled = false;
                pool[i] = sr;
            }
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            float leftEdge = ScreenSpace.LeftEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
            field.EnsureCoverage(gm.ScrollX + rightEdge + (rightEdge - leftEdge) * 0.2f);

            CheckPickups(gm);
            RenderVisible(gm, leftEdge, rightEdge);
        }

        private void CheckPickups(GameManager gm)
        {
            var entries = field.Entries;
            float rr = pickupRadius * pickupRadius;

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Taken) continue;

                float canvasX = e.WorldX - gm.ScrollX;
                float canvasY = gm.Ground.GroundY(e.WorldX) - e.Offset;
                float dx = canvasX - bird.CanvasX;
                float dy = canvasY - bird.CanvasY;
                if (dx * dx + dy * dy >= rr) continue;

                field.MarkTaken(i);
                Vector3 worldPos = ToWorldPos(gm, canvasX, canvasY);

                bird.StartSkyFlight(flightDuration, skyFlightLaunchScale);
                burst.Burst(worldPos, OrbColor, 14);
                OnPickupPopup?.Invoke(worldPos, Localization.Get("skyorb.popup"), OrbColor);
                OnOrbCollected?.Invoke();
            }
        }

        private void RenderVisible(GameManager gm, float leftEdge, float rightEdge)
        {
            int used = 0;
            var entries = field.Entries;

            for (int i = 0; i < entries.Count && used < pool.Length; i++)
            {
                var e = entries[i];
                if (e.Taken) continue;

                float canvasX = e.WorldX - gm.ScrollX;
                if (canvasX < leftEdge - 60f || canvasX > rightEdge + 60f) continue;

                float canvasY = gm.Ground.GroundY(e.WorldX) - e.Offset;
                var sr = pool[used++];
                sr.enabled = true;
                sr.transform.position = ToWorldPos(gm, canvasX, canvasY);
            }

            for (int i = used; i < pool.Length; i++) pool[i].enabled = false;
        }

        private Vector3 ToWorldPos(GameManager gm, float canvasX, float canvasY)
        {
            float localX = ScreenSpace.ToWorldX(canvasX, gm.ViewHeight, cam.aspect);
            float localY = ScreenSpace.ToWorldY(canvasY, gm.ViewHeight);
            return new Vector3(localX, localY, 0f);
        }
    }
}
