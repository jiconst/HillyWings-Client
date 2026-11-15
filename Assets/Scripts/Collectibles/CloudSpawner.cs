using System;
using UnityEngine;

namespace HillyWings
{
    // 풀링된 구름 비주얼 + 구름 터치 감지. 참조 사양: 공중(airborne) 중에만 터치 인정,
    // 20*(mult/10) 점, 구름 하나당 한 번만 터치 가능. 풀링된 구름 하나는
    // 원형 블롭 자식 여러 개를 가진 작은 부모 GameObject(한 번 빌드해 재사용).
    public class CloudSpawner : MonoBehaviour
    {
        [SerializeField] private int poolSize = 24;
        [SerializeField] private float touchRadiusBase = 42f; // 구름 스케일에 곱해짐
        [SerializeField] private float baseCloudScore = 20f;

        public event Action<Vector3, string, Color> OnPickupPopup;
        // 순수 도메인 이벤트(비주얼 페이로드 없음) — DailyMissions/통계용.
        public event Action OnCloudTouched;

        // Day Over 통계용 카운트.
        public int TouchCount { get; private set; }

        private CloudField field;
        private BirdController bird;
        private Camera cam;
        private PickupBurst burst;

        private Transform[] pool;
        private Sprite blobSprite;

        public void Configure(BirdController birdRef, Camera camera, PickupBurst burstRef, int seed)
        {
            bird = birdRef;
            cam = camera;
            burst = burstRef;
            var gm = GameManager.Instance;
            field = new CloudField(seed, gm.ViewHeight, gm.ScrollX);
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
            var gm = GameManager.Instance;
            field = new CloudField(UnityEngine.Random.Range(1, int.MaxValue), gm.ViewHeight, gm.ScrollX);
            TouchCount = 0;
            if (pool != null)
                foreach (var t in pool) t.gameObject.SetActive(false);
        }

        private void Awake()
        {
            blobSprite = ProceduralSprite.CreateCircle(40, new Color(1f, 1f, 1f, 0.92f));

            pool = new Transform[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"Cloud_{i}");
                go.transform.SetParent(transform, false);
                AddBlob(go.transform, new Vector2(-14f, 0f), 0.9f);
                AddBlob(go.transform, new Vector2(0f, 6f), 1.1f);
                AddBlob(go.transform, new Vector2(14f, 0f), 0.85f);
                AddBlob(go.transform, new Vector2(0f, -3f), 1.0f);
                go.SetActive(false);
                pool[i] = go.transform;
            }
        }

        private void AddBlob(Transform parent, Vector2 localOffset, float scale)
        {
            var go = new GameObject("Blob");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localOffset.x, localOffset.y, 0f);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = blobSprite;
            sr.sortingOrder = 3;
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            // 줌 반영 경계(ScreenSpace.LeftEdgeCanvasX 주석 참조) —
            // CameraZoom(M7)이 기본 범위보다 가시 영역을 넓힐 수 있다.
            float leftEdge = ScreenSpace.LeftEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
            field.EnsureCoverage(gm.ScrollX + rightEdge + (rightEdge - leftEdge) * 0.5f);

            CheckTouches(gm);
            RenderVisible(gm, leftEdge, rightEdge);
        }

        private void CheckTouches(GameManager gm)
        {
            if (!bird.Airborne) return;

            var entries = field.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Touched) continue;

                float canvasX = e.WorldX - gm.ScrollX;
                float dx = canvasX - bird.CanvasX;
                float dy = e.CanvasY - bird.CanvasY;
                float r = bird.Radius + touchRadiusBase * e.Scale;
                if (dx * dx + dy * dy >= r * r) continue;

                field.MarkTouched(i);
                TouchCount++;
                float gain = baseCloudScore * (GameManager.Instance.Multiplier / 10f);
                ScoreManager.Instance.AddScore(gain);

                Vector3 worldPos = ToWorldPos(gm, canvasX, e.CanvasY);
                burst.Burst(worldPos, Color.white, 20);
                OnPickupPopup?.Invoke(worldPos, $"CLOUD TOUCH! +{Mathf.RoundToInt(gain):0}", new Color(0.6f, 0.4f, 1f));
                OnCloudTouched?.Invoke();
            }
        }

        private void RenderVisible(GameManager gm, float leftEdge, float rightEdge)
        {
            int used = 0;
            var entries = field.Entries;

            for (int i = 0; i < entries.Count && used < pool.Length; i++)
            {
                var e = entries[i];
                float canvasX = e.WorldX - gm.ScrollX;
                if (canvasX < leftEdge - 140f || canvasX > rightEdge + 140f) continue;

                var t = pool[used++];
                t.gameObject.SetActive(true);
                t.position = ToWorldPos(gm, canvasX, e.CanvasY);
                t.localScale = Vector3.one * e.Scale;
            }

            for (int i = used; i < pool.Length; i++) pool[i].gameObject.SetActive(false);
        }

        private Vector3 ToWorldPos(GameManager gm, float canvasX, float canvasY)
        {
            float localX = ScreenSpace.ToWorldX(canvasX, gm.ViewHeight, cam.aspect);
            float localY = ScreenSpace.ToWorldY(canvasY, gm.ViewHeight);
            return new Vector3(localX, localY, 0f);
        }
    }
}
