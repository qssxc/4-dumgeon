using UnityEngine;

namespace DungeonCore
{
    /// <summary>강화 주문서. effectAmount = 강화 수치 (0이면 +1).</summary>
    [CreateAssetMenu(menuName = "Dungeon/Scroll/Enchant", fileName = "NewEnchantScroll")]
    public class EnchantScrollData : ItemTargetScrollData
    {
        public override string TargetPrompt => "강화할 장비를 고르세요";

        public override bool CanTarget(ItemInstance candidate) => candidate.data.IsEquipment;

        protected override void Affect(ItemInstance target)
        {
            target.enhanceLevel += AmountOr(1);
            MessageLog.Post($"{target.DisplayName}이(가) 빛나며 강해졌다.", MessageLog.Good);
        }
    }
}
