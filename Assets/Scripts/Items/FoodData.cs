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
            MessageLog.Post($"{Josa.EulReul(item.DisplayName)} 먹었다.", MessageLog.Good);
            user.Hunger.Eat(effectAmount); // "배가 부르다"가 먹었다는 메시지 뒤에 나오도록 나중에
        }
    }
}
