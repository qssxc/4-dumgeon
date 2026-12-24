using UnityEngine;

namespace DungeonCore
{
    /// <summary>감정 주문서. 대상 아이템의 정체와, 장비면 강화 수치·저주 여부를 공개한다.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Scroll/Identify", fileName = "NewIdentifyScroll")]
    public class IdentifyScrollData : ItemTargetScrollData
    {
        public override string TargetPrompt => "감정할 아이템을 고르세요";

        // 정체를 모르거나, 장비인데 강화 수치나 저주 여부를 아직 모르는 것
        public override bool CanTarget(ItemInstance candidate) =>
            !candidate.IsIdentified || (candidate.data.IsEquipment && !(candidate.enhanceKnown && candidate.curseKnown));

        protected override void Affect(ItemInstance target)
        {
            string before = target.DisplayName;
            target.Identify();
            if (target.data.IsEquipment) target.RevealEquipment();
            string curse = target.data.IsEquipment ? (target.isCursed ? " 저주받은 물건이다!" : " 저주는 없다.") : "";
            MessageLog.Post($"{before}의 정체는 {target.DisplayName}.{curse}", MessageLog.Highlight);
        }
    }
}
