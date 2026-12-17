using TMPro;
using UnityEngine;

namespace HillyWings
{
    // 게임 최초 실행 시 타이틀 화면을 보여주고 메인 화면으로 전환.
    // 임시 플레이스홀더 — 나중에 실제 타이틀 이미지/애니메이션으로 교체 예정.
    public class SplashScreen : MonoBehaviour
    {
        // 타이틀 표시 시간 (초) — 탭하면 즉시 건너뜀
        private const float DisplayDuration = 2.5f;
        private const float FadeOutDuration = 0.5f;

        private GameObject canvasGo;
        private CanvasGroup canvasGroup;
        private float timer;
        private bool fadingOut;
        private System.Action onComplete;

        public void Show(System.Action onDone)
        {
            onComplete = onDone;
            BuildUI();
            timer = 0f;
            fadingOut = false;
        }

        private void BuildUI()
        {
            canvasGo = UIFactory.CreateCanvas("SplashCanvas", sortingOrder: 100).gameObject;
            canvasGroup = canvasGo.AddComponent<CanvasGroup>();

            // 배경 — 진한 남색
            var bg = UIFactory.CreatePanel(canvasGo.transform, "SplashBg", new Color(0.08f, 0.10f, 0.22f));
            UIFactory.SetTopLeft((RectTransform)bg.transform, 0f, 0f, Screen.width, Screen.height);

            // 타이틀 텍스트 (임시)
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            var title = UIFactory.CreateText(canvasGo.transform, "TitleText", 90,
                new Color(1f, 0.92f, 0.3f), TextAlignmentOptions.Center, FontStyles.Bold);
            title.text = "Hilly Wings";
            UIFactory.SetTopLeftCentered((RectTransform)title.transform,
                cx - 480f, cy - 80f, 960f, 120f);

            var sub = UIFactory.CreateText(canvasGo.transform, "SubText", 32,
                new Color(0.8f, 0.88f, 1f), TextAlignmentOptions.Center);
            sub.text = "tap to start";
            UIFactory.SetTopLeftCentered((RectTransform)sub.transform,
                cx - 300f, cy + 80f, 600f, 50f);
        }

        private void Update()
        {
            if (canvasGo == null) return;

            timer += Time.unscaledDeltaTime;

            // 탭/클릭으로 즉시 건너뜀 (InputService 경유 — 레거시 Input 금지)
            bool tapped = InputService.IsPointerDownThisFrame();
            if (tapped && !fadingOut && timer > 0.3f)
                StartFadeOut();

            if (!fadingOut && timer >= DisplayDuration)
                StartFadeOut();

            if (fadingOut)
            {
                float t = (timer - DisplayDuration) / FadeOutDuration;
                if (tapped) t = 1f; // 탭하면 즉시
                canvasGroup.alpha = Mathf.Clamp01(1f - t);
                if (canvasGroup.alpha <= 0f)
                    Finish();
            }
        }

        private void StartFadeOut()
        {
            if (fadingOut) return;
            fadingOut = true;
            timer = DisplayDuration;
        }

        private void Finish()
        {
            Destroy(canvasGo);
            canvasGo = null;
            onComplete?.Invoke();
            Destroy(this);
        }
    }
}
