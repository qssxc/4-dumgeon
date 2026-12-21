using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 부양 포션. effectDuration 턴 동안 떠올라 함정을 밟지 않는다.
    /// 효과가 끝나 내려앉을 때 그 칸에 함정이 있으면 발동한다. (장판/가스는 그대로 받는다)
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Levitation", fileName = "NewLevitationPotion")]
    public class LevitationPotionData : BuffPotionData
    {
        protected override string DrinkMessage => "몸이 공중으로 떠올랐다! ({0}턴)";

        protected override void Apply(PlayerController user, StatusEffects status, int turns)
            => status.ApplyLevitation(turns);
    }
}
