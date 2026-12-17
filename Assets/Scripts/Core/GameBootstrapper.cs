using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace HillyWings
{
    // 현재 마일스톤 슬라이스를 런타임에 연결하여 수동 씬 설정 없이 Play 가능.
    // 카메라 X 위치는 런 내내 완전히 고정 — 원본은 새/카메라가 아닌 ScrollX로
    // 월드를 스크롤. orthographicSize(줌)는 변할 수 있고, 이제 Y 위치도 줌아웃
    // 시 위로 올라감(sky-bias), CameraZoom(M7) 참조.
    //
    // M1: 지형 + 새 물리 + 입력.
    // M2 (추가): Great Slide 스트릭 판정, Fever, 섬 진행 보너스/속도 킥
    //   (섬 로직 자체는 GameManager에 있음), 점수 HUD.
    // M3 (추가): 코인, 스피드 코인, 구름, 픽업 파티클 버스트 + 팝업.
    // M4 (추가): Start/Playing/DayOver 상태 머신, 낮 타이머 + 하늘 색조,
    //   Start/DayOver 화면, 최고 점수 저장.
    // M5 (추가): 코인 지갑, Nest Multiplier(런 단위 목표 → 시작 배수 영구 +N),
    //   데일리 미션.
    // M6 (추가): 새 컬렉션/알 가챠 + Perk, 홈 화면 새 선택,
    //   로컬 Top-10 리더보드 + 평생 통계.
    // M7 (현재까지 추가): 지면 고도 기반 카메라 줌아웃; 다이브 먼지 +
    //   Fever 별 트레일 파티클; 섬별 팔레트 하늘 그라디언트 + 해/달/별;
    //   프로시저럴 합성 SFX + 앰비언트 BGM; GC 할당 정리;
    //   OnGUI → UGUI/TextMeshPro UI (HUD/StartScreen/DayOverScreen,
    //   그래서 EventSystem도 여기서 생성); 패럴랙스 배경 언덕 + 잔디 tuft.
    // Post-M7 (원래 스펙, M1-M7 계획의 일부 아님):
    //   한국어/영어 현지화(Core/Localization.cs), 자동 생성·리롤·수동 편집
    //   가능한 플레이어 닉네임(Meta/PlayerProfile.cs, Meta/NicknameGenerator.cs).
    //   선택적 온라인 계정 레이어(Network/ApiClient.cs, AuthService.cs,
    //   RankingService.cs) — 별도 백엔드(~/src/HillyWings-Server, FastAPI + MySQL,
    //   해당 README 참고)와 통신. 로그인하면 온라인 점수 랭킹 잠금 해제,
    //   계정 없이도 게임은 항상 100% 오프라인 동작.
    public class GameBootstrapper : MonoBehaviour
    {
        [SerializeField] private float viewHeight = 720f;
        [SerializeField] private int terrainSeed = 0; // 0 = 런마다 무작위
        // 서버 주소는 HillyWings-Server/.env (SERVER_HOST, API_PORT) 에서 관리됨.
        // 에디터 시작 시 ServerConfigSync 가 ServerConfig.cs 를 자동 재생성하므로
        // 서버 주소 변경은 .env 만 수정하면 됨.
        // 테스트용 임시 오버라이드가 필요할 때만 아래 필드를 채울 것 (비워두면 ServerConfig 사용).
        [SerializeField] private string apiBaseUrlOverride = "";

        private void Awake()
        {
            // 가로 모드 강제 고정 — 세로 회전 완전 차단
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.autorotateToPortrait          = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft      = true;
            Screen.autorotateToLandscapeRight     = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        private void Start()
        {
            // 스플래시 화면을 먼저 보여주고, 끝나면 본 초기화 실행
            var splash = gameObject.AddComponent<SplashScreen>();
            splash.Show(InitGame);
        }

        private void InitGame()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
                cam = camGO.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = viewHeight * 0.5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.backgroundColor = new Color(0.98f, 0.97f, 0.85f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            // M7: 씬 전체에 EventSystem 하나 — UGUI 캔버스(HUD/StartScreen/
            // DayOverScreen)가 클릭/탭을 받도록. New Input System을 통해 라우팅
            // (이 프로젝트는 레거시 UnityEngine.Input 비활성 — InputService 참고),
            // InputSystemUIInputModule.AssignDefaultActions()로 .inputactions
            // 에셋 없이도 동작.
            var eventSystemGO = new GameObject("EventSystem");
            eventSystemGO.AddComponent<EventSystem>();
            var uiInputModule = eventSystemGO.AddComponent<InputSystemUIInputModule>();
            uiInputModule.AssignDefaultActions();

            // SaveSystem 먼저: CoinWallet/BirdCollection/Leaderboard가 자체
            // Awake/Configure에서 SaveSystem.Instance를 읽으므로 먼저 존재해야 함.
            var saveGO = new GameObject("SaveSystem");
            saveGO.AddComponent<SaveSystem>();

            // Localization.LoadSaved()는 SaveSystem.Instance가 필요하고,
            // 미션/새 설명, UI 텍스트 등이 Localization.Get()을 호출하기 전에
            // 실행돼야 함 — 그렇지 않으면 저장된 언어로 전환되기 전 몇 프레임이
            // 기본값(한국어)으로 렌더링됨.
            Localization.LoadSaved();

            var profileGO = new GameObject("PlayerProfile");
            var profile = profileGO.AddComponent<PlayerProfile>();
            profile.Configure();

            // 온라인 계정(HillyWings-Server, 별도 FastAPI/MySQL 코드베이스 —
            // ~/src/HillyWings-Server). 완전히 선택 사항: 연결 실패/불가 서버는
            // 플레이어를 로그아웃 상태로만 둠, 시작 또는 오프라인 플레이를 절대
            // 막지 않음. AuthService 클래스 주석 참고.
            var apiGO = new GameObject("ApiClient");
            var api = apiGO.AddComponent<ApiClient>();
            api.Configure(string.IsNullOrEmpty(apiBaseUrlOverride) ? ServerConfig.BaseUrl : apiBaseUrlOverride);

            var authGO = new GameObject("AuthService");
            var auth = authGO.AddComponent<AuthService>();
            auth.Configure(api);

            var rankingGO = new GameObject("RankingService");
            var ranking = rankingGO.AddComponent<RankingService>();
            ranking.Configure(api);

            if (SaveSystem.Instance != null && !string.IsNullOrEmpty(SaveSystem.Instance.Data.authToken))
                auth.ValidateStoredToken(SaveSystem.Instance.Data.authToken);

            int seed = terrainSeed != 0 ? terrainSeed : UnityEngine.Random.Range(1, int.MaxValue);
            // 새 출발 월드 X: ViewWidth × startXFraction(0.5) — GroundSampler가 이 위치에 첫 언덕 정상을 배치
            float nestX = ScreenSpace.ViewWidth(viewHeight, cam.aspect) * 0.5f;
            var gmGO = new GameObject("GameManager");
            var gm = gmGO.AddComponent<GameManager>();
            gm.Configure(viewHeight, seed, nestX);

            var terrainGO = new GameObject("Terrain");
            var terrain = terrainGO.AddComponent<TerrainGenerator>();

            var birdGO = new GameObject("Bird");
            var bird = birdGO.AddComponent<BirdController>();
            var birdVisual = birdGO.AddComponent<BirdVisual>();
            bird.Configure(cam);

            // 출발 둥지: GroundSampler가 배치한 첫 언덕 정상 위치와 동일한 nestX 사용
            var nestObjGO = new GameObject("NestObject");
            var nestObj = nestObjGO.AddComponent<NestObject>();
            nestObj.Configure(nestX, cam);

            var zoomGO = new GameObject("CameraZoom");
            var cameraZoom = zoomGO.AddComponent<CameraZoom>();
            cameraZoom.Configure(cam, bird);
            // 최대 줌 아웃 시 화면 상단을 Sky Flight 천장으로 고정
            bird.SetSkyFlightCeiling(cameraZoom.MaxZoomCeilingCanvasY);

            var feverGO = new GameObject("FeverSystem");
            var fever = feverGO.AddComponent<FeverSystem>();

            var trailParticles = birdGO.AddComponent<BirdTrailParticles>();
            trailParticles.Configure(bird, fever);

            var scoreGO = new GameObject("ScoreManager");
            var score = scoreGO.AddComponent<ScoreManager>();
            score.Configure(fever);

            var judgeGO = new GameObject("SlideJudge");
            var slideJudge = judgeGO.AddComponent<SlideJudge>();
            slideJudge.Configure(bird, fever);

            var burstGO = new GameObject("PickupBurst");
            var burst = burstGO.AddComponent<PickupBurst>();

            var coinGO = new GameObject("CoinSpawner");
            var coinSpawner = coinGO.AddComponent<CoinSpawner>();
            coinSpawner.Configure(bird, cam, burst, seed + 1);

            var cloudGO = new GameObject("CloudSpawner");
            var cloudSpawner = cloudGO.AddComponent<CloudSpawner>();
            cloudSpawner.Configure(bird, cam, burst, seed + 2);

            var dropletGO = new GameObject("DropletSpawner");
            var dropletSpawner = dropletGO.AddComponent<DropletSpawner>();
            dropletSpawner.Configure(bird, cam, burst, seed + 4);

            var balloonGO = new GameObject("BalloonSpawner");
            var balloonSpawner = balloonGO.AddComponent<BalloonSpawner>();
            balloonSpawner.Configure(bird, cam, burst, seed + 5);

            var skyOrbGO = new GameObject("SkyOrbSpawner");
            var skyOrbSpawner = skyOrbGO.AddComponent<SkyOrbSpawner>();
            skyOrbSpawner.Configure(bird, cam, burst, seed + 6);

            var dayGO = new GameObject("DayCycle");
            var dayCycle = dayGO.AddComponent<DayCycle>();
            // 속도 연동: 빠를수록 해가 느리게 움직임 (Tiny Wings 방식)
            dayCycle.Configure(bird);
            terrain.SetDayCycle(dayCycle);

            var backHillGO = new GameObject("BackgroundHill");
            var backHill = backHillGO.AddComponent<BackgroundHillGenerator>();
            backHill.SetDayCycle(dayCycle);

            var grassGO = new GameObject("GrassTufts");
            var grass = grassGO.AddComponent<GrassTuftGenerator>();
            grass.SetDayCycle(dayCycle);

            var treeGO = new GameObject("Trees");
            var trees = treeGO.AddComponent<TreeGenerator>();
            trees.SetDayCycle(dayCycle);

            var leafGO = new GameObject("LeafParticles");
            leafGO.AddComponent<LeafParticles>();

            var skyGO = new GameObject("SkyRenderer");
            var sky = skyGO.AddComponent<SkyRenderer>();
            sky.Configure(cam, dayCycle, gm);

            var skyObjectsGO = new GameObject("SkyObjects");
            var skyObjects = skyObjectsGO.AddComponent<SkyObjects>();
            skyObjects.Configure(cam, dayCycle, viewHeight);

            var walletGO = new GameObject("CoinWallet");
            var wallet = walletGO.AddComponent<CoinWallet>();
            wallet.Configure(gm, score);
            wallet.BindAuth(auth);

            var nestGO = new GameObject("NestMultiplier");
            var nest = nestGO.AddComponent<NestMultiplier>();
            nest.Configure(gm, slideJudge, fever, cloudSpawner, score);

            var dailyGO = new GameObject("DailyMissions");
            var dailyMissions = dailyGO.AddComponent<DailyMissions>();
            dailyMissions.Configure(wallet, slideJudge, fever, coinSpawner, cloudSpawner, gm);

            var collectionGO = new GameObject("BirdCollection");
            var collection = collectionGO.AddComponent<BirdCollection>();
            collection.Configure(wallet);

            bird.SetCollection(collection);
            birdVisual.SetCollection(collection);
            slideJudge.SetCollection(collection);
            fever.SetCollection(collection);
            coinSpawner.SetCollection(collection);

            var leaderboardGO = new GameObject("Leaderboard");
            var leaderboard = leaderboardGO.AddComponent<Leaderboard>();
            leaderboard.Configure(gm, score, slideJudge);

            // "총 이동한 거리값을 가지고 레벨업" — 매 런 리셋되는 gm.Island와
            // 별개로, 런이 끝나도 안 사라지는 계정 평생 누적 거리 기반 레벨.
            var playerLevelGO = new GameObject("PlayerLevel");
            var playerLevel = playerLevelGO.AddComponent<PlayerLevel>();
            playerLevel.Configure(gm, auth);

            var islandFlightGO = new GameObject("IslandFlightController");
            var islandFlight = islandFlightGO.AddComponent<IslandFlightController>();
            islandFlight.Configure(bird, dayCycle);

            var audioGO = new GameObject("AudioManager");
            var audio = audioGO.AddComponent<AudioManager>();
            audio.Configure(bird, slideJudge, fever, coinSpawner, cloudSpawner, gm, dayCycle);

            var hud = gameObject.AddComponent<HUD>();
            hud.Bind(bird, score, slideJudge, fever, gm);
            hud.BindCollectibles(coinSpawner, cloudSpawner, cam);
            hud.BindDroplet(dropletSpawner);
            hud.BindBalloon(balloonSpawner);
            hud.BindSkyOrb(skyOrbSpawner);
            hud.BindDayCycle(dayCycle);
            hud.BindMeta(nest);
            hud.BindIdentity(profile, auth);
            hud.BindLevel(playerLevel);

            var startScreen = gameObject.AddComponent<StartScreen>();
            startScreen.Bind(wallet, dailyMissions, collection, leaderboard, audio, profile, auth);
            startScreen.BindLevel(playerLevel);
            startScreen.BindRanking(ranking);
            startScreen.BindNest(nest);

            var dayOverScreen = gameObject.AddComponent<DayOverScreen>();
            dayOverScreen.Bind(score, slideJudge, cloudSpawner, fever, gm, wallet, nest, audio, auth);
        }
    }
}
