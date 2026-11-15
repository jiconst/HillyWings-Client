using System;
using UnityEngine;

namespace HillyWings
{
    // 스펙: 하루 미션 3개, 완료 시 각 100코인, DateTime.Today가 바뀌면 리셋.
    // 진행 상황은 같은 날 여러 런 및 앱 재시작에 걸쳐 유지(SaveSystem.Data) —
    // 런 하나에 국한되는 NestMultiplier와 다름. 미션은 하루에 한 번만 뽑힘
    // (날짜 문자열을 시드로 써서 같은 날 앱 재시작 시 같은 미션이 나옴) —
    // 다른 시스템이 발생시키는 게임플레이 이벤트를 구독해서 진행 추적.
    public class DailyMissions : MonoBehaviour
    {
        private const int MissionCount = 3;
        [SerializeField] private int coinReward = 100;

        public MissionDefinition[] ActiveMissions { get; private set; } = new MissionDefinition[0];
        public int[] Progress { get; private set; } = new int[0];
        public bool[] Completed { get; private set; } = new bool[0];

        public event Action<int> OnMissionCompleted; // index into ActiveMissions

        private CoinWallet wallet;

        public void Configure(CoinWallet walletRef, SlideJudge slideJudge, FeverSystem fever, CoinSpawner coinSpawner, CloudSpawner cloudSpawner, GameManager gameManager)
        {
            wallet = walletRef;

            LoadOrRollForToday();

            slideJudge.OnGreatSlide += (streak, gained) => AddProgress(MissionType.GreatSlideCount, 1);
            fever.OnFeverStart += () => AddProgress(MissionType.FeverTriggerCount, 1);
            coinSpawner.OnCoinCollected += () => AddProgress(MissionType.CollectCoins, 1);
            cloudSpawner.OnCloudTouched += () => AddProgress(MissionType.CloudTouchCount, 1);
            gameManager.OnIslandAdvanced += island => SetBest(MissionType.ReachIsland, island);
        }

        private void LoadOrRollForToday()
        {
            string today = DateTime.Today.ToString("yyyy-MM-dd");
            var data = SaveSystem.Instance != null ? SaveSystem.Instance.Data : null;

            if (data != null && data.dailyMissionDate == today && data.dailyMissionTypes.Length == MissionCount)
            {
                ActiveMissions = new MissionDefinition[MissionCount];
                Progress = (int[])data.dailyMissionProgress.Clone();
                Completed = (bool[])data.dailyMissionCompleted.Clone();
                for (int i = 0; i < MissionCount; i++)
                {
                    var type = (MissionType)data.dailyMissionTypes[i];
                    ActiveMissions[i] = FindDefinition(type);
                }
                return;
            }

            // 새 날(또는 최초 실행): 리롤. 날짜로 시드 고정 — 같은 날 앱 재시작해도 같은 미션 3개.
            var rng = new System.Random(today.GetHashCode());
            var pool = (MissionDefinition[])MissionPool.Daily.Clone();
            for (int i = pool.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int count = Mathf.Min(MissionCount, pool.Length);
            ActiveMissions = new MissionDefinition[count];
            Array.Copy(pool, ActiveMissions, count);
            Progress = new int[count];
            Completed = new bool[count];

            Persist(today);
        }

        private MissionDefinition FindDefinition(MissionType type)
        {
            foreach (var m in MissionPool.Daily)
                if (m.Type == type) return m;
            return default;
        }

        private void AddProgress(MissionType type, int amount)
        {
            bool changed = false;
            for (int i = 0; i < ActiveMissions.Length; i++)
            {
                if (Completed[i] || ActiveMissions[i].Type != type) continue;
                Progress[i] += amount;
                changed = true;
                CheckCompletion(i);
            }
            if (changed) Persist(DateTime.Today.ToString("yyyy-MM-dd"));
        }

        private void SetBest(MissionType type, int value)
        {
            bool changed = false;
            for (int i = 0; i < ActiveMissions.Length; i++)
            {
                if (Completed[i] || ActiveMissions[i].Type != type) continue;
                if (value > Progress[i])
                {
                    Progress[i] = value;
                    changed = true;
                }
                CheckCompletion(i);
            }
            if (changed) Persist(DateTime.Today.ToString("yyyy-MM-dd"));
        }

        private void CheckCompletion(int index)
        {
            if (Completed[index] || Progress[index] < ActiveMissions[index].Target) return;
            Completed[index] = true;
            wallet.AddCoins(coinReward);
            OnMissionCompleted?.Invoke(index);
        }

        private void Persist(string today)
        {
            if (SaveSystem.Instance == null) return;
            var data = SaveSystem.Instance.Data;
            data.dailyMissionDate = today;
            data.dailyMissionTypes = new int[ActiveMissions.Length];
            for (int i = 0; i < ActiveMissions.Length; i++) data.dailyMissionTypes[i] = (int)ActiveMissions[i].Type;
            data.dailyMissionProgress = (int[])Progress.Clone();
            data.dailyMissionCompleted = (bool[])Completed.Clone();
            SaveSystem.Instance.Save();
        }
    }
}
