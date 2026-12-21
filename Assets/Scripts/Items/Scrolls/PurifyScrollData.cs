using UnityEngine;

namespace DungeonCore
{
    /// <summary>정화 주문서. 소지품(착용 장비 포함) 전체의 저주를 푼다.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Scroll/Purify", fileName = "NewPurifyScroll")]
    public class PurifyScrollData : ScrollData
    {
        public override void Consume(PlayerController user, ItemInstance item)
        {
            // 착용 중인 장비도 인벤토리에 들어 있으므로 인벤토리만 훑으면 된다
            int purified = 0;
            foreach (var owned in user.Inventory.Items)
            {
                if (!owned.data.IsEquipment) continue;
                if (owned.isCursed) { owned.isCursed = false; purified++; }
                owned.curseKnown = true; // 정화했으니 이제 저주가 없다는 걸 안다
            }

            if (purified > 0)
                MessageLog.Post($"정화의 빛이 퍼지며 {purified}개 장비의 저주가 풀렸다.", MessageLog.Good);
            else
                MessageLog.Post("정화의 빛이 퍼졌지만 저주받은 물건은 없었다.");
        }
    }
}
