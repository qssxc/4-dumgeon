using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 마비 가스 포션. 범위에 마비 가스 장판 (위에 있는 동안 마비가 계속 갱신되어 행동 불가).
    /// effectDuration = 가스 지속 턴 수. 마비 턴 수 자체는 TileEffectManager에서 공통으로 설정.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Paralytic", fileName = "NewParalyticPotion")]
    public class ParalyticPotionData : TilePotionData
    {
        protected override int DefaultDuration => 4;

        protected override string DrinkMessage => "마비 가스가 터져 나왔다!";
        protected override string ThrowMessage => "마비 가스가 퍼졌다!";

        protected override void PlaceTiles(TileEffectManager tiles, Vector2Int center, int radius, int duration, ITurnActor instigator)
            => tiles.ParalyticArea(center, radius, duration, instigator);
    }
}
