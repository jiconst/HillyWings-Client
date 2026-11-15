using System;

namespace HillyWings
{
    // HillyWings-Server 요청/응답 DTO, JsonUtility로 역직렬화(로컬 저장
    // 시스템과 같은 방식 — Meta/SaveData.cs 참고, 새 JSON 라이브러리 불필요).
    // JsonUtility는 이름 변환 없이 정확한 이름으로 필드를 매핑하므로,
    // 서버 JSON 키(FastAPI/Pydantic)에 맞춰 일반 C# PascalCase 대신 snake_case.

    [Serializable]
    public class SignupRequest
    {
        public string login_id;
        public string password;
    }

    [Serializable]
    public class LoginRequest
    {
        public string login_id;
        public string password;
    }

    [Serializable]
    public class TokenResponse
    {
        public string access_token;
        public string token_type;
        public string nickname;
        public int user_level;
        public int coins;
        public int total_slides;
        public int total_runs;
    }

    [Serializable]
    public class MeResponse
    {
        public string login_id;
        public string nickname;
        public int user_level;
        public int coins;
        public int total_slides;
        public int total_runs;
        public string created_at;
    }

    [Serializable]
    public class NicknameResponse
    {
        public string nickname;
    }

    [Serializable]
    public class NicknameSetRequest
    {
        public string nickname;
    }

    [Serializable]
    public class RankingEntry
    {
        public int rank;
        public string nickname;
        public int score;
        public string achieved_at;
    }

    [Serializable]
    public class RankingResponse
    {
        public string period;
        public RankingEntry[] entries;
    }

    [Serializable]
    public class MyRankResponse
    {
        public string period;
        public int rank; // 서버가 null 반환 시(이 기간 내 점수 없음) 0 — RankingService 주석 참고
        public int best_score;
    }

    // 런 종료 결과 -- DayOverScreen → AuthService.SubmitScore()가 사용.
    [Serializable]
    public class ScoreSubmitRequest
    {
        public int score;
        public int island;
        public int great_slides;
    }

    // 코인 동기화 -- CoinWallet이 현재 보유 코인 총액을 PUT /auth/coins로 보냄.
    [Serializable]
    public class CoinSyncRequest
    {
        public int coins;
    }

    [Serializable]
    public class CoinResponse
    {
        public int coins;
    }

    // GET /scores/me 응답 -- 이 유저 본인의 개인 최고 기록 Top-N.
    [Serializable]
    public class UserScoreEntry
    {
        public int score;
        public int island;
        public int great_slides;
        public string created_at;
    }

    [Serializable]
    public class UserScoresResponse
    {
        public UserScoreEntry[] scores;
    }

    // "총 이동한 거리값을 가지고 레벨업" 요청 -- 클라이언트는 누적 거리만
    // 보내고, 레벨은 서버가 공유 레벨 테이블(level_ranges.json, 유니티도
    // 같은 파일을 갖고 있음 -- Meta/LevelConfig.cs)로 다시 계산해서 돌려줌.
    [Serializable]
    public class LevelSyncRequest
    {
        public float total_distance;
    }

    [Serializable]
    public class LevelResponse
    {
        public int user_level;
    }
}
