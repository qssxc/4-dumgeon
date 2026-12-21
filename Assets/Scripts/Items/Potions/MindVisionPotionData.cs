using UnityEngine;

namespace DungeonCore
{
    /// <summary>정신감응 포션. effectDuration 턴 동안 시야와 상관없이 층의 모든 몬스터가 보인다.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Mind Vision", fileName = "NewMindVisionPotion")]
    public class MindVisionPotionData : BuffPotionData
    {
        protected override string DrinkMessage => "주변 생명체의 기척이 느껴진다. ({0}턴)";

        protected override void Apply(PlayerController user, StatusEffects status, int turns)
            => status.ApplyMindVision(turns);
    }
}
