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

        private AudioClip coinClip, speedClip, greatSlideClip, feverClip, cloudClip, islandClip, launchClip, clickClip, dayOverClip, bgmClip, yahoClip;
        // "녹색공을 먹었을때는 병아리 삐약거리는 사운드와 함께 정말 병아리가
        // 날아가는 듯한 사운드" 요청 -- 두 클립을 같이 재생(Play()를 두 번
        // 호출하면 각각 다른 sfxSources 슬롯을 잡아서 자연스럽게 겹쳐 들림).
        private AudioClip skyFlightChirpClip, skyFlightWhooshClip;

        private BirdController bird;
        private SlideJudge slideJudge;
        private FeverSystem fever;
        private CoinSpawner coinSpawner;
        private CloudSpawner cloudSpawner;
        private SkyOrbSpawner skyOrbSpawner;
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
            coinClip = ProceduralAudio.Chime("SFX_Coin", new[] { 1046.5f, 1568f }, 0.06f, 0.35f);
            speedClip = ProceduralAudio.Sweep("SFX_Speed", 500f, 1400f, 0.25f, 0.4f);
            greatSlideClip = ProceduralAudio.Chime("SFX_GreatSlide", new[] { 784f, 987.8f, 1174.7f }, 0.08f, 0.35f);
            feverClip = ProceduralAudio.Chime("SFX_Fever", new[] { 523.3f, 659.3f, 784f, 1046.5f }, 0.09f, 0.4f);
            cloudClip = ProceduralAudio.Tone("SFX_Cloud", 1318.5f, 0.3f, 0.25f, 0.02f, 0.6f);
            islandClip = ProceduralAudio.Chime("SFX_Island", new[] { 659.3f, 830.6f, 1046.5f }, 0.1f, 0.4f);
            yahoClip = ProceduralAudio.Yaho("SFX_Yaho");
            launchClip = ProceduralAudio.Sweep("SFX_Launch", 300f, 900f, 0.18f, 0.3f);
            clickClip = ProceduralAudio.NoiseBurst("SFX_Click", 0.05f, 0.25f);
            dayOverClip = ProceduralAudio.Chime("SFX_DayOver", new[] { 587.3f, 493.9f, 392f }, 0.35f, 0.3f);

            // Sky Flight 오브 픽업: 병아리 "삐약-삐약" 하는 빠른 4음 치프(chirp) +
            // 훨씬 길고 상승하는 스윕(launchClip의 0.18초짜리 발사음보다 훨씬
            // 길게, 1초에 걸쳐 낮은 데서 높은 데로) -- "정말 날아가는" 느낌.
            skyFlightChirpClip = ProceduralAudio.Chime("SFX_SkyFlightChirp", new[] { 2200f, 1800f, 2400f, 2000f }, 0.07f, 0.4f);
            skyFlightWhooshClip = ProceduralAudio.Sweep("SFX_SkyFlightWhoosh", 250f, 1100f, 1.0f, 0.3f);

            // Resources/Audio/BGM/bensound-cute 에서 실제 BGM을 로드,
            // 없으면 절차적 합성 BGM으로 폴백
            bgmClip = Resources.Load<AudioClip>("Audio/BGM/bensound-cute");
            if (bgmClip == null)
            {
                Debug.LogWarning("[AudioManager] Assets/Resources/Audio/BGM/bensound-cute.mp3 를 찾지 못했습니다. 절차적 BGM으로 폴백합니다.");
                bgmClip = ProceduralAudio.GameBGM("BGM_Main");
            }
            bgmSource.clip = bgmClip;
        }

        public void Configure(BirdController birdRef, SlideJudge slideJudgeRef, FeverSystem feverRef, CoinSpawner coinSpawnerRef, CloudSpawner cloudSpawnerRef, SkyOrbSpawner skyOrbSpawnerRef, GameManager gameManagerRef, DayCycle dayCycleRef)
        {
            bird = birdRef;
            slideJudge = slideJudgeRef;
            fever = feverRef;
            coinSpawner = coinSpawnerRef;
            cloudSpawner = cloudSpawnerRef;
            skyOrbSpawner = skyOrbSpawnerRef;
            gameManager = gameManagerRef;
            dayCycle = dayCycleRef;

            bird.OnLaunch += HandleLaunch;
            slideJudge.OnGreatSlide += HandleGreatSlide;
            fever.OnFeverStart += HandleFeverStart;
            coinSpawner.OnCoinCollected += HandleCoin;
            coinSpawner.OnSpeedCoinCollected += HandleSpeedCoin;
            cloudSpawner.OnCloudTouched += HandleCloudTouch;
            skyOrbSpawner.OnOrbCollected += HandleSkyFlight;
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
            if (skyOrbSpawner != null) skyOrbSpawner.OnOrbCollected -= HandleSkyFlight;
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
        private void HandleSkyFlight()
        {
            Play(skyFlightChirpClip);
            Play(skyFlightWhooshClip);
        }
        private void HandleIslandAdvanced(int island)
        {
            Play(islandClip);
            Play(yahoClip); // 섬 전환 "야호!" 환호성
        }
        private void HandleDayOver() => Play(dayOverClip);

        private void HandleRunStart()
        {
            if (!bgmSource.isPlaying) bgmSource.Play();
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
