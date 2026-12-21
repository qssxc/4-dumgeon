using UnityEngine;

namespace DungeonCore
{
    /// <summary>힘 포션. effectAmount = 영구 공격력 증가량.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Strength", fileName = "NewStrengthPotion")]
    public class StrengthPotionData : PotionData
    {
        protected override void Drink(PlayerController user, ItemInstance item)
        {
            var c = user.Combatant;
            c.AddPermanentAttack(effectAmount);
            MessageLog.Post($"공격력이 영구적으로 {effectAmount} 상승 (현재 {c.attack})", MessageLog.Good);
        }
    }
}
