using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 범위 효과 포션의 베이스 (abstract). 마시면 자기 위치, 던지면 깨진 위치를 중심으로
    /// 같은 범위 효과(Affect)를 낸다. 마신 경우 촉발자는 마신 사람, 던진 경우 던진 사람.
    /// </summary>
    public abstract class AreaPotionData : PotionData
    {
        [Header("범위")]
        [Tooltip("효과 반경 (원형)")]
        public int radius = 1;

        protected override void Drink(PlayerController user, ItemInstance item)
            => TryAffect(user.GridPosition, user, drunk: true);

        public override void OnThrown(PlayerController thrower, Vector2Int target, ItemInstance item)
            => TryAffect(target, thrower, drunk: false);

        private void TryAffect(Vector2Int center, ITurnActor instigator, bool drunk)
        {
            var tiles = TileEffectManager.Instance;
            if (tiles == null) return; // 장판/범위 판정 시스템이 없는 씬 (테스트 등)
            Affect(tiles, center, Mathf.Max(0, radius), instigator, drunk);
        }

        /// <summary>center 중심 반경 radius에 효과를 낸다. drunk = 마셔서 발동했는지.</summary>
        protected abstract void Affect(TileEffectManager tiles, Vector2Int center, int radius, ITurnActor instigator, bool drunk);
    }
}
