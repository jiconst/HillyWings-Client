using UnityEngine;

namespace HillyWings
{
    // 배경에 흩날리는 낙엽 파티클 — 오른쪽에서 왼쪽으로 빠르게 날아가며 속도감 연출.
    // 작은 타원형 스프라이트를 풀링해 수평으로 이동시키고,
    // 사인파로 위아래로 흔들린다. sortingOrder=-3으로 배경 뒤에 위치.
    public class LeafParticles : MonoBehaviour
    {
        private const int   LeafCount  = 36;
        // 수직 흔들림 진폭 — 작을수록 직선 느낌
        private const float DriftAmp   = 22f;
        // 수평 속도 범위 (canvas-space units/sec, 음수 = 왼쪽)
        private const float MinSpeedX  = 320f;
        private const float MaxSpeedX  = 560f;

        private SpriteRenderer[] leafRenderers;

        private float[] leafX;
        private float[] leafY;
        private float[] leafVX;       // 수평 속도 (음수 = 왼쪽)
        private float[] leafDriftFreq;
        private float[] leafPhase;
        private float[] leafRotation;
        private float[] leafRotSpeed;
        private float[] leafAge;

        // 오색 단풍 — 진하고 선명한 색상
        private static readonly Color[] LeafColors =
        {
            new Color(0.80f, 0.12f, 0.08f, 0.92f), // 진한 빨강
            new Color(0.90f, 0.42f, 0.04f, 0.92f), // 진한 주황
            new Color(0.88f, 0.75f, 0.04f, 0.92f), // 진한 노랑
            new Color(0.12f, 0.60f, 0.10f, 0.90f), // 진한 초록
            new Color(0.60f, 0.20f, 0.52f, 0.90f), // 진한 보라
        };

        private Camera        cam;
        private System.Random rng;

        private void Awake()
        {
            cam = Camera.main;
            rng = new System.Random(777);

            var sprite = ProceduralSprite.CreateCircle(5, Color.white);

            leafX         = new float[LeafCount];
            leafY         = new float[LeafCount];
            leafVX        = new float[LeafCount];
            leafDriftFreq = new float[LeafCount];
            leafPhase     = new float[LeafCount];
            leafRotation  = new float[LeafCount];
            leafRotSpeed  = new float[LeafCount];
            leafAge       = new float[LeafCount];

            leafRenderers = new SpriteRenderer[LeafCount];
            for (int i = 0; i < LeafCount; i++)
            {
                var go = new GameObject($"Leaf_{i}");
                go.transform.SetParent(transform, false);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite       = sprite;
                sr.sortingOrder = -3; // 배경 언덕(-5) 앞, 메인 지형(0) 뒤
                sr.color        = LeafColors[i % LeafColors.Length];
                // 가로로 납작한 타원형으로 나뭇잎 형태 표현
                go.transform.localScale = new Vector3(1.2f, 0.48f, 1f);

                leafRenderers[i] = sr;
                // 초기화: 화면 전체에 흩어져서 시작
                ResetLeaf(i, true);
            }
        }

        // scatter=true : 화면 전체에 랜덤 배치 (게임 시작 시)
        // scatter=false: 오른쪽 밖에서 재진입
        private void ResetLeaf(int i, bool scatter)
        {
            var gm = GameManager.Instance;
            float viewHeight = gm != null ? gm.ViewHeight : 720f;
            float width      = ScreenSpace.ViewWidth(viewHeight, cam.aspect);

            leafVX[i]        = -(MinSpeedX + (float)rng.NextDouble() * (MaxSpeedX - MinSpeedX));
            leafDriftFreq[i] = 1.2f + (float)rng.NextDouble() * 2.0f;
            leafPhase[i]     = (float)rng.NextDouble() * Mathf.PI * 2f;
            leafRotation[i]  = (float)rng.NextDouble() * 360f;
            leafRotSpeed[i]  = (60f + (float)rng.NextDouble() * 100f) * (rng.NextDouble() > 0.5 ? 1f : -1f);
            leafAge[i]       = 0f;
            leafY[i]         = (float)rng.NextDouble() * viewHeight;

            if (scatter)
                // 첫 번째 초기화: 화면 전체 X 범위에 흩어지게
                leafX[i] = (float)rng.NextDouble() * width;
            else
                // 재진입: 오른쪽 화면 밖에서 날아들어옴
                leafX[i] = width + 20f + (float)rng.NextDouble() * 180f;
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            float viewHeight = gm.ViewHeight;
            float width      = ScreenSpace.ViewWidth(viewHeight, cam.aspect);
            float dt         = Time.deltaTime;

            for (int i = 0; i < LeafCount; i++)
            {
                leafAge[i] += dt;

                // 수평: 왼쪽으로 이동 (속도감)
                leafX[i] += leafVX[i] * dt;
                // 수직: 사인파 흔들림 (팔랑거리는 낙엽 느낌)
                leafY[i] += Mathf.Sin(leafAge[i] * leafDriftFreq[i] + leafPhase[i]) * DriftAmp * dt;
                leafRotation[i] += leafRotSpeed[i] * dt;

                // 왼쪽 화면 밖으로 사라지면 오른쪽에서 재진입
                if (leafX[i] < -80f)
                    ResetLeaf(i, false);

                float wx = ScreenSpace.ToWorldX(leafX[i], viewHeight, cam.aspect);
                float wy = ScreenSpace.ToWorldY(leafY[i], viewHeight);
                leafRenderers[i].transform.position = new Vector3(wx, wy, 0f);
                leafRenderers[i].transform.rotation = Quaternion.Euler(0f, 0f, leafRotation[i]);
            }
        }
    }
}
