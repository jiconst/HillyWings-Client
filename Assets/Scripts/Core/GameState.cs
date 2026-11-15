namespace HillyWings
{
    // Start: 타이틀 화면 대기 중(새가 가만히 있음, 아무 입력이나 하면 시작).
    // Playing: 정상 게임플레이 — 물리/스크롤/점수/스폰 전부 동작.
    // DayOver: 낮 타이머 만료, 최종 통계 화면 표시.
    public enum GameState
    {
        Start,
        Playing,
        DayOver
    }
}
