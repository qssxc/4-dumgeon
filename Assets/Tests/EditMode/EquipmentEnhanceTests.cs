using System;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 강화 수치가 장비의 어느 능력치를 올리는지 확인한다.
    /// (장비 타입은 Assembly-CSharp에 있어 테스트에서 직접 쓸 수 없으므로 리플렉션으로 만든다)
    /// </summary>
    public class EquipmentEnhanceTests
    {
        [TestCase(1, 0, 3, 4, 0)]   // 공격만 있으면 공격만 (무기, 힘반지)
        [TestCase(0, 1, 3, 0, 4)]   // 방어만 있으면 방어만 (방어구, 수호반지)
        [TestCase(2, 1, 3, 5, 4)]   // 둘 다 있으면 둘 다
        [TestCase(1, 0, -2, -1, 0)] // 약화도 같은 규칙
        public void Enhance_ChangesOnlyTheStatsTheEquipmentHas(int attack, int defense, int enhance, int expectedAttack, int expectedDefense)
        {
            var data = ScriptableObject.CreateInstance(GameType("EquipmentData"));
            Set(data, "attackBonus", attack);
            Set(data, "defenseBonus", defense);
            var item = Activator.CreateInstance(GameType("ItemInstance"), data, 1);
            Set(item, "enhanceLevel", enhance);

            var actual = (Get(item, "EffectiveAttackBonus"), Get(item, "EffectiveDefenseBonus"));
            UnityEngine.Object.DestroyImmediate(data);
            Assert.AreEqual((expectedAttack, expectedDefense), actual, "(공격, 방어)");
        }

        private static Type GameType(string name) => Type.GetType($"DungeonCore.{name}, Assembly-CSharp", throwOnError: true);
        private static void Set(object target, string field, int value) => target.GetType().GetField(field).SetValue(target, value);
        private static int Get(object target, string property) => (int)target.GetType().GetProperty(property).GetValue(target);
    }
}
