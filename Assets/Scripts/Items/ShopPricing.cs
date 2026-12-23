using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 상점 판매가 계산. ItemData.price가 0이면 타입별 기본가를 쓰고,
    /// 층이 깊을수록 비싸지며, 장비 강화 수치만큼 가산(약화면 할인)된다.
    /// </summary>
    public static class ShopPricing
    {
        public static int BasePrice(ItemData data)
        {
            if (data == null) return 0;
            if (data.price > 0) return data.price;
            return data.itemType switch
            {
                ItemType.Weapon => 60,
                ItemType.Armor => 60,
                ItemType.Ring => 100,
                ItemType.Potion => 30,
                ItemType.Scroll => 30,
                ItemType.Wand => 80,
                ItemType.Food => 15,
                _ => 20,
            };
        }

        /// <param name="depthScaling">층이 1 깊어질 때마다 붙는 가산율 (0.1 = 층당 +10%).</param>
        public static int PriceFor(ItemInstance item, int depth, float depthScaling)
        {
            if (item == null) return 0;
            float p = BasePrice(item.data);
            p *= 1f + Mathf.Max(0f, depthScaling) * Mathf.Max(0, depth - 1);
            p *= Mathf.Max(0.5f, 1f + 0.2f * item.enhanceLevel); // +1당 +20%, 최소 반값
            return Mathf.Max(1, Mathf.RoundToInt(p * item.quantity));
        }
    }
}
