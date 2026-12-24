using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 무기/방어구의 티어와 강화 규칙 (픽셀던전 참고). 티어는 보스 구간마다 하나씩 올라간다 (1~5층 = 1티어, 6~10층 = 2티어 ...).
    ///   - 기본 보너스: 에셋에 적힌 값(1티어 기준) x 티어
    ///   - 강화 1당: 무기 +(티어+1)/2 (합계에서 내림), 방어구 +티어
    ///   - 반지는 티어 없이 강화 1당 +1
    /// 강화 수치에는 상한이 없다. 대신 강화 주문서 개수가 정해져 있다 (ItemSpawnTable).
    /// </summary>
    public static class EquipmentTiers
    {
        public const int Max = 4;

        public static bool HasTier(ItemType type) => type == ItemType.Weapon || type == ItemType.Armor;

        /// <summary>depth층에서 나오는 무기/방어구의 티어. floorsPerTier는 보스층 간격.</summary>
        public static int ForDepth(int depth, int floorsPerTier) =>
            floorsPerTier <= 0 ? 1 : Mathf.Clamp((depth - 1) / floorsPerTier + 1, 1, Max);

        /// <summary>티어와 강화가 반영된 보너스. 원래 없는 능력치(baseBonus 0)는 강화해도 0이다.</summary>
        public static int Bonus(ItemType type, int baseBonus, int tier, int enhance)
        {
            if (baseBonus == 0) return 0;
            return type switch
            {
                ItemType.Weapon => baseBonus * tier + Mathf.FloorToInt((tier + 1) * enhance / 2f),
                ItemType.Armor => baseBonus * tier + tier * enhance,
                _ => baseBonus + enhance,
            };
        }
    }
}
