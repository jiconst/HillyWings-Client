using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 언덕 꼭대기에 2단 삼각형 소나무를 배치한다 — GrassTuftGenerator 패턴을 따름.
    // 경사가 완만한 지점(|slope| < flatSlopeThreshold)마다 나무 한 그루.
    // sortingOrder=2로 메인 지형(0)·잔디(1) 위에 그려짐.
    public class TreeGenerator : MonoBehaviour
    {
        [SerializeField] private float spacing            = 190f;
        [SerializeField] private float treeHeight         = 44f;
        [SerializeField] private float treeWidth          = 20f;
        [SerializeField] private float flatSlopeThreshold = 0.35f;
        // 간격 그리드 중 실제로 나무를 심을 확률 (0~1). 낮을수록 성기게.
        [SerializeField] private float spawnChance        = 0.30f;

        private Mesh mesh;
        private Camera cam;
        private DayCycle dayCycle;

        private readonly List<Vector3> vertexBuffer   = new List<Vector3>(256);
        private readonly List<Color>   colorBuffer    = new List<Color>(256);
        private readonly List<int>     triangleBuffer = new List<int>(512);

        // 나무 고유 색상 — 팔레트 무관, 항상 녹색 계열 유지
        private static readonly Color TreeBright = new Color(0.35f, 0.72f, 0.22f, 1f);
        private static readonly Color TreeDark   = new Color(0.24f, 0.52f, 0.14f, 1f);
        private static readonly Color NightTree  = ColorUtil.Hex("#1a3a1a");

        private void Awake()
        {
            cam = Camera.main;

            var meshFilter   = gameObject.AddComponent<MeshFilter>();
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.material     = new Material(Shader.Find("Sprites/Default"));
            meshRenderer.sortingOrder = 2;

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

            float night = dayCycle != null ? Mathf.Pow(dayCycle.DayTime, 1.4f) : 0f;
            Color bright = Color.Lerp(TreeBright, NightTree, night * 0.75f);
            Color dark   = Color.Lerp(TreeDark,   NightTree, night * 0.80f);

            float leftEdge  = ScreenSpace.LeftEdgeCanvasX (viewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);

            vertexBuffer.Clear();
            colorBuffer.Clear();
            triangleBuffer.Clear();

            // 월드 좌표 기반 고정 그리드로 순회 — ScrollX가 바뀌어도 각 worldX의
            // 노이즈·경사 판정이 항상 같아서 나무가 깜빡이지 않고 화면을 가로질러 지나감
            float worldLeft  = gm.ScrollX + leftEdge;
            float worldRight = gm.ScrollX + rightEdge;
            float gridStart  = Mathf.Floor(worldLeft / spacing) * spacing;

            for (float worldX = gridStart; worldX <= worldRight + spacing; worldX += spacing)
            {
                float canvasX = worldX - gm.ScrollX;
                if (canvasX < leftEdge - spacing || canvasX > rightEdge + spacing) continue;

                // worldX 기반 의사난수 — 항상 같은 worldX → 같은 결과 (프레임 간 안정)
                float noise = Mathf.Abs(Mathf.Sin(worldX * 0.0531f) * 0.55f
                                      + Mathf.Sin(worldX * 0.0113f) * 0.45f);
                if (noise > spawnChance) continue;

                float slope = ground.GroundSlope(worldX);
                if (Mathf.Abs(slope) >= flatSlopeThreshold) continue;

                float canvasY = ground.GroundY(worldX);
                // 위치 미세 변동으로 자연스러운 배치 느낌
                float xOffset = Mathf.Sin(worldX * 0.0317f) * 12f;
                AddTree(canvasX + xOffset, canvasY, slope, bright, dark, viewHeight);
            }

            mesh.Clear();
            mesh.SetVertices(vertexBuffer);
            mesh.SetColors(colorBuffer);
            mesh.SetTriangles(triangleBuffer, 0);
            mesh.RecalculateBounds();
        }

        private void AddTree(float cx, float cy, float slope, Color bright, Color dark, float viewHeight)
        {
            float h = treeHeight;
            float w = treeWidth;
            // 하단 레이어: 더 넓고 어두운 아랫부분
            AddTriangle(cx, cy, cy - h * 0.58f, w, slope, dark, viewHeight);
            // 상단 레이어: 더 좁고 밝은 윗부분
            AddTriangle(cx, cy - h * 0.30f, cy - h, w * 0.62f, slope, bright, viewHeight);
        }

        // slope: canvas-space dY/dX (양수 = 오른쪽으로 내리막)
        // 베이스 양쪽 꼭짓점의 Y를 slope에 맞게 기울여 언덕 경사에 붙도록 함
        private void AddTriangle(float cx, float baseY, float tipY, float halfW, float slope, Color col, float viewHeight)
        {
            float aspect = cam.aspect;
            int idx = vertexBuffer.Count;

            // 경사 보정: 왼쪽 베이스는 위로, 오른쪽 베이스는 아래로 (내리막 기준)
            float leftBaseY  = baseY - slope * halfW;
            float rightBaseY = baseY + slope * halfW;

            Vector3 leftBase  = new Vector3(ScreenSpace.ToWorldX(cx - halfW, viewHeight, aspect), ScreenSpace.ToWorldY(leftBaseY,  viewHeight), 0f);
            Vector3 rightBase = new Vector3(ScreenSpace.ToWorldX(cx + halfW, viewHeight, aspect), ScreenSpace.ToWorldY(rightBaseY, viewHeight), 0f);
            Vector3 tip       = new Vector3(ScreenSpace.ToWorldX(cx,         viewHeight, aspect), ScreenSpace.ToWorldY(tipY,       viewHeight), 0f);

            vertexBuffer.Add(leftBase);
            vertexBuffer.Add(rightBase);
            vertexBuffer.Add(tip);

            // 끝점을 살짝 밝게 — 빛을 받는 듯한 효과
            Color tipColor = new Color(
                Mathf.Min(1f, col.r + 0.12f),
                Mathf.Min(1f, col.g + 0.12f),
                Mathf.Min(1f, col.b + 0.08f),
                col.a);
            colorBuffer.Add(col);
            colorBuffer.Add(col);
            colorBuffer.Add(tipColor);

            triangleBuffer.Add(idx);
            triangleBuffer.Add(idx + 1);
            triangleBuffer.Add(idx + 2);
        }
    }
}
