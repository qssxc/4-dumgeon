using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 정화 포션. 범위 안의 모든 장판(화염/냉기/독/마비 가스)을 걷어낸다.
    /// 마시면 자기 주변을 정화하고, 추가로 effectDuration 턴 동안 가스(독/마비) 면역.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Purity", fileName = "NewPurityPotion")]
    public class PurityPotionData : AreaPotionData
    {
        public PurityPotionData() { radius = 2; }

        protected override void Drink(PlayerController user, ItemInstance item)
        {
            base.Drink(user, item); // 자기 주변 정화 (AreaPotionData 공통 흐름)

            int turns = DurationOr(15);
            user.Combatant.Status.ApplyGasImmunity(turns);
            MessageLog.Post($"숨결이 맑아졌다. {turns}턴 동안 가스에 면역.", MessageLog.Good);
        }

        protected override void Affect(TileEffectManager tiles, Vector2Int center, int radius, ITurnActor instigator, bool drunk)
        {
            int removed = tiles.ClearArea(center, radius);
            MessageLog.Post(removed > 0 ? "주변의 공기가 정화되었다." : "주변이 잠시 맑게 빛났다.", MessageLog.Good);
        }
    }
}
