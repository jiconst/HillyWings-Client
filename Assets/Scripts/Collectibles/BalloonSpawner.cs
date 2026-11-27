using System;
using UnityEngine;

namespace HillyWings
{
    // 풀링된 풍선 비주얼 + 충돌 감지.
    // 풍선에 맞으면 BirdController.AddVerticalBoost 로 위쪽 힘을 가해
    // 반발 점프를 구현한다. canvas-y 는 아래 방향이므로 음수 값 = 위쪽.
    public class BalloonSpawner : MonoBehaviour
    {
        [SerializeField] private int   poolSize     = 24;
        // 충돌 시 위로 가하는 canvas-y 속도 증분 (음수 = 위쪽)
        [SerializeField] private float bouncePower  = -560f;
        // 풍선 팝 시 속도 소량 추가로 활기찬 반응
        [SerializeField] private float popSpeedAdd  = 60f;

        public event Action<Vector3, string, Color> OnPickupPopup;

        // 파스텔 풍선 색상 배열 — 풀 인덱스 순환으로 색상 선택
        private static readonly Color[] BalloonColors =
        {
            new Color(0.60f, 0.80f, 1.00f, 0.90f), // 소프트 블루
            new Color(1.00f, 0.78f, 0.30f, 0.90f), // 소프트 옐로우
            new Color(0.70f, 0.90f, 0.50f, 0.90f), // 소프트 그린
            new Color(0.90f, 0.65f, 0.90f, 0.90f), // 소프트 퍼플
            new Color(1.00f, 0.75f, 0.65f, 0.90f), // 소프트 피치
            new Color(0.60f, 0.90f, 0.88f, 0.90f), // 소프트 민트
            new Color(1.00f, 0.85f, 0.55f, 0.90f), // 소프트 선샤인
        };

        private BalloonField    field;
        private BirdController  bird;
        private Camera          cam;
        private PickupBurst     burst;

        private SpriteRenderer[] pool;
        private Sprite           balloonSprite;

        public void Configure(BirdController birdRef, Camera camera, PickupBurst burstRef, int seed)
        {
            bird  = birdRef;
            cam   = camera;
            burst = burstRef;
            field = new BalloonField();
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
            field = new BalloonField();
            if (pool != null)
                foreach (var sr in pool) sr.enabled = false;
        }

        private void Awake()
        {
            // 흰색 베이스 스프라이트 하나를 모든 풍선이 공유하고,
            // SpriteRenderer.color 로 각자 다른 색을 적용
            balloonSprite = ProceduralSprite.CreateCircle(32, Color.white);

            pool = new SpriteRenderer[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"Balloon_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite       = balloonSprite;
                sr.color        = BalloonColors[i % BalloonColors.Length];
                sr.sortingOrder = 6;
                sr.enabled      = false;
                pool[i] = sr;
            }
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            float leftEdge  = ScreenSpace.LeftEdgeCanvasX (gm.ViewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
            field.EnsureCoverage(gm.ScrollX + rightEdge + (rightEdge - leftEdge) * 0.2f);

            CheckPops(gm);
            RenderVisible(gm, leftEdge, rightEdge);
        }

        private void CheckPops(GameManager gm)
        {
            var entries = field.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Popped) continue;

                float r       = e.Radius;
                float canvasX = e.WorldX - gm.ScrollX;
                float canvasY = gm.Ground.GroundY(e.WorldX) - e.FloatHeight;
                float dx = canvasX - bird.CanvasX;
                float dy = canvasY - bird.CanvasY;
                if (dx * dx + dy * dy >= r * r) continue;

                field.MarkPopped(i);
                Vector3 worldPos  = ToWorldPos(gm, canvasX, canvasY);
                // 충돌한 풍선의 색은 현재 렌더링 풀의 색과 무관하게 임시 색 사용
                Color popColor = BalloonColors[i % BalloonColors.Length];

                // 반발 점프: 위쪽 속도 + 소량 수평 가속
                bird.AddVerticalBoost(bouncePower);
                bird.AddSpeedBoost(popSpeedAdd);
                burst.Burst(worldPos, popColor, 12);
                OnPickupPopup?.Invoke(worldPos, "POP!", popColor);
            }
        }

        private void RenderVisible(GameManager gm, float leftEdge, float rightEdge)
        {
            int used    = 0;
            var entries = field.Entries;

            for (int i = 0; i < entries.Count && used < pool.Length; i++)
            {
                var e = entries[i];
                if (e.Popped) continue;

                float canvasX = e.WorldX - gm.ScrollX;
                if (canvasX < leftEdge - 80f || canvasX > rightEdge + 80f) continue;

                float canvasY = gm.Ground.GroundY(e.WorldX) - e.FloatHeight;
                var sr = pool[used++];
                sr.enabled            = true;
                sr.transform.localScale = Vector3.one * (e.Radius / 28f); // 반지름 → 스케일 변환
                sr.transform.position   = ToWorldPos(gm, canvasX, canvasY);
            }

            for (int i = used; i < pool.Length; i++) pool[i].enabled = false;
        }

        private Vector3 ToWorldPos(GameManager gm, float canvasX, float canvasY)
        {
            float lx = ScreenSpace.ToWorldX(canvasX, gm.ViewHeight, cam.aspect);
            float ly = ScreenSpace.ToWorldY(canvasY, gm.ViewHeight);
            return new Vector3(lx, ly, 0f);
        }
    }
}
