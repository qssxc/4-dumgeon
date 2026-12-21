using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 투명 포션. effectDuration 턴 동안 몬스터가 플레이어를 감지하지 못한다(배회만 함).
    /// 공격하거나 아이템을 던지면 즉시 풀린다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Invisibility", fileName = "NewInvisibilityPotion")]
    public class InvisibilityPotionData : BuffPotionData
    {
        protected override string DrinkMessage => "몸이 투명해졌다! ({0}턴, 공격하면 풀린다)";

        protected override void Apply(PlayerController user, StatusEffects status, int turns)
            => status.ApplyInvisibility(turns);
    }
}
