using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 범위에 장판을 까는 포션의 베이스 (abstract). effectDuration = 장판 지속 턴 수.
    /// 서브클래스는 어떤 장판을 깔지(PlaceTiles)와 메시지만 정하면 된다.
    /// </summary>
    public abstract class TilePotionData : AreaPotionData
    {
        /// <summary>effectDuration이 비어 있을 때의 장판 지속 턴 수.</summary>
        protected virtual int DefaultDuration => 5;

        /// <summary>마셨을 때 메시지 (자기 발밑에 깔림 - 대개 나쁜 일).</summary>
        protected abstract string DrinkMessage { get; }
        /// <summary>던졌을 때 메시지.</summary>
        protected abstract string ThrowMessage { get; }

        protected sealed override void Affect(TileEffectManager tiles, Vector2Int center, int radius, ITurnActor instigator, bool drunk)
        {
            PlaceTiles(tiles, center, radius, DurationOr(DefaultDuration), instigator);
            MessageLog.Post(drunk ? DrinkMessage : ThrowMessage, drunk ? MessageLog.Bad : MessageLog.Highlight);
        }

        protected abstract void PlaceTiles(TileEffectManager tiles, Vector2Int center, int radius, int duration, ITurnActor instigator);
    }
}
