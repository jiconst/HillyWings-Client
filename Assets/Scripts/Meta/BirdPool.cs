using UnityEngine;

namespace HillyWings
{
    // 순수 C# 데이터, ScriptableObject 에셋 아님 — MissionPool(M5)과 같은 이유:
    // 이 프로젝트는 수동 에디터 작업 없이 완전 코드 주도로 유지하고,
    // 손으로 작성한 .asset YAML은 깨지기 쉬움.
    public enum PerkType
    {
        None,
        SlideScoreBonus,    // 모든 Great Slide 점수 +%
        FeverDurationBonus, // Fever 기본/연장 지속시간 +초
        CoinMagnet,         // 코인 픽업 감지 반경 +
        StartSpeedBonus     // 모든 런 시작 속도 +
    }

    public struct BirdDefinition
    {
        public string Id;
        public Color BodyColor;
        public Color WingColor;
        public Color BellyColor;
        public PerkType Perk;
        public float PerkValue;

        // 읽는 시점에 현지화 — MissionDefinition.Description과 같은 이유.
        public string Name => Localization.Get($"bird.{Id}");

        public string PerkDescription => Perk == PerkType.None
            ? Localization.Get("perk.none")
            : string.Format(Localization.Get($"perk.{Perk}"), Perk == PerkType.SlideScoreBonus ? PerkValue * 100f : PerkValue);

        public BirdDefinition(string id, Color body, Color wing, Color belly, PerkType perk, float perkValue)
        {
            Id = id;
            BodyColor = body;
            WingColor = wing;
            BellyColor = belly;
            Perk = perk;
            PerkValue = perkValue;
        }
    }

    public static class BirdPool
    {
        public const string DefaultBirdId = "chick_yellow";
        public const int EggCostCoins = 500;

        public static readonly BirdDefinition[] All =
        {
            new BirdDefinition("chick_yellow",
                new Color(1f, 0.86f, 0.25f), new Color(0.93f, 0.72f, 0.15f), new Color(1f, 0.97f, 0.82f),
                PerkType.None, 0f),

            new BirdDefinition("chick_red",
                new Color(0.95f, 0.35f, 0.25f), new Color(0.8f, 0.2f, 0.15f), new Color(1f, 0.85f, 0.75f),
                PerkType.SlideScoreBonus, 0.10f),

            new BirdDefinition("chick_blue",
                new Color(0.3f, 0.6f, 0.95f), new Color(0.2f, 0.45f, 0.8f), new Color(0.85f, 0.93f, 1f),
                PerkType.FeverDurationBonus, 1f),

            new BirdDefinition("chick_green",
                new Color(0.4f, 0.8f, 0.35f), new Color(0.25f, 0.6f, 0.2f), new Color(0.9f, 1f, 0.85f),
                PerkType.CoinMagnet, 20f),

            new BirdDefinition("chick_purple",
                new Color(0.65f, 0.4f, 0.9f), new Color(0.5f, 0.25f, 0.75f), new Color(0.92f, 0.85f, 1f),
                PerkType.StartSpeedBonus, 50f),
        };

        public static BirdDefinition Find(string id)
        {
            foreach (var b in All)
                if (b.Id == id) return b;
            return All[0];
        }
    }
}
