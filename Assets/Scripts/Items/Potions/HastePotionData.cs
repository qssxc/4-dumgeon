using UnityEngine;

namespace DungeonCore
{
    /// <summary>신속 포션. effectAmount = 속도 증가량, effectDuration = 지속 턴 수.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Haste", fileName = "NewHastePotion")]
    public class HastePotionData : PotionData
    {
        protected override void Drink(PlayerController user, ItemInstance item)
        {
            user.Combatant.ApplyHaste(effectAmount, effectDuration);
            MessageLog.Post($"{effectDuration}턴 동안 속도 +{effectAmount}", MessageLog.Good);
        }
    }
}
