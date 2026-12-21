using UnityEngine;

namespace DungeonCore
{
    /// <summary>화염 포션. 범위에 화염 장판. effectDuration = 불이 유지되는 턴 수.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Fire", fileName = "NewFirePotion")]
    public class FirePotionData : TilePotionData
    {
        public FirePotionData() { radius = 3; }

        protected override string DrinkMessage => "화염 포션을 마셔 주변이 불길에 휩싸였다!";
        protected override string ThrowMessage => "화염 포션이 깨지며 불길이 번졌다!";

        protected override void PlaceTiles(TileEffectManager tiles, Vector2Int center, int radius, int duration, ITurnActor instigator)
            => tiles.IgniteArea(center, radius, duration, instigator);
    }
}
