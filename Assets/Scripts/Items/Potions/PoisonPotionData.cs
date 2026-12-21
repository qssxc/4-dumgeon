using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 독 포션. 범위에 독 장판 (위에 있을 때만 피해).
    /// effectAmount = 턴당 피해 (0이면 장판 기본값), effectDuration = 장판 지속 턴 수.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Poison", fileName = "NewPoisonPotion")]
    public class PoisonPotionData : TilePotionData
    {
        protected override string DrinkMessage => "주변에 독기가 피어올랐다!";
        protected override string ThrowMessage => "독기가 바닥에 깔렸다!";

        protected override void PlaceTiles(TileEffectManager tiles, Vector2Int center, int radius, int duration, ITurnActor instigator)
            => tiles.PoisonArea(center, radius, duration, effectAmount, instigator);
    }
}
