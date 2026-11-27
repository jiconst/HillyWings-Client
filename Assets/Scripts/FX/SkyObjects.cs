using UnityEngine;

namespace HillyWings
{
    // 참조: 하강하는 해/달 원판(sunY = H*0.14 + dayTime*H*0.62, 고정 sunX = W*0.16,
    // dayTime 0.8 초과 시 달로 교체)과 night > 0.2에서 페이드인하는 별 40개.
    // 둘 다 ScrollX를 더하지 않고 canvas 좌표로 위치 지정 — 원본에서 월드 스크롤과
    // 무관하게 매 프레임 고정 캔버스 위치에 그리므로, 고정 카메라에서 화면 고정
    // 배경 장식으로 보임.
    public class SkyObjects : MonoBehaviour
    {
        private const int StarCount = 40;

        private Camera cam;
        private DayCycle dayCycle;
        private float viewHeight;

        private Transform sun;
        private Transform moon;
        private SpriteRenderer[] stars;

        public void Configure(Camera camera, DayCycle dayCycleRef, float viewHeightValue)
        {
            cam = camera;
            dayCycle = dayCycleRef;
            viewHeight = viewHeightValue;
        }

        private void Awake()
        {
            var sunGO = new GameObject("Sun");
            sunGO.transform.SetParent(transform, false);
            var sunRenderer = sunGO.AddComponent<SpriteRenderer>();
            sunRenderer.sprite = ProceduralSprite.CreateCircle(56, new Color(1f, 0.94f, 0.7f));
            sunRenderer.sortingOrder = -15;
            sun = sunGO.transform;

            var moonGO = new GameObject("Moon");
            moonGO.transform.SetParent(transform, false);
            var moonRenderer = moonGO.AddComponent<SpriteRenderer>();
            moonRenderer.sprite = ProceduralSprite.CreateCircle(46, new Color(0.94f, 0.94f, 0.85f));
            moonRenderer.sortingOrder = -15;
            moon = moonGO.transform;

            var starSprite = ProceduralSprite.CreateCircle(6, Color.white);
            stars = new SpriteRenderer[StarCount];
            for (int i = 0; i < StarCount; i++)
            {
                var go = new GameObject($"Star_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = starSprite;
                sr.sortingOrder = -16;
                stars[i] = sr;
            }
        }

        private void LateUpdate()
        {
            if (cam == null || dayCycle == null) return;

            float dayTime = dayCycle.DayTime;
            float night = Mathf.Pow(dayTime, 1.4f);
            float aspect = cam.aspect;
            float width = ScreenSpace.ViewWidth(viewHeight, aspect);

            float canvasX = width * 0.16f;
            bool isMoon = dayTime > 0.8f;

            // 해: dayTime 0.70 이후 지평선 아래로 가속 하강 (일몰 애니메이션)
            float normalSunY = viewHeight * 0.14f + dayTime * (viewHeight * 0.62f);
            float sunCanvasY;
            if (dayTime < 0.70f)
            {
                sunCanvasY = normalSunY;
            }
            else
            {
                float sinkT  = Mathf.Clamp01((dayTime - 0.70f) / 0.10f);
                sunCanvasY   = normalSunY + viewHeight * 0.22f * sinkT * sinkT;
            }

            // 달: isMoon 전환 직후 지평선 근처에서 올라오는 애니메이션
            float moonRiseT   = Mathf.Clamp01((dayTime - 0.80f) / 0.09f);
            float moonNormY   = viewHeight * 0.14f + dayTime * (viewHeight * 0.62f);
            float moonCanvasY = Mathf.Lerp(viewHeight * 0.86f, moonNormY, moonRiseT);

            float canvasY = isMoon ? moonCanvasY : sunCanvasY;
            Vector3 pos = ToWorld(canvasX, canvasY, aspect);

            sun.gameObject.SetActive(!isMoon);
            moon.gameObject.SetActive(isMoon);
            (isMoon ? moon : sun).position = pos;

            float starAlpha = Mathf.Clamp01((night - 0.2f) * 1.2f);
            bool starsVisible = starAlpha > 0.01f;
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].gameObject.SetActive(starsVisible);
                if (!starsVisible) continue;

                float sx = (i * 97.3f) % width;
                float sy = (i * 53.7f) % (viewHeight * 0.5f);
                stars[i].transform.position = ToWorld(sx, sy, aspect);

                float twinkle = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f + i);
                var c = Color.white;
                c.a = starAlpha * twinkle;
                stars[i].color = c;
            }
        }

        private Vector3 ToWorld(float canvasX, float canvasY, float aspect)
        {
            float localX = ScreenSpace.ToWorldX(canvasX, viewHeight, aspect);
            float localY = ScreenSpace.ToWorldY(canvasY, viewHeight);
            return new Vector3(localX, localY, 0f);
        }
    }
}
