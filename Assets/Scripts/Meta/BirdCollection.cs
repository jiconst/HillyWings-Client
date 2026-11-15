using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HillyWings
{
    // 보유 새 + 선택된 새, SaveSystem.Data.ownedBirdIds/selectedBirdId로 저장.
    // 모든 사람은 기본(무료) 새만 보유하고 시작. 싱글톤 아님 — 다른 시스템
    // (BirdVisual, BirdController, SlideJudge, FeverSystem, CoinSpawner)이
    // Configure를 통해 참조를 받아 선택된 새의 Perk를 읽음.
    public class BirdCollection : MonoBehaviour
    {
        public IReadOnlyList<string> OwnedBirdIds { get; private set; } = new List<string>();
        public string SelectedBirdId { get; private set; } = BirdPool.DefaultBirdId;
        public BirdDefinition SelectedBird => BirdPool.Find(SelectedBirdId);

        public event Action OnSelectionChanged;
        public event Action OnCollectionChanged;

        private CoinWallet wallet;

        public void Configure(CoinWallet walletRef)
        {
            wallet = walletRef;

            var data = SaveSystem.Instance != null ? SaveSystem.Instance.Data : null;
            if (data == null)
            {
                OwnedBirdIds = new List<string> { BirdPool.DefaultBirdId };
                SelectedBirdId = BirdPool.DefaultBirdId;
                return;
            }

            if (data.ownedBirdIds == null || data.ownedBirdIds.Length == 0)
            {
                data.ownedBirdIds = new[] { BirdPool.DefaultBirdId };
                data.selectedBirdId = BirdPool.DefaultBirdId;
                SaveSystem.Instance.Save();
            }

            OwnedBirdIds = new List<string>(data.ownedBirdIds);
            SelectedBirdId = string.IsNullOrEmpty(data.selectedBirdId) ? BirdPool.DefaultBirdId : data.selectedBirdId;
        }

        public bool IsOwned(string id) => OwnedBirdIds.Contains(id);

        public void Select(string id)
        {
            if (!IsOwned(id) || id == SelectedBirdId) return;
            SelectedBirdId = id;
            Persist();
            OnSelectionChanged?.Invoke();
        }

        // 부화한 새 반환. 코인 부족 또는 모든 새 보유 시 null (이 경우 알 비용 소모 안 됨).
        public BirdDefinition? BuyEgg()
        {
            var unowned = BirdPool.All.Where(b => !IsOwned(b.Id)).ToArray();
            if (unowned.Length == 0) return null;
            if (!wallet.SpendCoins(BirdPool.EggCostCoins)) return null;

            var hatched = unowned[UnityEngine.Random.Range(0, unowned.Length)];
            var list = new List<string>(OwnedBirdIds) { hatched.Id };
            OwnedBirdIds = list;
            Persist();
            OnCollectionChanged?.Invoke();
            return hatched;
        }

        private void Persist()
        {
            if (SaveSystem.Instance == null) return;
            var data = SaveSystem.Instance.Data;
            data.ownedBirdIds = OwnedBirdIds.ToArray();
            data.selectedBirdId = SelectedBirdId;
            SaveSystem.Instance.Save();
        }
    }
}
