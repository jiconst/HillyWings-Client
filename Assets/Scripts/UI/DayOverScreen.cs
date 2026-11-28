using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HillyWings
{
    // 하루 종료 화면.
    // 획득 코인이 화면 중앙에서 우상단 총액 카운터로 날아가며 합산되는 연출 포함.
    public class DayOverScreen : MonoBehaviour
    {
        private ScoreManager score;
        private SlideJudge slideJudge;
        private CloudSpawner cloudSpawner;
        private FeverSystem fever;
        private GameManager gameManager;
        private CoinWallet wallet;
        private NestMultiplier nest;
        private AudioManager audio;
        private AuthService auth;

        private bool submittedThisRun;
        private bool isNewBest;
        private bool prevWasActive;

        private GameObject root;

        // 타이틀 & 뱃지
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI newBestText;

        // 코인 총액 (우상단)
        private RectTransform totalCoinPanelRect;
        private TextMeshProUGUI totalCoinText;

        // 점수
        private TextMeshProUGUI scoreText;

        // 구분선
        private RectTransform divider1Rect;
        private RectTransform divider2Rect;

        // 스탯 4줄
        private const int StatCount = 4;
        private TextMeshProUGUI[] statLabelTexts = new TextMeshProUGUI[StatCount];
        private TextMeshProUGUI[] statValueTexts = new TextMeshProUGUI[StatCount];

        // 이번 런 획득 코인
        private TextMeshProUGUI coinEarnedText;

        // 네스트 보너스 뱃지
        private TextMeshProUGUI nestBonusBadgeText;

        // 버튼
        private Button homeButton;
        private Button restartButton;

        // ── 코인 날아가기 애니메이션 ────────────────────────────────────
        private const int   CoinFlyCount    = 8;      // 날아가는 코인 파티클 수
        private const float CoinFlyWait     = 0.65f;  // 화면 표시 후 시작까지 대기
        private const float CoinFlyStagger  = 0.12f;  // 코인 간 출발 간격
        private const float CoinFlyDur      = 0.55f;  // 코인 하나의 비행 시간
        private const float CoinCountUpEnd  = 0.90f;  // 전체 애니메이션 중 카운터가 완료되는 비율

        private RectTransform[] coinFlyRects;         // 날아가는 코인 UI 오브젝트들
        private float coinAnimElapsed  = -1f;         // -1 = 아직 시작 안 함
        private int   coinDisplayed;                  // 카운터에 표시 중인 값
        private int   coinAnimFrom;                   // 애니메이션 시작 시 카운터 값
        private int   coinAnimTo;                     // 애니메이션 종료 시 카운터 값

        // Layout()에서 매 프레임 갱신 — 애니메이션이 항상 올바른 위치를 참조
        private float coinSrcCx, coinSrcCy;           // 획득 코인 텍스트 중심 (캔버스 좌표)
        private float coinDstCx, coinDstCy;           // 코인 총액 패널 중심 (캔버스 좌표)

        // 전체 애니메이션 시간 = 대기 + 마지막 코인 출발 + 비행 완료
        private float TotalAnimDuration => CoinFlyWait + (CoinFlyCount - 1) * CoinFlyStagger + CoinFlyDur + 0.1f;

        public void Bind(ScoreManager scoreRef, SlideJudge slideJudgeRef, CloudSpawner cloudSpawnerRef,
            FeverSystem feverRef, GameManager gameManagerRef, CoinWallet walletRef,
            NestMultiplier nestRef, AudioManager audioRef, AuthService authRef = null)
        {
            score        = scoreRef;
            slideJudge   = slideJudgeRef;
            cloudSpawner = cloudSpawnerRef;
            fever        = feverRef;
            gameManager  = gameManagerRef;
            wallet       = walletRef;
            nest         = nestRef;
            audio        = audioRef;
            auth         = authRef;

            gameManager.OnRunStart += HandleRunStart;
            BuildUI();
            Localization.OnLanguageChanged += RefreshStaticLabels;
        }

        private void OnDestroy()
        {
            if (gameManager != null) gameManager.OnRunStart -= HandleRunStart;
            Localization.OnLanguageChanged -= RefreshStaticLabels;
        }

        private void HandleRunStart()
        {
            submittedThisRun = false;
            prevWasActive    = false;
            coinAnimElapsed  = -1f;
        }

        private void BuildUI()
        {
            var canvas = UIFactory.CreateCanvas("DayOverScreen Canvas", 20);
            root = canvas.gameObject;
            var t = canvas.transform;

            // 반투명 어두운 오버레이
            var overlay = UIFactory.CreatePanel(t, "Overlay", new Color(0.04f, 0.07f, 0.18f, 0.78f));
            UIFactory.StretchFull((RectTransform)overlay.transform);

            // 타이틀
            titleText = UIFactory.CreateText(t, "Title", 56,
                new Color(0.70f, 0.90f, 1.00f), TextAlignmentOptions.Center, FontStyles.Bold);

            // 코인 총액 패널 (우상단)
            var totalCoinPanel = UIFactory.CreatePanel(t, "TotalCoinPanel", new Color(0.98f, 0.84f, 0.08f, 0.95f));
            totalCoinPanelRect = (RectTransform)totalCoinPanel.transform;
            totalCoinText = UIFactory.CreateText(totalCoinPanelRect, "TotalCoinText", 24,
                new Color(0.22f, 0.12f, 0.04f), TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)totalCoinText.transform);

            // New Highscore 뱃지
            newBestText = UIFactory.CreateText(t, "NewBest", 26,
                new Color(0.40f, 0.90f, 1.00f), TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.Italic);
            newBestText.text = "New Highscore !!!";

            // 점수 텍스트
            scoreText = UIFactory.CreateText(t, "Score", 44,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

            // 구분선
            var div1 = UIFactory.CreatePanel(t, "Divider1", new Color(0.55f, 0.75f, 0.95f, 0.45f));
            divider1Rect = (RectTransform)div1.transform;
            var div2 = UIFactory.CreatePanel(t, "Divider2", new Color(0.55f, 0.75f, 0.95f, 0.45f));
            divider2Rect = (RectTransform)div2.transform;

            // 스탯 4줄
            var labelCol = new Color(0.65f, 0.85f, 1.00f);
            for (int i = 0; i < StatCount; i++)
            {
                statLabelTexts[i] = UIFactory.CreateText(t, $"StatLabel{i}", 26,
                    labelCol, TextAlignmentOptions.Right, FontStyles.Bold);
                statValueTexts[i] = UIFactory.CreateText(t, $"StatValue{i}", 26,
                    Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            }

            // 획득 코인 텍스트
            coinEarnedText = UIFactory.CreateText(t, "CoinEarned", 42,
                new Color(1.00f, 0.88f, 0.10f), TextAlignmentOptions.Center, FontStyles.Bold);

            // 네스트 보너스 뱃지
            nestBonusBadgeText = UIFactory.CreateText(t, "NestBonus", 20,
                new Color(1.00f, 0.75f, 0.20f), TextAlignmentOptions.Center, FontStyles.Bold);

            // ── 코인 날아가기 파티클 풀 ────────────────────────────────
            // 각 코인은 작은 노란 원 패널 — 비행 중에만 보이고, 평소엔 숨김
            coinFlyRects = new RectTransform[CoinFlyCount];
            for (int i = 0; i < CoinFlyCount; i++)
            {
                var cp = UIFactory.CreatePanel(t, $"CoinFly{i}", new Color(1f, 0.85f, 0.05f, 0.95f));
                coinFlyRects[i] = (RectTransform)cp.transform;
                coinFlyRects[i].gameObject.SetActive(false);
            }

            // 홈 버튼
            homeButton = UIFactory.CreateButton(t, "HomeButton", "", 28,
                Color.white, out var homeText);
            homeButton.image.color = new Color(0.72f, 0.26f, 0.18f, 1f);
            homeText.text = Localization.Current == Language.Korean ? "홈" : "Home";
            homeButton.onClick.AddListener(() => { audio?.PlayClick(); gameManager.ReturnToStart(); });

            // 재시작 버튼
            restartButton = UIFactory.CreateButton(t, "RestartButton", "", 28,
                Color.white, out var restartText);
            restartButton.image.color = new Color(0.72f, 0.26f, 0.18f, 1f);
            restartText.text = Localization.Current == Language.Korean ? "다시" : "Retry";
            restartButton.onClick.AddListener(() => { audio?.PlayClick(); gameManager.BeginRun(); });

            RefreshStaticLabels();
        }

        private void RefreshStaticLabels()
        {
            titleText.text = Localization.Get("dayover.title");
        }

        private void Update()
        {
            bool active = gameManager.State == GameState.DayOver;
            if (root.activeSelf != active) root.SetActive(active);
            if (!active) return;

            if (!submittedThisRun)
            {
                isNewBest = SaveSystem.Instance != null && SaveSystem.Instance.SubmitScore(score.Score);
                submittedThisRun = true;
                int slides = slideJudge != null ? slideJudge.TotalSlides : 0;
                auth?.SubmitScore(score.Score, gameManager.Island, slides);
            }

            // 화면이 처음 활성화된 프레임에 애니메이션 초기화
            if (!prevWasActive)
            {
                InitCoinAnim();
                prevWasActive = true;
            }

            Layout();
            TickCoinAnim(Time.deltaTime);
        }

        // ── 레이아웃 ──────────────────────────────────────────────────────
        private void Layout()
        {
            float sw = Screen.width;
            float sh = Screen.height;
            float cx = sw * 0.5f;

            // 타이틀
            const float titleH = 70f;
            float titleTop = sh * 0.06f;
            UIFactory.SetTopLeftCentered((RectTransform)titleText.transform, cx - 320f, titleTop, 640f, titleH);

            // 코인 총액 패널 (우상단)
            const float coinPanelW = 200f, coinPanelH = 54f;
            UIFactory.SetTopLeft(totalCoinPanelRect, sw - coinPanelW - 20f, 20f, coinPanelW, coinPanelH);
            // 코인 총액 패널 중심 위치 저장 (날아가기 목적지)
            coinDstCx = sw - coinPanelW * 0.5f - 20f;
            coinDstCy = 20f + coinPanelH * 0.5f;

            // 카운터 텍스트: 애니메이션 중이면 coinDisplayed, 아니면 실제 값
            bool animRunning = coinAnimElapsed >= 0f && coinAnimElapsed < TotalAnimDuration;
            int displayVal   = animRunning ? coinDisplayed : (wallet != null ? wallet.Coins : 0);
            totalCoinText.text = $"● {displayVal:N0}";

            // New Highscore 뱃지
            float contentTop = titleTop + titleH + 10f;
            newBestText.gameObject.SetActive(isNewBest);
            if (isNewBest)
            {
                UIFactory.SetTopLeftCentered((RectTransform)newBestText.transform, cx - 320f, contentTop, 640f, 36f);
                contentTop += 40f;
            }

            // 점수
            scoreText.text = $"Score:  {score.Score:N0}";
            UIFactory.SetTopLeftCentered((RectTransform)scoreText.transform, cx - 320f, contentTop, 640f, 60f);
            contentTop += 68f;

            // 구분선 1
            UIFactory.SetTopLeft(divider1Rect, cx - 260f, contentTop, 520f, 3f);
            contentTop += 14f;

            // 스탯 4줄
            int   slides  = slideJudge   != null ? slideJudge.TotalSlides   : 0;
            int   clouds  = cloudSpawner != null ? cloudSpawner.TouchCount  : 0;
            float longestF = fever       != null ? fever.LongestDuration    : 0f;
            int   island  = gameManager  != null ? gameManager.Island       : 1;

            string[] labels = { "GREAT SLIDES:", "CLOUD TOUCHES:", "LONGEST FEVER:", "ISLAND:" };
            string[] values = { slides.ToString(), clouds.ToString(), $"{longestF:0.0}s", island.ToString() };

            const float statH = 44f, labelW = 280f, valueW = 160f, colGap = 10f;
            float labelX = cx - colGap * 0.5f - labelW;
            float valueX = cx + colGap * 0.5f;

            for (int i = 0; i < StatCount; i++)
            {
                float y = contentTop + i * statH;
                UIFactory.SetTopLeft((RectTransform)statLabelTexts[i].transform, labelX, y, labelW, statH);
                UIFactory.SetTopLeft((RectTransform)statValueTexts[i].transform, valueX, y, valueW, statH);
                statLabelTexts[i].text = labels[i];
                statValueTexts[i].text = values[i];
            }
            contentTop += StatCount * statH + 10f;

            // 구분선 2
            UIFactory.SetTopLeft(divider2Rect, cx - 260f, contentTop, 520f, 3f);
            contentTop += 14f;

            // 획득 코인 텍스트 & 위치 저장 (날아가기 출발지)
            int earned = wallet != null ? wallet.LastRunCoinsAwarded : 0;
            coinEarnedText.text = $"● {earned}";
            float earnedCy = contentTop + 27f;
            UIFactory.SetTopLeftCentered((RectTransform)coinEarnedText.transform, cx - 200f, contentTop, 400f, 54f);
            coinSrcCx = cx;
            coinSrcCy = earnedCy;
            contentTop += 60f;

            // 네스트 보너스 뱃지
            if (nest != null && nest.Bonus > 0)
            {
                nestBonusBadgeText.gameObject.SetActive(true);
                nestBonusBadgeText.text = Localization.Current == Language.Korean
                    ? $"Nest Bonus +{nest.Bonus} 적용 중!"
                    : $"Nest Bonus +{nest.Bonus} active!";
                UIFactory.SetTopLeftCentered((RectTransform)nestBonusBadgeText.transform, cx - 240f, contentTop, 480f, 30f);
            }
            else
            {
                nestBonusBadgeText.gameObject.SetActive(false);
            }

            // 버튼 2개 (하단 중앙)
            const float btnSz = 110f, btnGap = 30f;
            float btnY      = sh - btnSz - 36f;
            float btnTotalW = btnSz * 2f + btnGap;
            UIFactory.SetTopLeftCentered((RectTransform)homeButton.transform,
                cx - btnTotalW * 0.5f, btnY, btnSz, btnSz);
            UIFactory.SetTopLeftCentered((RectTransform)restartButton.transform,
                cx - btnTotalW * 0.5f + btnSz + btnGap, btnY, btnSz, btnSz);
        }

        // ── 코인 날아가기 애니메이션 ──────────────────────────────────────

        private void InitCoinAnim()
        {
            int earned = wallet != null ? wallet.LastRunCoinsAwarded : 0;
            coinAnimFrom    = (wallet != null ? wallet.Coins : 0) - earned;
            coinAnimTo      = wallet != null ? wallet.Coins : 0;
            coinDisplayed   = coinAnimFrom;
            coinAnimElapsed = 0f;

            // 파티클 모두 숨김 (다음 Tick에서 순차 표시)
            for (int i = 0; i < CoinFlyCount; i++)
                coinFlyRects[i].gameObject.SetActive(false);
        }

        private void TickCoinAnim(float dt)
        {
            if (coinAnimElapsed < 0f) return; // 초기화 전

            coinAnimElapsed += dt;
            float total = TotalAnimDuration;
            if (coinAnimElapsed > total)
            {
                // 애니메이션 완료: 모든 파티클 숨기고 카운터 최종값 확정
                coinDisplayed = coinAnimTo;
                for (int i = 0; i < CoinFlyCount; i++)
                    coinFlyRects[i].gameObject.SetActive(false);
                return;
            }

            // 카운터 카운트업: CoinCountUpEnd 비율 시점까지 선형 증가
            float countProgress = Mathf.Clamp01(coinAnimElapsed / (total * CoinCountUpEnd));
            coinDisplayed = Mathf.RoundToInt(Mathf.Lerp(coinAnimFrom, coinAnimTo, countProgress));

            // 각 코인 파티클 애니메이션
            for (int i = 0; i < CoinFlyCount; i++)
            {
                // 이 코인의 출발 시각
                float coinStart = CoinFlyWait + i * CoinFlyStagger;
                float localT    = coinAnimElapsed - coinStart;

                if (localT < 0f)
                {
                    // 아직 출발 전 — 숨김
                    coinFlyRects[i].gameObject.SetActive(false);
                    continue;
                }

                float t = Mathf.Clamp01(localT / CoinFlyDur);

                if (t >= 1f)
                {
                    // 도착 완료 — 숨김
                    coinFlyRects[i].gameObject.SetActive(false);
                    continue;
                }

                coinFlyRects[i].gameObject.SetActive(true);

                // 이징: 출발은 빠르게, 도착 직전에 느려지며 빨려들어가는 느낌
                float easedT = EaseInOutCubic(t);

                // 2차 베지어 곡선: 출발 → 제어점(우상단 방향 아크) → 도착
                // 각 코인마다 약간 다른 아크로 자연스럽게 흩어지는 효과
                float arcOffsetX = Mathf.Sin(i * 2.1f) * 60f;
                float arcOffsetY = -80f - i * 15f; // 모든 코인이 위쪽으로 볼록한 아크

                Vector2 src  = new Vector2(coinSrcCx, coinSrcCy);
                Vector2 dst  = new Vector2(coinDstCx, coinDstCy);
                Vector2 ctrl = new Vector2(
                    Mathf.Lerp(src.x, dst.x, 0.5f) + arcOffsetX,
                    Mathf.Min(src.y, dst.y) + arcOffsetY
                );

                Vector2 pos = BezierQuad(src, ctrl, dst, easedT);

                // 크기: 출발은 보통 크기, 도착할수록 점점 작아져 "빨려들어가는" 효과
                float sz = Mathf.Lerp(22f, 8f, Mathf.Pow(t, 1.5f));

                // 알파: 출발 직후 불투명, 도착 직전에 페이드 아웃
                float alpha = t < 0.75f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.75f) / 0.25f);
                coinFlyRects[i].GetComponent<Image>().color = new Color(1f, 0.85f, 0.05f, alpha);

                UIFactory.SetTopLeftCentered(coinFlyRects[i], pos.x - sz * 0.5f, pos.y - sz * 0.5f, sz, sz);
            }
        }

        // 2차 베지어 보간
        private static Vector2 BezierQuad(Vector2 p0, Vector2 p1, Vector2 p2, float t)
        {
            float u = 1f - t;
            return u * u * p0 + 2f * u * t * p1 + t * t * p2;
        }

        // 이징 함수: 출발/도착 모두 부드럽게
        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }
    }
}
