using System;
using UnityEngine;

namespace HillyWings
{
    // 플레이어 로컬 닉네임 보유, SaveSystem.Data.nickname으로 저장.
    // 싱글톤 아님(프로젝트 관례상 GameManager/ScoreManager/SaveSystem만 허용) —
    // StartScreen이 Configure를 통해 참조. 최초 실행 시 NicknameGenerator로
    // 자동 생성; 이후 시작 화면에서 명시적 리롤 또는 수동 편집으로만 변경.
    //
    // 범위 결정: 닉네임은 시작 화면에 표시하지만 개별 리더보드 행에는 붙이지 않음 —
    // 로컬 Top 10은 모두 같은 단일 플레이어 런이라 모든 행에 같은 이름을 붙여도
    // 정보가 없음. 공유/온라인 리더보드로 발전하면 그때 재검토.
    public class PlayerProfile : MonoBehaviour
    {
        public string Nickname { get; private set; } = "";

        public event Action OnNicknameChanged;

        public void Configure()
        {
            var data = SaveSystem.Instance != null ? SaveSystem.Instance.Data : null;
            if (data != null && !string.IsNullOrEmpty(data.nickname))
            {
                Nickname = data.nickname;
                return;
            }

            Nickname = NicknameGenerator.Generate();
            Persist();
        }

        public void Reroll()
        {
            Nickname = NicknameGenerator.Generate();
            Persist();
            OnNicknameChanged?.Invoke();
        }

        // 공백 제거 및 길이 제한 — 무분별한 붙여넣기로 UI 레이아웃이 무너지지 않도록.
        // 빈 입력은 빈 이름을 허용하는 대신 무시.
        public void SetNickname(string nickname)
        {
            nickname = (nickname ?? string.Empty).Trim();
            if (nickname.Length == 0 || nickname == Nickname) return;
            if (nickname.Length > 16) nickname = nickname.Substring(0, 16);

            Nickname = nickname;
            Persist();
            OnNicknameChanged?.Invoke();
        }

        private void Persist()
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.nickname = Nickname;
            SaveSystem.Instance.Save();
        }
    }
}
