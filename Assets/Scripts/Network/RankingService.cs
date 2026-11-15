using System;
using UnityEngine;

namespace HillyWings
{
    // HillyWings-Server의 /rankings 엔드포인트 래퍼. 싱글톤 아님,
    // AuthService와 같은 이유. GetRankings는 공개(랭킹 조회에 로그인 불필요);
    // GetMyRank는 AuthService 로그인 선행 필요(그렇지 않으면 서버 401 —
    // 호출 전 AuthService.IsLoggedIn 확인 필요).
    //
    // UI 소비(Day Over 랭킹 패널)는 추후 작업 — 이 클래스는 HTTP 호출만 래핑.
    public class RankingService : MonoBehaviour
    {
        public const string PeriodDaily = "daily";
        public const string PeriodWeekly = "weekly";
        public const string PeriodAllTime = "alltime";

        private ApiClient api;

        public void Configure(ApiClient apiClient)
        {
            api = apiClient;
        }

        public void GetRankings(string period, int limit, Action<ApiClient.ApiResult<RankingResponse>> callback)
        {
            api.Get($"/rankings?period={period}&limit={limit}", callback);
        }

        // 결과의 rank <= 0은 "이 기간 내 기록된 점수 없음"을 의미
        // (서버는 그 경우 두 필드 모두 null 반환; JsonUtility는 nullable int
        // 미지원이라 0 — 원래 불가능한 순위값 — 을 센티넬로 사용; ApiModels.cs 참고).
        public void GetMyRank(string period, Action<ApiClient.ApiResult<MyRankResponse>> callback)
        {
            api.Get($"/rankings/me?period={period}", callback);
        }

        // 이 유저 본인의 개인 최고 기록 Top-N -- 기록(Stats > 리더보드) 탭에서
        // 로그인 유저에게 서버 점수를 보여줄 때 사용(StartScreen.RefreshLeaderboard).
        public void GetMyScores(int limit, Action<ApiClient.ApiResult<UserScoresResponse>> callback)
        {
            api.Get($"/scores/me?limit={limit}", callback);
        }
    }
}
