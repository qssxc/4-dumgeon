using UnityEngine;

namespace DungeonCore
{
    /// <summary>음식. effectAmount = 회복할 포만감.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Food", fileName = "NewFood")]
    public class FoodData : ConsumableData
    {
        public override void Consume(PlayerController user, ItemInstance item)
        {
            if (user.Hunger == null) return;
            int filled = user.Hunger.Eat(effectAmount);
            Debug.Log($"{item.DisplayName}을(를) 먹었다 (포만감 +{filled}, {user.Hunger.Satiety}/{user.Hunger.MaxSatiety})");
            MessageLog.Post($"{item.DisplayName}을(를) 먹었다.", MessageLog.Good);
        }
    }
}
