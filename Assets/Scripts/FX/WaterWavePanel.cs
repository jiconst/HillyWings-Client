using UnityEngine;
using UnityEngine.UI;

namespace HillyWings
{
    // 설정 화면 하단에 출렁이는 파란 물결을 그리는 커스텀 UI 그래픽.
    // 여러 레이어를 겹쳐서 깊이감 있는 바다 느낌을 만든다.
    [RequireComponent(typeof(CanvasRenderer))]
    public class WaterWavePanel : MaskableGraphic
    {
        public Color  waveColor     = new Color(0.12f, 0.42f, 0.80f, 0.85f);
        public float  waveHeight    = 22f;   // 파형 진폭 (px)
        public float  waveFrequency = 1.6f;  // 가로 반복 횟수
        public float  waveSpeed     = 1.1f;  // 시간 속도 배율
        public float  timeOffset    = 0f;    // 레이어별 위상 차이

        private float _t;

        // raycastTarget 기본값 false — 터치/클릭 흘려보냄
        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            const int seg = 48; // 가로 분할 수 — 많을수록 부드러운 곡선
            float segW = rect.width / seg;
            Color32 c = waveColor;

            for (int i = 0; i <= seg; i++)
            {
                float x    = rect.xMin + i * segW;
                float phase = timeOffset + _t * waveSpeed
                              + i * (waveFrequency * Mathf.PI * 2f / seg);
                float topY = rect.yMax - waveHeight * (0.5f + 0.5f * Mathf.Sin(phase));

                vh.AddVert(new Vector3(x, topY),      c, Vector2.zero); // 파형 꼭짓점
                vh.AddVert(new Vector3(x, rect.yMin), c, Vector2.zero); // 바닥 꼭짓점

                if (i > 0)
                {
                    int idx = (i - 1) * 2;
                    vh.AddTriangle(idx,     idx + 2, idx + 1);
                    vh.AddTriangle(idx + 1, idx + 2, idx + 3);
                }
            }
        }

        private void Update()
        {
            _t += Time.deltaTime;
            SetVerticesDirty(); // 매 프레임 메시 갱신
        }
    }
}
