using System;
using UnityEngine;

namespace HillyWings
{
    // Fever의 타이머/배수 상태만 소유 — 언제 Fever가 시작돼야 하는지는 모름
    // (그건 SlideJudge가 스트릭 기반으로 결정). 참조: 5초 기본, 활성 중 Great
    // Slide마다 +2.5초, 최대 20초, 점수 2배.
    public class FeverSystem : MonoBehaviour
    {
        [SerializeField] private float baseDuration = 5f;
        [SerializeField] private float extendPerSlide = 2.5f;
        [SerializeField] private float maxDuration = 20f;
        [SerializeField] private float multiplierWhenActive = 2f;

        public bool IsActive { get; private set; }
        public float TimeRemaining { get; private set; }
        public float Multiplier => IsActive ? multiplierWhenActive : 1f;

        // 이번 런에서 단일 Fever 활성 최장 시간 — Day Over 통계 화면용(참조: "LONGEST FEVER").
        public float LongestDuration { get; private set; }
        private float sessionElapsed;

        public event Action OnFeverStart;
        public event Action OnFeverEnd;

        private BirdCollection collection;

        // BirdCollection이 생기면(M6) 연결 — FeverDurationBonus Perk를 기본 지속시간과
        // 상한 양쪽에 적용(그래야 긴 Fever 체인이 maxDuration에 닿아도 보너스가 낭비 안 됨).
        public void SetCollection(BirdCollection collectionRef) => collection = collectionRef;

        private float PerkBonus => collection != null && collection.SelectedBird.Perk == PerkType.FeverDurationBonus
            ? collection.SelectedBird.PerkValue
            : 0f;

        private void Start()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnRunStart += HandleRunStart;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnRunStart -= HandleRunStart;
        }

        public void TriggerOrExtend()
        {
            if (!IsActive)
            {
                IsActive = true;
                TimeRemaining = baseDuration + PerkBonus;
                sessionElapsed = 0f;
                OnFeverStart?.Invoke();
            }
            else
            {
                TimeRemaining = Mathf.Min(maxDuration + PerkBonus, TimeRemaining + extendPerSlide);
            }
        }

        public void EndImmediately()
        {
            if (!IsActive) return;
            IsActive = false;
            TimeRemaining = 0f;
            LongestDuration = Mathf.Max(LongestDuration, sessionElapsed);
            OnFeverEnd?.Invoke();
        }

        private void Update()
        {
            if (!IsActive) return;
            TimeRemaining -= Time.deltaTime;
            sessionElapsed += Time.deltaTime;
            if (TimeRemaining <= 0f) EndImmediately();
        }

        private void HandleRunStart()
        {
            IsActive = false;
            TimeRemaining = 0f;
            LongestDuration = 0f;
            sessionElapsed = 0f;
        }
    }
}
