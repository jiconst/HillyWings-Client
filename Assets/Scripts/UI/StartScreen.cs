using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HillyWings
{
    // 시작 화면. GameState.Start일 때만 보임.
    //
    // 메인 메뉴(타이틀 + 카드 안에 PLAY/설정/기록/게임 방법 4개 버튼, 참고
    // 스크린샷 레이아웃) + 3개 하위 화면(설정/게임 방법/기록)으로 구성.
    // PLAY는 화면 전환 없이 바로 GameManager.BeginRun() 호출 — 예전처럼
    // "탭하면 시작"하는 별도 게임플레이 화면이 없어짐.
    //
    // 예전에 게임플레이 화면에 있던 코인/새 선택+알구매/오늘의 미션은 전부
    // "기록"(Stats) 화면의 탭 3개(기록/새 선택/일일미션)로 재배치됨.
    //
    // 계정(로그인/회원가입)은 설정 화면 안의 하위 흐름:
    //   환경설정(Preferences) → [로그인/회원가입 선택] → [아이디+비번] →
    //   (회원가입이면) [닉네임 확인/수정] → 메인 메뉴로 복귀
    // 로그인이면 아이디+비번 제출 성공 즉시 메인 메뉴로 복귀.
    public class StartScreen : MonoBehaviour
    {
        private const int MaxDailyMissionLines = 5;
        // 닉네임 표시 줄(신규) 1개 추가 여유분 -- 원래 12(점수 최대 10줄 + 총
        // 슬라이드 + 총 비행일 수)로 꽉 차 있었음.
        private const int MaxLeaderboardLines = 13;
        // Tiny Wings 방식 슬라이드 튜토리얼 페이지 수
        private const int HowToPlayPageCount = 4;

        private enum Panel { MainMenu, TodayMissions, StandardInfo, Settings, HowToPlay, Stats }
        private enum StatsTab { Leaderboard, Birds, Missions }
        private enum SettingsView { Preferences, AuthChoice, Credentials, SignupNickname }

        private CoinWallet wallet;
        private DailyMissions dailyMissions;
        private NestMultiplier nestMultiplier;
        private BirdCollection collection;
        private Leaderboard leaderboard;
        private AudioManager audio;
        private PlayerProfile profile;
        private AuthService auth;
        private RankingService ranking;
        private PlayerLevel playerLevel;

        // 로그인 유저의 서버 기록. null = 아직 미조회(또는 비로그인).
        // [] = 조회 완료했지만 기록 없음. 조회 중 중복 요청 방지 플래그도 함께.
        private int[] serverScores;
        private bool serverScoresFetchInFlight;

        private Panel currentPanel = Panel.MainMenu;
        private StatsTab currentStatsTab = StatsTab.Leaderboard;
        private SettingsView currentSettingsView = SettingsView.Preferences;
        private bool isSignupFlow;
        // 서버 응답 오는 동안 중복 제출 방지 -- 실제로 로그에서 관찰된 문제:
        // 422(비밀번호가 너무 짧음 등) 에러 메시지가 예전엔 제대로 안 보여서
        // 사용자가 짧은 시간에 엔터를 여러 번 눌러 같은 요청이 반복 전송됨.
        // 에러 메시지 자체는 ApiClient.cs에서 고쳤지만, 응답 오기 전 중복
        // 제출을 막는 게 근본적으로 더 안전함.
        private bool authSubmitInFlight;

        private string hatchMessage;
        private float hatchMessageTimeLeft;

        private GameObject root;
        private GameObject mainMenuGroup;
        private GameObject todayMissionsGroup;
        private GameObject standardInfoGroup;
        private GameObject settingsGroup;
        private GameObject howToPlayGroup;
        private GameObject statsGroup;

        // 메인 메뉴
        private RectTransform titleRect;
        private RectTransform titleBannerRect;
        private TextMeshProUGUI bestText;
        private RectTransform mainMenuCoinPanelRect;
        private TextMeshProUGUI mainMenuCoinText;
        private Button mainMenuNicknameButton;
        private TextMeshProUGUI mainMenuNicknameText;
        // TODAY/STANDARD 두 플레이 버튼 (Tiny Wings 방식)
        private Button playTodayButton, playButton, settingsButton, statsButton, howToPlayButton;
        private TextMeshProUGUI playTodayButtonText, playButtonText, settingsButtonText, statsButtonText, howToPlayButtonText;

        // 일반 플레이 정보 패널 (Nest Multiplier + 목표 3개)
        private RectTransform standardInfoBannerRect;
        private RectTransform standardInfoCardRect;
        private TextMeshProUGUI standardInfoMultiplierLabelText;
        private TextMeshProUGUI standardInfoMultiplierValueText;
        private TextMeshProUGUI standardInfoNestHeaderText;
        private RectTransform[] standardInfoGoalRects;
        private Image[] standardInfoGoalStatusImages;
        private TextMeshProUGUI[] standardInfoGoalStatusTexts;
        private TextMeshProUGUI[] standardInfoGoalTexts;
        private TextMeshProUGUI standardInfoFooterText;
        private Button standardInfoPlayButton;
        private TextMeshProUGUI standardInfoPlayButtonText;
        private Button standardInfoBackButton;
        private TextMeshProUGUI standardInfoBackButtonText;
        private RectTransform standardInfoCoinPanelRect;
        private TextMeshProUGUI standardInfoCoinText;

        // 오늘의 미션 패널
        private RectTransform todayMissionsBannerRect;
        private TextMeshProUGUI todayMissionsBannerText;
        private RectTransform todayMissionsCoinPanelRect;
        private TextMeshProUGUI todayMissionsCoinText;
        private RectTransform[] todayMissionRowRects;
        private TextMeshProUGUI[] todayMissionRowTexts;
        private Image[] todayMissionStatusImages;
        private TextMeshProUGUI[] todayMissionStatusTexts;
        private RectTransform[] todayMissionRewardRects;
        private Button todayMissionsPlayButton;
        private TextMeshProUGUI todayMissionsPlayButtonText;
        private Button todayMissionsBackButton;
        private TextMeshProUGUI todayMissionsBackButtonText;

        // 설정 - 환경설정
        private GameObject settingsPreferencesGroup;
        private TextMeshProUGUI musicLabelText, sfxLabelText;
        private Slider musicSlider, sfxSlider;
        private Button languageToggleButton;
        private TextMeshProUGUI languageToggleText;
        private TextMeshProUGUI accountStatusText;
        private Button logoutButton;
        private TextMeshProUGUI logoutButtonText;
        private Button authEntryButton;
        private TextMeshProUGUI authEntryButtonText;
        // 설정 화면 스크롤 전환
        private WaterWavePanel[] waterWavePanels;
        private Button settingsUpButton;
        private TextMeshProUGUI settingsUpButtonText;
        private Coroutine scrollCoroutine;

        // 설정 - 로그인/회원가입 선택
        private GameObject settingsAuthChoiceGroup;
        private Button authChoiceLoginButton, authChoiceSignupButton, authChoiceBackButton;
        private TextMeshProUGUI authChoiceLoginButtonText, authChoiceSignupButtonText, authChoiceBackButtonText;

        // 설정 - 아이디/비밀번호 (로그인/회원가입 공용)
        private GameObject settingsCredentialsGroup;
        private TextMeshProUGUI authLoginIdLabelText, authPasswordLabelText;
        private TMP_InputField authLoginIdField, authPasswordField;
        private TextMeshProUGUI authErrorText;
        private Button authSubmitButton;
        private TextMeshProUGUI authSubmitButtonText;
        private Button authCredentialsBackButton;
        private TextMeshProUGUI authCredentialsBackButtonText;

        // 설정 - 회원가입 닉네임 확인
        private GameObject settingsSignupNicknameGroup;
        private TextMeshProUGUI signupNicknameTitleText;
        private TMP_InputField signupNicknameField;
        private Button signupNicknameRerollButton;
        private TextMeshProUGUI signupNicknameRerollButtonText;
        private Button signupNicknameDoneButton;
        private TextMeshProUGUI signupNicknameDoneButtonText;

        // 게임 방법 (슬라이드 방식, Tiny Wings 스타일)
        private int howToPlayPage;
        private TextMeshProUGUI howToPlayTitleText;
        private RectTransform howToPlayCardRT;
        private TextMeshProUGUI howToPlayBodyText;
        private TextMeshProUGUI howToPlayPageText;
        private Button howToPlayPrevButton;
        private TextMeshProUGUI howToPlayPrevButtonText;
        private Button howToPlayBackButton;
        private TextMeshProUGUI howToPlayBackButtonText;
        private Button howToPlayNextButton;
        private TextMeshProUGUI howToPlayNextButtonText;

        // 기록 - 탭바
        private Button statsTabLeaderboardButton, statsTabBirdsButton, statsTabMissionsButton;
        private TextMeshProUGUI statsTabLeaderboardText, statsTabBirdsText, statsTabMissionsText;
        private Image statsTabLeaderboardBg, statsTabBirdsBg, statsTabMissionsBg;
        private Button statsBackButton;
        private TextMeshProUGUI statsBackButtonText;

        // 기록 - 기록 탭
        private GameObject statsLeaderboardGroup;
        private TextMeshProUGUI[] leaderboardLines;

        // 기록 - 새 선택 탭
        private GameObject statsBirdsGroup;
        private TMP_InputField nicknameField;
        private Button rerollButton;
        private TextMeshProUGUI rerollButtonText;
        private RectTransform statsCoinPanelRect;
        private TextMeshProUGUI coinsText;
        private Button eggButton;
        private TextMeshProUGUI eggButtonText;
        private TextMeshProUGUI hatchText;
        private TextMeshProUGUI birdNameText;
        private TextMeshProUGUI birdSkillText;
        private Button[] birdButtons;
        private Image[] birdSelectionBorders;
        private TextMeshProUGUI[] birdLockTexts;
        private RectTransform[] birdIconRects;

        // 기록 - 일일미션 탭
        private GameObject statsMissionsGroup;
        private TextMeshProUGUI dailyHeaderText;
        private TextMeshProUGUI[] dailyLines;

        private int lastWidth = -1, lastHeight = -1;
        private bool wasStartActive; // 이전 프레임 Start 화면 활성 여부 — 복귀 시 레이아웃 재계산용

        public void Bind(CoinWallet walletRef, DailyMissions dailyMissionsRef, BirdCollection collectionRef, Leaderboard leaderboardRef, AudioManager audioRef, PlayerProfile profileRef, AuthService authRef)
        {
            wallet = walletRef;
            dailyMissions = dailyMissionsRef;
            collection = collectionRef;
            leaderboard = leaderboardRef;
            audio = audioRef;
            profile = profileRef;
            auth = authRef;

            BuildUI();

            if (profile != null) profile.OnNicknameChanged += HandleNicknameChanged;
            Localization.OnLanguageChanged += RefreshStaticLabels;
            if (auth != null)
            {
                auth.OnLoggedIn += HandleLoggedIn;
                auth.OnLoggedOut += HandleLoggedOut;
                auth.OnAuthError += HandleAuthError;
                auth.OnNicknameChanged += HandleAuthNicknameChanged;
            }
        }

        // 서버 기록 조회용 -- GameBootstrapper가 Bind 이후 호출(선택적, null이면 미연동).
        public void BindRanking(RankingService rankingRef) => ranking = rankingRef;

        // NestMultiplier 연결 — 일반 플레이 사전 화면에 목표 3개 표시용
        public void BindNest(NestMultiplier nestRef) => nestMultiplier = nestRef;

        // "총 이동한 거리값을 가지고 레벨업" 요청 -- 기록(Leaderboard) 탭
        // 닉네임 줄 옆에 표시(RefreshLeaderboard). 별도 이벤트 구독 없이
        // 매 프레임 RefreshLeaderboard가 이미 하듯 그냥 값을 다시 읽음.
        public void BindLevel(PlayerLevel playerLevelRef) => playerLevel = playerLevelRef;

        private void OnDestroy()
        {
            if (profile != null) profile.OnNicknameChanged -= HandleNicknameChanged;
            Localization.OnLanguageChanged -= RefreshStaticLabels;
            if (auth != null)
            {
                auth.OnLoggedIn -= HandleLoggedIn;
                auth.OnLoggedOut -= HandleLoggedOut;
                auth.OnAuthError -= HandleAuthError;
                auth.OnNicknameChanged -= HandleAuthNicknameChanged;
            }
        }

        private void HandleNicknameChanged()
        {
            if (nicknameField != null) nicknameField.text = profile.Nickname;
        }

        private void HandleAuthNicknameChanged()
        {
            if (signupNicknameField != null) signupNicknameField.text = auth.ServerNickname;
        }

        // 로그인 성공 시: 회원가입 흐름 중이었으면 닉네임 확인 단계로,
        // 그냥 로그인이었으면(또는 앱 시작 시 저장된 토큰 검증 성공) 바로
        // 메인 메뉴로.
        private void HandleLoggedIn()
        {
            authSubmitInFlight = false;
            authErrorText.gameObject.SetActive(false);
            if (isSignupFlow)
            {
                signupNicknameField.text = auth.ServerNickname;
                SwitchSettingsView(SettingsView.SignupNickname);
            }
            else
            {
                SwitchTo(Panel.MainMenu);
            }
        }

        // 로그아웃 시 서버 점수 캐시를 비워서 다음 번 기록 탭 열 때
        // 로컬 기록을 보여주고(재조회 없이), 재로그인 시 다시 조회하도록 함.
        private void HandleLoggedOut()
        {
            serverScores = null;
            serverScoresFetchInFlight = false;
        }

        private void HandleAuthError(string message)
        {
            authSubmitInFlight = false;
            authErrorText.gameObject.SetActive(true);
            authErrorText.text = message;
        }

        private void BuildUI()
        {
            var canvas = UIFactory.CreateCanvas("StartScreen Canvas", 10);
            root = canvas.gameObject;
            var t = canvas.transform;

            // 메인 메뉴는 게임 배경이 투명하게 보이도록 오버레이를 최소화.
            // 설정/기록/게임방법 패널은 자체 배경을 갖고 있어 가독성 유지.
            var overlay = UIFactory.CreatePanel(t, "Overlay", new Color(1f, 0.97f, 0.87f, 0.15f));
            UIFactory.StretchFull((RectTransform)overlay.transform);

            mainMenuGroup = UIFactory.CreateFullStretchChild(t, "MainMenuGroup").gameObject;
            BuildMainMenu(mainMenuGroup.transform);

            todayMissionsGroup = UIFactory.CreateFullStretchChild(t, "TodayMissionsGroup").gameObject;
            BuildTodayMissions(todayMissionsGroup.transform);

            standardInfoGroup = UIFactory.CreateFullStretchChild(t, "StandardInfoGroup").gameObject;
            BuildStandardInfo(standardInfoGroup.transform);

            settingsGroup = UIFactory.CreateFullStretchChild(t, "SettingsGroup").gameObject;
            BuildSettings(settingsGroup.transform);

            howToPlayGroup = UIFactory.CreateFullStretchChild(t, "HowToPlayGroup").gameObject;
            BuildHowToPlayPanel(howToPlayGroup.transform);

            statsGroup = UIFactory.CreateFullStretchChild(t, "StatsGroup").gameObject;
            BuildStats(statsGroup.transform);

            lastWidth = Screen.width;
            lastHeight = Screen.height;
            ReflowLayout();
            RefreshStaticLabels();
            SwitchTo(Panel.MainMenu);
        }

        private void SwitchTo(Panel panel)
        {
            currentPanel = panel;
            mainMenuGroup.SetActive(panel == Panel.MainMenu);
            todayMissionsGroup.SetActive(panel == Panel.TodayMissions);
            standardInfoGroup.SetActive(panel == Panel.StandardInfo);
            settingsGroup.SetActive(panel == Panel.Settings);
            howToPlayGroup.SetActive(panel == Panel.HowToPlay);
            statsGroup.SetActive(panel == Panel.Stats);

            // 설정/기록 화면을 벗어날 땐 하위 상태를 초기화 — 다음에 다시
            // 들어왔을 때 회원가입 위자드 중간이나 이전 탭에 멈춰 있으면
            // 헷갈림.
            if (panel != Panel.Settings) SwitchSettingsView(SettingsView.Preferences);
            if (panel != Panel.Stats) SwitchStatsTab(StatsTab.Leaderboard);
            // 게임 방법을 열 때마다 첫 슬라이드부터 시작
            if (panel == Panel.HowToPlay) SetHowToPlayPage(0);
        }

        private void SwitchSettingsView(SettingsView view)
        {
            currentSettingsView = view;
            settingsPreferencesGroup.SetActive(view == SettingsView.Preferences);
            settingsAuthChoiceGroup.SetActive(view == SettingsView.AuthChoice);
            settingsCredentialsGroup.SetActive(view == SettingsView.Credentials);
            settingsSignupNicknameGroup.SetActive(view == SettingsView.SignupNickname);
        }

        // ── 설정 화면 스크롤 전환 ─────────────────────────────────────────────

        private void OpenSettings()
        {
            if (currentPanel != Panel.MainMenu) return;
            if (scrollCoroutine != null) StopCoroutine(scrollCoroutine);
            scrollCoroutine = StartCoroutine(DoScrollDown());
        }

        private void CloseSettings()
        {
            if (currentPanel != Panel.Settings) return;
            if (scrollCoroutine != null) StopCoroutine(scrollCoroutine);
            scrollCoroutine = StartCoroutine(DoScrollUp());
        }

        private IEnumerator DoScrollDown()
        {
            // 메인 → 설정: UI + 카메라(게임 오브젝트) 모두 위로 스크롤
            var parentRt = settingsGroup.transform.parent.GetComponent<RectTransform>();
            float sh = parentRt != null ? parentRt.rect.height : Screen.height;

            // 게임 오브젝트(지형·새·하늘)도 같이 이동 — CameraZoom.transitionCameraYOffset 사용
            var camZoom = FindObjectOfType<CameraZoom>();
            float camWorldH = Camera.main != null ? Camera.main.orthographicSize * 2f : sh;

            var menuRt = (RectTransform)mainMenuGroup.transform;
            var settRt = (RectTransform)settingsGroup.transform;

            todayMissionsGroup.SetActive(false);
            standardInfoGroup.SetActive(false);
            howToPlayGroup.SetActive(false);
            statsGroup.SetActive(false);
            settingsGroup.SetActive(true);
            settRt.anchoredPosition = new Vector2(0f, -sh);
            currentPanel = Panel.Settings;

            const float duration = 0.44f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                menuRt.anchoredPosition = new Vector2(0f,  Mathf.Lerp(0f,  sh, t));
                settRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-sh, 0f, t));
                if (camZoom != null) camZoom.transitionCameraYOffset = Mathf.Lerp(0f, -camWorldH, t);
                yield return null;
            }
            menuRt.anchoredPosition = Vector2.zero;
            settRt.anchoredPosition = Vector2.zero;
            if (camZoom != null) camZoom.transitionCameraYOffset = -camWorldH; // 설정 화면 중 고정
            mainMenuGroup.SetActive(false);
            scrollCoroutine = null;
        }

        private IEnumerator DoScrollUp()
        {
            // 설정 → 메인: UI + 카메라(게임 오브젝트) 모두 아래로 스크롤 복귀
            var parentRt = settingsGroup.transform.parent.GetComponent<RectTransform>();
            float sh = parentRt != null ? parentRt.rect.height : Screen.height;

            var camZoom = FindObjectOfType<CameraZoom>();
            float camWorldH = Camera.main != null ? Camera.main.orthographicSize * 2f : sh;

            var menuRt = (RectTransform)mainMenuGroup.transform;
            var settRt = (RectTransform)settingsGroup.transform;

            mainMenuGroup.SetActive(true);
            menuRt.anchoredPosition = new Vector2(0f, sh);
            currentPanel = Panel.MainMenu;

            const float duration = 0.44f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                menuRt.anchoredPosition = new Vector2(0f, Mathf.Lerp( sh, 0f, t));
                settRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -sh, t));
                if (camZoom != null) camZoom.transitionCameraYOffset = Mathf.Lerp(-camWorldH, 0f, t);
                yield return null;
            }
            menuRt.anchoredPosition = Vector2.zero;
            settRt.anchoredPosition = Vector2.zero;
            if (camZoom != null) camZoom.transitionCameraYOffset = 0f; // 완전 복귀
            settingsGroup.SetActive(false);
            SwitchSettingsView(SettingsView.Preferences);
            scrollCoroutine = null;
        }

        private void SwitchStatsTab(StatsTab tab)
        {
            currentStatsTab = tab;
            statsLeaderboardGroup.SetActive(tab == StatsTab.Leaderboard);
            statsBirdsGroup.SetActive(tab == StatsTab.Birds);
            statsMissionsGroup.SetActive(tab == StatsTab.Missions);

            // 리더보드 탭 전환 시 로그인 유저면 서버 기록 새로 조회.
            // 이미 조회 중이거나 비로그인이면 건너뜀.
            if (tab == StatsTab.Leaderboard && ranking != null
                && auth != null && auth.IsLoggedIn && !serverScoresFetchInFlight)
                FetchServerScores();
        }

        private void FetchServerScores()
        {
            serverScoresFetchInFlight = true;
            ranking.GetMyScores(10, result =>
            {
                serverScoresFetchInFlight = false;
                if (!result.Success || result.Data?.scores == null)
                {
                    // 조회 실패 시 로컬 기록 그대로 사용(serverScores 건드리지 않음)
                    return;
                }
                var entries = result.Data.scores;
                serverScores = new int[entries.Length];
                for (int i = 0; i < entries.Length; i++)
                    serverScores[i] = entries[i].score;
            });
        }

        private void BuildMainMenu(Transform parent)
        {
            var darkBrown = new Color(0.22f, 0.12f, 0.04f);
            var white = Color.white;

            // ── 타이틀 배너 (청록색 스크롤 배경 + 타이틀 텍스트) ─────────────────
            var titleBanner = UIFactory.CreatePanel(parent, "TitleBanner", new Color(0.44f, 0.78f, 0.82f, 0.95f));
            titleBannerRect = (RectTransform)titleBanner.transform;
            var title = UIFactory.CreateText(titleBannerRect, "Title", 68, darkBrown, TextAlignmentOptions.Center, FontStyles.Bold);
            titleRect = (RectTransform)title.transform;
            UIFactory.StretchFull(titleRect);
            title.text = "Hilly Wings";

            // 최고점수 (배너 바로 아래)
            bestText = UIFactory.CreateText(parent, "Best", 30, new Color(0.3f, 0.18f, 0.06f, 0.9f), TextAlignmentOptions.Center);

            // ── 코인 카운터 (우상단 노란 패널) ──────────────────────────────────
            var coinPanel = UIFactory.CreatePanel(parent, "CoinPanel", new Color(0.98f, 0.84f, 0.08f, 0.95f));
            mainMenuCoinPanelRect = (RectTransform)coinPanel.transform;
            mainMenuCoinText = UIFactory.CreateText(mainMenuCoinPanelRect, "CoinText", 40, darkBrown, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)mainMenuCoinText.transform);

            // ── 닉네임 버튼 (클릭하면 기록 > 새 탭으로 이동) ───────────────────
            mainMenuNicknameButton = UIFactory.CreateButton(parent, "NicknameButton", "", 64, darkBrown, out mainMenuNicknameText);
            mainMenuNicknameButton.image.color = Color.clear;
            mainMenuNicknameText.fontStyle = FontStyles.Bold;
            mainMenuNicknameText.alignment = TextAlignmentOptions.Center;
            mainMenuNicknameButton.onClick.AddListener(() =>
            {
                audio?.PlayClick();
                SwitchTo(Panel.Stats);
                SwitchStatsTab(StatsTab.Birds);
            });

            // ── 오늘의 비행 버튼 → 미션 확인 화면으로 ──────────────────────────
            playTodayButton = UIFactory.CreateButton(parent, "PlayTodayButton", "", 52, white, out playTodayButtonText);
            playTodayButton.image.color = new Color(0.72f, 0.26f, 0.18f, 1f);
            playTodayButton.onClick.AddListener(() =>
            {
                audio?.PlayClick();
                SwitchTo(Panel.TodayMissions);
            });

            // ── 일반 비행 버튼 (대형, 갈색) ──────────────────────────────────────
            playButton = UIFactory.CreateButton(parent, "PlayButton", "", 48, white, out playButtonText);
            playButton.image.color = new Color(0.50f, 0.30f, 0.12f, 1f);
            playButton.onClick.AddListener(() =>
            {
                audio?.PlayClick();
                SwitchTo(Panel.StandardInfo);
            });

            // ── 하단 아이콘 버튼 (설정 / 기록 / 게임 방법) ───────────────────────
            var iconBg = new Color(0.60f, 0.26f, 0.14f, 1f);

            settingsButton = UIFactory.CreateButton(parent, "SettingsButton", "", 36, white, out settingsButtonText);
            settingsButton.image.color = iconBg;
            settingsButton.onClick.AddListener(() => { audio?.PlayClick(); OpenSettings(); });

            statsButton = UIFactory.CreateButton(parent, "StatsButton", "", 36, white, out statsButtonText);
            statsButton.image.color = iconBg;
            statsButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchTo(Panel.Stats); });

            howToPlayButton = UIFactory.CreateButton(parent, "HowToPlayButton", "", 36, white, out howToPlayButtonText);
            howToPlayButton.image.color = iconBg;
            howToPlayButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchTo(Panel.HowToPlay); });
        }

        private void BuildTodayMissions(Transform parent)
        {
            const int rowCount = 3;
            var darkBrown = new Color(0.22f, 0.12f, 0.04f);
            var teal      = new Color(0.44f, 0.78f, 0.74f, 0.95f);
            var orange    = new Color(0.74f, 0.30f, 0.16f, 1f);
            var white     = Color.white;

            // 타이틀 배너
            var banner = UIFactory.CreatePanel(parent, "TodayBanner", new Color(0.25f, 0.44f, 0.44f, 0.92f));
            todayMissionsBannerRect = (RectTransform)banner.transform;
            todayMissionsBannerText = UIFactory.CreateText(todayMissionsBannerRect, "BannerText", 36, white, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)todayMissionsBannerText.transform);

            // 코인 카운터 (우상단)
            var coinPanel = UIFactory.CreatePanel(parent, "TodayCoinPanel", new Color(0.98f, 0.84f, 0.08f, 0.95f));
            todayMissionsCoinPanelRect = (RectTransform)coinPanel.transform;
            todayMissionsCoinText = UIFactory.CreateText(coinPanel.transform, "TodayCoinText", 40, darkBrown, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)todayMissionsCoinText.transform);

            // 미션 행 3개
            todayMissionRowRects     = new RectTransform[rowCount];
            todayMissionRowTexts     = new TextMeshProUGUI[rowCount];
            todayMissionStatusImages = new Image[rowCount];
            todayMissionStatusTexts  = new TextMeshProUGUI[rowCount];
            todayMissionRewardRects  = new RectTransform[rowCount];

            for (int i = 0; i < rowCount; i++)
            {
                // 행 배경 (청록색)
                var row = UIFactory.CreatePanel(parent, $"MissionRow{i}", teal);
                todayMissionRowRects[i] = (RectTransform)row.transform;

                // 미션 텍스트 (왼쪽)
                todayMissionRowTexts[i] = UIFactory.CreateText(row.transform, $"MissionText{i}", 20, darkBrown, TextAlignmentOptions.Left, FontStyles.Bold);
                todayMissionRowTexts[i].overflowMode = TextOverflowModes.Ellipsis;

                // 완료 상태 원 (중간-우측 경계)
                var statusPanel = UIFactory.CreatePanel(row.transform, $"StatusPanel{i}", new Color(0.55f, 0.28f, 0.16f, 1f));
                todayMissionStatusImages[i] = statusPanel;
                todayMissionStatusTexts[i]  = UIFactory.CreateText(statusPanel.transform, $"StatusText{i}", 40, white, TextAlignmentOptions.Center, FontStyles.Bold);
                UIFactory.StretchFull((RectTransform)todayMissionStatusTexts[i].transform);

                // 보상 패널 (우측, 주황색, "100" 고정)
                var rewardPanel = UIFactory.CreatePanel(row.transform, $"RewardPanel{i}", orange);
                todayMissionRewardRects[i] = (RectTransform)rewardPanel.transform;
                var rewardText = UIFactory.CreateText(rewardPanel.transform, $"RewardText{i}", 52, white, TextAlignmentOptions.Center, FontStyles.Bold);
                UIFactory.StretchFull((RectTransform)rewardText.transform);
                rewardText.text = "100";
            }

            // 큰 플레이 버튼 (가운데 아래, 정사각형으로 원형 느낌)
            todayMissionsPlayButton = UIFactory.CreateButton(parent, "TodayPlayButton", "▶", 84, white, out todayMissionsPlayButtonText);
            todayMissionsPlayButton.image.color = new Color(0.74f, 0.30f, 0.16f, 1f);
            todayMissionsPlayButton.onClick.AddListener(() =>
            {
                audio?.PlayClick();
                GameManager.Instance.BeginRun(GameManager.TodaySeed());
            });

            // 뒤로(홈) 버튼 — 하단 왼쪽
            todayMissionsBackButton = UIFactory.CreateButton(parent, "TodayBackButton", "", 36, white, out todayMissionsBackButtonText);
            todayMissionsBackButton.image.color = new Color(0.60f, 0.26f, 0.14f, 1f);
            todayMissionsBackButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchTo(Panel.MainMenu); });
        }

        private void BuildStandardInfo(Transform parent)
        {
            const int goalCount = 3;
            var darkBrown = new Color(0.22f, 0.12f, 0.04f);
            var teal      = new Color(0.44f, 0.78f, 0.74f, 0.95f);
            var white     = Color.white;

            // 타이틀 배너 (청록 계열 짙은 색)
            var banner = UIFactory.CreatePanel(parent, "StandardBanner", new Color(0.25f, 0.44f, 0.44f, 0.92f));
            standardInfoBannerRect = (RectTransform)banner.transform;
            var bannerText = UIFactory.CreateText(standardInfoBannerRect, "BannerText", 48, white, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)bannerText.transform);
            bannerText.text = "Nest Multiplier";

            // 코인 카운터 (우상단)
            var coinPanel = UIFactory.CreatePanel(parent, "StandardCoinPanel", new Color(0.98f, 0.84f, 0.08f, 0.95f));
            standardInfoCoinPanelRect = (RectTransform)coinPanel.transform;
            standardInfoCoinText = UIFactory.CreateText(coinPanel.transform, "StandardCoinText", 40, darkBrown, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)standardInfoCoinText.transform);

            // 카드 배경 (청록색)
            var card = UIFactory.CreatePanel(parent, "StandardCard", teal);
            standardInfoCardRect = (RectTransform)card.transform;

            // 배수 헤더 텍스트 "Nest Multiplier" — 타이틀 배너와 중복이므로 비활성화
            standardInfoMultiplierLabelText = UIFactory.CreateText(standardInfoCardRect, "MultiplierLabel", 36, darkBrown, TextAlignmentOptions.Center, FontStyles.Italic);
            UIFactory.SetTopLeft((RectTransform)standardInfoMultiplierLabelText.transform, 20f, 14f, 400f, 28f);
            standardInfoMultiplierLabelText.gameObject.SetActive(false);

            // 배수 값 텍스트 "Score X12" — 소제목 삭제로 카드 상단에 단독 배치, 폰트 적당히
            standardInfoMultiplierValueText = UIFactory.CreateText(standardInfoCardRect, "MultiplierValue", 56, darkBrown, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.SetTopLeft((RectTransform)standardInfoMultiplierValueText.transform, 10f, 46f, 420f, 56f);

            // "For the next nest:" 섹션 헤더
            standardInfoNestHeaderText = UIFactory.CreateText(standardInfoCardRect, "NestHeader", 34, darkBrown, TextAlignmentOptions.Left);
            UIFactory.SetTopLeft((RectTransform)standardInfoNestHeaderText.transform, 20f, 112f, 400f, 26f);

            // 목표 행 3개
            standardInfoGoalRects       = new RectTransform[goalCount];
            standardInfoGoalStatusImages = new Image[goalCount];
            standardInfoGoalStatusTexts  = new TextMeshProUGUI[goalCount];
            standardInfoGoalTexts        = new TextMeshProUGUI[goalCount];

            const float goalRowH = 46f, goalRowGap = 10f, circleSz = 32f;
            float goalRowsTop = 148f;
            for (int i = 0; i < goalCount; i++)
            {
                float rowY = goalRowsTop + i * (goalRowH + goalRowGap);
                var row = UIFactory.CreatePanel(standardInfoCardRect, $"GoalRow{i}", new Color(0f, 0f, 0f, 0.07f));
                standardInfoGoalRects[i] = (RectTransform)row.transform;
                UIFactory.SetTopLeft(standardInfoGoalRects[i], 12f, rowY, 416f, goalRowH);

                // 완료 상태 원
                var statusPanel = UIFactory.CreatePanel(row.transform, $"GoalStatus{i}", new Color(0.60f, 0.60f, 0.60f, 0.3f));
                standardInfoGoalStatusImages[i] = statusPanel;
                UIFactory.SetTopLeft((RectTransform)statusPanel.transform, (goalRowH - circleSz) * 0.5f, (goalRowH - circleSz) * 0.5f, circleSz, circleSz);
                standardInfoGoalStatusTexts[i] = UIFactory.CreateText(statusPanel.transform, $"GoalStatusText{i}", 36, white, TextAlignmentOptions.Center, FontStyles.Bold);
                UIFactory.StretchFull((RectTransform)standardInfoGoalStatusTexts[i].transform);
                standardInfoGoalStatusTexts[i].text = "?";

                // 목표 설명 텍스트
                standardInfoGoalTexts[i] = UIFactory.CreateText(row.transform, $"GoalText{i}", 32, darkBrown, TextAlignmentOptions.Left, FontStyles.Bold);
                standardInfoGoalTexts[i].overflowMode = TextOverflowModes.Ellipsis;
                UIFactory.SetTopLeft((RectTransform)standardInfoGoalTexts[i].transform, goalRowH + 4f, (goalRowH - 24f) * 0.5f, 416f - goalRowH - 20f, 24f);
            }

            // 푸터 "No Perks in Standard mode!" (이탤릭 소문자)
            standardInfoFooterText = UIFactory.CreateText(standardInfoCardRect, "Footer", 30, new Color(0.35f, 0.20f, 0.10f), TextAlignmentOptions.Center, FontStyles.Italic);
            UIFactory.SetTopLeft((RectTransform)standardInfoFooterText.transform, 10f, goalRowsTop + goalCount * (goalRowH + goalRowGap) + 6f, 420f, 24f);

            // 큰 플레이 버튼 (가운데 아래, 정사각형으로 원형 느낌)
            standardInfoPlayButton = UIFactory.CreateButton(parent, "StandardPlayButton", "▶", 84, white, out standardInfoPlayButtonText);
            standardInfoPlayButton.image.color = new Color(0.74f, 0.30f, 0.16f, 1f);
            standardInfoPlayButton.onClick.AddListener(() =>
            {
                audio?.PlayClick();
                GameManager.Instance.BeginRun();
            });

            // 뒤로(홈) 버튼 — 하단 왼쪽
            standardInfoBackButton = UIFactory.CreateButton(parent, "StandardBackButton", "", 36, white, out standardInfoBackButtonText);
            standardInfoBackButton.image.color = new Color(0.60f, 0.26f, 0.14f, 1f);
            standardInfoBackButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchTo(Panel.MainMenu); });
        }

        private void BuildSettings(Transform parent)
        {
            // 물결 레이어 — 하위 패널보다 먼저 추가해 뒤에 그려지게 함
            var waveColors  = new Color[]{ new Color(0.08f, 0.32f, 0.70f, 0.82f),
                                           new Color(0.12f, 0.42f, 0.80f, 0.72f),
                                           new Color(0.20f, 0.52f, 0.88f, 0.60f) };
            var waveSpeeds  = new float[]{ 0.85f, 1.25f, 1.65f };
            var waveOffsets = new float[]{ 0f, 1.1f, 2.2f };
            var waveHeights = new float[]{ 18f, 26f, 34f };
            waterWavePanels = new WaterWavePanel[3];
            for (int i = 0; i < 3; i++)
            {
                var rt   = UIFactory.CreateChild(parent, $"WaveLayer{i}");
                var wave = rt.gameObject.AddComponent<WaterWavePanel>();
                wave.waveColor  = waveColors[i];
                wave.waveSpeed  = waveSpeeds[i];
                wave.timeOffset = waveOffsets[i];
                wave.waveHeight = waveHeights[i];
                waterWavePanels[i] = wave;
            }

            settingsPreferencesGroup = UIFactory.CreateFullStretchChild(parent, "Preferences").gameObject;
            BuildSettingsPreferences(settingsPreferencesGroup.transform);

            settingsAuthChoiceGroup = UIFactory.CreateFullStretchChild(parent, "AuthChoice").gameObject;
            BuildSettingsAuthChoice(settingsAuthChoiceGroup.transform);

            settingsCredentialsGroup = UIFactory.CreateFullStretchChild(parent, "Credentials").gameObject;
            BuildSettingsCredentials(settingsCredentialsGroup.transform);

            settingsSignupNicknameGroup = UIFactory.CreateFullStretchChild(parent, "SignupNickname").gameObject;
            BuildSettingsSignupNickname(settingsSignupNicknameGroup.transform);

            // 위로 화살표 버튼 — 맨 마지막에 추가해 모든 콘텐츠 위에 그려짐
            settingsUpButton = UIFactory.CreateButton(parent, "SettingsUpButton", "↑", 64,
                Color.white, out settingsUpButtonText);
            settingsUpButton.image.color = new Color(0.14f, 0.42f, 0.80f, 0.90f);
            settingsUpButton.onClick.AddListener(() => { audio?.PlayClick(); CloseSettings(); });
        }

        private void BuildSettingsPreferences(Transform parent)
        {
            var brown = new Color(0.42f, 0.29f, 0.12f);

            musicLabelText = UIFactory.CreateText(parent, "MusicLabel", 32, brown);
            musicSlider = UIFactory.CreateSlider(parent, "MusicSlider", audio != null ? audio.MusicVolume : 0.16f);
            musicSlider.onValueChanged.AddListener(v => audio?.SetMusicVolume(v));

            sfxLabelText = UIFactory.CreateText(parent, "SfxLabel", 32, brown);
            sfxSlider = UIFactory.CreateSlider(parent, "SfxSlider", audio != null ? audio.SfxVolume : 0.6f);
            sfxSlider.onValueChanged.AddListener(v => audio?.SetSfxVolume(v));

            languageToggleButton = UIFactory.CreateButton(parent, "LanguageToggle", "", 30, brown, out languageToggleText);
            languageToggleButton.onClick.AddListener(() =>
            {
                Localization.Current = Localization.Current == Language.Korean ? Language.English : Language.Korean;
                audio?.PlayClick();
            });

            accountStatusText = UIFactory.CreateText(parent, "AccountStatus", 30, brown, TextAlignmentOptions.Center, FontStyles.Bold);

            logoutButton = UIFactory.CreateButton(parent, "LogoutButton", "", 30, brown, out logoutButtonText);
            logoutButton.onClick.AddListener(() => { audio?.PlayClick(); auth?.Logout(); });

            authEntryButton = UIFactory.CreateButton(parent, "AuthEntryButton", "", 30, brown, out authEntryButtonText);
            authEntryButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchSettingsView(SettingsView.AuthChoice); });

            // 뒤로 버튼은 settingsUpButton(화면 상단 위화살표)으로 대체됨
        }

        private void BuildSettingsAuthChoice(Transform parent)
        {
            var brown = new Color(0.42f, 0.29f, 0.12f);

            authChoiceLoginButton = UIFactory.CreateButton(parent, "AuthChoiceLogin", "", 36, brown, out authChoiceLoginButtonText);
            authChoiceLoginButton.onClick.AddListener(() => BeginAuthCredentials(false));

            authChoiceSignupButton = UIFactory.CreateButton(parent, "AuthChoiceSignup", "", 36, brown, out authChoiceSignupButtonText);
            authChoiceSignupButton.onClick.AddListener(() => BeginAuthCredentials(true));

            authChoiceBackButton = UIFactory.CreateButton(parent, "AuthChoiceBack", "", 30, brown, out authChoiceBackButtonText);
            authChoiceBackButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchSettingsView(SettingsView.Preferences); });
        }

        private void BeginAuthCredentials(bool signup)
        {
            audio?.PlayClick();
            isSignupFlow = signup;
            authSubmitInFlight = false;
            authErrorText.gameObject.SetActive(false);
            authLoginIdField.text = "";
            authPasswordField.text = "";
            SwitchSettingsView(SettingsView.Credentials);
        }

        private void BuildSettingsCredentials(Transform parent)
        {
            var white = Color.white;
            var dark = new Color(0.15f, 0.15f, 0.15f);
            var brown = new Color(0.42f, 0.29f, 0.12f);

            authLoginIdLabelText = UIFactory.CreateText(parent, "LoginIdLabel", 28, white);
            authLoginIdField = UIFactory.CreateInputField(parent, "LoginIdField", 30, dark, 255);

            authPasswordLabelText = UIFactory.CreateText(parent, "PasswordLabel", 28, white);
            authPasswordField = UIFactory.CreateInputField(parent, "PasswordField", 30, dark, 128, password: true);

            // 엔터 = 회원가입/로그인 버튼 클릭. TMP_InputField.onSubmit은
            // onEndEdit과 달리 포커스를 잃어서가 아니라 엔터/리턴을 눌러서
            // 편집이 끝났을 때만 불림.
            authPasswordField.onSubmit.AddListener(_ => SubmitAuthCredentials());

            authErrorText = UIFactory.CreateText(parent, "ErrorText", 26, new Color(0.7f, 0.15f, 0.15f), TextAlignmentOptions.Center);
            authErrorText.gameObject.SetActive(false);

            authSubmitButton = UIFactory.CreateButton(parent, "AuthSubmitButton", "", 32, brown, out authSubmitButtonText);
            authSubmitButton.onClick.AddListener(SubmitAuthCredentials);

            authCredentialsBackButton = UIFactory.CreateButton(parent, "AuthCredentialsBack", "", 30, brown, out authCredentialsBackButtonText);
            authCredentialsBackButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchSettingsView(SettingsView.AuthChoice); });
        }

        private void SubmitAuthCredentials()
        {
            if (authSubmitInFlight) return; // 응답 오기 전 중복 제출(엔터 연타 등) 방지
            authSubmitInFlight = true;

            audio?.PlayClick();
            if (isSignupFlow) auth?.Signup(authLoginIdField.text, authPasswordField.text);
            else auth?.Login(authLoginIdField.text, authPasswordField.text);
        }

        private void BuildSettingsSignupNickname(Transform parent)
        {
            var brown = new Color(0.42f, 0.29f, 0.12f);
            var dark = new Color(0.15f, 0.15f, 0.15f);

            signupNicknameTitleText = UIFactory.CreateText(parent, "Title", 36, brown, TextAlignmentOptions.Center, FontStyles.Bold);

            signupNicknameField = UIFactory.CreateInputField(parent, "NicknameField", 32, dark, 32);
            signupNicknameField.onEndEdit.AddListener(value => auth?.SetNickname(value));

            signupNicknameRerollButton = UIFactory.CreateButton(parent, "RerollButton", "", 28, brown, out signupNicknameRerollButtonText);
            signupNicknameRerollButton.onClick.AddListener(() => { audio?.PlayClick(); auth?.RerollNickname(); });

            signupNicknameDoneButton = UIFactory.CreateButton(parent, "DoneButton", "", 34, brown, out signupNicknameDoneButtonText);
            signupNicknameDoneButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchTo(Panel.MainMenu); });
        }

        private void BuildHowToPlayPanel(Transform parent)
        {
            var brown = new Color(0.42f, 0.29f, 0.12f);

            // 슬라이드 제목 (페이지마다 바뀜)
            howToPlayTitleText = UIFactory.CreateText(parent, "Title", 84,
                new Color(0.98f, 0.92f, 0.75f), TextAlignmentOptions.Center, FontStyles.Bold);

            // 카드 배경 — 본문보다 먼저 생성해야 뒤에 렌더링됨
            var card = UIFactory.CreatePanel(parent, "HowToPlayCard", new Color(0.06f, 0.03f, 0.12f, 0.82f));
            howToPlayCardRT = (RectTransform)card.transform;

            // 슬라이드 본문 (페이지마다 바뀜)
            howToPlayBodyText = UIFactory.CreateText(parent, "Body", 48,
                new Color(0.93f, 0.88f, 0.8f), TextAlignmentOptions.TopLeft, FontStyles.Bold);

            // 페이지 표시 "1 / 4"
            howToPlayPageText = UIFactory.CreateText(parent, "PageText", 40,
                new Color(0.85f, 0.78f, 0.65f), TextAlignmentOptions.Center);

            // 이전 버튼 (첫 페이지에선 숨김)
            howToPlayPrevButton = UIFactory.CreateButton(parent, "PrevButton", "", 44, brown, out howToPlayPrevButtonText);
            howToPlayPrevButton.onClick.AddListener(() => { audio?.PlayClick(); SetHowToPlayPage(howToPlayPage - 1); });

            // 닫기(뒤로가기) 버튼
            howToPlayBackButton = UIFactory.CreateButton(parent, "HowToPlayBackButton", "", 44, brown, out howToPlayBackButtonText);
            howToPlayBackButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchTo(Panel.MainMenu); });

            // 다음 버튼 (마지막 페이지에선 숨김)
            howToPlayNextButton = UIFactory.CreateButton(parent, "NextButton", "", 44, brown, out howToPlayNextButtonText);
            howToPlayNextButton.onClick.AddListener(() => { audio?.PlayClick(); SetHowToPlayPage(howToPlayPage + 1); });
        }

        private void BuildStats(Transform parent)
        {
            var brown = new Color(0.42f, 0.29f, 0.12f);
            var white = Color.white;

            // 탭 버튼: 흰 텍스트 — 배경색(갈색)이 RefreshStats에서 적용되어야 버튼처럼 보임
            statsTabLeaderboardButton = UIFactory.CreateButton(parent, "TabLeaderboard", "", 28, white, out statsTabLeaderboardText);
            statsTabLeaderboardBg = statsTabLeaderboardButton.image;
            statsTabLeaderboardButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchStatsTab(StatsTab.Leaderboard); });

            statsTabBirdsButton = UIFactory.CreateButton(parent, "TabBirds", "", 28, white, out statsTabBirdsText);
            statsTabBirdsBg = statsTabBirdsButton.image;
            statsTabBirdsButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchStatsTab(StatsTab.Birds); });

            statsTabMissionsButton = UIFactory.CreateButton(parent, "TabMissions", "", 28, white, out statsTabMissionsText);
            statsTabMissionsBg = statsTabMissionsButton.image;
            statsTabMissionsButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchStatsTab(StatsTab.Missions); });

            statsBackButton = UIFactory.CreateButton(parent, "StatsBackButton", "", 30, brown, out statsBackButtonText);
            statsBackButton.onClick.AddListener(() => { audio?.PlayClick(); SwitchTo(Panel.MainMenu); });

            statsLeaderboardGroup = UIFactory.CreateFullStretchChild(parent, "LeaderboardTab").gameObject;
            BuildStatsLeaderboardTab(statsLeaderboardGroup.transform);

            statsBirdsGroup = UIFactory.CreateFullStretchChild(parent, "BirdsTab").gameObject;
            BuildStatsBirdsTab(statsBirdsGroup.transform);

            statsMissionsGroup = UIFactory.CreateFullStretchChild(parent, "MissionsTab").gameObject;
            BuildStatsMissionsTab(statsMissionsGroup.transform);
        }

        private void BuildStatsLeaderboardTab(Transform parent)
        {
            // 요청: "배경색 때문에 글자가 잘 안보여 볼드체로... 폰트 사이즈를
            // 두배 정도" -- 카드 배경(반투명 크림색) 뒤로 게임 월드(하늘/언덕
            // 색상, 낮/밤에 따라 계속 바뀜)가 비쳐서 배경 대비가 불안정했음.
            // 폰트를 16->28로 키우고 Bold를 추가, 색도 더 짙게(0.32,0.2,0.2 ->
            // 0.15,0.08,0.05) 낮춰서 어떤 배경에서도 잘 읽히도록 함.
            leaderboardLines = new TextMeshProUGUI[MaxLeaderboardLines];
            for (int i = 0; i < MaxLeaderboardLines; i++)
                leaderboardLines[i] = UIFactory.CreateText(parent, $"Line{i}", 40, new Color(0.15f, 0.08f, 0.05f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
        }

        private void BuildStatsBirdsTab(Transform parent)
        {
            var brown = new Color(0.42f, 0.29f, 0.12f);
            var darkBrown = new Color(0.22f, 0.12f, 0.04f);

            BuildNicknameRow(parent, brown);

            // 코인 — 메인/오늘의 미션과 동일한 노란 패널 형태, 우상단 배치
            var coinPanel = UIFactory.CreatePanel(parent, "StatsCoinPanel", new Color(0.98f, 0.84f, 0.08f, 0.95f));
            statsCoinPanelRect = (RectTransform)coinPanel.transform;
            coinsText = UIFactory.CreateText(coinPanel.transform, "Coins", 40, darkBrown, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.StretchFull((RectTransform)coinsText.transform);

            // 새 아이콘 줄 (eggButton 위)
            BuildBirdRow(parent);

            // 선택된 새 이름
            birdNameText = UIFactory.CreateText(parent, "BirdName", 36, brown, TextAlignmentOptions.Center, FontStyles.Bold);

            // 선택된 새 스킬 설명 — 이름 바로 아래
            birdSkillText = UIFactory.CreateText(parent, "BirdSkill", 30, new Color(0.35f, 0.20f, 0.08f), TextAlignmentOptions.Center, FontStyles.Italic);

            // 알 구매 / "새를 모두 모았어요" — 새 아이콘 아래
            eggButton = UIFactory.CreateButton(parent, "EggButton", "", 30, brown, out eggButtonText);
            eggButton.onClick.AddListener(OnEggButtonClicked);

            hatchText = UIFactory.CreateText(parent, "HatchMessage", 44, new Color(1f, 0.6f, 0.15f), TextAlignmentOptions.Center, FontStyles.Bold);
            hatchText.gameObject.SetActive(false);
        }

        private void BuildStatsMissionsTab(Transform parent)
        {
            dailyHeaderText = UIFactory.CreateText(parent, "DailyHeader", 60, new Color(0.42f, 0.29f, 0.12f), TextAlignmentOptions.Center, FontStyles.Bold);

            dailyLines = new TextMeshProUGUI[MaxDailyMissionLines];
            for (int i = 0; i < MaxDailyMissionLines; i++)
                dailyLines[i] = UIFactory.CreateText(parent, $"DailyLine{i}", 28, new Color(0.15f, 0.08f, 0.05f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
        }

        private void BuildNicknameRow(Transform parent, Color brown)
        {
            nicknameField = UIFactory.CreateInputField(parent, "NicknameField", 56, brown, 16);
            // UIFactory.CreateInputField엔 Bold 옵션이 없어서 생성 후 직접 설정.
            nicknameField.textComponent.fontStyle = FontStyles.Bold;
            nicknameField.text = profile != null ? profile.Nickname : "";
            nicknameField.onEndEdit.AddListener(value =>
            {
                profile?.SetNickname(value);
                audio?.PlayClick();
            });

            rerollButton = UIFactory.CreateButton(parent, "RerollButton", "", 26, brown, out rerollButtonText);
            rerollButton.onClick.AddListener(() =>
            {
                profile?.Reroll();
                audio?.PlayClick();
            });
        }

        private void BuildBirdRow(Transform parent)
        {
            var birds = BirdPool.All;
            int n = birds.Length;
            birdButtons = new Button[n];
            birdSelectionBorders = new Image[n];
            birdLockTexts = new TextMeshProUGUI[n];
            birdIconRects = new RectTransform[n];

            for (int i = 0; i < n; i++)
            {
                var border = UIFactory.CreatePanel(parent, $"BirdBorder{i}", Color.white);
                birdSelectionBorders[i] = border;

                var iconSprite = ProceduralSprite.CreateCircle(40, birds[i].BodyColor);
                var iconRt = UIFactory.CreateChild(parent, $"BirdIcon{i}");
                birdIconRects[i] = iconRt;
                var iconImg = iconRt.gameObject.AddComponent<Image>();
                iconImg.sprite = iconSprite;

                var btn = iconRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = iconImg;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                birdButtons[i] = btn;

                int captured = i;
                btn.onClick.AddListener(() => OnBirdClicked(captured));

                var lockText = UIFactory.CreateText(iconRt, "Lock", 40, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                UIFactory.StretchFull((RectTransform)lockText.transform);
                lockText.text = "?";
                lockText.raycastTarget = false;
                birdLockTexts[i] = lockText;
            }
        }

        private void OnBirdClicked(int index)
        {
            var birds = BirdPool.All;
            if (!collection.IsOwned(birds[index].Id)) return;
            collection.Select(birds[index].Id);
            audio?.PlayClick();
        }

        private void OnEggButtonClicked()
        {
            bool allOwned = collection.OwnedBirdIds.Count >= BirdPool.All.Length;
            if (allOwned) return;

            audio?.PlayClick();
            var hatched = collection.BuyEgg();
            if (hatched.HasValue)
            {
                hatchMessage = string.Format(Localization.Get("start.hatchMessage"), hatched.Value.Name);
                hatchMessageTimeLeft = 2.5f;
            }
            // null이면 코인 부족 — 버튼은 그대로 눌러볼 수 있게 둠.
        }

        private void Update()
        {
            if (hatchMessageTimeLeft > 0f) hatchMessageTimeLeft -= Time.deltaTime;

            var gm = GameManager.Instance;
            bool active = gm.State == GameState.Start;
            if (root.activeSelf != active) root.SetActive(active);
            if (!active) { wasStartActive = false; return; }

            // Start 화면으로 복귀한 첫 프레임에 레이아웃 재계산 — 런마다 지형 시드가
            // 바뀌면 병아리 위치도 달라지므로 이름·미션 패널 위치를 갱신해야 함.
            bool justBecameActive = !wasStartActive;
            wasStartActive = true;

            if (justBecameActive || Screen.width != lastWidth || Screen.height != lastHeight)
            {
                lastWidth = Screen.width;
                lastHeight = Screen.height;
                ReflowLayout();
            }

            RefreshContent();

            // 아이디 입력 필드에서 탭 -> 암호 필드로 포커스 이동. uGUI/TMP_InputField는
            // 기본적으로 탭 키로 다음 필드 이동을 지원하지 않아서 직접 구현해야 함
            // (Move 액션은 보통 방향키/게임패드용이라 탭이 안 걸림).
            if (authLoginIdField != null && authLoginIdField.isFocused
                && Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                authPasswordField.Select();
                authPasswordField.ActivateInputField();
            }

            bool typing = (nicknameField != null && nicknameField.isFocused)
                || (authLoginIdField != null && authLoginIdField.isFocused)
                || (authPasswordField != null && authPasswordField.isFocused)
                || (signupNicknameField != null && signupNicknameField.isFocused);
            if (currentPanel == Panel.MainMenu && !typing && InputService.IsSpaceDownThisFrame())
                gm.BeginRun();
        }

        // 현재 지형 기준으로 병아리 머리 중심의 화면 Y 좌표를 반환.
        // NestObject 높이(40) + BirdController.radius(15) = 55 canvas units.
        // 이름·미션 패널·플레이 버튼 배치의 기준점으로 사용.
        private float GetBirdScreenY(float sh)
        {
            var gm = GameManager.Instance;
            if (gm?.Ground == null || Camera.main == null) return sh * 0.56f;
            float viewWidth   = ScreenSpace.ViewWidth(gm.ViewHeight, Camera.main.aspect);
            float worldX      = gm.ScrollX + viewWidth * 0.5f; // BirdController.startXFraction = 0.5
            float groundY     = gm.Ground.GroundY(worldX);
            float birdCanvasY = groundY - 55f;
            return birdCanvasY / gm.ViewHeight * sh;
        }

        private void ReflowLayout()
        {
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            ReflowMainMenu(cx, cy);
            ReflowTodayMissions(cx, cy);
            ReflowStandardInfo(cx, cy);
            ReflowSettings(cx, cy);
            ReflowHowToPlay(cx, cy);
            ReflowStats(cx, cy);
        }

        // 참조 이미지(Tiny Wings Day Trip) 스타일 레이아웃:
        //  - 타이틀 배너: 상단 중앙
        //  - 코인 카운터: 우상단
        //  - 닉네임: 화면 중앙 위
        //  - 플레이 버튼 2개: 중하단 큰 가로형
        //  - 아이콘 버튼 3개: 하단 좌/우 배치
        private void ReflowMainMenu(float cx, float cy)
        {
            float sw = Screen.width;
            float sh = Screen.height;

            // 모서리 여백: 아이폰 라운드 코너 잘림 방지
            const float edge = 80f;

            // 타이틀 배너 (상단 중앙, 2배 크기)
            const float bannerW = 760f, bannerH = 120f;
            float bannerY = sh * 0.06f;
            UIFactory.SetTopLeftCentered(titleBannerRect, cx - bannerW * 0.5f, bannerY, bannerW, bannerH);
            UIFactory.SetTopLeftCentered((RectTransform)bestText.transform, cx - 300f, bannerY + bannerH + 6f, 600f, 36f);

            // 코인 카운터 (우상단, 2배 크기 + 모서리 여백)
            const float coinW = 320f, coinH = 80f;
            UIFactory.SetTopLeft(mainMenuCoinPanelRect, sw - coinW - edge, edge, coinW, coinH);

            // 닉네임: 화면 고정 위치 (병아리 위치 계산 제거)
            const float nameH = 400f, nameW = 560f;
            float nameY = sh * 0.08f;
            UIFactory.SetTopLeftCentered((RectTransform)mainMenuNicknameButton.transform, cx - nameW * 0.5f, nameY, nameW, nameH);

            // 플레이 버튼 (2배 크기, 중앙)
            const float btnW = 560f, btnH = 110f;
            float playBtnTop = sh * 0.52f;
            UIFactory.SetTopLeftCentered((RectTransform)playTodayButton.transform, cx - btnW * 0.5f, playBtnTop,               btnW, btnH);
            UIFactory.SetTopLeftCentered((RectTransform)playButton.transform,      cx - btnW * 0.5f, playBtnTop + btnH + 14f,  btnW, btnH);

            // 하단 아이콘 버튼 (2배 크기 + 모서리 여백)
            // 설정: 좌하단 → 오른쪽으로 edge 여백
            // 기록/도움말: 우하단 → 왼쪽으로 edge 여백
            const float iconSz = 140f;
            float iconY = sh - iconSz - edge;
            UIFactory.SetTopLeftCentered((RectTransform)settingsButton.transform,  edge,                                         iconY, iconSz, iconSz);
            UIFactory.SetTopLeftCentered((RectTransform)statsButton.transform,     sw - edge - iconSz * 2f - 16f,                iconY, iconSz, iconSz);
            UIFactory.SetTopLeftCentered((RectTransform)howToPlayButton.transform, sw - edge - iconSz,                           iconY, iconSz, iconSz);
        }

        private void ReflowTodayMissions(float cx, float cy)
        {
            float sw = Screen.width;
            float sh = Screen.height;
            const int rowCount = 3;

            // 코인 카운터 (우상단) — 메인 메뉴와 동일한 여백(80px)
            const float coinW = 320f, coinH = 80f;
            const float edge = 80f;
            UIFactory.SetTopLeft(todayMissionsCoinPanelRect, sw - coinW - edge, edge, coinW, coinH);

            // 타이틀 배너 — 코인 패널과 같은 높이(y=80), 왼쪽에서 코인 패널 직전까지
            const float bannerH = coinH;
            float bannerLeft = edge;
            float bannerW = sw - coinW - edge - 20f - bannerLeft; // 코인 패널 20px 앞까지
            UIFactory.SetTopLeft(todayMissionsBannerRect, bannerLeft, edge, bannerW, bannerH);

            // 병아리 화면 Y 기준으로 미션 박스(위)와 플레이 버튼(아래)를 배치
            float birdScreenY = GetBirdScreenY(sh);

            // 미션 행들: 배너 하단 아래부터 시작해 병아리 머리 위에서 끝나도록 배치
            const float rowW = 760f, rowH = 72f, rowGap = 12f;
            float totalRowH = rowCount * rowH + (rowCount - 1) * rowGap;
            // 배너 하단(edge + bannerH) 아래 여백 20f 확보
            float bannerBottom = edge + bannerH + 20f;
            float rowsTop = Mathf.Max(bannerBottom, birdScreenY - totalRowH - 50f);
            const float statusSz = 64f, rewardW = 140f;
            const float rowTextH = 46f;
            float textW = rowW - statusSz - rewardW - 20f;

            for (int i = 0; i < rowCount; i++)
            {
                float rowY = rowsTop + i * (rowH + rowGap);
                UIFactory.SetTopLeftCentered(todayMissionRowRects[i], cx - rowW * 0.5f, rowY, rowW, rowH);

                // 행 내부 — 로컬 좌표(부모 행 패널의 좌상단 기준)
                UIFactory.SetTopLeft((RectTransform)todayMissionRowTexts[i].transform,  20f, (rowH - rowTextH) * 0.5f, textW, rowTextH);
                UIFactory.SetTopLeft((RectTransform)todayMissionStatusImages[i].transform, textW + 14f, (rowH - statusSz) * 0.5f, statusSz, statusSz);
                UIFactory.SetTopLeft(todayMissionRewardRects[i], rowW - rewardW, 0f, rewardW, rowH);
            }

            // 플레이 버튼: 병아리 아래 중앙
            const float playBtnSz = 160f;
            UIFactory.SetTopLeftCentered((RectTransform)todayMissionsPlayButton.transform,
                cx - playBtnSz * 0.5f, birdScreenY + 170f, playBtnSz, playBtnSz);

            // 홈(뒤로) 버튼 — 메인 설정 버튼과 동일한 사이즈/위치(좌하단 80px 여백)
            const float backBtnSz = 140f;
            UIFactory.SetTopLeftCentered((RectTransform)todayMissionsBackButton.transform,
                80f, sh - backBtnSz - 80f, backBtnSz, backBtnSz);
        }

        private void ReflowStandardInfo(float cx, float cy)
        {
            float sw = Screen.width;
            float sh = Screen.height;

            // 카드를 화면 오른쪽에 배치 — 왼쪽에 병아리·둥지·언덕이 보이도록.
            float cardLeft = sw * 0.55f;
            float cardW    = sw - cardLeft - 20f;

            // 코인 카운터 (왼쪽 상단)
            const float coinW = 320f, coinH = 80f;
            UIFactory.SetTopLeft(standardInfoCoinPanelRect, 40f, 40f, coinW, coinH);

            // 타이틀 배너 (오른쪽 패널 상단)
            const float bannerH = 90f;
            float bannerY = sh * 0.06f;
            UIFactory.SetTopLeft(standardInfoBannerRect, cardLeft, bannerY, cardW, bannerH);

            // 카드 내부 레이아웃 — 소제목("Nest Multiplier") 숨겨서 배수 값이 카드 맨 위로 올라옴
            const int   goalCount   = 3;
            const float goalRowH    = 76f, goalRowGap = 16f;
            // 배수 값(Score X) 텍스트를 카드 상단에 배치, 폰트 56으로 줄임
            const float valueH = 66f;
            const float nestHeaderH = 40f;
            const float nestHeaderTop = valueH + 10f;    // 배수 값 바로 아래
            const float goalRowsTop   = nestHeaderTop + nestHeaderH + 8f;

            // footer Y 계산 후 카드 높이 결정 — footer가 카드 하단을 넘지 않도록
            float footerY = goalRowsTop + goalCount * (goalRowH + goalRowGap) + 8f;
            float cardH   = footerY + 48f; // footer 높이 40 + 하단 패딩 8
            float cardTop = bannerY + bannerH + 8f;
            UIFactory.SetTopLeft(standardInfoCardRect, cardLeft, cardTop, cardW, cardH);

            // 카드 내부 (로컬 좌표) — multiplierLabel 비활성 상태이므로 위치 설정 불필요
            UIFactory.SetTopLeft((RectTransform)standardInfoMultiplierValueText.transform, 8f, 8f, cardW - 16f, valueH);
            UIFactory.SetTopLeft((RectTransform)standardInfoNestHeaderText.transform, 16f, nestHeaderTop, cardW - 32f, nestHeaderH);

            for (int i = 0; i < goalCount; i++)
            {
                if (standardInfoGoalRects == null || i >= standardInfoGoalRects.Length) break;
                float rowY  = goalRowsTop + i * (goalRowH + goalRowGap);
                float textW = cardW - 20f - goalRowH - 16f;
                UIFactory.SetTopLeft(standardInfoGoalRects[i], 10f, rowY, cardW - 20f, goalRowH);
                UIFactory.SetTopLeft((RectTransform)standardInfoGoalTexts[i].transform, goalRowH + 4f, (goalRowH - 40f) * 0.5f, textW, 40f);
            }
            // footer를 카드 하단 패딩 안쪽에 배치
            UIFactory.SetTopLeft((RectTransform)standardInfoFooterText.transform, 8f, footerY, cardW - 16f, 40f);

            // 플레이/홈 버튼: 오늘의 미션과 동일한 위치 — 병아리 아래(플레이), 하단 왼쪽(홈)
            float birdScreenY = GetBirdScreenY(sh);
            const float playBtnSz = 160f;
            UIFactory.SetTopLeftCentered((RectTransform)standardInfoPlayButton.transform,
                cx - playBtnSz * 0.5f, birdScreenY + 170f, playBtnSz, playBtnSz);

            // 홈(뒤로) 버튼 — 메인 설정 버튼과 동일한 사이즈/위치(좌하단 80px 여백)
            const float backBtnSz = 140f;
            UIFactory.SetTopLeftCentered((RectTransform)standardInfoBackButton.transform,
                80f, sh - backBtnSz - 80f, backBtnSz, backBtnSz);
        }

        private void ReflowSettings(float cx, float cy)
        {
            float sw = cx * 2f;
            float sh = cy * 2f;

            // 위로 화살표 버튼 — 화면 상단 중앙
            const float upBtnSz = 120f;
            UIFactory.SetTopLeftCentered((RectTransform)settingsUpButton.transform,
                cx - upBtnSz * 0.5f, sh * 0.03f, upBtnSz, upBtnSz);

            // 물결 레이어 — 화면 하단 세 개 겹쳐서 바다 느낌
            if (waterWavePanels != null)
            {
                float[] tops = { 0.63f, 0.70f, 0.76f };
                for (int i = 0; i < waterWavePanels.Length; i++)
                {
                    float t = sh * tops[i];
                    UIFactory.SetTopLeft((RectTransform)waterWavePanels[i].transform, 0f, t, sw, sh - t);
                }
            }

            const float btnW = 500f, btnH = 80f, gap = 20f;

            // 환경설정
            const float rowW = 600f, labelW = 160f;
            float sliderW = rowW - labelW - 10f;
            float x = cx - rowW * 0.5f;

            float y = cy - 280f;
            UIFactory.SetTopLeft((RectTransform)musicLabelText.transform, x, y, labelW, 42f);
            UIFactory.SetTopLeft((RectTransform)musicSlider.transform, x + labelW + 10f, y + 6f, sliderW, 32f);

            y += 100f;
            UIFactory.SetTopLeft((RectTransform)sfxLabelText.transform, x, y, labelW, 42f);
            UIFactory.SetTopLeft((RectTransform)sfxSlider.transform, x + labelW + 10f, y + 6f, sliderW, 32f);

            y += 130f;
            UIFactory.SetTopLeftCentered((RectTransform)languageToggleButton.transform, cx - btnW * 0.5f, y, btnW, btnH);

            y += btnH + gap;
            UIFactory.SetTopLeftCentered((RectTransform)accountStatusText.transform, cx - btnW * 0.5f, y, btnW, 42f);

            y += 56f;
            UIFactory.SetTopLeftCentered((RectTransform)logoutButton.transform, cx - btnW * 0.5f, y, btnW, btnH);
            UIFactory.SetTopLeftCentered((RectTransform)authEntryButton.transform, cx - btnW * 0.5f, y, btnW, btnH); // 같은 자리 - 로그인 여부에 따라 둘 중 하나만 보임

            // 로그인/회원가입 선택
            float ay = cy - 100f;
            UIFactory.SetTopLeftCentered((RectTransform)authChoiceLoginButton.transform, cx - btnW * 0.5f, ay, btnW, btnH);
            ay += btnH + gap;
            UIFactory.SetTopLeftCentered((RectTransform)authChoiceSignupButton.transform, cx - btnW * 0.5f, ay, btnW, btnH);
            ay += btnH + gap;
            UIFactory.SetTopLeftCentered((RectTransform)authChoiceBackButton.transform, cx - btnW * 0.5f, ay, btnW, btnH);

            // 아이디/비밀번호 (로그인/회원가입 공용)
            const float formW = 600f;
            float fx = cx - formW * 0.5f;
            float fy = cy - 240f;
            UIFactory.SetTopLeft((RectTransform)authLoginIdLabelText.transform, fx, fy, 320f, 36f);
            UIFactory.SetTopLeft((RectTransform)authLoginIdField.transform, fx, fy + 44f, formW, 64f);
            UIFactory.SetTopLeft((RectTransform)authPasswordLabelText.transform, fx, fy + 124f, 320f, 36f);
            UIFactory.SetTopLeft((RectTransform)authPasswordField.transform, fx, fy + 168f, formW, 64f);
            UIFactory.SetTopLeft((RectTransform)authErrorText.transform, fx, fy + 244f, formW, 52f);
            UIFactory.SetTopLeftCentered((RectTransform)authSubmitButton.transform, cx - btnW * 0.5f, fy + 310f, btnW, btnH);
            UIFactory.SetTopLeftCentered((RectTransform)authCredentialsBackButton.transform, cx - btnW * 0.5f, fy + 310f + btnH + gap, btnW, btnH);

            // 회원가입 닉네임 확인
            float ny = cy - 180f;
            UIFactory.SetTopLeftCentered((RectTransform)signupNicknameTitleText.transform, cx - 400f, ny, 800f, 54f);
            UIFactory.SetTopLeft((RectTransform)signupNicknameField.transform, cx - 240f, ny + 76f, 480f, 70f);
            UIFactory.SetTopLeftCentered((RectTransform)signupNicknameRerollButton.transform, cx - 160f, ny + 164f, 320f, 70f);
            UIFactory.SetTopLeftCentered((RectTransform)signupNicknameDoneButton.transform, cx - btnW * 0.5f, ny + 256f, btnW, btnH);
        }

        private void ReflowHowToPlay(float cx, float cy)
        {
            const float cardW    = 1000f;
            const float cardPad  = 24f;
            const float titleH   = 110f;
            const float bodyH    = 500f;
            const float sideBtnW = 180f;
            const float closeBtnW = 300f;
            const float btnH     = 100f;
            const float btnGap   = 20f;

            float titleTop = cy - 400f;
            UIFactory.SetTopLeftCentered((RectTransform)howToPlayTitleText.transform,
                cx - cardW * 0.5f, titleTop, cardW, titleH);

            float bodyTop = titleTop + titleH + 10f;
            UIFactory.SetTopLeft((RectTransform)howToPlayBodyText.transform,
                cx - cardW * 0.5f + cardPad, bodyTop + cardPad,
                cardW - cardPad * 2f, bodyH);

            // 카드 박스
            UIFactory.SetTopLeft(howToPlayCardRT,
                cx - cardW * 0.5f, bodyTop,
                cardW, bodyH + cardPad * 2f);

            // 버튼 3개: [이전] [닫기] [다음] 가로 정렬
            float totalBtnW = sideBtnW + btnGap + closeBtnW + btnGap + sideBtnW;
            float bx = cx - totalBtnW * 0.5f;
            float btnY = bodyTop + bodyH + cardPad * 2f + 14f;

            UIFactory.SetTopLeftCentered((RectTransform)howToPlayPrevButton.transform,
                bx, btnY, sideBtnW, btnH);
            UIFactory.SetTopLeftCentered((RectTransform)howToPlayBackButton.transform,
                bx + sideBtnW + btnGap, btnY, closeBtnW, btnH);
            UIFactory.SetTopLeftCentered((RectTransform)howToPlayNextButton.transform,
                bx + sideBtnW + btnGap + closeBtnW + btnGap, btnY, sideBtnW, btnH);

            // 페이지 표시 (버튼 아래 중앙)
            UIFactory.SetTopLeftCentered((RectTransform)howToPlayPageText.transform,
                cx - 120f, btnY + btnH + 12f, 240f, 52f);
        }

        private void SetHowToPlayPage(int page)
        {
            howToPlayPage = Mathf.Clamp(page, 0, HowToPlayPageCount - 1);
            RefreshHowToPlayPage();
        }

        private void RefreshHowToPlayPage()
        {
            int p = howToPlayPage;
            howToPlayTitleText.text  = Localization.Get($"howtoplay.slide{p + 1}.title");
            howToPlayBodyText.text   = Localization.Get($"howtoplay.slide{p + 1}.body");
            howToPlayPageText.text   = $"{p + 1} / {HowToPlayPageCount}";
            howToPlayPrevButton.gameObject.SetActive(p > 0);
            howToPlayNextButton.gameObject.SetActive(p < HowToPlayPageCount - 1);
            howToPlayPrevButtonText.text = Localization.Get("howtoplay.prev");
            howToPlayNextButtonText.text = Localization.Get("howtoplay.next");
            howToPlayBackButtonText.text = Localization.Get("menu.back");
        }

        private void ReflowStats(float cx, float cy)
        {
            const float tabW = 220f, tabH = 72f, tabGap = 12f;
            float totalTabW = tabW * 3f + tabGap * 2f;
            float tabX = cx - totalTabW * 0.5f;
            const float tabY = 60f;

            UIFactory.SetTopLeft((RectTransform)statsTabLeaderboardButton.transform, tabX, tabY, tabW, tabH);
            UIFactory.SetTopLeft((RectTransform)statsTabBirdsButton.transform, tabX + tabW + tabGap, tabY, tabW, tabH);
            UIFactory.SetTopLeft((RectTransform)statsTabMissionsButton.transform, tabX + (tabW + tabGap) * 2f, tabY, tabW, tabH);

            UIFactory.SetTopLeftCentered((RectTransform)statsBackButton.transform, cx - 160f, Screen.height - 100f, 320f, 80f);

            ReflowStatsLeaderboardTab(cx);
            ReflowStatsBirdsTab(cx);
            ReflowStatsMissionsTab(cx);
        }

        private void ReflowStatsLeaderboardTab(float cx)
        {
            // 폰트 40, 줄 높이 50, 간격 56
            float y = 160f;
            for (int i = 0; i < MaxLeaderboardLines; i++)
            {
                UIFactory.SetTopLeftCentered((RectTransform)leaderboardLines[i].transform, cx - 400f, y, 800f, 50f);
                y += 56f;
            }
        }

        private void ReflowStatsBirdsTab(float cx)
        {
            float sw = Screen.width;

            // 코인 패널 — 메인 메뉴와 동일한 우상단 위치/크기
            const float coinW = 320f, coinH = 80f;
            UIFactory.SetTopLeft(statsCoinPanelRect, sw - coinW - 80f, 80f, coinW, coinH);

            // 새 아이콘 줄 — 병아리 바구니 아래, 겹치지 않게 충분한 간격
            float sh = Screen.height;
            float birdBasketY = GetBirdScreenY(sh);
            const float basketGap = 180f;

            var birds = BirdPool.All;
            const float iconSize = 90f, spacing = 20f;
            float totalW = birds.Length * iconSize + (birds.Length - 1) * spacing;
            float startX = cx - totalW * 0.5f;
            float iconsY = birdBasketY + basketGap;

            for (int i = 0; i < birds.Length; i++)
            {
                float x = startX + i * (iconSize + spacing);
                UIFactory.SetTopLeft(birdIconRects[i], x, iconsY, iconSize, iconSize);
                UIFactory.SetTopLeft((RectTransform)birdSelectionBorders[i].transform, x - 4f, iconsY - 4f, iconSize + 8f, iconSize + 8f);
            }

            // 새 이름 (아이콘 아래)
            float nameY = iconsY + iconSize + 14f;
            UIFactory.SetTopLeftCentered((RectTransform)birdNameText.transform, cx - 360f, nameY, 720f, 44f);

            // 스킬 설명 (이름 아래)
            float skillY = nameY + 44f + 6f;
            UIFactory.SetTopLeftCentered((RectTransform)birdSkillText.transform, cx - 360f, skillY, 720f, 40f);

            // 닉네임 + reroll — 병아리 머리 위 중앙 정렬
            const float nickW = 380f, rerollW = 90f, rowGap = 10f;
            float nickTotalW = nickW + rowGap + rerollW;
            float nickStartX = cx - nickTotalW * 0.5f; // 화면 중앙 정렬
            float nickY = birdBasketY - 72f - 160f; // 바구니(머리) 위로 충분히 올림
            UIFactory.SetTopLeft((RectTransform)nicknameField.transform, nickStartX, nickY, nickW, 72f);
            UIFactory.SetTopLeft((RectTransform)rerollButton.transform, nickStartX + nickW + rowGap, nickY, rerollW, 72f);

            // 알 구매 / 새를 모두 모았어요 (닉네임 아래)
            float eggY = nickY + 72f + 14f;
            UIFactory.SetTopLeftCentered((RectTransform)eggButton.transform, cx - 200f, eggY, 400f, 72f);

            // 부화 메시지 (알 버튼 아래)
            UIFactory.SetTopLeftCentered((RectTransform)hatchText.transform, cx - 320f, eggY + 72f + 10f, 640f, 54f);
        }

        private void ReflowStatsMissionsTab(float cx)
        {
            float sw = Screen.width;
            // 헤더 — 탭 버튼(y=60, h=72) 바로 아래 20px 간격
            const float headerY = 60f + 72f + 20f; // = 152f
            UIFactory.SetTopLeftCentered((RectTransform)dailyHeaderText.transform, cx - 320f, headerY, 640f, 56f);
            // 미션 행 — 헤더 아래 중앙 정렬
            const float listW = 330f;
            float y = headerY + 56f + 16f;
            for (int i = 0; i < MaxDailyMissionLines; i++)
            {
                UIFactory.SetTopLeftCentered((RectTransform)dailyLines[i].transform, cx - listW * 0.5f, y, listW, 56f);
                y += 64f;
            }
        }

        // Build*()에서 한 번만 설정되고 그 뒤로 안 건드리는 라벨들 — 언어가
        // 바뀌면 여기서 한꺼번에 다시 씀. 로그인 상태나 회원가입 흐름처럼
        // 언어 말고 다른 상태에도 의존하는 라벨(예: 아이디/비번 제출 버튼의
        // "로그인"/"회원가입" 라벨)은 RefreshContent() 쪽에서 처리.
        private void RefreshStaticLabels()
        {
            // 플레이 버튼: ▶ 접두사로 즉각적인 액션 느낌 강조
            playTodayButtonText.text = "▶  " + Localization.Get("menu.playToday");
            playButtonText.text      = "▶  " + Localization.Get("menu.playStandard");
            // 아이콘 버튼: 작은 정사각형이라 짧은 텍스트만 들어감
            settingsButtonText.text  = Localization.Current == Language.Korean ? "설정" : "Config";
            statsButtonText.text     = Localization.Current == Language.Korean ? "기록" : "Stats";
            howToPlayButtonText.text = Localization.Current == Language.Korean ? "도움" : "Help";

            // 오늘의 미션 패널
            if (todayMissionsBannerText != null)
                todayMissionsBannerText.text = Localization.Current == Language.Korean ? "· 오늘의 미션 ·" : "· Daily Missions ·";
            if (todayMissionsBackButtonText != null)
                todayMissionsBackButtonText.text = Localization.Current == Language.Korean ? "홈" : "Home";

            // 일반 플레이 정보 패널
            if (standardInfoBackButtonText != null)
                standardInfoBackButtonText.text = Localization.Current == Language.Korean ? "홈" : "Home";
            if (standardInfoNestHeaderText != null)
                standardInfoNestHeaderText.text = Localization.Current == Language.Korean ? "다음 둥지 목표:" : "For the next nest:";
            if (standardInfoFooterText != null)
                standardInfoFooterText.text = Localization.Current == Language.Korean ? "일반 모드에서는 Perk가 적용되지 않습니다!" : "No Perks in Standard mode!";

            musicLabelText.text = Localization.Get("settings.music");
            sfxLabelText.text = Localization.Get("settings.sfx");
            languageToggleText.text = Localization.Current == Language.Korean ? "English" : "한국어";
            logoutButtonText.text = Localization.Get("auth.logoutButton");
            authEntryButtonText.text = Localization.Get("settings.accountEntry");
            authChoiceLoginButtonText.text = Localization.Get("auth.loginButton");
            authChoiceSignupButtonText.text = Localization.Get("auth.signupButton");
            authChoiceBackButtonText.text = Localization.Get("menu.back");

            authLoginIdLabelText.text = Localization.Get("auth.loginIdLabel");
            authPasswordLabelText.text = Localization.Get("auth.passwordLabel");
            authCredentialsBackButtonText.text = Localization.Get("menu.back");

            signupNicknameTitleText.text = Localization.Get("settings.nicknameStepTitle");
            signupNicknameRerollButtonText.text = Localization.Get("start.nicknameReroll");
            signupNicknameDoneButtonText.text = Localization.Get("settings.nicknameStepDone");

            // 현재 슬라이드 텍스트 갱신 (언어 변경 시 현재 페이지 내용 유지)
            RefreshHowToPlayPage();

            statsTabLeaderboardText.text = Localization.Get("stats.tabLeaderboard");
            statsTabBirdsText.text = Localization.Get("stats.tabBirds");
            statsTabMissionsText.text = Localization.Get("stats.tabMissions");
            statsBackButtonText.text = Localization.Get("menu.back");

            dailyHeaderText.text = Localization.Get("start.dailyMissionsHeader");
            rerollButtonText.text = Localization.Get("start.nicknameReroll");
        }

        private void RefreshContent()
        {
            if (SaveSystem.Instance != null && SaveSystem.Instance.BestScore > 0)
            {
                bestText.gameObject.SetActive(true);
                bestText.text = $"Best: {SaveSystem.Instance.BestScore:N0}";
            }
            else
            {
                bestText.gameObject.SetActive(false);
            }

            // 메인 메뉴 코인 카운터 갱신
            if (mainMenuCoinText != null)
                mainMenuCoinText.text = wallet != null ? $"● {wallet.Coins:N0}" : "● 0";

            // 메인 메뉴 닉네임 갱신
            if (mainMenuNicknameText != null && profile != null)
                mainMenuNicknameText.text = profile.Nickname;

            switch (currentPanel)
            {
                case Panel.TodayMissions:
                    RefreshTodayMissions();
                    break;
                case Panel.StandardInfo:
                    RefreshStandardInfo();
                    break;
                case Panel.Settings:
                    RefreshSettings();
                    break;
                case Panel.Stats:
                    RefreshStats();
                    break;
            }
        }

        private void RefreshStandardInfo()
        {
            if (standardInfoCoinText != null)
                standardInfoCoinText.text = wallet != null ? $"● {wallet.Coins:N0}" : "● 0";

            // 현재 배수 값 표시
            if (standardInfoMultiplierLabelText != null)
                standardInfoMultiplierLabelText.text = "Nest Multiplier";
            if (standardInfoMultiplierValueText != null)
            {
                int mult = GameManager.Instance != null ? GameManager.Instance.Multiplier : 10;
                standardInfoMultiplierValueText.text = $"Score X{mult}";
            }

            if (nestMultiplier == null) return;
            var missions = nestMultiplier.ActiveMissions;
            for (int i = 0; i < standardInfoGoalRects.Length; i++)
            {
                if (i >= missions.Length)
                {
                    standardInfoGoalRects[i].gameObject.SetActive(false);
                    continue;
                }
                standardInfoGoalRects[i].gameObject.SetActive(true);
                float progress = nestMultiplier.GetProgress(missions[i]);
                bool done = progress >= missions[i].Target;

                standardInfoGoalTexts[i].text = missions[i].Description;
                standardInfoGoalStatusTexts[i].text = done ? "O" : "?";
                standardInfoGoalStatusImages[i].color = done
                    ? new Color(0.20f, 0.60f, 0.25f, 1f)   // 완료: 초록
                    : new Color(0.60f, 0.60f, 0.60f, 0.3f); // 미완료: 반투명 회색
            }
        }

        private void RefreshTodayMissions()
        {
            if (todayMissionsCoinText != null)
                todayMissionsCoinText.text = wallet != null ? $"● {wallet.Coins:N0}" : "● 0";

            if (dailyMissions == null) return;
            var missions = dailyMissions.ActiveMissions;
            for (int i = 0; i < todayMissionRowRects.Length; i++)
            {
                if (i >= missions.Length)
                {
                    todayMissionRowRects[i].gameObject.SetActive(false);
                    continue;
                }
                todayMissionRowRects[i].gameObject.SetActive(true);
                bool done = i < dailyMissions.Completed.Length && dailyMissions.Completed[i];
                int prog  = i < dailyMissions.Progress.Length  ? dailyMissions.Progress[i]  : 0;

                // 미션 텍스트: 설명 + 진행 상황
                string desc = missions[i].Description;
                if (!done && missions[i].Target > 1)
                    desc += $"  ({prog}/{missions[i].Target})";
                todayMissionRowTexts[i].text = desc;

                // 완료 여부: 완료=진한 갈색 원 "O", 미완료=반투명 회색 원 "?"
                todayMissionStatusTexts[i].text  = done ? "O" : "?";
                todayMissionStatusImages[i].color = done
                    ? new Color(0.55f, 0.28f, 0.16f, 1f)
                    : new Color(0.70f, 0.70f, 0.70f, 0.35f);
            }
        }

        private void RefreshSettings()
        {
            bool loggedIn = auth != null && auth.IsLoggedIn;
            accountStatusText.gameObject.SetActive(loggedIn);
            logoutButton.gameObject.SetActive(loggedIn);
            authEntryButton.gameObject.SetActive(!loggedIn);
            if (loggedIn) accountStatusText.text = auth.ServerNickname;

            if (currentSettingsView == SettingsView.Credentials)
                authSubmitButtonText.text = isSignupFlow ? Localization.Get("auth.signupButton") : Localization.Get("auth.loginButton");
        }

        private void RefreshStats()
        {
            // 활성 탭: 짙은 갈색 / 비활성 탭: 반투명 갈색 — 버튼 외형 명확히 구분
            var activeColor   = new Color(0.42f, 0.29f, 0.12f, 1.00f);
            var inactiveColor = new Color(0.42f, 0.29f, 0.12f, 0.40f);
            statsTabLeaderboardBg.color = currentStatsTab == StatsTab.Leaderboard ? activeColor : inactiveColor;
            statsTabBirdsBg.color = currentStatsTab == StatsTab.Birds ? activeColor : inactiveColor;
            statsTabMissionsBg.color = currentStatsTab == StatsTab.Missions ? activeColor : inactiveColor;

            switch (currentStatsTab)
            {
                case StatsTab.Leaderboard:
                    RefreshLeaderboard();
                    break;
                case StatsTab.Birds:
                    if (wallet != null)
                    {
                        coinsText.gameObject.SetActive(true);
                        coinsText.text = $"Coins: {wallet.Coins:N0}";
                    }
                    RefreshBirdRow();
                    break;
                case StatsTab.Missions:
                    RefreshDailyMissions();
                    break;
            }
        }

        private void RefreshBirdRow()
        {
            if (collection == null) return;

            var birds = BirdPool.All;
            for (int i = 0; i < birds.Length; i++)
            {
                bool owned = collection.IsOwned(birds[i].Id);
                bool selected = collection.SelectedBirdId == birds[i].Id;

                birdSelectionBorders[i].gameObject.SetActive(selected);
                birdButtons[i].image.color = owned ? Color.white : new Color(0.35f, 0.35f, 0.35f, 0.85f);
                birdLockTexts[i].gameObject.SetActive(!owned);
            }

            var selectedBird = collection.SelectedBird;
            birdNameText.text = selectedBird.Name;
            // 스킬 설명을 별도 텍스트에 표시 (Perk 없는 기본 새는 빈 칸)
            birdSkillText.text = selectedBird.Perk == PerkType.None ? "" : selectedBird.PerkDescription;

            bool allOwned = collection.OwnedBirdIds.Count >= BirdPool.All.Length;
            eggButton.interactable = !allOwned;
            eggButtonText.text = allOwned
                ? Localization.Get("start.eggButtonAllOwned")
                : string.Format(Localization.Get("start.eggButtonBuy"), BirdPool.EggCostCoins);

            if (hatchMessageTimeLeft > 0f)
            {
                hatchText.gameObject.SetActive(true);
                hatchText.text = hatchMessage;
            }
            else
            {
                hatchText.gameObject.SetActive(false);
            }
        }

        private void RefreshDailyMissions()
        {
            if (dailyMissions == null) return;

            var missions = dailyMissions.ActiveMissions;
            for (int i = 0; i < MaxDailyMissionLines; i++)
            {
                if (i >= missions.Length) { dailyLines[i].gameObject.SetActive(false); continue; }

                dailyLines[i].gameObject.SetActive(true);
                bool done = dailyMissions.Completed[i];
                dailyLines[i].color = done ? new Color(0.15f, 0.45f, 0.1f) : new Color(0.15f, 0.08f, 0.05f);
                string mark = done ? "O" : $"{dailyMissions.Progress[i]}/{missions[i].Target}";
                dailyLines[i].text = $"{missions[i].Description} ({mark})";
            }
        }

        private void RefreshLeaderboard()
        {
            if (leaderboard == null) return;

            var defaultColor = new Color(0.15f, 0.08f, 0.05f);
            var nicknameColor = new Color(0.75f, 0.45f, 0.05f);
            int line = 0;

            bool loggedIn = auth != null && !string.IsNullOrEmpty(auth.ServerNickname);

            // 닉네임: 서버 닉네임 우선, 없으면 로컬 닉네임.
            string playerNick = loggedIn ? auth.ServerNickname
                : (profile != null ? profile.Nickname : "-");

            // 점수 소스: 로그인 유저는 serverScores(DB), 비로그인은 로컬 TopScores.
            // serverScores가 아직 조회 중이면(null) 로컬 기록을 임시로 보여줌.
            IReadOnlyList<int> localScores = leaderboard.TopScores;
            bool usingServerScores = loggedIn && serverScores != null;
            // 배열을 IReadOnlyList로 직접 사용할 수 없어서 아래에서 인덱서로 접근
            int scoreCount = usingServerScores ? serverScores.Length : localScores.Count;
            System.Func<int, int> getScore = usingServerScores
                ? (i => serverScores[i])
                : (i => localScores[i]);
            if (scoreCount == 0)
            {
                leaderboardLines[line].gameObject.SetActive(true);
                leaderboardLines[line].color = defaultColor;
                leaderboardLines[line].text = (loggedIn && serverScores == null && serverScoresFetchInFlight)
                    ? Localization.Get("leaderboard.loading")
                    : Localization.Get("leaderboard.empty");
                line++;
            }
            else
            {
                for (int i = 0; i < scoreCount && line < MaxLeaderboardLines; i++, line++)
                {
                    leaderboardLines[line].gameObject.SetActive(true);
                    leaderboardLines[line].color = defaultColor;
                    leaderboardLines[line].text = $"{i + 1}.  {getScore(i):N0}  {playerNick}";
                }
            }

            // "나의 기록" 섹션 -- 로그인한 유저에게만 표시(서버에 저장된 누적치).
            // 비로그인이면 이 섹션 전체가 숨겨짐.
            if (loggedIn)
            {
                if (line < MaxLeaderboardLines)
                {
                    leaderboardLines[line].gameObject.SetActive(true);
                    leaderboardLines[line].color = nicknameColor;
                    string levelStr = playerLevel != null ? $" · Lv.{playerLevel.Level}" : "";
                    leaderboardLines[line].text = $"★ {auth.ServerNickname}{levelStr}";
                    line++;
                }
                if (line < MaxLeaderboardLines)
                {
                    leaderboardLines[line].gameObject.SetActive(true);
                    leaderboardLines[line].color = defaultColor;
                    leaderboardLines[line].text = string.Format(Localization.Get("leaderboard.totalSlides"), auth.ServerTotalSlides)
                        + "  " + string.Format(Localization.Get("leaderboard.totalRuns"), auth.ServerTotalRuns);
                    line++;
                }
            }

            for (; line < MaxLeaderboardLines; line++)
                leaderboardLines[line].gameObject.SetActive(false);
        }
    }
}
