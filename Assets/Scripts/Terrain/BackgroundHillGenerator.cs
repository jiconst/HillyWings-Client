using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 배경 패럴랙스 언덕 — 원거리/근거리 2개 레이어로 원근감 연출.
    // 레이어를 하나의 메시에 합쳐서 그림: 원거리 삼각형을 먼저, 근거리를 나중에 쌓아
    // 페인터 알고리즘(드로우 순서)으로 올바른 앞뒤 관계를 유지.
    //
    // 레이어별 패럴랙스 원리: canvas 위치(canvasX)는 그대로 쓰고, GroundY()를 샘플링할
    // 월드X만 (scrollX * factor + canvasX)로 느리게 — 더 느릴수록 더 멀어 보임.
    public class BackgroundHillGenerator : MonoBehaviour
    {
        [SerializeField] private float sampleStep = 10f;
        [SerializeField] private float fillDepth  = 200f;

        // 근거리 배경
        [SerializeField] private float parallaxNear   = 0.42f;
        [SerializeField] private float vertOffsetNear = 65f;
        [SerializeField] private float alphaNear      = 0.72f;

        // 원거리 배경
        [SerializeField] private float parallaxFar    = 0.18f;
        [SerializeField] private float vertOffsetFar  = 145f;
        [SerializeField] private float alphaFar       = 0.48f;

        private Mesh mesh;
        private Camera cam;
        private DayCycle dayCycle;

        private readonly List<Vector3> vertexBuffer   = new List<Vector3>(256);
        private readonly List<Color>   colorBuffer    = new List<Color>(256);
        private readonly List<int>     triangleBuffer = new List<int>(768);

        private static readonly Color NightBackground = ColorUtil.Hex("#20204a");

        private void Awake()
        {
            cam = Camera.main;

            var meshFilter   = gameObject.AddComponent<MeshFilter>();
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.material     = new Material(Shader.Find("Sprites/Default"));
            meshRenderer.sortingOrder = -5;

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

            float leftEdge  = ScreenSpace.LeftEdgeCanvasX (viewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);
            float bottomY   = cam.transform.position.y - cam.orthographicSize - fillDepth;

            vertexBuffer.Clear();
            colorBuffer.Clear();
            triangleBuffer.Clear();

            // 원거리 레이어를 먼저 → 뒤에 그려져 근거리 레이어에 가려짐
            Color farBase  = Color.Lerp(pal.HillTop, pal.SkyBottom, 0.60f);
            Color farColor = Color.Lerp(farBase, NightBackground, night * 0.7f);
            farColor.a = alphaFar;
            AddLayer(gm, ground, viewHeight, farColor, parallaxFar, vertOffsetFar, leftEdge, rightEdge, bottomY);

            // 근거리 레이어
            Color nearBase  = Color.Lerp(pal.HillTop, pal.SkyBottom, 0.28f);
            Color nearColor = Color.Lerp(nearBase, NightBackground, night * 0.7f);
            nearColor.a = alphaNear;
            AddLayer(gm, ground, viewHeight, nearColor, parallaxNear, vertOffsetNear, leftEdge, rightEdge, bottomY);

            mesh.Clear();
            mesh.SetVertices(vertexBuffer);
            mesh.SetColors(colorBuffer);
            mesh.SetTriangles(triangleBuffer, 0);
            mesh.RecalculateBounds();
        }

        private void AddLayer(
            GameManager gm, GroundSampler ground, float viewHeight,
            Color fillColor, float parallaxFactor, float verticalOffset,
            float leftEdge, float rightEdge, float bottomY)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt((rightEdge - leftEdge) / sampleStep) + 1);
            int baseVertex = vertexBuffer.Count;

            for (int i = 0; i < steps; i++)
            {
                float canvasX = leftEdge + i * sampleStep;
                float worldX  = gm.ScrollX * parallaxFactor + canvasX;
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
                int tl = baseVertex + i * 2;
                int bl = tl + 1;
                int tr = tl + 2;
                int br = tl + 3;
                triangleBuffer.Add(tl); triangleBuffer.Add(tr); triangleBuffer.Add(bl);
                triangleBuffer.Add(bl); triangleBuffer.Add(tr); triangleBuffer.Add(br);
            }
        }
    }
}
