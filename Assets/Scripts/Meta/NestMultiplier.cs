using System;
using UnityEngine;

namespace HillyWings
{
    // 스펙: 런마다 목표 3개 뽑기. 3개 모두 달성 시 모든 미래 런의 시작 섬 배수에
    // +1 영구 추가(저장됨). 실패해도 현재 보너스 유지 — 감소 없음.
    //
    // 원래 스펙의 세 번째 예시 목표("1번 섬에서 5000점")를 단순화:
    // 특정 섬에 국한된 점수 소계를 추적하려면 ScoreManager에 새 상태가
    // 필요해서, "이번 런에서 5000점 획득"으로 단순화함. 조용히 삭제하지 않고
    // 여기에 명시적으로 기록.
    //
    // 목표 평가는 Day Over 시 한 번, 그 런의 살아있는 통계
    // (SlideJudge/FeverSystem/CloudSpawner/ScoreManager/GameManager) 기준 —
    // 해당 시스템들이 이미 전체 런 수치를 보관하므로 별도 진행 추적 불필요.
    public class NestMultiplier : MonoBehaviour
    {
        private const int PickCount = 3;

        private GameManager gameManager;
        private SlideJudge slideJudge;
        private FeverSystem fever;
        private CloudSpawner cloudSpawner;
        private ScoreManager score;

        public MissionDefinition[] ActiveMissions { get; private set; } = new MissionDefinition[0];
        public int Bonus { get; private set; }

        public event Action<bool[]> OnRunEvaluated; // per-mission pass/fail, in ActiveMissions order

        public void Configure(GameManager gameManagerRef, SlideJudge slideJudgeRef, FeverSystem feverRef, CloudSpawner cloudSpawnerRef, ScoreManager scoreRef)
        {
            gameManager = gameManagerRef;
            slideJudge = slideJudgeRef;
            fever = feverRef;
            cloudSpawner = cloudSpawnerRef;
            score = scoreRef;

            Bonus = SaveSystem.Instance != null ? SaveSystem.Instance.Data.nestMultiplierBonus : 0;
            gameManager.NestBonus = Bonus;

            gameManager.OnRunStart += RollMissions;
            gameManager.OnRunEnd += EvaluateRunEnd;
            RollMissions();
        }

        private void OnDestroy()
        {
            if (gameManager == null) return;
            gameManager.OnRunStart -= RollMissions;
            gameManager.OnRunEnd -= EvaluateRunEnd;
        }

        // GameManager.OnRunEnd 구독 — 이 런의 통계가 아직 살아 있을 때(State가 DayOver가 되기 직전) 발생.
        private void EvaluateRunEnd()
        {
            var results = new bool[ActiveMissions.Length];
            bool allPassed = true;
            for (int i = 0; i < ActiveMissions.Length; i++)
            {
                results[i] = GetProgress(ActiveMissions[i]) >= ActiveMissions[i].Target;
                allPassed &= results[i];
            }

            OnRunEvaluated?.Invoke(results);

            if (allPassed && ActiveMissions.Length > 0)
            {
                Bonus++;
                if (SaveSystem.Instance != null)
                {
                    SaveSystem.Instance.Data.nestMultiplierBonus = Bonus;
                    SaveSystem.Instance.Save();
                }
            }
        }

        public float GetProgress(MissionDefinition mission)
        {
            switch (mission.Type)
            {
                case MissionType.CloudTouchCount: return cloudSpawner.TouchCount;
                case MissionType.FeverDuration: return fever.LongestDuration;
                case MissionType.ScoreReached: return score.Score;
                case MissionType.GreatSlideCount: return slideJudge.TotalSlides;
                case MissionType.ReachIsland: return gameManager.Island;
                default: return 0f;
            }
        }

        private void RollMissions()
        {
            // 풀 복사본에 Fisher-Yates 적용, 처음 PickCount개를 선택.
            var pool = (MissionDefinition[])MissionPool.Nest.Clone();
            for (int i = pool.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int count = Mathf.Min(PickCount, pool.Length);
            ActiveMissions = new MissionDefinition[count];
            Array.Copy(pool, ActiveMissions, count);

            // 이전 런 평가에서 새 보너스가 적용됐을 수 있음 — 매 런 시작 시 동기화.
            gameManager.NestBonus = Bonus;
        }
    }
}
