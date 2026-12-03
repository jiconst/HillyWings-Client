using System.Collections.Generic;
using UnityEngine;

namespace HillyWings
{
    // 매 프레임 현재 가시 폭에 걸쳐 GroundSampler를 샘플링하여 단일 재사용
    // 가능 지면 메시를 재구성(참조: 6px 간격, 매 캔버스 프레임 재그리기).
    // 청크 스폰/삭제 없음.
    //
    // M7: 색이 IslandPalette.ForIsland(GameManager.Island)(10색 팔레트 전환, 참조
    // PALETTES)에서 오며, 참조의 drawHills()와 같은 4-stop 그라디언트 및 lerp
    // 타겟으로 밤을 향해 어두워짐. 패럴랙스 배경 언덕과 잔디 tuft는 아직 스킵.
    //
    // M7 성능 패스: 정점/색/삼각형 버퍼가 이전엔 매 LateUpdate(이 클래스는 매 프레임
    // 재구성)마다 `new`로 할당됐음. 이제 재사용 List를 제자리에서 초기화·재채움 —
    // List.Clear()는 내부 배열을 유지하므로, 리스트가 정상 용량에 도달하면(메시 폭은
    // 프레임 간 거의 변하지 않음) GC 할당이 더 이상 없음.
    public class TerrainGenerator : MonoBehaviour
    {
        [SerializeField] private float sampleStep = 6f;
        [SerializeField] private float fillDepth = 200f;

        private Mesh mesh;
        private Camera cam;
        private DayCycle dayCycle;

        private readonly List<Vector3> vertexBuffer = new List<Vector3>(256);
        private readonly List<Color> colorBuffer = new List<Color>(256);
        private readonly List<int> triangleBuffer = new List<int>(768);

        // 참조: drawHills() 그라디언트의 밤 어둡힘 타깃.
        private static readonly Color NightTop = ColorUtil.Hex("#1a1a3a");
        private static readonly Color NightHill0 = ColorUtil.Hex("#1a1a3a");
        private static readonly Color NightHill1 = ColorUtil.Hex("#141430");
        private static readonly Color NightHill2 = ColorUtil.Hex("#0e0e28");

        private void Awake()
        {
            cam = Camera.main;

            var meshFilter = gameObject.AddComponent<MeshFilter>();
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Sprites/Default");
            meshRenderer.material = new Material(shader);

            mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            meshFilter.mesh = mesh;
        }

        // DayCycle 존재 후 연결; 밤 어둡힘에 dayTime이 필요.
        public void SetDayCycle(DayCycle dayCycleRef) => dayCycle = dayCycleRef;

        private void LateUpdate()
        {
            RebuildMesh();
        }

        private void RebuildMesh()
        {

            var gm = GameManager.Instance;
            var ground = gm.Ground;
            float viewHeight = gm.ViewHeight;

            var pal = IslandPalettes.ForIsland(gm.Island);
            float night = dayCycle != null ? Mathf.Pow(dayCycle.DayTime, 1.4f) : 0f;

            Color top = Color.Lerp(pal.HillTop, NightTop, night * 0.75f);
            Color band0 = Color.Lerp(pal.Hill0, NightHill0, night * 0.75f);
            Color band1 = Color.Lerp(pal.Hill1, NightHill1, night * 0.78f);
            Color band2 = Color.Lerp(pal.Hill2, NightHill2, night * 0.8f);

            // 기준값 [0, ViewWidth]가 아닌 현재 줌 기준 실제 화면 범위를 샘플링 —
            // 그렇지 않으면 CameraZoom 줌아웃 시 가장자리에 빈 gap이 생김
            // (ScreenSpace 주석 참고).
            float leftEdge = ScreenSpace.LeftEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);
            float rightEdge = ScreenSpace.RightEdgeCanvasX(viewHeight, cam.aspect, cam.orthographicSize);
            int steps = Mathf.Max(2, Mathf.CeilToInt((rightEdge - leftEdge) / sampleStep) + 1);

            // 세로도 같은 줌 인식 적용: 하단 채움선이 기존엔 고정 -viewHeight/2
            // - fillDepth에 위치해 기준(비줌) 카메라에 맞춰져 있었음. CameraZoom
            // 줌아웃이 가시 세로 범위를 더 늘리면 고정 선이 화면 하단 위로 올라올
            // 수 있어 언덕 채움 아래 배경이 보였다 사라짐. 현재 orthographicSize를
            // 기준으로 삼으면 어떤 줌에서도 가시 영역 아래에 항상 위치.
            // CameraZoom(M7 sky-bias 패스)이 줌아웃 중 카메라 Y를 위로 이동시키므로
            // 화면 하단은 더 이상 -orthographicSize가 아님 —
            // cam.position.y - orthographicSize.
            float bottomY = cam.transform.position.y - cam.orthographicSize - fillDepth;

            vertexBuffer.Clear();
            colorBuffer.Clear();
            triangleBuffer.Clear();

            float bandTop = ground.BaseY - ground.MaxAmplitude;
            float bandRange = ground.MaxAmplitude * 2f;

            for (int i = 0; i < steps; i++)
            {
                float canvasX = leftEdge + i * sampleStep;
                float worldX = gm.ScrollX + canvasX;
                float canvasY = ground.GroundY(worldX);

                float localX = ScreenSpace.ToWorldX(canvasX, viewHeight, cam.aspect);
                float localY = ScreenSpace.ToWorldY(canvasY, viewHeight);

                vertexBuffer.Add(new Vector3(localX, localY, 0f));
                vertexBuffer.Add(new Vector3(localX, bottomY, 0f));

                float t = Mathf.Clamp01((canvasY - bandTop) / bandRange);
                Color hillColor = SampleBand(t, top, band0, band1, band2);
                // Tiny Wings 스타일 대각 줄무늬: X(스크롤 무관 worldX)와 Y의 조합으로 언덕
                // 경사 방향에 대략 수직인 대각선 무늬 생성. 주기 ≈ 390 canvas unit.
                float stripePhase = (worldX * 0.65f - canvasY * 0.35f) * 0.016f;
                float stripe = Mathf.Sin(stripePhase) * 0.11f;
                hillColor = new Color(
                    Mathf.Clamp01(hillColor.r + stripe),
                    Mathf.Clamp01(hillColor.g + stripe),
                    Mathf.Clamp01(hillColor.b + stripe * 0.7f), // 파란 채널은 약하게 → 따뜻한 줄무늬 느낌
                    hillColor.a
                );
                colorBuffer.Add(hillColor);
                colorBuffer.Add(band2);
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

        // 참조: drawHills() 내부 4-stop CSS 그라디언트(0, 0.25, 0.55, 1).
        private Color SampleBand(float t, Color top, Color band0, Color band1, Color band2)
        {
            if (t < 0.25f) return Color.Lerp(top, band0, t / 0.25f);
            if (t < 0.55f) return Color.Lerp(band0, band1, (t - 0.25f) / 0.30f);
            return Color.Lerp(band1, band2, (t - 0.55f) / 0.45f);
        }
    }
}
