using UnityEngine;

namespace HillyWings
{
    // 참조: draw()의 하늘 선형 그라디언트(섬별 팔레트 상단/하단, 밤으로 어두워짐,
    // dayTime 0.55 초과 시 따뜻한 황혼 밴드 추가).
    // IslandPalette.cs로 섬별 팔레트가 생기면서 M4의 flat camera.backgroundColor
    // lerp(FX/SkyTint.cs)를 대체.
    //
    // 매 프레임 카메라의 실제 현재 경계(+ 안전 여백)에 맞춰 크기를 조정하는 쿼드
    // (정점 색 2개: 상단/하단). 이전 버전은 CameraZoom의 최악 수직 도달만을 위해
    // 손으로 크기를 정한 고정 quadHalfSize=2000(나중에 3000)이었는데, Sky Flight 중
    // 옆쪽에서 여전히 깨졌음("좌측, 우측의 배경 색이 깨져 보였어" 피드백): 고정
    // 정사각형은 가로 범위(orthographicSize*aspect, 넓은 화면비에서 수직과 독립적으로
    // 커짐)를 동시에 커버 불가. TerrainGenerator가 지형 폭에서 이미 하는 것처럼
    // 매 프레임 실제 카메라 경계에 맞추면, 어떤 줌/화면비/미래 CameraZoom 튜닝에서도
    // 정확 — 뭔가 바뀔 때마다 "충분히 큰 수"를 다시 추측할 필요 없음.
    public class SkyRenderer : MonoBehaviour
    {
        [SerializeField] private float boundsMargin = 1.15f; // 카메라 정확한 현재 경계 대비 추가 크기 — 같은 프레임에서 이 LateUpdate가 CameraZoom보다 먼저 실행될 때의 1프레임 지연 흡수(Unity는 스크립트 간 LateUpdate 순서 미보장)

        private Camera cam;
        private DayCycle dayCycle;
        private GameManager gm;
        private Mesh mesh;
        private Vector3[] vertices;

        private static readonly Color NightTop = ColorUtil.Hex("#20204a");
        private static readonly Color NightBottom = ColorUtil.Hex("#3a2a5a");
        private static readonly Color DuskBottom = ColorUtil.Hex("#ff8a5a");

        public void Configure(Camera camera, DayCycle dayCycleRef, GameManager gameManagerRef)
        {
            cam = camera;
            dayCycle = dayCycleRef;
            gm = gameManagerRef;
        }

        private void Awake()
        {
            var meshFilter = gameObject.AddComponent<MeshFilter>();
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.material = new Material(Shader.Find("Sprites/Default"));
            meshRenderer.sortingOrder = -20; // 씬의 모든 것보다 뒤에 그려짐

            mesh = new Mesh();
            // 첫 LateUpdate(Configure 실행 후)에서 실제 카메라에 맞춰지기 전까지의
            // 임시 크기 — Configure/첫 LateUpdate가 첫 프레임 렌더링 전에 발생하므로
            // 이 크기로 실제로 렌더링되지 않음.
            vertices = new[]
            {
                new Vector3(-1f, 1f, 0f),
                new Vector3(1f, 1f, 0f),
                new Vector3(-1f, -1f, 0f),
                new Vector3(1f, -1f, 0f),
            };
            mesh.vertices = vertices;
            mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            mesh.colors = new Color[4];
            mesh.RecalculateBounds();
            meshFilter.mesh = mesh;
        }

        private void LateUpdate()
        {
            if (dayCycle == null || gm == null || cam == null) return;

            UpdateQuadBounds();

            var pal = IslandPalettes.ForIsland(gm.Island);
            float dayTime = dayCycle.DayTime;
            float night = Mathf.Pow(dayTime, 1.4f);

            Color top = Color.Lerp(pal.SkyTop, NightTop, night * 0.85f);
            Color bottom = Color.Lerp(pal.SkyBottom, NightBottom, night * 0.7f);
            if (dayTime > 0.55f)
            {
                float d = (dayTime - 0.55f) / 0.45f;
                bottom = Color.Lerp(bottom, DuskBottom, Mathf.Min(0.5f, d * 0.6f));
            }

            var colors = mesh.colors;
            colors[0] = top;
            colors[1] = top;
            colors[2] = bottom;
            colors[3] = bottom;
            mesh.colors = colors;
        }

        // 카메라의 현재 transform.position/orthographicSize를 직접 읽음
        // (CameraZoom의 내부 skyBias 공식이 아님) — 카메라가 어떻게/왜 이동/줌했든
        // 항상 정확하게 유지됨. CameraZoom은 현재 유일한 이동 주체일 뿐.
        private void UpdateQuadBounds()
        {
            float halfWidth = cam.orthographicSize * cam.aspect * boundsMargin;
            float halfHeight = cam.orthographicSize * boundsMargin;
            float centerX = cam.transform.position.x;
            float centerY = cam.transform.position.y;

            vertices[0] = new Vector3(centerX - halfWidth, centerY + halfHeight, 0f);
            vertices[1] = new Vector3(centerX + halfWidth, centerY + halfHeight, 0f);
            vertices[2] = new Vector3(centerX - halfWidth, centerY - halfHeight, 0f);
            vertices[3] = new Vector3(centerX + halfWidth, centerY - halfHeight, 0f);
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }
    }
}
