using UnityEngine;

namespace DungeonCore
{
    /// <summary>모든 주문서의 베이스 (abstract). 주문서 공통 기본값을 잡아 두고, 읽기 효과는 Consume으로 서브클래스에 맡긴다.</summary>
    public abstract class ScrollData : ConsumableData
    {
        protected ScrollData()
        {
            // 새 에셋을 만들 때의 기본값 (이미 저장된 에셋 값은 그대로 유지됨)
            itemType = ItemType.Scroll;
            appearanceGroup = "Scroll";
            identifiedByDefault = false;
            stackable = true;
            maxStack = 9;
        }
    }
}
