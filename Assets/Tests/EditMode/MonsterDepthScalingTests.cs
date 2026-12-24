using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>층별 몬스터 배율과 보스 수치가 확정한 밸런스 표와 같은지 확인한다.</summary>
    public class MonsterDepthScalingTests
    {
        private static MonsterDepthScaling At(int depth) => MonsterDepthScaling.ForDepth(MonsterDepthScaling.CreateDefaults(), depth);

        private static (int hp, int attack, int accuracy) Stats(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"Assets/Data/monster/{path}.asset");
            Assert.IsNotNull(asset, path);
            var data = new SerializedObject(asset);
            return (data.FindProperty("maxHP").intValue, data.FindProperty("attack").intValue, data.FindProperty("accuracy").intValue);
        }

        [TestCase("Yeoneo_2M", 6, 38, 7, 15)]
        [TestCase("Yeoneo_2M", 11, 58, 9, 19)]
        [TestCase("Yeoneo_2M", 16, 67, 11, 23)]
        [TestCase("Leuttang_2M", 6, 19, 7, 17)]
        [TestCase("Leuttang_2M", 11, 29, 9, 21)]
        [TestCase("Leuttang_2M", 16, 34, 11, 25)]
        [TestCase("ManeulDan_2M", 6, 13, 11, 18)]
        [TestCase("ManeulDan_2M", 11, 19, 14, 22)]
        [TestCase("ManeulDan_2M", 16, 22, 18, 26)]
        [TestCase("Sigyang_2M", 6, 19, 4, 15)]
        [TestCase("Sigyang_2M", 11, 29, 5, 19)]
        [TestCase("Sigyang_2M", 16, 34, 7, 23)]
        public void Monsters_MatchTheBalanceTable(string monster, int depth, int hp, int attack, int accuracy)
        {
            var s = At(depth);
            var data = Stats(monster);
            Assert.AreEqual((hp, attack, accuracy), (s.ScaleHP(data.hp), s.ScaleAttack(data.attack), s.ScaleAccuracy(data.accuracy)));
        }

        [TestCase("boss/Boss1_BigYeoneo", 35, 5, 10)]
        [TestCase("boss/Boss2_BigLeuttang", 90, 9, 17)]
        [TestCase("boss/Boss3_BigSigyang", 140, 11, 22)]
        [TestCase("boss/Boss4_BigManeulDan", 240, 22, 26)]
        public void Bosses_MatchTheBalanceTable(string boss, int hp, int attack, int accuracy) =>
            Assert.AreEqual((hp, attack, accuracy), Stats(boss));

        [Test]
        public void Scaling_ChangesOnlyAfterEachBoss()
        {
            foreach (var (from, to) in new[] { (1, 5), (6, 10), (11, 15), (16, 20) })
                Assert.AreEqual(1, Enumerable.Range(from, to - from + 1).Select(d => (At(d).hp, At(d).attack, At(d).accuracy)).Distinct().Count(), $"{from}~{to}층");
            Assert.AreEqual((1f, 1f, 0), (At(5).hp, At(5).attack, At(5).accuracy), "1~5층은 에셋 수치 그대로");
        }

        [Test]
        public void EmptyTable_LeavesStatsAlone()
        {
            var s = MonsterDepthScaling.ForDepth(new List<MonsterDepthScaling>(), 20);
            Assert.AreEqual((24, 5, 9), (s.ScaleHP(24), s.ScaleAttack(5), s.ScaleAccuracy(9)));
        }
    }
}
