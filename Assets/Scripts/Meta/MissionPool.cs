namespace HillyWings
{
    // DailyMissions(하루 단위 누적)와 NestMultiplier(런 단위, Day Over 시
    // 살아있는 통계 기준 1회 평가)의 공통 미션 어휘. 원래 스펙의 "버블 트램폴린"은
    // 미구현이라 양쪽 풀에서 제외 — 여기 있는 미션은 모두 이미 존재하는 통계에 매핑.
    //
    // ScriptableObject 에셋 아닌 순수 C# 데이터: 이 프로젝트는 처음부터 끝까지
    // 완전 코드 주도(Play 버튼만 눌러도 에디터 수동 설정 불필요)라, 에디터 없이
    // .asset YAML을 손으로 작성하면 깨지기 쉬움. 에디터 내 콘텐츠 제작 워크플로가
    // 생기면 ScriptableObject로 재검토 가능.
    public enum MissionType
    {
        FeverTriggerCount,
        ReachIsland,
        CollectCoins,
        GreatSlideCount,
        CloudTouchCount,
        ScoreReached,
        FeverDuration
    }

    public struct MissionDefinition
    {
        public MissionType Type;
        public int Target;

        // 고정 문자열이 아닌 읽는 시점에 현지화(Localization.Current는 시작 화면
        // 언어 토글로 언제든 바뀔 수 있음). 포맷 템플릿은 Type만으로 키를 구성하고
        // Target은 이미 파라미터로 들어가므로(Localization의 mission.* 항목 참고),
        // (Type, Target) 조합마다 테이블 항목 없이도 모든 Target 값에 동작.
        public string Description => string.Format(Localization.Get($"mission.{Type}"), Target);

        public MissionDefinition(MissionType type, int target)
        {
            Type = type;
            Target = target;
        }
    }

    public static class MissionPool
    {
        public static readonly MissionDefinition[] Daily =
        {
            new MissionDefinition(MissionType.FeverTriggerCount, 3),
            new MissionDefinition(MissionType.ReachIsland, 6),
            new MissionDefinition(MissionType.CollectCoins, 50),
            new MissionDefinition(MissionType.GreatSlideCount, 20),
            new MissionDefinition(MissionType.CloudTouchCount, 5),
        };

        public static readonly MissionDefinition[] Nest =
        {
            new MissionDefinition(MissionType.CloudTouchCount, 3),
            new MissionDefinition(MissionType.FeverDuration, 5),
            new MissionDefinition(MissionType.ScoreReached, 5000),
            new MissionDefinition(MissionType.GreatSlideCount, 10),
            new MissionDefinition(MissionType.ReachIsland, 3),
        };
    }
}
