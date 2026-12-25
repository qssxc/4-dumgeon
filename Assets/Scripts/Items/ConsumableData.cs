using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 소비 아이템(포션/음식/스크롤 등)의 공통 베이스 (abstract).
    /// 효과는 enum 분기가 아니라 서브클래스가 직접 구현한다 - 새 효과는 클래스 하나를 추가하면 끝.
    ///
    /// 상속 구조:
    ///   ConsumableData
    ///   ├ FoodData                      먹기
    ///   ├ ScrollData                    읽기 (주문서)
    ///   │ ├ PurifyScrollData            대상 선택 없음
    ///   │ └ ItemTargetScrollData        읽은 뒤 인벤토리에서 대상 아이템을 고른다
    ///   │   ├ IdentifyScrollData, EnchantScrollData
    ///   └ PotionData                    마시기 / 던지기(기본: 깨져도 효과 없음)
    ///     ├ HealPotionData, StrengthPotionData, HastePotionData   마시는 효과만
    ///     └ AreaPotionData              마시면 자기 위치, 던지면 대상 위치에 범위 효과
    ///       ├ VenomPotionData           범위 안 대상에게 맹독 (마시면 자신만)
    ///       └ TilePotionData            범위에 장판을 깐다
    ///         ├ FirePotionData, FreezePotionData, PoisonPotionData
    ///
    /// effectAmount / effectDuration의 의미는 서브클래스마다 다르다 (각 클래스 주석 참고).
    /// </summary>
    public abstract class ConsumableData : ItemData
    {
        [Header("소비 효과 (의미는 아이템 종류마다 다름)")]
        [Tooltip("회복량, 스탯 증가치, 턴당 피해 등")]
        public int effectAmount = 0;
        [Tooltip("지속 턴 수 (버프, 장판, 맹독 등)")]
        public int effectDuration = 0;

        /// <summary>사용(마시기/먹기/읽기). 호출 후 아이템 1개는 ItemInstance가 소모 처리한다.</summary>
        public abstract void Consume(PlayerController user, ItemInstance item);

        /// <summary>target 타일로 던져져 깨졌을 때. 기본은 아무 효과 없음.</summary>
        public virtual void OnThrown(PlayerController thrower, Vector2Int target, ItemInstance item)
        {
            MessageLog.Post($"{Josa.IGa(item.DisplayName)} 깨졌지만 별 효과가 없다.");
        }

        // 데이터가 0으로 비어 있어도 동작하도록 기본값 보정
        protected int AmountOr(int fallback) => effectAmount > 0 ? effectAmount : fallback;
        protected int DurationOr(int fallback) => effectDuration > 0 ? effectDuration : fallback;
    }
}
