using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 마시면 일정 턴 동안 지속되는 버프를 거는 포션의 베이스 (abstract).
    /// effectDuration = 지속 턴 수 (0이면 DefaultDuration). 던지면 ConsumableData 기본(효과 없음).
    /// 서브클래스는 어떤 상태를 걸지(Apply)와 메시지만 정한다.
    /// </summary>
    public abstract class BuffPotionData : PotionData
    {
        /// <summary>effectDuration이 비어 있을 때 쓰는 지속 턴 수.</summary>
        protected virtual int DefaultDuration => 20;

        /// <summary>마셨을 때 메시지. {0} = 지속 턴 수.</summary>
        protected abstract string DrinkMessage { get; }

        protected sealed override void Drink(PlayerController user, ItemInstance item)
        {
            int turns = DurationOr(DefaultDuration);
            Apply(user, user.Combatant.Status, turns);
            MessageLog.Post(string.Format(DrinkMessage, turns), MessageLog.Good);
        }

        /// <summary>상태를 건다.</summary>
        protected abstract void Apply(PlayerController user, StatusEffects status, int turns);
    }
}
