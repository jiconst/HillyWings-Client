using UnityEngine;

namespace HillyWings
{
    // 팔레트 테이블(IslandPalette, 하늘/밤 색상)을 hilly-wings.html 원본과
    // 동일한 hex 문자열로 작성할 수 있게 해주는 얇은 래퍼 —
    // 직접 float으로 변환하는 것보다 원본 대조와 나중 수정이 훨씬 쉬움.
    public static class ColorUtil
    {
        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }
    }
}
