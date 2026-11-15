using System;

namespace HillyWings
{
    // JsonUtility 직렬화 저장 데이터 (Application.persistentDataPath).
    // 최고 점수는 의도적으로 여기 없음 — 스펙("PlayerPrefs는 최고점수만")에 따라
    // PlayerPrefs에 유지(M4, SaveSystem.BestScore).
    [Serializable]
    public class SaveData
    {
        public int coins;
        public int nestMultiplierBonus;

        // "yyyy-MM-dd"; DateTime.Today와 더 이상 일치하지 않으면 미션 리롤 + 진행 리셋.
        public string dailyMissionDate = "";
        public int[] dailyMissionTypes = new int[0]; // MissionType를 int로 캐스트
        public int[] dailyMissionProgress = new int[0];
        public bool[] dailyMissionCompleted = new bool[0];

        // M6: 새 컬렉션.
        public string[] ownedBirdIds = new string[0];
        public string selectedBirdId = "";

        // M6: 로컬 리더보드/통계.
        public int[] topScores = new int[0]; // 내림차순 정렬, 최대 10개
        public int totalSlidesAllTime;
        public int totalRuns; // "총 비행일 수" — 완료된 런 하나 = 하루 비행

        // 현지화/닉네임 기능.
        public int language; // Language enum을 int로 캐스트; 0 = 한국어(기본값)
        public string nickname = "";

        // 온라인 계정(HillyWings-Server) — 이전 로그인/회원가입의 JWT 액세스 토큰.
        // 시작 시 GET /auth/me로 재검증(AuthService.ValidateStoredToken 참고).
        // 빈 문자열이면 로그아웃 상태. 디스크의 평문 JSON은 보안 저장소가 아님;
        // 이 취미 프로젝트의 위협 모델에서는 허용 가능하나, 필요 시 향후
        // 강화 항목(Keychain/Keystore)으로 표시.
        public string authToken = "";

        // 사운드 설정 (설정 화면). 기본값은 AudioManager의 기존 SerializeField
        // 기본값(sfxVolume=0.6f, bgmVolume=0.16f)과 동일하게 맞춤 — 새 세이브
        // 파일에는 이 키가 없으므로 JsonUtility가 이 필드 초기값을 그대로
        // 씀(기존 language/nickname 필드와 같은 패턴).
        public float musicVolume = 0.16f;
        public float sfxVolume = 0.6f;

        // "총 이동한 거리값을 가지고 레벨업" 요청 -- 런이 끝날 때마다 그 런의
        // GameManager.ScrollX가 여기 누적됨(Meta/PlayerLevel.cs). 런 하나가
        // 끝나도 리셋 안 되는 계정 전체(오프라인 포함) 평생 누적치라, 매 런
        // 리셋되는 GameManager.Island/ScrollX와는 완전히 다른 값.
        public float totalDistanceTraveled;
    }
}
