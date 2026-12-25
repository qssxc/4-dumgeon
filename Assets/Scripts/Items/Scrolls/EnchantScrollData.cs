using UnityEngine;

namespace DungeonCore
{
    /// <summary>강화 주문서. effectAmount = 강화 수치 (0이면 +1). 실패도 상한도 없고, 저주받은 장비면 저주도 풀린다.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Scroll/Enchant", fileName = "NewEnchantScroll")]
    public class EnchantScrollData : ItemTargetScrollData
    {
        public override string TargetPrompt => "강화할 장비를 고르세요";

        public override bool CanTarget(ItemInstance candidate) => candidate.data.IsEquipment;

        protected override void Affect(ItemInstance target)
        {
            bool wasCursed = target.isCursed;
            target.enhanceLevel += AmountOr(1);
            target.isCursed = false;
            target.RevealEquipment();
            MessageLog.Post($"{Josa.IGa(target.DisplayName)} 빛나며 강해졌다.{(wasCursed ? " 저주도 풀렸다." : "")}", MessageLog.Good);
        }
    }
}
