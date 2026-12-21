using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 빙결 포션. 범위에 냉기 장판 (위에 있으면 둔화가 쌓이고 3스택이면 빙결).
    /// effectDuration = 장판 지속 턴 수.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Freeze", fileName = "NewFreezePotion")]
    public class FreezePotionData : TilePotionData
    {
        protected override string DrinkMessage => "주변이 냉기로 뒤덮였다!";
        protected override string ThrowMessage => "냉기가 바닥을 뒤덮었다!";

        protected override void PlaceTiles(TileEffectManager tiles, Vector2Int center, int radius, int duration, ITurnActor instigator)
            => tiles.FrostArea(center, radius, duration, instigator);
    }
}
