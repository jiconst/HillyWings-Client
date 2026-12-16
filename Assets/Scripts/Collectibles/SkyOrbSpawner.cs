using System;
using UnityEngine;

namespace HillyWings
{
    // 풀링된 녹색 오브 비주얼 + 픽업 감지.
    // 먹으면 BirdController.StartSkyFlight()를 호출해 하늘 비행 버프를 발동한다.
    public class SkyOrbSpawner : MonoBehaviour
    {
        [SerializeField] private int   poolSize       = 6;
        [SerializeField] private float pickupRadius   = 30f;
        [SerializeField] private float flightDuration = 5.5f;

        public event Action<Vector3, string, Color> OnPickupPopup;
        public event Action OnOrbCollected;

        private SkyOrbField    field;
        private BirdController bird;
        private Camera         cam;
        private PickupBurst    burst;

        private SpriteRenderer[] pool;
        private Sprite           orbSprite;

        private static readonly Color OrbColor = new Color(0.15f, 0.80f, 0.30f);

        public void Configure(BirdController birdRef, Camera camera, PickupBurst burstRef, int seed)
        {
            bird  = birdRef;
            cam   = camera;
            burst = burstRef;
            field = new SkyOrbField(seed, GameManager.Instance.ScrollX);
        }

        private void Awake()
        {
            orbSprite = ProceduralSprite.CreateCircle(28, OrbColor);

            pool = new SpriteRenderer[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"SkyOrb_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 5;
                sr.sprite  = orbSprite;
                sr.enabled = false;
                pool[i] = sr;
            }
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
            field.Reset(GameManager.Instance.ScrollX);
            foreach (var sr in pool) sr.enabled = false;
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            float leftEdge  = ScreenSpace.LeftEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);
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

                bird.StartSkyFlight(flightDuration, 0.5f);
                burst.Burst(worldPos, OrbColor, 16);
                OnPickupPopup?.Invoke(worldPos, "SKY FLIGHT!", OrbColor);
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
                Vector3 worldPos = ToWorldPos(gm, canvasX, canvasY);

                var sr = pool[used++];
                sr.enabled          = true;
                sr.transform.position = worldPos;
            }

            for (int i = used; i < pool.Length; i++)
                pool[i].enabled = false;
        }

        private Vector3 ToWorldPos(GameManager gm, float canvasX, float canvasY)
            => new Vector3(
                ScreenSpace.ToWorldX(canvasX, gm.ViewHeight, cam.aspect),
                ScreenSpace.ToWorldY(canvasY, gm.ViewHeight),
                0f);
    }
}
