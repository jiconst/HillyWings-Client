using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HillyWings
{
    // M2 범위는 OnGUI로 동작하는 점수/섬/Fever/스트릭 출력이었음. M7: OnGUI 대체
    // 옵션 중 명시적 선택으로 런타임 빌드 UGUI/TextMeshPro 계층
    // (Canvas + TMP_Text + Image)으로 전환(CLAUDE.md 참조). 여전히 완전 코드 주도 —
    // Bind()에서 한 번 빌드, 에디터에서 절대 건드리지 않음. 토스트와 픽업 토스트는
    // Instantiate/Destroy 대신 미리 빌드된 UI 요소의 작은 고정 크기 풀
    // (활성/비활성 + 프레임당 텍스트/색상/위치 갱신) 사용 — 이 프로젝트의 기존 풀링
    // 규칙과 동일(Collectibles/CoinSpawner 등 참조).
    //
    // 한글 텍스트("STREAK"/미션 설명 등)에는 한글 커버리지가 있는 폰트 에셋이 필요 —
    // 수동 에디터 임포트 없이 런타임에 빌드하는 방법은 UIFontProvider 참조.
    // 첫 플레이테스트에서 한글 글리프가 두부(□)로 보이면 그 파일을 살펴볼 것.
    public class HUD : MonoBehaviour
    {
        private struct Toast
        {
            public string Text;
            public Color Color;
            public float Duration;
            public float TimeLeft;
        }

        private struct PositionedToast
        {
            public string Text;
            public Color Color;
            public Vector3 WorldPos;
            public float Duration;
            public float TimeLeft;
        }

        private const int ToastPoolSize = 6;
        private const int PickupToastPoolSize = 10;
        private const int NestLinePoolSize = 5;
        private const int StreakDotCount = 3;

        [SerializeField] private float toastDuration = 1.1f;
        [SerializeField] private float feverToastDuration = 1.6f;
        [SerializeField] private float pickupToastDuration = 0.8f;

        private BirdController bird;
        private ScoreManager score;
        private SlideJudge slideJudge;
        private FeverSystem fever;
        private GameManager gameManager;
        private DayCycle dayCycle;
        private Camera cam;
        private CoinSpawner coinSpawner;
        private CloudSpawner cloudSpawner;
        private DropletSpawner dropletSpawner;
        private BalloonSpawner balloonSpawner;
        private SkyOrbSpawner  skyOrbSpawner;
        private NestMultiplier nest;
        private PlayerProfile profile;
        private AuthService auth;
        private PlayerLevel playerLevel;

        private readonly List<Toast> toasts = new List<Toast>();
        private readonly List<PositionedToast> pickupToasts = new List<PositionedToast>();

        // 디버그 HUD: false = 출시 빌드에서 숨김 (Tiny Wings처럼 미니멀한 HUD 유지)
        [SerializeField] private bool showDebugHud = false;

        // Island 도착 배너 (Tiny Wings 스타일 슬라이드 인 애니메이션)
        private RectTransform islandBannerRect;
        private TextMeshProUGUI islandBannerText;
        private Image islandBannerBg;
        private float islandBannerTimeLeft;
        private const float IslandBannerDuration = 2.8f;

        private GameObject root;

        private RectTransform scorePanelRect;
        private TextMeshProUGUI nicknameText;
        private TextMeshProUGUI scoreLabelText;
        private TextMeshProUGUI scoreText;

        // "레벨 값" 요청 -- 기존엔 우측 상단에 "Island N · Mx" 한 줄짜리
        // 텍스트만 있었음. Score 박스와 짝을 이루도록 라벨+큰 숫자+배수를
        // 세로로 쌓은 전용 박스로 승격.
        private RectTransform levelPanelRect;
        private TextMeshProUGUI levelLabelText;
        private TextMeshProUGUI levelText;
        private TextMeshProUGUI levelMultText;

        // 우측 상단 픽업 개수 박스 -- 골드 코인/스피드(파랑) 코인/Sky Flight(초록)
        // 오브 각각 몇 개 먹었는지. 런 시작 시 0으로 리셋(HandleRunStart).
        private RectTransform pickupCountsPanelRect;
        private TextMeshProUGUI goldCountText;
        private TextMeshProUGUI blueCountText;
        private TextMeshProUGUI greenCountText;
        private int goldPickupCount;
        private int bluePickupCount;
        private int greenPickupCount;

        // "다음 섬까지 얼마나 남았는지 알 수가 없다" 피드백으로 신설 -- LEVEL
        // 박스(levelText) 바로 아래, GameManager.IslandProgress(0~1)를 채움으로
        // 보여주는 진행 바. 해/밤 바(dayTrackFill)와 같은 트랙+필 패턴.
        private RectTransform islandProgressTrackRect;
        private Image islandProgressFill;
        // "레벨업 기준"(다음 섬까지 남은 거리)을 숫자로도 보여줌 -- 진행 바
        // 바로 아래. GameManager.IslandRemainingDistance가 0이 되는 순간이
        // 곧 레벨업(Island 증가) 조건이라, 이 숫자가 그 기준 자체.
        private TextMeshProUGUI islandRemainingText;

        // 화면 중앙 하단에 표시하는 "DIST: ...  AIRTIME: ..." -- Score(좌측
        // 상단)와는 별개의 값으로, GameManager.ScrollX(월드 스크롤 거리)와
        // BirdController.TotalAirborneTime(누적 체공 시간)을 한 줄로 보여줌.
        private TextMeshProUGUI distanceText;
        private RectTransform distanceRect;

        private RectTransform dayTrackRect;
        private Image dayTrackFill;
        private RectTransform sunIconRect;

        private RectTransform streakPanelRect;
        private TextMeshProUGUI streakLabel;
        private readonly Image[] streakDots = new Image[StreakDotCount];

        private RectTransform nestPanelRect;
        private Image nestPanelBg;
        private TextMeshProUGUI nestHeaderText;
        private readonly TextMeshProUGUI[] nestLines = new TextMeshProUGUI[NestLinePoolSize];

        private RectTransform feverRect;
        private TextMeshProUGUI feverText;

        private readonly TextMeshProUGUI[] toastPool = new TextMeshProUGUI[ToastPoolSize];
        private readonly TextMeshProUGUI[] pickupToastPool = new TextMeshProUGUI[PickupToastPoolSize];

        private RectTransform debugPanelRect;
        private TextMeshProUGUI dbgStateText;
        private TextMeshProUGUI dbgHeightText;

        // 일시정지 버튼 및 오버레이
        private bool isPaused;
        private bool pauseShowingStats = true;   // true=STATS 뷰, false=MISSIONS 뷰
        private int greatSlideCount;             // 현재 런 그레이트 슬라이드 횟수
        private RectTransform pauseButtonRect;
        private GameObject pauseOverlay;
        private RectTransform pauseOverlayRect;
        private RectTransform pauseCardRect;
        // STATS 뷰
        private GameObject pauseStatsPanel;
        private readonly TextMeshProUGUI[] statValueTexts = new TextMeshProUGUI[7];
        // MISSIONS 뷰
        private GameObject pauseMissionsPanel;
        private TextMeshProUGUI pauseHeaderText;
        private readonly RectTransform[] missionRowRects = new RectTransform[3];
        private readonly TextMeshProUGUI[] missionTexts = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] missionProgressTexts = new TextMeshProUGUI[3];
        private readonly Image[] missionProgressFills = new Image[3];
        private readonly Image[] missionCheckmarks = new Image[3];
        // 토글·액션 버튼
        private TextMeshProUGUI pauseToggleBtnText;
        private RectTransform pauseResumeBtn;
        private RectTransform pauseRestartBtn;
        private RectTransform pauseHomeBtn;

        public void Bind(BirdController birdRef, ScoreManager scoreRef, SlideJudge slideJudgeRef, FeverSystem feverRef, GameManager gameManagerRef)
        {
            bird = birdRef;
            score = scoreRef;
            slideJudge = slideJudgeRef;
            fever = feverRef;
            gameManager = gameManagerRef;

            slideJudge.OnGreatSlide += HandleGreatSlide;
            slideJudge.OnStreakBroken += HandleStreakBroken;
            fever.OnFeverStart += HandleFeverStart;
            gameManager.OnRunStart += HandleRunStart;
            gameManager.OnIslandAdvanced += HandleIslandAdvanced;
            gameManager.OnRunEnd += HandleRunEnd;

            BuildUI();
        }

        public void BindDayCycle(DayCycle dayCycleRef) => dayCycle = dayCycleRef;
        public void BindMeta(NestMultiplier nestRef) => nest = nestRef;

        // "나의 레벨 값과 닉네임 표시도 같이 추가해줬으면" 요청 -- 로그인
        // 상태면 서버 닉네임, 아니면 로컬 PlayerProfile 닉네임을 씀(StartScreen의
        // 기록 탭에서 이미 쓰던 것과 같은 우선순위).
        // "레벨업은 누적 기록의 합산" -- HUD LEVEL 박스가 런마다 리셋되는 Island가
        // 아니라 평생 누적 거리 기반 PlayerLevel을 보여주도록 연결.
        public void BindLevel(PlayerLevel playerLevelRef) => playerLevel = playerLevelRef;

        public void BindIdentity(PlayerProfile profileRef, AuthService authRef)
        {
            profile = profileRef;
            auth = authRef;
        }

        private string DisplayNickname()
        {
            if (auth != null && !string.IsNullOrEmpty(auth.ServerNickname)) return auth.ServerNickname;
            return profile != null ? profile.Nickname : "";
        }

        public void BindCollectibles(CoinSpawner coinSpawnerRef, CloudSpawner cloudSpawnerRef, Camera camera)
        {
            cam = camera;
            coinSpawner = coinSpawnerRef;
            cloudSpawner = cloudSpawnerRef;
            coinSpawner.OnPickupPopup += HandlePickupPopup;
            cloudSpawner.OnPickupPopup += HandlePickupPopup;
            coinSpawner.OnCoinCollected += HandleGoldPickup;
            coinSpawner.OnSpeedCoinCollected += HandleBluePickup;
        }

        public void BindDroplet(DropletSpawner dropletSpawnerRef)
        {
            dropletSpawner = dropletSpawnerRef;
            dropletSpawner.OnPickupPopup      += HandlePickupPopup;
            dropletSpawner.OnDropletGoldCoin  += HandleGoldPickup;
            dropletSpawner.OnDropletSpeedCoin += HandleBluePickup;
            dropletSpawner.OnDropletGreenCoin += HandleGreenPickup;
        }

        public void BindBalloon(BalloonSpawner balloonSpawnerRef)
        {
            balloonSpawner = balloonSpawnerRef;
            balloonSpawner.OnPickupPopup += HandlePickupPopup;
        }

        public void BindSkyOrb(SkyOrbSpawner skyOrbSpawnerRef)
        {
            skyOrbSpawner = skyOrbSpawnerRef;
            skyOrbSpawner.OnPickupPopup  += HandlePickupPopup;
            skyOrbSpawner.OnOrbCollected += HandleGreenPickup;
        }

        private void HandlePickupPopup(Vector3 worldPos, string text, Color color)
        {
            pickupToasts.Add(new PositionedToast { Text = text, Color = color, WorldPos = worldPos, Duration = pickupToastDuration, TimeLeft = pickupToastDuration });
        }

        // 우측 상단 픽업 개수 박스("골드/파랑/초록 몇 개 먹었는지 박스 안에" 요청) --
        // 시각 효과 없는 순수 카운트만. CoinSpawner의 기존
        // "clean domain event" 패턴(OnCoinCollected 등)을 그대로 구독.
        private void HandleGoldPickup() => goldPickupCount++;
        private void HandleBluePickup() => bluePickupCount++;
        private void HandleGreenPickup() => greenPickupCount++;

        private void HandleRunStart()
        {
            goldPickupCount = 0;
            bluePickupCount = 0;
            greenPickupCount = 0;
            greatSlideCount = 0;
            if (isPaused) { isPaused = false; Time.timeScale = 1f; }
        }

        // "도착하면 기록" 요청 -- 다음 섬(스테이지) 목표(레벨업 기준 -- 다음 섬까지
        // IslandRemainingDistance가 0이 되는 것)에 도달한 순간을 토스트로 눈에
        // 보이게 남김. 그 다음 섬의 남은 거리 카운트다운은 별도 처리 없이 그대로
        // 이어짐(GameManager.AdvanceScroll이 islandDistance를 알아서 리셋).
        private void HandleIslandAdvanced(int island)
        {
            // 스타일 배너 표시 (Tiny Wings 스크린샷 참고)
            islandBannerText.text   = $"ISLAND  {island}";
            islandBannerTimeLeft    = IslandBannerDuration;
            islandBannerBg.gameObject.SetActive(true);
            // 토스트로도 배수 변경 안내
            AddToast($"×{GameManager.Instance.Multiplier}  MULTIPLIER!", new Color(0.4f, 0.85f, 0.5f), toastDuration);
        }

        private void OnDestroy()
        {
            if (isPaused) Time.timeScale = 1f;
            if (slideJudge != null)
            {
                slideJudge.OnGreatSlide -= HandleGreatSlide;
                slideJudge.OnStreakBroken -= HandleStreakBroken;
            }
            if (fever != null) fever.OnFeverStart -= HandleFeverStart;
            if (gameManager != null)
            {
                gameManager.OnRunStart -= HandleRunStart;
                gameManager.OnIslandAdvanced -= HandleIslandAdvanced;
                gameManager.OnRunEnd -= HandleRunEnd;
            }
            if (coinSpawner != null)
            {
                coinSpawner.OnPickupPopup -= HandlePickupPopup;
                coinSpawner.OnCoinCollected -= HandleGoldPickup;
                coinSpawner.OnSpeedCoinCollected -= HandleBluePickup;
            }
            if (cloudSpawner != null) cloudSpawner.OnPickupPopup -= HandlePickupPopup;
            if (dropletSpawner != null)
            {
                dropletSpawner.OnPickupPopup      -= HandlePickupPopup;
                dropletSpawner.OnDropletGoldCoin  -= HandleGoldPickup;
                dropletSpawner.OnDropletSpeedCoin -= HandleBluePickup;
                dropletSpawner.OnDropletGreenCoin -= HandleGreenPickup;
            }
            if (balloonSpawner != null)
                balloonSpawner.OnPickupPopup -= HandlePickupPopup;
            if (skyOrbSpawner != null)
            {
                skyOrbSpawner.OnPickupPopup  -= HandlePickupPopup;
                skyOrbSpawner.OnOrbCollected -= HandleGreenPickup;
            }
        }

        private void HandleGreatSlide(int streak, int gained)
        {
            greatSlideCount++;
            string text = streak >= 3 ? $"GREAT SLIDE x{streak}! +{gained}" : $"SLIDE! +{gained}";
            AddToast(text, new Color(1f, 0.6f, 0.2f), toastDuration);
        }

        private void HandleStreakBroken() => AddToast("STREAK RESET", new Color(0.85f, 0.35f, 0.35f), toastDuration);
        private void HandleFeverStart() => AddToast($"FEVER TRIGGERED!  SCORE x{fever.Multiplier:0}", new Color(1f, 0.3f, 0.55f), feverToastDuration);

        private void AddToast(string text, Color color, float duration)
        {
            toasts.Add(new Toast { Text = text, Color = color, Duration = duration, TimeLeft = duration });
        }

        private void BuildUI()
        {
            var canvas = UIFactory.CreateCanvas("HUD Canvas", 0);
            root = canvas.gameObject;
            var t = canvas.transform;

            var brown = new Color(0.42f, 0.29f, 0.12f);

            // 요청: "게임 플레이 화면 내 텍스트와 박스를 좀더 키워주고" -- 이전
            // 패스(96 높이)에서 한 단계 더 키움(150), "닉네임 표시도 같이"
            // 요청으로 라벨 위에 닉네임 한 줄을 더 얹음.
            var scorePanel = UIFactory.CreatePanel(t, "ScorePanel", new Color(0f, 0f, 0f, 0.4f));
            scorePanelRect = (RectTransform)scorePanel.transform;
            // 모서리 여백: 아이폰 라운드 코너에서 UI 잘림 방지용 (기존 대비 3배)
            const float cornerL = 36f, cornerT = 24f;
            UIFactory.SetTopLeft(scorePanelRect, cornerL, cornerT, 340, 150);

            nicknameText = UIFactory.CreateText(t, "Nickname", 20, new Color(1f, 0.9f, 0.65f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)nicknameText.transform, cornerL + 12, cornerT, 300, 26);

            scoreLabelText = UIFactory.CreateText(t, "ScoreLabel", 18, new Color(1f, 0.85f, 0.55f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)scoreLabelText.transform, cornerL + 12, cornerT + 28, 200, 24);
            scoreLabelText.text = "SCORE"; // 정적 텍스트라 매 프레임 다시 설정할 필요 없음

            scoreText = UIFactory.CreateText(t, "Score", 60, new Color(1f, 0.95f, 0.75f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)scoreText.transform, cornerL + 12, cornerT + 54, 360, 78);

            // "레벨 값" 요청 -- Score 박스와 짝을 이루는 우측 상단 LEVEL 박스로
            // 승격(이전엔 "Island N · Mx" 한 줄짜리 평문 텍스트였음).
            var levelPanel = UIFactory.CreatePanel(t, "LevelPanel", new Color(0f, 0f, 0f, 0.4f));
            levelPanelRect = (RectTransform)levelPanel.transform;

            levelLabelText = UIFactory.CreateText(t, "LevelLabel", 18, new Color(1f, 0.85f, 0.55f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
            levelLabelText.text = "LEVEL";

            levelText = UIFactory.CreateText(t, "LevelValue", 56, new Color(1f, 0.95f, 0.75f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
            levelMultText = UIFactory.CreateText(t, "LevelMult", 20, new Color(1f, 0.85f, 0.55f), TextAlignmentOptions.TopLeft, FontStyles.Bold);

            // "다음 섬(스테이지)까지 얼마나 남았는지 알 수가 없다" 피드백 -- Island
            // 텍스트 바로 아래에 진행 바. 해/밤 바(주황~보라 계열)와 헷갈리지 않게
            // 초록 계열로 색을 다르게 둠.
            var islandProgressTrack = UIFactory.CreatePanel(t, "IslandProgressTrack", new Color(0f, 0f, 0f, 0.35f));
            islandProgressTrackRect = (RectTransform)islandProgressTrack.transform;

            islandProgressFill = UIFactory.CreatePanel(islandProgressTrack.transform, "IslandProgressFill", new Color(0.35f, 0.8f, 0.4f));
            var islandFillRect = (RectTransform)islandProgressFill.transform;
            islandFillRect.anchorMin = new Vector2(0f, 0f);
            islandFillRect.anchorMax = new Vector2(0f, 1f);
            islandFillRect.pivot = new Vector2(0f, 0.5f);
            islandFillRect.anchoredPosition = Vector2.zero;
            islandFillRect.sizeDelta = Vector2.zero;

            // 요청: "남은 거리 표시" -- 진행 바 아래 숫자로도 보여줌(레벨업 기준을
            // 눈에 보이는 값으로). brown은 카드 배경 없이 게임 월드 위에 바로
            // 뜨는 텍스트라 배경에 묻히기 쉬워서, 다른 HUD 텍스트와 같은 밝은
            // 크림색 + Bold로 바꿈(가독성 요청 반영).
            islandRemainingText = UIFactory.CreateText(t, "IslandRemaining", 18, new Color(1f, 0.95f, 0.75f), TextAlignmentOptions.TopLeft, FontStyles.Bold);

            // 요청: "거리 표시는 화면 중앙 하단에" + "dist: 뒤에 표시, 그 옆에
            // airtime:" -- 화면 하단 가로 중앙에 "DIST: ...  AIRTIME: ..."를 한
            // 줄로 표시. TextAlignmentOptions.Bottom이 상자 안에서 가로 중앙 +
            // 세로 하단 정렬해주므로, 상자 자체를 화면 하단 중앙에 두면 됨
            // (Update에서 Screen.width/height 기준으로 매 프레임 재배치).
            distanceText = UIFactory.CreateText(t, "Distance", 34, new Color(1f, 0.95f, 0.75f), TextAlignmentOptions.Bottom, FontStyles.Bold);
            distanceRect = (RectTransform)distanceText.transform;

            BuildDayClock(t);
            BuildPickupCountsPanel(t);
            BuildStreakPanel(t);
            BuildNestPanel(t);
            BuildFeverBadge(t);
            BuildIslandBanner(t);

            // 토스트 전용 중첩 Canvas — 텍스트 변경 시 메인 HUD 캔버스 리빌드에서 격리.
            var toastCanvasGO = new GameObject("ToastCanvas");
            toastCanvasGO.transform.SetParent(t, false);
            toastCanvasGO.AddComponent<Canvas>();
            var toastParent = toastCanvasGO.transform;
            BuildToastPool(toastParent);
            BuildPickupToastPool(toastParent);

            BuildDebugText(t);
            BuildPauseButton(t);
            BuildPauseOverlay(t);
        }

        // 우측 상단 픽업 개수 박스("골드/파랑/초록 몇 개 먹었는지 박스 안에" 요청) --
        // 원 아이콘(각 픽업과 같은 색) + 숫자를 가로로 3쌍 나열.
        private void BuildPickupCountsPanel(Transform parent)
        {
            var panel = UIFactory.CreatePanel(parent, "PickupCountsPanel", new Color(0f, 0f, 0f, 0.35f));
            pickupCountsPanelRect = (RectTransform)panel.transform;

            // 요청: "텍스트와 박스를 좀더 키워주고" -- 아이콘 20->28, 폰트 16->22.
            var goldSprite = ProceduralSprite.CreateCircle(28, new Color(1f, 0.82f, 0.25f));
            var blueSprite = ProceduralSprite.CreateCircle(28, new Color(0.25f, 0.65f, 1f));
            var greenSprite = ProceduralSprite.CreateCircle(28, new Color(0.3f, 0.9f, 0.45f));

            var goldIcon = UIFactory.CreateImage(panel.transform, "GoldIcon", goldSprite);
            UIFactory.SetTopLeft((RectTransform)goldIcon.transform, 12f, 16f, 28f, 28f);
            goldCountText = UIFactory.CreateText(panel.transform, "GoldCount", 22, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)goldCountText.transform, 44f, 14f, 44f, 32f);

            var blueIcon = UIFactory.CreateImage(panel.transform, "BlueIcon", blueSprite);
            UIFactory.SetTopLeft((RectTransform)blueIcon.transform, 102f, 16f, 28f, 28f);
            blueCountText = UIFactory.CreateText(panel.transform, "BlueCount", 22, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)blueCountText.transform, 134f, 14f, 44f, 32f);

            var greenIcon = UIFactory.CreateImage(panel.transform, "GreenIcon", greenSprite);
            UIFactory.SetTopLeft((RectTransform)greenIcon.transform, 192f, 16f, 28f, 28f);
            greenCountText = UIFactory.CreateText(panel.transform, "GreenCount", 22, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)greenCountText.transform, 224f, 14f, 44f, 32f);
        }

        private void BuildDayClock(Transform parent)
        {
            var track = UIFactory.CreatePanel(parent, "DayTrack", new Color(0f, 0f, 0f, 0.45f));
            dayTrackRect = (RectTransform)track.transform;

            dayTrackFill = UIFactory.CreatePanel(track.transform, "DayFill", new Color(1f, 0.6f, 0.15f));
            var fillRect = (RectTransform)dayTrackFill.transform;
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = Vector2.zero;

            var sunSprite = BuildSunSprite(32);
            var sun = UIFactory.CreateImage(parent, "SunIcon", sunSprite);
            sunIconRect = (RectTransform)sun.transform;
        }

        private void BuildStreakPanel(Transform parent)
        {
            var panel = UIFactory.CreatePanel(parent, "StreakPanel", new Color(0f, 0f, 0f, 0.35f));
            streakPanelRect = (RectTransform)panel.transform;

            streakLabel = UIFactory.CreateText(panel.transform, "StreakLabel", 18, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)streakLabel.transform, 10f, 4f, 190f, 24f);

            for (int i = 0; i < StreakDotCount; i++)
            {
                var dot = UIFactory.CreatePanel(panel.transform, $"Dot{i}", Color.white);
                streakDots[i] = dot;
                UIFactory.SetTopLeft((RectTransform)dot.transform, 10f + i * 34f, 28f, 26f, 26f);
            }
        }

        private void BuildNestPanel(Transform parent)
        {
            var panel = UIFactory.CreatePanel(parent, "NestPanel", new Color(0f, 0f, 0f, 0.65f));
            nestPanelRect = (RectTransform)panel.transform;
            nestPanelBg = panel;

            nestHeaderText = UIFactory.CreateText(panel.transform, "NestHeader", 26, new Color(1f, 0.95f, 0.3f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)nestHeaderText.transform, 16f, 4f, 428f, 36f);

            for (int i = 0; i < NestLinePoolSize; i++)
            {
                var line = UIFactory.CreateText(panel.transform, $"NestLine{i}", 24, new Color(0.9f, 0.95f, 1f));
                nestLines[i] = line;
                UIFactory.SetTopLeft((RectTransform)line.transform, 16f, 40f + i * 40f, 428f, 36f);
            }
        }

        private void BuildFeverBadge(Transform parent)
        {
            var panel = UIFactory.CreatePanel(parent, "FeverBadge", new Color(1f, 0.25f, 0.5f));
            feverRect = (RectTransform)panel.transform;

            feverText = UIFactory.CreateText(panel.transform, "FeverText", 22, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)feverText.transform);

            panel.gameObject.SetActive(false);
        }

        // Tiny Wings 스타일 Island 도착 배너 — 화면 하단 중앙에서 슬라이드 인
        private void BuildIslandBanner(Transform parent)
        {
            var panel = UIFactory.CreatePanel(parent, "IslandBanner", new Color(0.18f, 0.40f, 0.72f));
            islandBannerRect = (RectTransform)panel.transform;
            islandBannerBg   = panel;

            islandBannerText = UIFactory.CreateText(panel.transform, "IslandBannerText", 32,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)islandBannerText.transform);

            panel.gameObject.SetActive(false);
        }

        private void BuildToastPool(Transform parent)
        {
            for (int i = 0; i < ToastPoolSize; i++)
            {
                var text = UIFactory.CreateText(parent, $"Toast{i}", 26, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                toastPool[i] = text;
                // 폰트 아틀라스 프리워밍 — 첫 출력 시 스터터 방지
                text.text = "GREAT SLIDE x3! +999  FEVER TRIGGERED!";
                text.ForceMeshUpdate();
                var c = Color.white;
                c.a = 0f;
                text.color = c;
                text.text = "";
            }
        }

        private void BuildPickupToastPool(Transform parent)
        {
            for (int i = 0; i < PickupToastPoolSize; i++)
            {
                var text = UIFactory.CreateText(parent, $"PickupToast{i}", 16, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                pickupToastPool[i] = text;
                text.text = "CLOUD TOUCH! +99  SPEED!  +3  SPLASH!";
                text.ForceMeshUpdate();
                var c = Color.white;
                c.a = 0f;
                text.color = c;
                text.text = "";
            }
        }

        private void BuildDebugText(Transform parent)
        {
            var panel = UIFactory.CreatePanel(parent, "DebugPanel", new Color(0f, 0f, 0f, 0.45f));
            debugPanelRect = (RectTransform)panel.transform;

            var brightWhite = new Color(1f, 0.95f, 0.75f);
            dbgStateText = UIFactory.CreateText(parent, "DbgState", 16, brightWhite, TextAlignmentOptions.TopRight, FontStyles.Bold);
            dbgHeightText = UIFactory.CreateText(parent, "DbgHeight", 16, brightWhite, TextAlignmentOptions.TopRight, FontStyles.Bold);
        }

        private void Update()
        {
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var tst = toasts[i];
                tst.TimeLeft -= Time.deltaTime;
                if (tst.TimeLeft <= 0f) toasts.RemoveAt(i);
                else toasts[i] = tst;
            }

            for (int i = pickupToasts.Count - 1; i >= 0; i--)
            {
                var tst = pickupToasts[i];
                tst.TimeLeft -= Time.deltaTime;
                if (tst.TimeLeft <= 0f) pickupToasts.RemoveAt(i);
                else pickupToasts[i] = tst;
            }

            if (score == null) return;

            bool playing = gameManager.State == GameState.Playing;
            if (root.activeSelf != playing) root.SetActive(playing);
            if (!playing) return;

            scoreText.text = score.Score.ToString("N0");
            nicknameText.text = DisplayNickname();

            // DIST/AIRTIME은 showDebugHud 블록 안에서만 표시 (아래 참고)

            // "레벨 값" 요청 -- Score 박스와 짝을 이루는 LEVEL 박스. 그 아래
            // (섬 진행 바/남은 거리/픽업 개수 박스)는 전부 이 박스의 x/폭 기준으로
            // 세로로 줄줄이 이어짐 -- 박스 하나 커지면 전부 다시 계산해야 하는
            // 이 화면의 고질적인 패턴(이전 HUD 작업들과 동일).
            // 우측 상단: 모서리 여백 3배 (우측 20→60, 상단 8→24)
            const float levelPanelW = 180f, levelPanelH = 150f;
            const float cornerR = 60f, cornerT2 = 24f;
            float levelX = Screen.width - levelPanelW - cornerR;
            UIFactory.SetTopLeft(levelPanelRect, levelX, cornerT2, levelPanelW, levelPanelH);
            UIFactory.SetTopLeft((RectTransform)levelLabelText.transform, levelX + 16f, cornerT2 + 8f, 140f, 24f);
            // PlayerLevel.Level = 누적 이동 거리 기반 계정 레벨(런 종료 후 저장됨).
            // gameManager.Island는 Multiplier 서브텍스트와 진행 바에서 계속 사용.
            levelText.text = playerLevel != null ? playerLevel.Level.ToString() : gameManager.Island.ToString();
            UIFactory.SetTopLeft((RectTransform)levelText.transform, levelX + 16f, cornerT2 + 36f, 140f, 68f);
            levelMultText.text = $"{gameManager.Multiplier}x";
            UIFactory.SetTopLeft((RectTransform)levelMultText.transform, levelX + 16f, cornerT2 + 106f, 140f, 26f);

            const float islandTrackH = 10f;
            UIFactory.SetTopLeft(islandProgressTrackRect, levelX, cornerT2 + 160f, levelPanelW, islandTrackH);
            ((RectTransform)islandProgressFill.transform).sizeDelta =
                new Vector2(levelPanelW * Mathf.Clamp01(gameManager.IslandProgress), 0f);

            islandRemainingText.text = $"{Mathf.Max(0f, gameManager.IslandRemainingDistance):0}m to Island {gameManager.Island + 1}";
            UIFactory.SetTopLeft((RectTransform)islandRemainingText.transform, levelX, cornerT2 + 176f, levelPanelW, 24f);

            // 요청: "골드/파랑/초록 몇 개 먹었는지 박스 안에" -- LEVEL 박스와
            // 오른쪽 끝을 맞춰서 정렬.
            const float pickupPanelW = 280f, pickupPanelH = 60f;
            UIFactory.SetTopLeft(pickupCountsPanelRect, levelX + levelPanelW - pickupPanelW, cornerT2 + 208f, pickupPanelW, pickupPanelH);
            goldCountText.text = goldPickupCount.ToString("N0");
            blueCountText.text = bluePickupCount.ToString("N0");
            greenCountText.text = greenPickupCount.ToString("N0");

            // 일시정지 버튼: 픽업 카운트 박스 바로 아래, 우측 정렬
            const float pauseBtnW = 88f, pauseBtnH = 64f;
            UIFactory.SetTopLeft(pauseButtonRect, levelX + levelPanelW - pauseBtnW, cornerT2 + 276f, pauseBtnW, pauseBtnH);

            // 일시정지 오버레이 on/off
            if (pauseOverlay.activeSelf != isPaused) pauseOverlay.SetActive(isPaused);
            if (isPaused) UpdatePauseOverlay();

            if (dayCycle != null) UpdateDayClock();
            UpdateStreakPanel();

            bool feverActive = fever.IsActive;
            if (feverRect.gameObject.activeSelf != feverActive) feverRect.gameObject.SetActive(feverActive);
            if (feverActive) UpdateFeverBadge();

            if (nest != null) UpdateNestPanel();
            else nestPanelBg.gameObject.SetActive(false);

            UpdateToasts();
            UpdatePickupToasts();
            UpdateIslandBanner();

            // 디버그 요소: showDebugHud=false(기본)이면 숨김 -- Tiny Wings처럼
            // 게임플레이 중 화면을 깔끔하게 유지
            distanceRect.gameObject.SetActive(showDebugHud);
            debugPanelRect.gameObject.SetActive(showDebugHud);

            if (showDebugHud)
            {
                bool showHeight = cam != null;
                UIFactory.SetTopLeft(debugPanelRect, Screen.width - 260, Screen.height - (showHeight ? 66 : 44), 248, showHeight ? 60 : 38);

                string state = bird.OnGround ? "Grounded" : bird.Airborne ? "Airborne" : "Falling";
                dbgStateText.text = $"{state}  spd {bird.Speed:0}{(bird.IsDiving ? "  DIVE" : "")}";
                UIFactory.SetTopLeft((RectTransform)dbgStateText.transform, Screen.width - 250, Screen.height - 58, 230, 24);

                if (showHeight)
                {
                    dbgHeightText.gameObject.SetActive(true);
                    dbgHeightText.text = $"height {bird.HeightAboveGround:0}  zoom {cam.orthographicSize:0}";
                    UIFactory.SetTopLeft((RectTransform)dbgHeightText.transform, Screen.width - 250, Screen.height - 34, 230, 24);
                }
                else dbgHeightText.gameObject.SetActive(false);

                distanceText.text = $"DIST: {gameManager.ScrollX:0.00}M   AIRTIME: {bird.TotalAirborneTime:0.00}S";
                const float distanceW2 = 620f, distanceH2 = 50f;
                UIFactory.SetTopLeft(distanceRect, (Screen.width - distanceW2) * 0.5f, Screen.height - distanceH2 - 16f, distanceW2, distanceH2);
            }
        }

        // Tiny Wings 스타일 Island 도착 배너: 페이드 인 → 유지 → 페이드 아웃
        private void UpdateIslandBanner()
        {
            if (islandBannerTimeLeft <= 0f) return;

            islandBannerTimeLeft -= Time.deltaTime;
            if (islandBannerTimeLeft <= 0f)
            {
                islandBannerBg.gameObject.SetActive(false);
                return;
            }

            float elapsed  = IslandBannerDuration - islandBannerTimeLeft;
            float fadeIn   = Mathf.Clamp01(elapsed / 0.3f);
            float fadeOut  = Mathf.Clamp01(islandBannerTimeLeft / 0.5f);
            float alpha    = Mathf.Min(fadeIn, fadeOut);

            islandBannerBg.color   = new Color(0.18f, 0.40f, 0.72f, alpha * 0.92f);
            islandBannerText.color = new Color(1f, 1f, 1f, alpha);

            // 하단 중앙에서 슬라이드 인 (스크린샷 참고: 하단 1/4 지점)
            float slideOffset = (1f - fadeIn) * 30f;
            const float bannerW = 340f, bannerH = 68f;
            float bannerY = Screen.height * 0.78f + slideOffset;
            UIFactory.SetTopLeftCentered(islandBannerRect,
                Screen.width * 0.5f - bannerW * 0.5f, bannerY, bannerW, bannerH);
        }

        private void UpdateDayClock()
        {
            // 요청: "텍스트와 박스를 좀더 키워주고" -- 스코어 패널이 닉네임
            // 줄 추가로 (12, 8, 340, 150)까지 커져서, 그 오른쪽 여백/trackY도
            // 다시 맞춤(패널 세로 중앙 8+150/2=83, trackH=18 -> trackY=74).
            // 바 자체도 135x14 -> 160x18, 태양 32 -> 38로 같이 키움.
            // trackY: 스코어 패널(y=24, h=150) 세로 중앙 기준
            const float trackX = 396f, trackY = 90f, trackW = 160f, trackH = 18f;
            UIFactory.SetTopLeft(dayTrackRect, trackX, trackY, trackW, trackH);

            float t = dayCycle.DayTime;
            ((RectTransform)dayTrackFill.transform).sizeDelta = new Vector2(trackW * t, 0f);
            dayTrackFill.color = Color.Lerp(new Color(1f, 0.6f, 0.15f), new Color(0.55f, 0.3f, 0.85f), t);

            const float sunSize = 38f;
            float sunX = trackX + trackW * t - sunSize * 0.5f;
            float sunY = trackY + trackH * 0.5f - sunSize * 0.5f;
            UIFactory.SetTopLeft(sunIconRect, sunX, sunY, sunSize, sunSize);
        }

        private void UpdateStreakPanel()
        {
            // 좌측 하단: 모서리 여백 3배 (좌 16→48, 하단 14→42)
            const float panelW = 210f, panelH = 56f;
            UIFactory.SetTopLeft(streakPanelRect, 48f, Screen.height - panelH - 42f, panelW, panelH);

            streakLabel.text = $"STREAK {slideJudge.SlideStreak}/3";

            for (int i = 0; i < StreakDotCount; i++)
            {
                bool lit = slideJudge.SlideStreak > i || fever.IsActive;
                streakDots[i].color = lit ? new Color(1f, 0.85f, 0.25f) : new Color(1f, 1f, 1f, 0.25f);
            }
        }

        private void UpdateNestPanel()
        {
            var missions = nest.ActiveMissions;
            if (missions.Length == 0)
            {
                nestPanelBg.gameObject.SetActive(false);
                return;
            }

            nestPanelBg.gameObject.SetActive(true);
            const float panelW = 460f;
            float panelH = 44f + missions.Length * 40f;
            // 고정 화면 좌표 — 다른 UI 요소 위치와 무관하게 독립적으로 지정
            const float nestFixedX = 36f, nestFixedY = 192f;
            UIFactory.SetTopLeft(nestPanelRect, nestFixedX, nestFixedY, panelW, panelH);

            nestHeaderText.text = string.Format(Localization.Get("hud.nestHeader"), nest.Bonus);

            for (int i = 0; i < NestLinePoolSize; i++)
            {
                if (i >= missions.Length) { nestLines[i].gameObject.SetActive(false); continue; }

                nestLines[i].gameObject.SetActive(true);
                var mission = missions[i];
                float progress = nest.GetProgress(mission);
                bool done = progress >= mission.Target;
                nestLines[i].color = done ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 1f, 1f, 0.85f);
                string mark = done ? "O" : $"{Mathf.Min(progress, mission.Target):0}/{mission.Target}";
                nestLines[i].text = $"{mission.Description} ({mark})";
            }
        }

        private void UpdateFeverBadge()
        {
            UIFactory.SetTopLeftCentered(feverRect, Screen.width * 0.5f - 130f, 16f, 260f, 44f);
            float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.06f;
            feverRect.localScale = new Vector3(pulse, pulse, 1f);
            feverText.text = $"FEVER x{fever.Multiplier:0}  {fever.TimeRemaining:0.0}s";
        }

        private void UpdateToasts()
        {
            float y = Screen.height * 0.32f;
            for (int i = 0; i < ToastPoolSize; i++)
            {
                if (i >= toasts.Count)
                {
                    var hide = toastPool[i].color;
                    if (hide.a > 0f) { hide.a = 0f; toastPool[i].color = hide; }
                    continue;
                }

                var tst = toasts[i];
                float alpha = Mathf.Clamp01(tst.TimeLeft / (tst.Duration * 0.4f));
                float rise = (1f - tst.TimeLeft / tst.Duration) * 30f;
                var c = tst.Color;
                c.a = alpha;
                toastPool[i].color = c;
                if (toastPool[i].text != tst.Text) toastPool[i].text = tst.Text;
                UIFactory.SetTopLeftCentered((RectTransform)toastPool[i].transform, Screen.width * 0.5f - 260f, y - rise, 520f, 40f);
                y += 34f;
            }
        }

        private void UpdatePickupToasts()
        {
            if (cam == null)
            {
                for (int i = 0; i < PickupToastPoolSize; i++)
                {
                    var hide = pickupToastPool[i].color;
                    if (hide.a > 0f) { hide.a = 0f; pickupToastPool[i].color = hide; }
                }
                return;
            }

            for (int i = 0; i < PickupToastPoolSize; i++)
            {
                if (i >= pickupToasts.Count)
                {
                    var hide = pickupToastPool[i].color;
                    if (hide.a > 0f) { hide.a = 0f; pickupToastPool[i].color = hide; }
                    continue;
                }

                var tst = pickupToasts[i];
                Vector3 screenPos = cam.WorldToScreenPoint(tst.WorldPos);
                if (screenPos.z < 0f)
                {
                    var hide = pickupToastPool[i].color;
                    if (hide.a > 0f) { hide.a = 0f; pickupToastPool[i].color = hide; }
                    continue;
                }

                float alpha = Mathf.Clamp01(tst.TimeLeft / (tst.Duration * 0.5f));
                float rise = (1f - tst.TimeLeft / tst.Duration) * 24f;
                var c = tst.Color;
                c.a = alpha;
                pickupToastPool[i].color = c;
                if (pickupToastPool[i].text != tst.Text) pickupToastPool[i].text = tst.Text;

                float guiY = Screen.height - screenPos.y;
                UIFactory.SetTopLeftCentered((RectTransform)pickupToastPool[i].transform, screenPos.x - 80f, guiY - rise - 20f, 160f, 26f);
            }
        }

        // 낮 시계 진행에 따라 움직이는 귀여운 태양 아이콘 — BirdVisual 병아리와
        // 같은 프로시저럴 픽셀 드로잉 방식으로 Sprite에 한 번 구워 사용
        // (매 OnGUI 호출마다 GUI.DrawTexture에 넘기던 방식 대신).
        private Sprite BuildSunSprite(int size)
        {
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

            float cx = size * 0.5f, cy = size * 0.5f;
            float bodyR = size * 0.30f;
            var core = new Color(1f, 0.82f, 0.25f);
            var rayColor = new Color(1f, 0.62f, 0.15f);
            var faceColor = new Color(0.35f, 0.22f, 0.05f);

            const int rayCount = 8;
            for (int r = 0; r < rayCount; r++)
            {
                float angle = r * Mathf.PI * 2f / rayCount + Mathf.PI / 8f;
                float dirX = Mathf.Cos(angle), dirY = Mathf.Sin(angle);
                for (int k = 0; k < 3; k++)
                {
                    float dist = bodyR * 0.95f + k * size * 0.085f;
                    float px = cx + dirX * dist;
                    float py = cy + dirY * dist;
                    float rr = size * (0.05f - k * 0.009f);
                    FillDot(pixels, size, px, py, rr, rayColor);
                }
            }

            FillDot(pixels, size, cx, cy, bodyR, core);
            FillDot(pixels, size, cx - bodyR * 0.4f, cy - bodyR * 0.1f, size * 0.035f, faceColor);
            FillDot(pixels, size, cx + bodyR * 0.4f, cy - bodyR * 0.1f, size * 0.035f, faceColor);
            for (int i = -2; i <= 2; i++)
            {
                float sx = cx + i * size * 0.035f;
                float sy = cy + bodyR * 0.25f + (2 - Mathf.Abs(i)) * size * 0.02f;
                FillDot(pixels, size, sx, sy, size * 0.025f, faceColor);
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        // ──────────────────────────────────────────────────────────────
        // 일시정지 UI 빌드
        // ──────────────────────────────────────────────────────────────

        private void BuildPauseButton(Transform parent)
        {
            var bg = UIFactory.CreatePanel(parent, "PauseButton", new Color(0f, 0f, 0f, 0.45f));
            pauseButtonRect = (RectTransform)bg.transform;

            var text = UIFactory.CreateText(bg.transform, "PauseIcon", 36,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            text.text = "II";
            UIFactory.StretchFull((RectTransform)text.transform);

            AddButtonHandler(bg.gameObject, TogglePause);
        }

        private void BuildPauseOverlay(Transform parent)
        {
            var overlay = UIFactory.CreatePanel(parent, "PauseOverlay", new Color(0f, 0f, 0f, 0.75f));
            pauseOverlay = overlay.gameObject;
            pauseOverlayRect = (RectTransform)overlay.transform;

            // 카드 패널 (STATS/MISSIONS 공통 컨테이너)
            const float cardW = 920f, cardH = 800f;
            var card = UIFactory.CreatePanel(overlay.transform, "PauseCard", new Color(0.62f, 0.82f, 0.78f, 0.97f));
            pauseCardRect = (RectTransform)card.transform;

            // STATS 뷰
            BuildStatsPanel(card.transform, cardW, cardH);

            // MISSIONS 뷰
            BuildMissionsPanel(card.transform, cardW, cardH);

            // 하단 토글 버튼 (STATS ↔ MISSIONS)
            var toggleBtn = UIFactory.CreatePanel(card.transform, "ToggleBtn", new Color(0.72f, 0.42f, 0.22f));
            UIFactory.SetTopLeft((RectTransform)toggleBtn.transform, (cardW - 480f) * 0.5f, cardH - 108f, 480f, 88f);
            pauseToggleBtnText = UIFactory.CreateText(toggleBtn.transform, "ToggleLbl", 40,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            pauseToggleBtnText.text = "MISSIONS";
            UIFactory.StretchFull((RectTransform)pauseToggleBtnText.transform);
            AddButtonHandler(toggleBtn.gameObject, ToggleStatsView);

            // 오른쪽 원형 액션 버튼 (오버레이 직접 자식)
            pauseResumeBtn  = BuildCircleButton(overlay.transform, "ResumeBtn",  "▶", new Color(0.72f, 0.42f, 0.22f), ResumeGame);
            pauseRestartBtn = BuildCircleButton(overlay.transform, "RestartBtn", "↺", new Color(0.72f, 0.42f, 0.22f), RestartGame);
            pauseHomeBtn    = BuildCircleButton(overlay.transform, "HomeBtn",    "⌂", new Color(0.72f, 0.42f, 0.22f), GoHome);

            overlay.gameObject.SetActive(false);
        }

        private void BuildStatsPanel(Transform parent, float cardW, float cardH)
        {
            var panel = UIFactory.CreatePanel(parent, "StatsPanel", Color.clear);
            pauseStatsPanel = panel.gameObject;
            var rt = (RectTransform)panel.transform;
            UIFactory.SetTopLeft(rt, 0f, 0f, cardW, cardH - 120f);

            // 통계 항목: Label + Value
            string[] labels = { "SCORE", "GREAT SLIDES", "COINS", "DISTANCE", "ISLAND", "BLUE COINS", "GREEN ORBS" };
            for (int i = 0; i < labels.Length; i++)
            {
                float rowY = 32f + i * 96f;
                bool even = i % 2 == 0;
                var rowBg = UIFactory.CreatePanel(panel.transform, $"StatRow{i}",
                    even ? new Color(0f, 0f, 0f, 0.08f) : Color.clear);
                UIFactory.SetTopLeft((RectTransform)rowBg.transform, 0f, rowY, cardW, 92f);

                var lbl = UIFactory.CreateText(rowBg.transform, "Lbl", 34,
                    new Color(0.25f, 0.35f, 0.35f), TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                UIFactory.SetTopLeft((RectTransform)lbl.transform, 48f, 0f, cardW * 0.6f, 92f);
                lbl.text = labels[i];

                var val = UIFactory.CreateText(rowBg.transform, "Val", 40,
                    new Color(0.2f, 0.28f, 0.28f), TextAlignmentOptions.MidlineRight, FontStyles.Bold);
                UIFactory.SetTopLeft((RectTransform)val.transform, 0f, 0f, cardW - 48f, 92f);
                statValueTexts[i] = val;
            }
        }

        private void BuildMissionsPanel(Transform parent, float cardW, float cardH)
        {
            var panel = UIFactory.CreatePanel(parent, "MissionsPanel", Color.clear);
            pauseMissionsPanel = panel.gameObject;
            var rt = (RectTransform)panel.transform;
            UIFactory.SetTopLeft(rt, 0f, 0f, cardW, cardH - 120f);

            pauseHeaderText = UIFactory.CreateText(panel.transform, "MissionHeader", 44,
                new Color(0.2f, 0.3f, 0.3f), TextAlignmentOptions.Center, FontStyles.Bold);
            pauseHeaderText.text = "DAILY MISSIONS";
            UIFactory.SetTopLeft((RectTransform)pauseHeaderText.transform, 0f, 20f, cardW, 72f);

            for (int i = 0; i < 3; i++)
                BuildMissionRow(panel.transform, i, cardW);

            panel.gameObject.SetActive(false);
        }

        private void BuildMissionRow(Transform parent, int index, float cardW)
        {
            float rowY = 104f + index * 172f;
            const float rowH = 160f;

            var row = UIFactory.CreatePanel(parent, $"MissionRow{index}",
                index % 2 == 0 ? new Color(0f, 0f, 0f, 0.06f) : Color.clear);
            missionRowRects[index] = (RectTransform)row.transform;
            UIFactory.SetTopLeft(missionRowRects[index], 0f, rowY, cardW, rowH);

            // 순번 원
            var numBg = UIFactory.CreatePanel(row.transform, "NumBg", new Color(0.3f, 0.5f, 0.5f));
            UIFactory.SetTopLeft((RectTransform)numBg.transform, 28f, 36f, 60f, 60f);
            var numText = UIFactory.CreateText(numBg.transform, "Num", 30,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            numText.text = (index + 1).ToString();
            UIFactory.StretchFull((RectTransform)numText.transform);

            // 미션 설명
            missionTexts[index] = UIFactory.CreateText(row.transform, "MText", 30,
                new Color(0.2f, 0.3f, 0.3f), TextAlignmentOptions.TopLeft);
            UIFactory.SetTopLeft((RectTransform)missionTexts[index].transform, 108f, 16f, 500f, 44f);

            // 진행 바
            var trackBg = UIFactory.CreatePanel(row.transform, "PTrack", new Color(0f, 0f, 0f, 0.2f));
            UIFactory.SetTopLeft((RectTransform)trackBg.transform, 108f, 72f, 480f, 20f);
            var fill = UIFactory.CreatePanel(trackBg.transform, "PFill", new Color(0.3f, 0.72f, 0.4f));
            missionProgressFills[index] = fill;
            var fillR = (RectTransform)fill.transform;
            fillR.anchorMin = new Vector2(0f, 0f);
            fillR.anchorMax = new Vector2(0f, 1f);
            fillR.pivot     = new Vector2(0f, 0.5f);
            fillR.anchoredPosition = Vector2.zero;
            fillR.sizeDelta = Vector2.zero;

            // 진행 수치
            missionProgressTexts[index] = UIFactory.CreateText(row.transform, "PText", 24,
                new Color(0.35f, 0.45f, 0.45f), TextAlignmentOptions.TopLeft);
            UIFactory.SetTopLeft((RectTransform)missionProgressTexts[index].transform, 108f, 100f, 480f, 36f);

            // 코인 보상 배지
            var badge = UIFactory.CreatePanel(row.transform, "Badge", new Color(0.82f, 0.62f, 0.08f));
            UIFactory.SetTopLeft((RectTransform)badge.transform, 612f, 28f, 116f, 56f);
            var bText = UIFactory.CreateText(badge.transform, "BText", 26,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            bText.text = "+100";
            UIFactory.StretchFull((RectTransform)bText.transform);

            // 완료 체크마크
            var check = UIFactory.CreatePanel(row.transform, "Check", new Color(0.2f, 0.72f, 0.32f));
            missionCheckmarks[index] = check;
            UIFactory.SetTopLeft((RectTransform)check.transform, 744f, 28f, 56f, 56f);
            var cText = UIFactory.CreateText(check.transform, "CText", 32,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            cText.text = "✓";
            UIFactory.StretchFull((RectTransform)cText.transform);
            check.gameObject.SetActive(false);
        }

        private RectTransform BuildCircleButton(Transform parent, string name, string icon, Color color, System.Action onClick)
        {
            var bg = UIFactory.CreatePanel(parent, name, color);
            var rect = (RectTransform)bg.transform;
            var lbl = UIFactory.CreateText(bg.transform, name + "Lbl", 64,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            lbl.font = UIFontProvider.GetSymbol();
            lbl.text = icon;
            UIFactory.StretchFull((RectTransform)lbl.transform);
            AddButtonHandler(bg.gameObject, onClick);
            return rect;
        }

        // UGUI 버튼 핸들러 등록 — Canvas 루트에 EventSystem이 이미 있음.
        // CreatePanel은 기본적으로 raycastTarget=false로 만들어서,
        // 버튼으로 쓸 Image는 여기서 반드시 true로 켜야 클릭이 감지됨.
        private static void AddButtonHandler(GameObject go, System.Action onClick)
        {
            var img = go.GetComponent<UnityEngine.UI.Image>();
            if (img != null) img.raycastTarget = true;
            var btn = go.GetComponent<UnityEngine.UI.Button>() ?? go.AddComponent<UnityEngine.UI.Button>();
            if (img != null && btn.targetGraphic == null) btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick());
        }

        // ──────────────────────────────────────────────────────────────
        // 일시정지 상태 제어
        // ──────────────────────────────────────────────────────────────

        private void HandleRunEnd()
        {
            if (isPaused) { isPaused = false; Time.timeScale = 1f; }
        }

        private void TogglePause()
        {
            if (isPaused) ResumeGame();
            else          { isPaused = true; Time.timeScale = 0f; }
        }

        private void ResumeGame()
        {
            isPaused = false;
            Time.timeScale = 1f;
        }

        private void RestartGame()
        {
            isPaused = false;
            Time.timeScale = 1f;
            pauseShowingStats = true;
            gameManager.BeginRun();
        }

        private void GoHome()
        {
            isPaused = false;
            Time.timeScale = 1f;
            pauseShowingStats = true;
            gameManager.ReturnToStart();
        }

        // STATS ↔ MISSIONS 토글
        private void ToggleStatsView()
        {
            pauseShowingStats = !pauseShowingStats;
            pauseStatsPanel.SetActive(pauseShowingStats);
            pauseMissionsPanel.SetActive(!pauseShowingStats);
            pauseToggleBtnText.text = pauseShowingStats ? "MISSIONS" : "STATS";
        }

        // ──────────────────────────────────────────────────────────────
        // 일시정지 오버레이 매 프레임 갱신
        // ──────────────────────────────────────────────────────────────

        private void UpdatePauseOverlay()
        {
            UIFactory.SetTopLeft(pauseOverlayRect, 0f, 0f, Screen.width, Screen.height);

            const float cardW = 920f, cardH = 800f;
            const float btnSize = 160f, btnGap = 36f;
            float totalW = cardW + 24f + btnSize;
            float startX = (Screen.width - totalW) * 0.5f;
            float startY = (Screen.height - cardH) * 0.5f;

            UIFactory.SetTopLeft(pauseCardRect, startX, startY, cardW, cardH);

            // 원형 버튼 세로 중앙 정렬
            float totalBtnH = btnSize * 3f + btnGap * 2f;
            float btnX = startX + cardW + 24f;
            float btnY = startY + (cardH - totalBtnH) * 0.5f;
            UIFactory.SetTopLeft(pauseResumeBtn,  btnX, btnY,                          btnSize, btnSize);
            UIFactory.SetTopLeft(pauseRestartBtn, btnX, btnY + btnSize + btnGap,        btnSize, btnSize);
            UIFactory.SetTopLeft(pauseHomeBtn,    btnX, btnY + (btnSize + btnGap) * 2f, btnSize, btnSize);

            if (pauseShowingStats)  UpdateStatValues();
            else                    UpdateMissionRows();
        }

        private void UpdateStatValues()
        {
            if (statValueTexts[0] == null) return;
            statValueTexts[0].text = score.Score.ToString("N0");
            statValueTexts[1].text = greatSlideCount.ToString();
            statValueTexts[2].text = goldPickupCount.ToString();
            statValueTexts[3].text = $"{gameManager.ScrollX / 1000f:0.0}km";
            statValueTexts[4].text = gameManager.Island.ToString();
            statValueTexts[5].text = bluePickupCount.ToString();
            statValueTexts[6].text = greenPickupCount.ToString();
        }

        private void UpdateMissionRows()
        {
            bool hasMissions = nest != null && nest.ActiveMissions != null && nest.ActiveMissions.Length > 0;
            string[] placeholder = { "섬 5개 건너기", "코인 100개 수집", "하늘 비행 3회 달성" };

            for (int i = 0; i < 3; i++)
            {
                if (hasMissions && i < nest.ActiveMissions.Length)
                {
                    var m = nest.ActiveMissions[i];
                    float progress = nest.GetProgress(m);
                    bool done = progress >= m.Target;
                    missionTexts[i].text = m.Description;
                    float fillW = 240f * Mathf.Clamp01(progress / Mathf.Max(1f, m.Target));
                    ((RectTransform)missionProgressFills[i].transform).sizeDelta = new Vector2(fillW, 0f);
                    missionProgressTexts[i].text = done ? "완료!" : $"{Mathf.Min(progress, m.Target):0} / {m.Target:0}";
                    missionCheckmarks[i].gameObject.SetActive(done);
                }
                else
                {
                    missionTexts[i].text = i < placeholder.Length ? placeholder[i] : $"미션 {i + 1}";
                    ((RectTransform)missionProgressFills[i].transform).sizeDelta = Vector2.zero;
                    missionProgressTexts[i].text = "- / -";
                    missionCheckmarks[i].gameObject.SetActive(false);
                }
            }
        }

        private static void FillDot(Color[] pixels, int size, float cx, float cy, float r, Color color)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r * r)
                        pixels[y * size + x] = color;
                }
            }
        }
    }
}
