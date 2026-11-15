using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // drawHills()의 "능선 따라 잔디 tuft" 패스 참조 — 언덕 능선을 따라 26
    // 캔버스 유닛마다 짧은 대각선, 경사가 너무 가팔라 "평지에 서있는"
    // 느낌이 안 나는 곳은 건너뜀(참조: abs(slope) < 0.5). 각 tuft는
    // LineRenderer/GameObject를 tuft마다 만들지 않고 단일 재사용 메시에 직접
    // quad(삼각형 2개)로 구축 — 프레임당 Instantiate 금지 관례(TerrainGenerator
    // 성능 주석에 같은 이유 적용됨).
    public class GrassTuftGenerator : MonoBehaviour
    {
        [SerializeField] private float spacing = 26f;
        [SerializeField] private float tuftHeight = 12f;
        [SerializeField] private float tuftWidth = 2.5f;
        [SerializeField] private float flatSlopeThreshold = 0.5f;

        private Mesh mesh;
        private Camera cam;
        private DayCycle dayCycle;

        private readonly List<Vector3> vertexBuffer = new List<Vector3>(256);
        private readonly List<Color> colorBuffer = new List<Color>(256);
        private readonly List<int> triangleBuffer = new List<int>(384);

        // 참조: lerpColor(pal.grass, '#2a2a4a', night*0.7).
        private static readonly Color NightGrass = ColorUtil.Hex("#2a2a4a");

        private void Awake()
        {
            cam = Camera.main;

            var meshFilter = gameObject.AddComponent<MeshFilter>();
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.material = new Material(Shader.Find("Sprites/Default"));
            meshRenderer.sortingOrder = 1; // just above the main terrain fill (default 0) -- tufts sit ON the crest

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
            Color grassColor = Color.Lerp(pal.Grass, NightGrass, night * 0.7f);

            float leftEdge = ScreenSpace.LeftEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);

            vertexBuffer.Clear();
            colorBuffer.Clear();
            triangleBuffer.Clear();

            float halfWidth = tuftWidth * 0.5f;
            for (float canvasX = leftEdge; canvasX <= rightEdge; canvasX += spacing)
            {
                float worldX = gm.ScrollX + canvasX;
                float slope = ground.GroundSlope(worldX);
                if (Mathf.Abs(slope) >= flatSlopeThreshold) continue;

                float canvasY = ground.GroundY(worldX);
                float tipCanvasX = canvasX + 2f;
                float tipCanvasY = canvasY - tuftHeight - Mathf.Sin(worldX) * 2f;

                Vector2 baseLocal = new Vector2(ScreenSpace.ToWorldX(canvasX, viewHeight, cam.aspect), ScreenSpace.ToWorldY(canvasY, viewHeight));
                Vector2 tipLocal = new Vector2(ScreenSpace.ToWorldX(tipCanvasX, viewHeight, cam.aspect), ScreenSpace.ToWorldY(tipCanvasY, viewHeight));

                Vector2 dir = (tipLocal - baseLocal).normalized;
                Vector2 perp = new Vector2(-dir.y, dir.x) * halfWidth;

                int baseIndex = vertexBuffer.Count;
                vertexBuffer.Add(new Vector3(baseLocal.x - perp.x, baseLocal.y - perp.y, 0f));
                vertexBuffer.Add(new Vector3(tipLocal.x - perp.x, tipLocal.y - perp.y, 0f));
                vertexBuffer.Add(new Vector3(baseLocal.x + perp.x, baseLocal.y + perp.y, 0f));
                vertexBuffer.Add(new Vector3(tipLocal.x + perp.x, tipLocal.y + perp.y, 0f));

                colorBuffer.Add(grassColor); colorBuffer.Add(grassColor); colorBuffer.Add(grassColor); colorBuffer.Add(grassColor);

                triangleBuffer.Add(baseIndex); triangleBuffer.Add(baseIndex + 1); triangleBuffer.Add(baseIndex + 2);
                triangleBuffer.Add(baseIndex + 2); triangleBuffer.Add(baseIndex + 1); triangleBuffer.Add(baseIndex + 3);
            }

            mesh.Clear();
            mesh.SetVertices(vertexBuffer);
            mesh.SetColors(colorBuffer);
            mesh.SetTriangles(triangleBuffer, 0);
            mesh.RecalculateBounds();
        }
    }
}
