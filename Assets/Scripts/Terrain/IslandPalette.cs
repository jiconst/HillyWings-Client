using UnityEngine;

namespace HillyWings
{
    // 참조: const PALETTES = [...] (10개), currentPalette() =
    // PALETTES[(island-1) % PALETTES.length]. hex 값은 검증된 참조와
    // 시각적으로 동일하게 유지하기 위해 hilly-wings.html에서 그대로 복사.
    public struct IslandPalette
    {
        public Color SkyTop;
        public Color SkyBottom;
        public Color HillTop;
        public Color Hill0;
        public Color Hill1;
        public Color Hill2;
        public Color Grass;
    }

    public static class IslandPalettes
    {
        public static readonly IslandPalette[] All =
        {
            // 1. 소프트 피치 크림
            Make("#fffef2", "#fff9d8", "#fcedb8", "#fad898", "#f5c27a", "#ecaa58", "#c0d870"),
            // 2. 소프트 스카이 블루
            Make("#f0fbff", "#d8f0ff", "#b8e4f8", "#90cff0", "#70b8e8", "#5898d8", "#88c8e0"),
            // 3. 소프트 코랄 살몬
            Make("#fff5f0", "#ffe0d8", "#ffc8b8", "#ffaa98", "#f88c78", "#ee6e5e", "#f0a0a0"),
            // 4. 소프트 라벤더
            Make("#f8f0ff", "#ead8ff", "#d4b8ff", "#c0a0f8", "#a888ee", "#9070e0", "#c0b0e8"),
            // 5. 소프트 민트 그린
            Make("#f0fff8", "#d0f8e8", "#a8eed0", "#88dab8", "#68c8a0", "#50b88a", "#90d8b8"),
            // 6. 소프트 웜 오렌지
            Make("#fffbf0", "#fff3c8", "#ffe8a8", "#ffd880", "#f8c460", "#ecb048", "#d0c068"),
            // 7. 소프트 로즈
            Make("#fff0f8", "#ffd8ee", "#ffb8e0", "#ff98c8", "#f878b0", "#ec5898", "#f0a0c0"),
            // 8. 소프트 틸 블루
            Make("#f0faff", "#d0ecff", "#b0d8f8", "#90c0ee", "#70a8e4", "#5890d8", "#90b8d8"),
            // 9. 소프트 실버 그레이
            Make("#f8f8fc", "#e8e8f4", "#d4d4e8", "#c0c0d8", "#a8a8c8", "#9090b8", "#b0b0d0"),
            // 10. 소프트 선샤인
            Make("#fffef0", "#fff8d0", "#fff0a8", "#ffe080", "#f8cc60", "#ecb848", "#d0c060"),
        };

        public static IslandPalette ForIsland(int island)
        {
            int index = Mathf.Max(0, island - 1) % All.Length;
            return All[index];
        }

        private static IslandPalette Make(string skyTop, string skyBottom, string hillTop, string hill0, string hill1, string hill2, string grass)
        {
            return new IslandPalette
            {
                SkyTop = ColorUtil.Hex(skyTop),
                SkyBottom = ColorUtil.Hex(skyBottom),
                HillTop = ColorUtil.Hex(hillTop),
                Hill0 = ColorUtil.Hex(hill0),
                Hill1 = ColorUtil.Hex(hill1),
                Hill2 = ColorUtil.Hex(hill2),
                Grass = ColorUtil.Hex(grass),
            };
        }
    }
}
