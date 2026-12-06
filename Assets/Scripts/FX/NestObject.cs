using UnityEngine;

namespace HillyWings
{
    // 새가 출발하는 둥지 — ScrollX=0 기준 월드 X 고정, 세계 스크롤에 따라 왼쪽으로 흘러감.
    // Start 화면에서도 표시되어 새가 둥지 위에 앉은 채 대기하는 연출이 완성됨.
    // 화면 밖으로 나가면 자동으로 렌더 비활성화.
    public class NestObject : MonoBehaviour
    {
        private float nestWorldX;
        private Camera cam;
        private SpriteRenderer sr;

        // nestWorldX: ScrollX=0 기준 새의 시작 월드 X (= ViewWidth * startXFraction)
        public void Configure(float worldX, Camera camera)
        {
            nestWorldX = worldX;
            cam        = camera;
        }

        private void Awake()
        {
            sr          = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite   = BuildNestSprite();
            sr.sortingOrder = 2;  // 지형(0) 위, 새 아래
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            // DayOver 화면에서는 숨김
            if (gm.State == GameState.DayOver) { sr.enabled = false; return; }

            float canvasX  = nestWorldX - gm.ScrollX;
            float leftEdge = ScreenSpace.LeftEdgeCanvasX(gm.ViewHeight, cam.aspect, cam.orthographicSize);

            // 화면 왼쪽 밖으로 완전히 나가면 비활성화
            if (canvasX < leftEdge - 80f) { sr.enabled = false; return; }

            sr.enabled = true;

            // 지형 표면에 앉힘 — nestWorldX는 고정이므로 매 프레임 같은 groundY 반환
            float groundY = gm.Ground.GroundY(nestWorldX);
            transform.position = new Vector3(
                ScreenSpace.ToWorldX(canvasX, gm.ViewHeight, cam.aspect),
                ScreenSpace.ToWorldY(groundY, gm.ViewHeight),
                0f);
        }

        private static Sprite BuildNestSprite()
        {
            const int   size = 80;
            const float cx   = size * 0.5f;
            const float cy   = size * 0.5f;
            const float rx   = size * 0.46f;  // 가로 반경
            const float ry   = size * 0.46f;  // 세로 반경

            // 갈색 3단 색상 — Tiny Wings 아트 스타일 둥지
            var dark  = new Color32( 85,  50, 15, 255);  // 가장자리 (어두운 갈색)
            var mid   = new Color32(130,  82, 32, 255);  // 중간 (엮인 짚)
            var light = new Color32(165, 110, 48, 255);  // 안쪽 (밝은 갈색)
            var empty = new Color32(  0,   0,  0,   0);

            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / rx;
                float dy = (y - cy) / ry;
                float r  = dx * dx + dy * dy;

                // y ≤ cy: 텍스처 하단 절반 = 그릇의 아랫부분
                if (y > cy || r > 1f) { pixels[y * size + x] = empty; continue; }

                // 엮인 짚 질감: 얇은 사인파 패턴으로 밝기 변조
                float weave = Mathf.Sin(x * 1.6f - y * 0.8f) * 0.12f;

                Color32 band;
                if      (r > 0.72f) band = dark;
                else if (r > 0.40f) band = mid;
                else                band = light;

                // 질감 적용
                pixels[y * size + x] = new Color32(
                    (byte)Mathf.Clamp(band.r + weave * 30, 0, 255),
                    (byte)Mathf.Clamp(band.g + weave * 20, 0, 255),
                    (byte)Mathf.Clamp(band.b + weave * 10, 0, 255),
                    band.a);
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply();

            // pivot=(0.5, 0): 텍스처 하단 중앙 → 지형 표면에 정렬 (ry≈0.46×80=37, 그릇 바닥 y≈3)
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0f), 1f);
        }
    }
}
