using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 맵 크기가 포만감에 맞는지 확인한다: 층마다 하나씩 확정으로 나오는 식량만으로
    /// 그 층을 빠짐없이 돌고 몬스터까지 잡을 수 있어야 한다.
    /// 방·통로를 키우거나 식량을 줄여서 깨졌다면 GenerationSettings의 방 수·크기를 다시 맞출 것.
    /// </summary>
    public class ExplorationBudgetTests
    {
        private const int FloorCount = 40;
        private const int VisionRadius = 7;       // 게임의 시야
        private const int FightTurns = 30;        // 몬스터와 싸우는 데 더 드는 턴 (게임에서 재 보니 층마다 25~30턴)
        private const float WanderFactor = 1.15f; // 사람은 아래 탐험보다 조금 더 헤맨다

        [Test]
        public void OneRation_CoversExploringAWholeFloor()
        {
            var ration = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Data/food/Ration.asset");
            Assert.IsNotNull(ration, "식량 에셋을 찾을 수 없음");
            int satiety = new SerializedObject(ration).FindProperty("effectAmount").intValue;

            double explore = Enumerable.Range(0, FloorCount).Average(seed => ExploreTurns(seed));
            double needed = explore * WanderFactor + FightTurns;
            Assert.LessOrEqual(needed, satiety,
                $"한 층에 평균 {needed:0}턴이 드는데 (빠짐없이 도는 데만 {explore:0}턴) 식량 하나는 {satiety}턴어치");
        }

        /// <summary>
        /// 시야에 들어온 곳만 아는 채로 한 층을 빠짐없이 돌고 계단까지 가는 데 걸리는 턴 (잠긴 방 제외).
        /// 매 턴, 주울 것이나 아직 못 본 바닥 중 가장 가까운 쪽으로 한 칸 간다.
        /// </summary>
        private static int ExploreTurns(int seed)
        {
            var d = new DungeonGenerator().Generate(new GenerationSettings(), seed, depth: 1 + seed % 20);
            var plan = SpawnPlanner.Plan(d, new SpawnRules
            {
                FoodCount = 1, ItemCount = 3, GoldPileCount = 4, EntranceSafeRadius = 4, // 아이템 표(ItemSpawnTable)는 층당 약 3개
            }, new DungeonRandom(seed));

            var pos = d.Entrance.Center;
            var unseen = MapAnalysis.Reachable(d.Map, pos);
            var pickups = plan.Items.Concat(plan.RewardItems.Select(r => r.position))
                .Concat(plan.Food).Concat(plan.Gold).Concat(plan.TreasureGold).Concat(plan.Keys)
                .Where(unseen.Contains).ToHashSet();

            for (int turns = 0; ; turns++)
            {
                pickups.Remove(pos);
                unseen.RemoveWhere(t => GridUtils.ChebyshevDistance(pos, t) <= VisionRadius
                                        && GridUtils.HasLineOfSight(d.Map, pos, t));

                var next = StepToNearest(d.Map, pos, t => unseen.Contains(t) || pickups.Contains(t));
                if (next == null) return turns + MapAnalysis.Distances(d.Map, pos)[d.Exit.StairsPosition];
                pos = next.Value;
            }
        }

        /// <summary>start에서 걸어서 가장 가까운 isTarget 칸으로 가는 길의 첫 칸. 그런 칸이 없으면 null.</summary>
        private static Vector2Int? StepToNearest(DungeonMap map, Vector2Int start, System.Predicate<Vector2Int> isTarget)
        {
            var firstStep = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var n in MapAnalysis.Neighbors(map, p))
                {
                    if (firstStep.ContainsKey(n)) continue;
                    firstStep[n] = p == start ? n : firstStep[p];
                    if (isTarget(n)) return firstStep[n];
                    queue.Enqueue(n);
                }
            }
            return null;
        }
    }
}
