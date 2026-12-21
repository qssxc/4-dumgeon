using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 모든 포션의 베이스 (abstract). 포션 공통 기본값(겉모습 그룹/투척/스택/미감정)을 잡아 두고,
    /// 마시기는 Drink로 서브클래스에 맡긴다. 던지기는 ConsumableData 기본(효과 없음)을 따른다.
    /// </summary>
    public abstract class PotionData : ConsumableData
    {
        protected PotionData()
        {
            // 새 에셋을 만들 때의 기본값 (이미 저장된 에셋 값은 그대로 유지됨)
            itemType = ItemType.Potion;
            appearanceGroup = "Potion";
            identifiedByDefault = false;
            throwable = true;
            stackable = true;
            maxStack = 9;
        }

        public sealed override void Consume(PlayerController user, ItemInstance item) => Drink(user, item);

        /// <summary>마셨을 때의 효과.</summary>
        protected abstract void Drink(PlayerController user, ItemInstance item);
    }
}
