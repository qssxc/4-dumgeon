using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 실제 아이템 표와 풀 에셋에 빈 칸이나 말이 안 되는 개수가 없는지 확인한다.
    /// (아이템 타입은 Assembly-CSharp에 있어 테스트에서 직접 쓸 수 없으므로 SerializedObject로 읽는다)
    /// </summary>
    public class ItemSpawnTableAssetTests
    {
        private const string TablePath = "Assets/Data/itempool/ItemSpawnTable.asset";

        private static SerializedObject LoadTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<ScriptableObject>(TablePath);
            Assert.IsNotNull(table, "아이템 표 에셋을 찾을 수 없음");
            return new SerializedObject(table);
        }

        private static List<SerializedProperty> Elements(SerializedObject asset, string arrayName)
        {
            var array = asset.FindProperty(arrayName);
            return Enumerable.Range(0, array.arraySize).Select(array.GetArrayElementAtIndex).ToList();
        }

        private static Object Reference(SerializedProperty owner, string name) => owner.FindPropertyRelative(name).objectReferenceValue;
        private static int Int(SerializedProperty owner, string name) => owner.FindPropertyRelative(name).intValue;

        [Test]
        public void RequiredItems_IncludeHealStrengthEnchant_WithoutEmptySlots()
        {
            var required = Elements(LoadTable(), "requiredItems");
            foreach (var r in required)
            {
                Assert.IsNotNull(Reference(r, "item"), "필수 아이템에 빈 칸이 있음");
                Assert.Greater(Int(r, "count"), 0, Reference(r, "item").name);
            }

            var names = required.Select(r => Reference(r, "item").name).ToList();
            CollectionAssert.AllItemsAreUnique(names, "같은 필수 아이템이 두 줄에 나뉘어 있음");
            CollectionAssert.IsSubsetOf(new[] { "Heal", "Strength", "Enchant" }, names);
        }

        [Test]
        public void EnchantScrolls_ThreePerSection_BeforeTheBossFloor_AndNowhereElse()
        {
            var enchant = Elements(LoadTable(), "requiredItems").Single(r => Reference(r, "item").name == "Enchant");
            Assert.AreEqual((3, 4, 0), (Int(enchant, "count"), Int(enchant, "firstFloors"), Int(enchant, "onlySection")), "(개수, 앞쪽 층 수, 구역)");

            // 풀에 들어 있으면 정해진 개수보다 더 나온다
            foreach (var path in AssetDatabase.FindAssets("t:ItemPoolData").Select(AssetDatabase.GUIDToAssetPath))
                foreach (var e in Elements(new SerializedObject(AssetDatabase.LoadAssetAtPath<ScriptableObject>(path)), "entries"))
                    Assert.AreNotEqual("Enchant", Reference(e, "item").name, path);
        }

        [TestCase("Weapon")]
        [TestCase("Armor")]
        public void LastSection_GuaranteesTopTierGear_OnItsFirstTwoFloors(string type)
        {
            // 아껴 둔 강화 주문서를 쓸 4티어 장비가 끝내 안 나오는 판이 없어야 한다
            var gear = Elements(LoadTable(), "requiredItems").Where(r => Int(r, "onlySection") == 4).Where(r =>
            {
                var itemType = new SerializedObject(Reference(r, "item")).FindProperty("itemType");
                return itemType.enumNames[itemType.enumValueIndex] == type;
            }).ToList();
            Assert.AreEqual(1, gear.Count);
            Assert.AreEqual((1, 2), (Int(gear[0], "count"), Int(gear[0], "firstFloors")), "(개수, 앞쪽 층 수)");
        }

        [Test]
        public void PoolDraws_HaveAPoolAndAValidRange()
        {
            foreach (var d in Elements(LoadTable(), "poolDraws"))
            {
                var pool = Reference(d, "pool");
                Assert.IsNotNull(pool, "풀이 비어 있는 줄이 있음");
                Assert.LessOrEqual(Int(d, "min"), Int(d, "max"), $"{pool.name}: 최소가 최대보다 큼");
            }
        }

        [Test]
        public void SpecialRoomsAndShop_HaveAPool()
        {
            var table = LoadTable();
            foreach (var field in new[] { "treasurePool", "vaultPool", "shopPool" })
                Assert.IsNotNull(table.FindProperty(field).objectReferenceValue, field);
        }

        [Test]
        public void EveryPool_HasItems_WithoutEmptySlotsOrDuplicates()
        {
            var paths = AssetDatabase.FindAssets("t:ItemPoolData").Select(AssetDatabase.GUIDToAssetPath).ToList();
            Assert.IsNotEmpty(paths, "아이템 풀 에셋이 하나도 없음");
            foreach (var path in paths)
            {
                var entries = Elements(new SerializedObject(AssetDatabase.LoadAssetAtPath<ScriptableObject>(path)), "entries");
                var items = entries.Select(e => Reference(e, "item")).ToList();
                CollectionAssert.AllItemsAreNotNull(items, $"{path}: 빈 칸이 있음");
                CollectionAssert.AllItemsAreUnique(items, $"{path}: 같은 아이템이 두 번 들어 있음");
                Assert.IsTrue(entries.Any(e => e.FindPropertyRelative("weight").floatValue > 0f), $"{path}: 나올 수 있는 아이템이 없음");
            }
        }

        [Test]
        public void EveryUnidentifiedKind_HasItsOwnAppearanceInTheScene()
        {
            // 겉모습이 모자라면 IdentifyManager가 돌려 쓰므로, 서로 다른 아이템이 감정 전에 똑같이 보인다
            var appearances = ScriptableObjectsUsedBy("Assets/Scenes/Game.unity", recursive: false)
                .Where(a => a.targetObject.GetType().Name == "AppearanceData")
                .Select(a => a.FindProperty("group").stringValue).ToList();
            var kinds = ScriptableObjectsUsedBy(TablePath, recursive: true)
                .Where(a => a.FindProperty("identifiedByDefault")?.boolValue == false)
                .GroupBy(a => a.FindProperty("appearanceGroup").stringValue).ToList();

            CollectionAssert.IsSubsetOf(new[] { "Potion", "Scroll" }, kinds.Select(k => k.Key));
            foreach (var kind in kinds)
                Assert.GreaterOrEqual(appearances.Count(a => a == kind.Key), kind.Count(),
                    $"{kind.Key} 겉모습이 모자람: {string.Join(", ", kind.Select(a => a.targetObject.name))}");
        }

        private static IEnumerable<SerializedObject> ScriptableObjectsUsedBy(string path, bool recursive) =>
            AssetDatabase.GetDependencies(path, recursive)
                .Select(AssetDatabase.LoadAssetAtPath<ScriptableObject>)
                .Where(a => a != null)
                .Select(a => new SerializedObject(a)).ToList();
    }
}
