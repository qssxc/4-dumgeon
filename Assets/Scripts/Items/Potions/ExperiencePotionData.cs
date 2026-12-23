using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 경험 포션. 마시면 즉시 레벨 업 (다음 레벨까지 남은 경험치를 그대로 채워 준다).
    /// effectAmount = 올릴 레벨 수 (0이면 1). 레벨 업 보상은 기존 Progression.OnLevelUp 경로를 그대로 탄다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Potion/Experience", fileName = "NewExperiencePotion")]
    public class ExperiencePotionData : PotionData
    {
        protected override void Drink(PlayerController user, ItemInstance item)
        {
            var p = user.Progression;
            if (p == null) return;

            MessageLog.Post("온몸에 깨달음이 밀려온다!", MessageLog.Highlight);
            int levels = AmountOr(1);
            for (int i = 0; i < levels; i++)
                p.AddXP(Mathf.Max(1, p.XpToNext - p.CurrentXP));
        }
    }
}
