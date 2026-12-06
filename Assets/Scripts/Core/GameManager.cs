using System;
using UnityEngine;

namespace HillyWings
{
    // 지형/물리/점수 모두가 읽고 전진시키는 런 전반 공유 상태를 소유: 월드가 얼마나
    // 스크롤됐는지, 어느 섬인지, 이식된 수식이 튜닝된 기준 뷰포트 높이.
    // 프로젝트 규칙에 따라 싱글톤(GameManager/ScoreManager/SaveSystem만 허용).
    //
    // Start/Playing/DayOver 상태 머신도 소유(M4). BeginRun()이 스크롤/섬을 리셋하고
    // 새 지형 시드를 생성한 뒤 OnRunStart를 발생 — 다른 모든 시스템(새, 점수, 스트릭,
    // Fever, 코인, 구름)은 이 이벤트를 구독해서 자체 리셋. GameManager는 그 세부를
    // 전혀 모름; 그냥 브로드캐스트만 함.
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        // 섬 하나의 길이 — 기본 속도(360) 기준 약 69초, 최고 속도(980)에서도 25초 소요.
        // GroundSampler.IslandLength / CoinField.IslandLength 와 반드시 동기화 유지.
        private const float IslandLength = 25000f;

        [SerializeField] private float viewHeight = 720f;

        public float ViewHeight => viewHeight;
        public float ScrollX { get; private set; }
        public int Island { get; private set; } = 1;
        // NestBonus(M5): 런에서 Nest Multiplier 목표 3개 완료 시 획득하는 시작 배수 영구 +N.
        // GameManager는 숫자만 보관 — NestMultiplier가 이유/저장을 소유.
        public int NestBonus { get; set; }
        public int Multiplier => 10 + NestBonus + (Island - 1) * 2;
        public GameState State { get; private set; } = GameState.Start;
        // 0~1, 다음 섬까지 얼마나 남았는지 -- HUD의 섬 진행 바("다음 판까지 얼마나
        // 가야 하는지 알 수가 없다" 피드백으로 신설)가 읽음.
        public float IslandProgress => islandDistance / IslandLength;
        // 다음 섬(스테이지)까지 남은 실제 거리(월드 유닛) -- "레벨업 기준"을
        // 눈에 보이는 숫자로 드러냄: 이 값이 0이 되는 순간(AdvanceScroll에서
        // Island가 올라가는 바로 그 조건) 레벨업. HUD의 "남은 거리" 표시가 읽음.
        public float IslandRemainingDistance => IslandLength - islandDistance;

        // 단일 공유 지형 인스턴스 — TerrainGenerator와 BirdPhysics 양쪽이 조회하여
        // 화면 언덕과 물리 지면선이 절대 어긋나지 않음(이전 섬 비동기 버그 참조).
        public GroundSampler Ground { get; private set; }

        public event Action<int> OnIslandAdvanced;
        public event Action OnRunStart;
        // 낮 타이머 만료 시 한 번 발생, State가 DayOver가 되기 전 —
        // 그 런의 모든 통계가 아직 살아있음. NestMultiplier/CoinWallet이
        // 런 종료 정산을 여기에 걸어둠.
        public event Action OnRunEnd;

        private float islandDistance;
        // 매 런 GroundSampler에 전달 — 새 출발 월드 X에 첫 언덕 정상을 배치.
        private float nestWorldX;

        private void Awake()
        {
            Instance = this;
        }

        public void Configure(float viewHeightValue, int terrainSeed, float nestX = 0f)
        {
            viewHeight   = viewHeightValue;
            nestWorldX   = nestX;
            Ground = new GroundSampler(terrainSeed, viewHeight, nestWorldX);
        }

        // TODAY 모드: UTC 날짜 기반 고정 씨앗 -- 같은 날은 세계 어디서나 같은 지형
        public static int TodaySeed()
        {
            var now = DateTime.UtcNow;
            return now.Year * 10000 + now.DayOfYear;
        }

        // seed 지정 시 해당 씨앗(TODAY 모드 등), null이면 매 런 랜덤
        public void BeginRun(int? seed = null)
        {
            ScrollX = 0f;
            Island = 1;
            islandDistance = 0f;
            int actualSeed = seed ?? UnityEngine.Random.Range(1, int.MaxValue);
            Ground = new GroundSampler(actualSeed, viewHeight, nestWorldX);
            State = GameState.Playing;
            OnRunStart?.Invoke();
        }

        // 낮 타이머가 다 됐을 때 DayCycle이 호출.
        public void EndRun()
        {
            OnRunEnd?.Invoke();
            State = GameState.DayOver;
        }

        // DayOverScreen("홈")이 호출.
        public void ReturnToStart()
        {
            State = GameState.Start;
        }

        public void AdvanceScroll(float delta)
        {
            ScrollX += delta;
            islandDistance += delta;

            if (islandDistance >= IslandLength)
            {
                islandDistance -= IslandLength;
                Island++;
                OnIslandAdvanced?.Invoke(Island);
            }
        }
    }
}
