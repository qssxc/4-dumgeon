using UnityEngine;

namespace DungeonCore
{
    /// <summary>회복 포션. effectAmount = 회복량.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Heal", fileName = "NewHealPotion")]
    public class HealPotionData : PotionData
    {
        protected override void Drink(PlayerController user, ItemInstance item)
        {
            var c = user.Combatant;
            int healed = c.Heal(effectAmount);
            MessageLog.Post($"체력 {healed} 회복 ({c.currentHP}/{c.maxHP})", MessageLog.Good);
        }
    }
}
