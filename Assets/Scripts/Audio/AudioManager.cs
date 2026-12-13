using UnityEngine;

namespace HillyWings
{
    // ProceduralAudio.cs에서 절차적으로 합성한 클립을 게임플레이 이벤트와
    // UI 버튼 클릭에 재생하고, 간단한 루프 앰비언트 패드를 흘린다.
    // 싱글톤이 아님(프로젝트 규칙상 GameManager/ScoreManager/SaveSystem만 싱글톤) —
    // 다른 시스템과 마찬가지로 Configure로 연결한다. 게임플레이 사운드는 각 시스템이
    // 이미 노출하는 이벤트를 구독(HUD/DailyMissions와 같은 패턴). UI 클릭은
    // 버튼 이벤트가 별도로 없어서 StartScreen/DayOverScreen이 PlayClick()을 직접 호출.
    public class AudioManager : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.10f;
        [SerializeField] private int sfxSourceCount = 6;

        private AudioSource[] sfxSources;
        private int nextSfxSource;
        private AudioSource bgmSource;

        private AudioClip coinClip, speedClip, greatSlideClip, feverClip, cloudClip, islandClip, launchClip, clickClip, dayOverClip, menuBgmClip, gameBgmClip, yahoClip;
        private BirdController bird;
        private SlideJudge slideJudge;
        private FeverSystem fever;
        private CoinSpawner coinSpawner;
        private CloudSpawner cloudSpawner;
        private GameManager gameManager;
        private DayCycle dayCycle;

        // 설정 화면에서 슬라이더로 조절 가능한 볼륨. sfxVolume/bgmVolume은 아직
        // 직렬화 필드로 남겨서 인스펙터 초기값 용도로만 쓰고, 실제 재생 볼륨은
        // 저장된 값(LoadSavedVolumes)이 로드된 뒤 값을 그대로 씀.
        public float MusicVolume => bgmVolume;
        public float SfxVolume => sfxVolume;

        public void SetMusicVolume(float value)
        {
            bgmVolume = Mathf.Clamp01(value);
            if (bgmSource != null) bgmSource.volume = bgmVolume;
            PersistVolumes();
        }

        public void SetSfxVolume(float value)
        {
            sfxVolume = Mathf.Clamp01(value);
            PersistVolumes();
        }

        private void LoadSavedVolumes()
        {
            if (SaveSystem.Instance == null) return;
            var data = SaveSystem.Instance.Data;
            bgmVolume = data.musicVolume;
            sfxVolume = data.sfxVolume;
        }

        private void PersistVolumes()
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.musicVolume = bgmVolume;
            SaveSystem.Instance.Data.sfxVolume = sfxVolume;
            SaveSystem.Instance.Save();
        }

        private void Awake()
        {
            // 오디오 소스를 만들기 전에 저장된 볼륨부터 불러와야 bgmSource.volume에
            // 인스펙터 기본값이 아니라 저장된 값이 반영됨.
            LoadSavedVolumes();

            sfxSources = new AudioSource[sfxSourceCount];
            for (int i = 0; i < sfxSourceCount; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                sfxSources[i] = src;
            }

            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.volume = bgmVolume;

            BuildClips();
        }

        private void BuildClips()
        {
            coinClip      = ProceduralAudio.Chime("SFX_Coin", new[] { 1046.5f, 1568f }, 0.06f, 0.35f);
            speedClip     = ProceduralAudio.Sweep("SFX_Speed", 500f, 1400f, 0.25f, 0.4f);
            greatSlideClip = ProceduralAudio.Chime("SFX_GreatSlide", new[] { 784f, 987.8f, 1174.7f }, 0.08f, 0.35f);
            feverClip     = ProceduralAudio.Chime("SFX_Fever", new[] { 523.3f, 659.3f, 784f, 1046.5f }, 0.09f, 0.4f);
            cloudClip     = ProceduralAudio.Tone("SFX_Cloud", 1318.5f, 0.3f, 0.25f, 0.02f, 0.6f);
            islandClip    = ProceduralAudio.Chime("SFX_Island", new[] { 659.3f, 830.6f, 1046.5f }, 0.1f, 0.4f);
            yahoClip = Resources.Load<AudioClip>("Audio/BGM/yoohoo");
            if (yahoClip == null)
            {
                Debug.LogWarning("[AudioManager] yoohoo.mp3 를 찾지 못했습니다. 절차적 사운드로 폴백합니다.");
                yahoClip = ProceduralAudio.Yaho("SFX_Yaho");
            }
            launchClip    = ProceduralAudio.Sweep("SFX_Launch", 300f, 900f, 0.18f, 0.3f);
            clickClip     = ProceduralAudio.NoiseBurst("SFX_Click", 0.05f, 0.25f);
            dayOverClip   = ProceduralAudio.Chime("SFX_DayOver", new[] { 587.3f, 493.9f, 392f }, 0.35f, 0.3f);

            // 메뉴 BGM: bensound-littleidea (메인화면·메뉴·데이오버 등 비게임플레이 전용)
            menuBgmClip = Resources.Load<AudioClip>("Audio/BGM/bensound-ukulele");
            if (menuBgmClip == null)
                Debug.LogWarning("[AudioManager] bensound-ukulele.mp3 를 찾지 못했습니다.");

            // 게임플레이 BGM: bensound-cute, 없으면 절차적 합성
            gameBgmClip = Resources.Load<AudioClip>("Audio/BGM/bensound-cute");
            if (gameBgmClip == null)
                gameBgmClip = ProceduralAudio.GameBGM("BGM_Game");
        }

        public void Configure(BirdController birdRef, SlideJudge slideJudgeRef, FeverSystem feverRef, CoinSpawner coinSpawnerRef, CloudSpawner cloudSpawnerRef, GameManager gameManagerRef, DayCycle dayCycleRef)
        {
            bird = birdRef;
            slideJudge = slideJudgeRef;
            fever = feverRef;
            coinSpawner = coinSpawnerRef;
            cloudSpawner = cloudSpawnerRef;
            gameManager = gameManagerRef;
            dayCycle = dayCycleRef;

            bird.OnLaunch += HandleLaunch;
            slideJudge.OnGreatSlide += HandleGreatSlide;
            fever.OnFeverStart += HandleFeverStart;
            coinSpawner.OnCoinCollected += HandleCoin;
            coinSpawner.OnSpeedCoinCollected += HandleSpeedCoin;
            cloudSpawner.OnCloudTouched += HandleCloudTouch;
            gameManager.OnIslandAdvanced += HandleIslandAdvanced;
            gameManager.OnRunStart += HandleRunStart;
            dayCycle.OnDayOver += HandleDayOver;
        }

        private void OnDestroy()
        {
            if (bird != null) bird.OnLaunch -= HandleLaunch;
            if (slideJudge != null) slideJudge.OnGreatSlide -= HandleGreatSlide;
            if (fever != null) fever.OnFeverStart -= HandleFeverStart;
            if (coinSpawner != null)
            {
                coinSpawner.OnCoinCollected -= HandleCoin;
                coinSpawner.OnSpeedCoinCollected -= HandleSpeedCoin;
            }
            if (cloudSpawner != null) cloudSpawner.OnCloudTouched -= HandleCloudTouch;
            if (gameManager != null)
            {
                gameManager.OnIslandAdvanced -= HandleIslandAdvanced;
                gameManager.OnRunStart -= HandleRunStart;
            }
            if (dayCycle != null) dayCycle.OnDayOver -= HandleDayOver;
        }

        // StartScreen/DayOverScreen 버튼 클릭 시 직접 호출 — 게임플레이 이벤트와 달리
        // 구독할 이벤트가 없기 때문에 직접 호출 방식을 사용한다.
        public void PlayClick() => Play(clickClip);

        private void HandleLaunch() => Play(launchClip);
        private void HandleGreatSlide(int streak, int gained) => Play(greatSlideClip);
        private void HandleFeverStart() => Play(feverClip);
        private void HandleCoin() => Play(coinClip);
        private void HandleSpeedCoin() => Play(speedClip);
        private void HandleCloudTouch() => Play(cloudClip);
        private void HandleIslandAdvanced(int island)
        {
            Play(islandClip);
            Play(yahoClip); // 섬 전환 "야호!" 환호성
        }
        private void HandleDayOver() => Play(dayOverClip);

        private void Start()
        {
            // 앱 시작 시 첫 화면은 메인 메뉴이므로 메뉴 BGM을 즉시 재생
            PlayBgm(menuBgmClip);
        }

        private void Update()
        {
            if (gameManager == null) return;
            // 게임 상태에 따라 BGM 클립을 자동 전환
            AudioClip desired = gameManager.State == GameState.Playing ? gameBgmClip : menuBgmClip;
            PlayBgm(desired);
        }

        // 현재 재생 중인 클립과 다를 때만 교체하여 불필요한 재시작을 막음
        private void PlayBgm(AudioClip clip)
        {
            if (clip == null) return;
            if (bgmSource.clip == clip)
            {
                if (!bgmSource.isPlaying) bgmSource.Play();
                return;
            }
            bgmSource.clip = clip;
            bgmSource.Play();
        }

        private void HandleRunStart()
        {
            // BGM 전환은 Update()의 상태 감지로 처리 — 별도 조치 불필요
        }

        private void Play(AudioClip clip)
        {
            if (clip == null) return;
            var src = sfxSources[nextSfxSource];
            nextSfxSource = (nextSfxSource + 1) % sfxSources.Length;
            src.PlayOneShot(clip, sfxVolume);
        }
    }
}
