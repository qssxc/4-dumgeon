using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DungeonCore.Tests
{
    /// <summary>구역(5층) 단위 아이템 배분: 필수 아이템 개수, 층별 분산, 풀에서 뽑는 규칙, 재현성.</summary>
    public class ItemSectionPlannerTests
    {
        private const int SeedCount = 300;
        private static readonly int[] SectionStarts = { 1, 6, 11, 16 };

        private static List<(string item, float weight)> Even(params string[] items) => items.Select(i => (i, 1f)).ToList();

        /// <summary>실제 아이템 표와 비슷한 규칙: 필수 6개 + 풀 7~10개.</summary>
        private static ItemSectionRules<string> Rules()
        {
            var rules = new ItemSectionRules<string> { Floors = 5 };
            rules.Required.Add(("회복", 3, 0));
            rules.Required.Add(("힘", 2, 0));
            rules.Required.Add(("식량", 1, 0));
            rules.Pools.Add((Even("정화", "투명", "부양", "경험"), 2, 3));
            rules.Pools.Add((Even("화염", "빙결", "독", "맹독", "마비"), 3, 5));
            rules.Pools.Add((Even("무기", "방어구"), 1, 1));
            rules.Pools.Add((Even("주문서"), 1, 1));
            return rules;
        }

        private static IEnumerable<(string label, List<string>[] floors)> Samples(ItemSectionRules<string> rules)
        {
            for (int seed = 0; seed < SeedCount; seed++)
                foreach (int depth in SectionStarts)
                    yield return ($"판 seed {seed}, {depth}층부터", ItemSectionPlanner.Plan(rules, seed, depth));
        }

        // ───────────── 필수 아이템 ─────────────

        [Test]
        public void Required_ComesExactly_OnDifferentFloors()
        {
            foreach (var (label, floors) in Samples(Rules()))
            {
                Assert.AreEqual(5, floors.Length, label);
                foreach (var (item, count) in new[] { ("회복", 3), ("힘", 2), ("식량", 1) })
                {
                    Assert.AreEqual(count, floors.Sum(f => f.Count(i => i == item)), $"{label}: {item} 개수");
                    Assert.LessOrEqual(floors.Max(f => f.Count(i => i == item)), 1, $"{label}: {item}이 한 층에 몰림");
                }
            }
        }

        [Test]
        public void Required_MoreThanFloors_GoesAroundAgain()
        {
            var rules = new ItemSectionRules<string> { Floors = 5 };
            rules.Required.Add(("회복", 7, 0));
            foreach (var (label, floors) in Samples(rules))
            {
                Assert.AreEqual(7, floors.Sum(f => f.Count), label);
                Assert.That(floors.Select(f => f.Count), Is.All.InRange(1, 2), label);
            }
        }

        [Test]
        public void Required_WithFirstFloors_StaysOnThoseFloors()
        {
            var rules = Rules();
            rules.Required.Add(("강화", 3, 4)); // 보스층(구역의 다섯째 층) 제외
            var seen = new HashSet<int>();
            foreach (var (label, floors) in Samples(rules))
            {
                Assert.AreEqual(3, floors.Sum(f => f.Count(i => i == "강화")), label);
                Assert.LessOrEqual(floors.Max(f => f.Count(i => i == "강화")), 1, $"{label}: 한 층에 몰림");
                for (int f = 0; f < floors.Length; f++)
                    if (floors[f].Contains("강화")) seen.Add(f);
            }
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, seen);
        }

        [Test]
        public void Required_CanLandOnAnyFloor()
        {
            var seen = new HashSet<int>();
            foreach (var (_, floors) in Samples(Rules()))
                for (int f = 0; f < floors.Length; f++)
                    if (floors[f].Contains("힘")) seen.Add(f);
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4 }, seen);
        }

        // ───────────── 풀 ─────────────

        [Test]
        public void PoolCounts_StayInRange_AndUseTheWholeRange()
        {
            var throwing = new[] { "화염", "빙결", "독", "맹독", "마비" };
            var seen = new HashSet<int>();
            foreach (var (label, floors) in Samples(Rules()))
            {
                var drawn = floors.SelectMany(f => f).Where(throwing.Contains).ToList();
                Assert.That(drawn.Count, Is.InRange(3, 5), label);
                Assert.AreEqual(drawn.Count, drawn.Distinct().Count(), $"{label}: 풀의 다른 것이 남았는데 같은 것이 또 나옴");
                seen.Add(drawn.Count);
            }
            CollectionAssert.AreEquivalent(new[] { 3, 4, 5 }, seen);
        }

        [Test]
        public void Floors_GetSimilarNumberOfItems()
        {
            foreach (var (label, floors) in Samples(Rules()))
                Assert.That(floors.Select(f => f.Count), Is.All.InRange(2, 4), $"{label}: 층마다 {string.Join(", ", floors.Select(f => f.Count))}개");
        }

        [Test]
        public void Draw_RepeatsOnly_AfterEverythingElseCameOut()
        {
            var pool = Even("가", "나", "다");
            for (int seed = 0; seed < SeedCount; seed++)
            {
                var drawn = ItemSectionPlanner.Draw(pool, 8, new DungeonRandom(seed));
                Assert.AreEqual(8, drawn.Count, $"seed {seed}");
                for (int round = 0; round < 8; round += 3)
                    CollectionAssert.AllItemsAreUnique(drawn.Skip(round).Take(3), $"seed {seed}: {string.Join(" ", drawn)}");
            }
        }

        [Test]
        public void Draw_FollowsWeights_AndSkipsZeroWeight()
        {
            var pool = new List<(string, float)> { ("흔함", 3f), ("드묾", 1f), ("안 나옴", 0f) };
            var rng = new DungeonRandom(1);
            int common = Enumerable.Range(0, 4000).Count(_ => ItemSectionPlanner.Draw(pool, 1, rng)[0] == "흔함");
            Assert.That(common / 4000.0, Is.EqualTo(0.75).Within(0.03));
            CollectionAssert.DoesNotContain(ItemSectionPlanner.Draw(pool, 10, rng), "안 나옴");
        }

        [Test]
        public void Draw_ReturnsNothing_WhenPoolHasNothingToGive()
        {
            Assert.IsEmpty(ItemSectionPlanner.Draw(new List<(string, float)>(), 3, new DungeonRandom(0)));
            Assert.IsEmpty(ItemSectionPlanner.Draw(new List<(string, float)> { ("가", 0f) }, 3, new DungeonRandom(0)));
        }

        // ───────────── 재현성 ─────────────

        [Test]
        public void EveryFloorOfASection_SeesTheSamePlan()
        {
            var rules = Rules();
            for (int seed = 0; seed < 20; seed++)
                foreach (int first in SectionStarts)
                    for (int depth = first; depth < first + 5; depth++)
                    {
                        Assert.AreEqual(first, ItemSectionPlanner.FirstDepth(depth, 5));
                        var expected = ItemSectionPlanner.Plan(rules, seed, first);
                        var actual = ItemSectionPlanner.Plan(rules, seed, depth);
                        for (int f = 0; f < 5; f++)
                            CollectionAssert.AreEqual(expected[f], actual[f], $"판 seed {seed}, {depth}층에서 본 {first + f}층");
                    }
        }

        [Test]
        public void SectionsAndRuns_DifferFromEachOther()
        {
            var plans = Samples(Rules()).Take(40).Select(s => string.Join("/", s.floors.Select(f => string.Join(",", f)))).ToList();
            Assert.Greater(plans.Distinct().Count(), 35);
        }
    }
}
