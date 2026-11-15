using UnityEngine;

namespace HillyWings
{
    // "형용사 + 병아리 + 숫자" 형식의 무작위 닉네임 (예: "용감한 병아리123" /
    // "BraveChick123"). 신규 플레이어마다, 그리고 시작 화면에서 "리롤" 할 때마다
    // 새로 생성. 단어 목록은 생성 시점의 언어(Localization.Current)를 따름 —
    // 이후 플레이어가 언어를 바꿔도 닉네임은 변하지 않음(ID이지 UI 텍스트가
    // 아님). 명시적 리롤 또는 수동 편집으로만 변경.
    public static class NicknameGenerator
    {
        private static readonly string[] KoreanAdjectives =
        {
            "용감한", "날쌘", "졸린", "배고픈", "행복한", "씩씩한", "포근한", "엉뚱한", "느긋한", "반짝이는"
        };

        private static readonly string[] EnglishAdjectives =
        {
            "Brave", "Swift", "Sleepy", "Hungry", "Happy", "Bold", "Cozy", "Silly", "Chill", "Shiny"
        };

        public static string Generate()
        {
            int number = Random.Range(0, 1000);
            if (Localization.Current == Language.Korean)
            {
                string adj = KoreanAdjectives[Random.Range(0, KoreanAdjectives.Length)];
                return $"{adj} 병아리{number}";
            }
            else
            {
                string adj = EnglishAdjectives[Random.Range(0, EnglishAdjectives.Length)];
                return $"{adj}Chick{number}";
            }
        }
    }
}
