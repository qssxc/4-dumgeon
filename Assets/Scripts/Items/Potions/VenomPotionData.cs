using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 맹독 포션. 장판 없이 즉발 - 대상의 몸에 맹독이 남아 행동할 때마다 피해.
    /// 마시면 자기 자신만, 던지면 범위 안 모두. effectAmount = 턴당 피해, effectDuration = 지속 턴 수.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Venom", fileName = "NewVenomPotion")]
    public class VenomPotionData : AreaPotionData
    {
        private int Damage => AmountOr(2);
        private int Turns => DurationOr(5);

        // 마시면 범위가 아니라 자기 자신에게만 (자기 자신 - 처치 귀속 없음)
        protected override void Drink(PlayerController user, ItemInstance item)
        {
            user.Combatant.Status.ApplyVenom(Damage, Turns, null);
            MessageLog.Post("맹독을 마셨다! 몸에 독이 퍼진다.", MessageLog.Bad);
        }

        protected override void Affect(TileEffectManager tiles, Vector2Int center, int radius, ITurnActor instigator, bool drunk)
        {
            var hits = tiles.CombatantsInArea(center, radius);
            foreach (var hit in hits)
                hit.Status.ApplyVenom(Damage, Turns, instigator);
            MessageLog.Post(hits.Count > 0 ? $"맹독이 튀어 {hits.Count}명이 중독됐다!" : "맹독이 흩어졌다.", MessageLog.Highlight);
        }
    }
}
