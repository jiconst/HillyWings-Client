using System;
using UnityEngine;

namespace HillyWings
{
    // 풀링된 코인 비주얼 + 픽업 감지. 코인마다 Instantiate/Destroy 없음
    // -- 고정 크기 SpriteRenderer 풀을 현재 화면에 보이는 미수집
    // CoinField 항목 위치로 재배치하는 방식.
    public class CoinSpawner : MonoBehaviour
    {
        [SerializeField] private int poolSize = 48;
        [SerializeField] private float pickupRadius = 31f; // reference: bird.radius(15) + 16
        [SerializeField] private float speedBoostAmount = 260f;
        [SerializeField] private float coinScore = 3f;

        public event Action<Vector3, string, Color> OnPickupPopup;
        // 순수 도메인 이벤트(비주얼 페이로드 없음) — 픽업 횟수만
        // 필요한 시스템(DailyMissions, 통계 등)용.
        public event Action OnCoinCollected;
        public event Action OnSpeedCoinCollected;

        private CoinField field;
        private BirdController bird;
        private Camera cam;
        private PickupBurst burst;
        private BirdCollection collection;

        private SpriteRenderer[] pool;
        private Sprite coinSprite;
        private Sprite speedSprite;

        public void Configure(BirdController birdRef, Camera camera, PickupBurst burstRef, int seed)
        {
            bird = birdRef;
            cam = camera;
            burst = burstRef;
            field = new CoinField(seed, GameManager.Instance.ScrollX);
        }

        // BirdCollection이 생기면(M6) 연결 — CoinMagnet Perk 적용.
        public void SetCollection(BirdCollection collectionRef) => collection = collectionRef;

        private float EffectivePickupRadius => collection != null && collection.SelectedBird.Perk == PerkType.CoinMagnet
            ? pickupRadius + collection.SelectedBird.PerkValue
            : pickupRadius;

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
            field = new CoinField(UnityEngine.Random.Range(1, int.MaxValue), GameManager.Instance.ScrollX);
            if (pool != null)
                foreach (var sr in pool) sr.enabled = false;
        }

        private void Awake()
        {
            coinSprite = ProceduralSprite.CreateCircle(20, new Color(1f, 0.82f, 0.25f));
            speedSprite = ProceduralSprite.CreateCircle(24, new Color(0.25f, 0.65f, 1f));

            pool = new SpriteRenderer[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"Coin_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 5;
                sr.enabled = false;
                pool[i] = sr;
            }
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            // 줌 반영 경계(ScreenSpace.LeftEdgeCanvasX 주석 참조) —
            // CameraZoom(M7)이 기본 범위보다 가시 영역을 넓힐 수 있다.
            float leftEdge = ScreenSpace.LeftEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
            field.EnsureCoverage(gm.ScrollX + rightEdge + (rightEdge - leftEdge) * 0.2f);

            CheckPickups(gm);
            RenderVisible(gm, leftEdge, rightEdge);
        }

        private void CheckPickups(GameManager gm)
        {
            var entries = field.Entries;
            float radius = EffectivePickupRadius;
            float rr = radius * radius;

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

                if (e.Type == CoinField.CoinType.Speed)
                {
                    bird.AddSpeedBoost(speedBoostAmount);
                    burst.Burst(worldPos, new Color(0.25f, 0.65f, 1f), 12);
                    OnPickupPopup?.Invoke(worldPos, "SPEED!", new Color(0.25f, 0.65f, 1f));
                    OnSpeedCoinCollected?.Invoke();
                }
                else
                {
                    ScoreManager.Instance.AddScore(coinScore);
                    burst.Burst(worldPos, new Color(1f, 0.82f, 0.25f), 6);
                    OnPickupPopup?.Invoke(worldPos, "+3", new Color(1f, 0.82f, 0.25f));
                    OnCoinCollected?.Invoke();
                }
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
                sr.sprite = e.Type == CoinField.CoinType.Speed ? speedSprite : coinSprite;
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
