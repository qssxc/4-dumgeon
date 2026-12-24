using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 강화 수치와 티어가 장비의 능력치를 어떻게 올리는지, 생성·강화 때 저주와 강화 수치가 어떻게 정해지고 드러나는지 확인한다.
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

        // 기본 보너스 2(1티어) 기준: 무기는 강화 1당 (티어+1)/2 (합계에서 내림), 방어구는 +티어
        [TestCase("Weapon", 1, 0, 2)]
        [TestCase("Weapon", 1, 6, 8)]
        [TestCase("Weapon", 2, 1, 5)]
        [TestCase("Weapon", 2, 3, 8)]
        [TestCase("Weapon", 3, 6, 18)]
        [TestCase("Weapon", 4, 3, 15)]
        [TestCase("Weapon", 4, 14, 43)]  // 상한 없음
        [TestCase("Weapon", 2, -1, 2)]   // 약화도 내림
        [TestCase("Armor", 1, 3, 5)]
        [TestCase("Armor", 2, 3, 10)]
        [TestCase("Armor", 3, 6, 24)]
        [TestCase("Armor", 4, 10, 48)]
        [TestCase("Armor", 4, -2, 0)]
        [TestCase("Ring", 4, 3, 5)]      // 반지는 티어의 영향을 받지 않음
        public void Tier_SetsBaseBonusAndGainPerEnhance(string type, int tier, int enhance, int expected)
        {
            var data = NewEquipment(type);
            string stat = type == "Armor" ? "defenseBonus" : "attackBonus";
            Set(data, stat, 2);
            var item = Activator.CreateInstance(GameType("ItemInstance"), data, 1);
            Set(item, "tier", tier);
            Set(item, "enhanceLevel", enhance);

            int actual = Get(item, type == "Armor" ? "EffectiveDefenseBonus" : "EffectiveAttackBonus");
            UnityEngine.Object.DestroyImmediate(data);
            Assert.AreEqual(expected, actual);
        }

        [Test]
        public void TierForDepth_GoesUpAfterEachBoss()
        {
            var forDepth = GameType("EquipmentTiers").GetMethod("ForDepth");
            var tiers = Enumerable.Range(1, 25).Select(depth => (int)forDepth.Invoke(null, new object[] { depth, 5 }));
            CollectionAssert.AreEqual(Enumerable.Range(0, 25).Select(i => Math.Min(i / 5 + 1, 4)), tiers);
        }

        [Test]
        public void Create_CursedIsNeverPositive_AndHidesItsNumber()
        {
            var data = NewEquipment("Weapon");
            Set(data, "maxEnhance", 2);

            Set(data, "curseChance", 1f);
            var cursed = Enumerable.Range(0, 200).Select(_ => Create(data, tier: 2, forSale: false)).ToList();
            CollectionAssert.AreEquivalent(new[] { -2, -1, 0 }, cursed.Select(i => Field<int>(i, "enhanceLevel")).Distinct());
            Assert.IsTrue(cursed.All(i => Field<bool>(i, "isCursed") && Field<int>(i, "tier") == 2));
            CollectionAssert.AreEqual(new[] { "미확인 검(2티어)" }, cursed.Select(Name).Distinct(), "이름에서 저주나 수치가 드러남");

            Set(data, "curseChance", 0f);
            var normal = Enumerable.Range(0, 200).Select(_ => Create(data, tier: 1, forSale: false)).ToList();
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, normal.Select(i => Field<int>(i, "enhanceLevel")).Distinct());

            UnityEngine.Object.DestroyImmediate(data);
        }

        [Test]
        public void Create_ForSale_IsRevealedAndNeverCursed()
        {
            var data = NewEquipment("Armor");
            Set(data, "minEnhance", 2);
            Set(data, "maxEnhance", 2);
            Set(data, "curseChance", 1f);
            for (int i = 0; i < 50; i++)
            {
                var item = Create(data, tier: 3, forSale: true);
                Assert.IsFalse(Field<bool>(item, "isCursed"));
                Assert.AreEqual("+2 검(3티어)", Name(item));
            }
            UnityEngine.Object.DestroyImmediate(data);
        }

        [Test]
        public void EnchantScroll_AddsOne_LiftsTheCurse_AndReveals()
        {
            var data = NewEquipment("Ring");
            var scroll = ScriptableObject.CreateInstance(GameType("EnchantScrollData"));
            var item = Activator.CreateInstance(GameType("ItemInstance"), data, 1);
            Set(item, "enhanceLevel", -2);
            Set(item, "isCursed", true);
            Assert.AreEqual("미확인 검", Name(item));

            scroll.GetType().GetMethod("Affect", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scroll, new[] { item });

            Assert.IsFalse(Field<bool>(item, "isCursed"));
            Assert.AreEqual("-1 검", Name(item));
            UnityEngine.Object.DestroyImmediate(scroll);
            UnityEngine.Object.DestroyImmediate(data);
        }

        [Test]
        public void Equip_RevealsNumberAndCurse()
        {
            var data = NewEquipment("Weapon");
            var item = Activator.CreateInstance(GameType("ItemInstance"), data, 1);
            Set(item, "enhanceLevel", -1);
            Set(item, "isCursed", true);

            var equipment = Activator.CreateInstance(GameType("Equipment"));
            equipment.GetType().GetMethod("Equip").Invoke(equipment, new[] { item });

            Assert.AreEqual("-1 검 (저주)", Name(item));
            UnityEngine.Object.DestroyImmediate(data);
        }

        private static ScriptableObject NewEquipment(string type)
        {
            var data = ScriptableObject.CreateInstance(GameType("EquipmentData"));
            Set(data, "itemName", "검");
            Set(data, "itemType", Enum.Parse(GameType("ItemType"), type));
            return data;
        }

        private static object Create(ScriptableObject data, int tier, bool forSale) =>
            GameType("ItemInstance").GetMethod("Create").Invoke(null, new object[] { data, 1, tier, forSale });

        private static string Name(object item) => (string)item.GetType().GetProperty("DisplayName").GetValue(item);
        private static T Field<T>(object target, string field) => (T)target.GetType().GetField(field).GetValue(target);

        private static Type GameType(string name) => Type.GetType($"DungeonCore.{name}, Assembly-CSharp", throwOnError: true);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field).SetValue(target, value);
        private static int Get(object target, string property) => (int)target.GetType().GetProperty(property).GetValue(target);
    }
}
