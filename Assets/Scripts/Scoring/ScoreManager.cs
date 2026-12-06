using System;
using UnityEngine;

namespace HillyWings
{
    // 참조: addScore(n) { let gain = n; if (feverActive) gain *= 2;
    // score += Math.round(gain); } — fever 2배 적용은 각 호출 지점이 아닌
    // 단일 진입점인 여기서 처리. 섬 점프 보너스(50 * mult * 0.1)도 수집.
    // 프로젝트 관례에 따라 싱글톤.
    public class ScoreManager : MonoBehaviour
    {
        public static ScoreManager Instance { get; private set; }

        public int Score { get; private set; }
        public event Action<int> OnScoreChanged;

        private FeverSystem fever;

        private void Awake()
        {
            Instance = this;
        }

        public void Configure(FeverSystem feverRef)
        {
            fever = feverRef;
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnIslandAdvanced += HandleIslandAdvanced;
                GameManager.Instance.OnRunStart += HandleRunStart;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnIslandAdvanced -= HandleIslandAdvanced;
                GameManager.Instance.OnRunStart -= HandleRunStart;
            }
        }

        public void AddScore(float baseAmount)
        {
            float gain = baseAmount * (fever != null ? fever.Multiplier : 1f);
            Score += Mathf.RoundToInt(gain);
            OnScoreChanged?.Invoke(Score);
        }

        private void HandleIslandAdvanced(int island)
        {
            // 점수 스케일 ×10 적용 — 슬라이드/거리 점수와 비례하도록 ×0.1 제거
            AddScore(50f * GameManager.Instance.Multiplier);
        }

        private void HandleRunStart()
        {
            Score = 0;
            OnScoreChanged?.Invoke(Score);
        }
    }
}
