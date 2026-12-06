using System;
using UnityEngine;

namespace HillyWings
{
    // BirdController의 착지 이벤트를 듣고 스트릭/점수/Fever 결정으로 변환.
    // 참조: holdWasDownhill 착지 → streak++, 기본 점수 10*(mult/10),
    // streak>=3 Fever 발동/연장; 다이브 없는 착지는 스트릭 리셋 및 Fever 즉시 종료.
    public class SlideJudge : MonoBehaviour
    {
        [SerializeField] private int feverTriggerStreak = 3;
        [SerializeField] private float baseSlideScore = 100f;

        public int SlideStreak { get; private set; }
        public int TotalSlides { get; private set; }

        public event Action<int, int> OnGreatSlide; // 현재 스트릭 수, 이번 슬라이드 획득 점수
        public event Action OnStreakBroken; // 다이브 없이 착지; 스트릭 리셋됨

        private BirdController bird;
        private FeverSystem fever;
        private BirdCollection collection;

        public void Configure(BirdController birdRef, FeverSystem feverRef)
        {
            bird = birdRef;
            fever = feverRef;
            bird.OnGreatSlideLanding += HandleGreatSlide;
            bird.OnMissedLanding += HandleMiss;
        }

        // BirdCollection이 생기면(M6) 연결 — SlideScoreBonus Perk 적용.
        public void SetCollection(BirdCollection collectionRef) => collection = collectionRef;

        private void Start()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnRunStart += HandleRunStart;
        }

        private void OnDestroy()
        {
            if (bird != null)
            {
                bird.OnGreatSlideLanding -= HandleGreatSlide;
                bird.OnMissedLanding -= HandleMiss;
            }
            if (GameManager.Instance != null)
                GameManager.Instance.OnRunStart -= HandleRunStart;
        }

        private void HandleRunStart()
        {
            SlideStreak = 0;
            TotalSlides = 0;
        }

        private void HandleGreatSlide()
        {
            SlideStreak++;
            TotalSlides++;

            float mult = GameManager.Instance.Multiplier;
            float baseScore = baseSlideScore * (mult / 10f);
            if (collection != null && collection.SelectedBird.Perk == PerkType.SlideScoreBonus)
                baseScore *= 1f + collection.SelectedBird.PerkValue;
            float multiplierAtAdd = fever.Multiplier; // capture before this slide can trigger fever
            ScoreManager.Instance.AddScore(baseScore);

            if (SlideStreak >= feverTriggerStreak) fever.TriggerOrExtend();

            int gained = Mathf.RoundToInt(baseScore * multiplierAtAdd);
            OnGreatSlide?.Invoke(SlideStreak, gained);
        }

        private void HandleMiss()
        {
            bool hadStreak = SlideStreak > 0 || fever.IsActive;
            SlideStreak = 0;
            fever.EndImmediately();
            if (hadStreak) OnStreakBroken?.Invoke();
        }
    }
}
