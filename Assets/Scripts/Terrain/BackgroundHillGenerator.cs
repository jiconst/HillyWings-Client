using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // drawHills()의 "배경 에코 언덕(패럴랙스, 밝음)" 패스 참조 — 같은
    // GroundSampler를 샘플링하되 parallaxFactor(0.55x) 속도로 스크롤하고
    // verticalOffset만큼 아래로 내려서, 완전히 스크롤되는 전경 언덕
    // (TerrainGenerator) 뒤에 단색 실루엣으로 저렴한 깊이감을 줌.
    // 화면 위치(canvasX)는 실제(비스케일) 그대로 — GroundY()에 넣는
    // 월드 X만 느려짐. 참조: `wx = scrollX*0.55 + x; lineTo(x, y)`.
    //
    // TerrainGenerator와 같은 재사용 메시/버퍼/줌 인식 경계 패턴(이유는
    // 그 파일 주석 참고). TerrainGenerator에 합치지 않고 별도 스크립트/
    // GameObject로 유지 — 고유 정렬 순서를 가진 별개 시각 레이어이기 때문
    // (한 스크립트 = 한 책임).
    public class BackgroundHillGenerator : MonoBehaviour
    {
        [SerializeField] private float sampleStep = 12f; // 전경보다 거칠게 — 부드럽고 초점 흐린 배경으로 보이게 의도적으로 설정
        [SerializeField] private float verticalOffset = 70f; // 참조: groundY(wx) + 70
        [SerializeField] private float fillDepth = 200f;
        [SerializeField] private float parallaxFactor = 0.42f; // 느린 스크롤 → 더 뚜렷한 원근감
        [SerializeField, Range(0f, 1f)] private float alpha = 0.68f; // 배경 언덕 가시성 향상

        private Mesh mesh;
        private Camera cam;
        private DayCycle dayCycle;

        private readonly List<Vector3> vertexBuffer = new List<Vector3>(128);
        private readonly List<Color> colorBuffer = new List<Color>(128);
        private readonly List<int> triangleBuffer = new List<int>(384);

        // 참조: lerpColor(pal.hillTop, '#20204a', night*0.7).
        private static readonly Color NightBackground = ColorUtil.Hex("#20204a");

        private void Awake()
        {
            cam = Camera.main;

            var meshFilter = gameObject.AddComponent<MeshFilter>();
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.material = new Material(Shader.Find("Sprites/Default"));
            meshRenderer.sortingOrder = -5; // 메인 지형(기본값 0) 뒤, 하늘/해/달/별(-15..-20, SkyRenderer/SkyObjects 참고) 앞

            mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            meshFilter.mesh = mesh;
        }

        public void SetDayCycle(DayCycle dayCycleRef) => dayCycle = dayCycleRef;

        private void LateUpdate() => RebuildMesh();

        private void RebuildMesh()
        {
            var gm = GameManager.Instance;
            var ground = gm.Ground;
            float viewHeight = gm.ViewHeight;

            var pal = IslandPalettes.ForIsland(gm.Island);
            float night = dayCycle != null ? Mathf.Pow(dayCycle.DayTime, 1.4f) : 0f;
            Color fillColor = Color.Lerp(pal.HillTop, NightBackground, night * 0.7f);
            fillColor.a = alpha;

            float leftEdge = ScreenSpace.LeftEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);
            int steps = Mathf.Max(2, Mathf.CeilToInt((rightEdge - leftEdge) / sampleStep) + 1);

            // TerrainGenerator와 동일한 줌 인식 하단 경계 (고정 vs 현재
            // orthographicSize 버그 및 CameraZoom sky-bias Y 이동은
            // TerrainGenerator 주석 참고).
            float bottomY = cam.transform.position.y - cam.orthographicSize - fillDepth;

            vertexBuffer.Clear();
            colorBuffer.Clear();
            triangleBuffer.Clear();

            for (int i = 0; i < steps; i++)
            {
                float canvasX = leftEdge + i * sampleStep;
                float worldX = gm.ScrollX * parallaxFactor + canvasX;
                float canvasY = ground.GroundY(worldX) + verticalOffset;

                float localX = ScreenSpace.ToWorldX(canvasX, viewHeight, cam.aspect);
                float localY = ScreenSpace.ToWorldY(canvasY, viewHeight);

                vertexBuffer.Add(new Vector3(localX, localY, 0f));
                vertexBuffer.Add(new Vector3(localX, bottomY, 0f));
                colorBuffer.Add(fillColor);
                colorBuffer.Add(fillColor);
            }

            for (int i = 0; i < steps - 1; i++)
            {
                int topLeft = i * 2, bottomLeft = i * 2 + 1, topRight = (i + 1) * 2, bottomRight = (i + 1) * 2 + 1;
                triangleBuffer.Add(topLeft); triangleBuffer.Add(topRight); triangleBuffer.Add(bottomLeft);
                triangleBuffer.Add(bottomLeft); triangleBuffer.Add(topRight); triangleBuffer.Add(bottomRight);
            }

            mesh.Clear();
            mesh.SetVertices(vertexBuffer);
            mesh.SetColors(colorBuffer);
            mesh.SetTriangles(triangleBuffer, 0);
            mesh.RecalculateBounds();
        }
    }
}
