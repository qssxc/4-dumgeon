using System;
using System.Collections.Generic;
using System.Linq;

namespace DungeonCore
{
    /// <summary>한 구역(연속한 몇 층)의 일반 방에 아이템을 몇 개 놓을지. 개수는 모두 구역 전체 기준이다.</summary>
    public class ItemSectionRules<T>
    {
        public int Floors = 5;

        /// <summary>구역마다 정확히 이 개수만큼 나오는 아이템. 구역의 앞쪽 firstFloors개 층에만 놓는다 (0이면 모든 층).</summary>
        public readonly List<(T item, int count, int firstFloors)> Required = new();

        /// <summary>풀마다 min~max개(양끝 포함)를 뽑는다.</summary>
        public readonly List<(IReadOnlyList<(T item, float weight)> pool, int min, int max)> Pools = new();
    }

    /// <summary>
    /// 여러 층(기본 5층)을 한 구역으로 묶어 아이템 개수를 먼저 정하고, 그다음 층마다 나눠 준다.
    /// 층마다 따로 뽑으면 회복포션이 5층 내내 안 나오거나 몰려 나올 수 있기 때문이다.
    ///   1. 필수 아이템: 종류마다 서로 다른 층에 하나씩 (놓을 수 있는 층 수보다 많으면 한 바퀴 더 돈다).
    ///   2. 풀에서 뽑은 아이템: 지금까지 받은 아이템이 적은 층부터 채워서 층마다 개수가 비슷해진다.
    /// 판 seed와 층 번호만으로 정해지므로, 층을 건너뛰거나 다시 만들어도 배분이 바뀌지 않는다.
    /// </summary>
    public static class ItemSectionPlanner
    {
        private const int SeedSalt = 0x1B873593; // 층 seed에서 아이템 배분용 난수열을 갈라내는 값

        /// <summary>depth층이 속한 구역의 첫 층 (5층 단위면 1, 6, 11, 16층).</summary>
        public static int FirstDepth(int depth, int floors) => (depth - 1) / floors * floors + 1;

        /// <summary>depth층이 속한 구역 전체의 배분. [0]이 그 구역의 첫 층이다.</summary>
        public static List<T>[] Plan<T>(ItemSectionRules<T> rules, int runSeed, int depth)
        {
            var rng = new DungeonRandom(DungeonGenerator.FloorSeed(runSeed, FirstDepth(depth, rules.Floors)) ^ SeedSalt);
            var floors = Enumerable.Range(0, rules.Floors).Select(_ => new List<T>()).ToArray();

            foreach (var (item, count, firstFloors) in rules.Required)
            {
                var allowed = firstFloors > 0 ? floors.Take(firstFloors).ToArray() : floors;
                Spread(allowed, Enumerable.Repeat(item, Math.Max(0, count)).ToList(), emptierFirst: false, rng);
            }

            foreach (var (pool, min, max) in rules.Pools)
            {
                int count = rng.Range(min, Math.Max(min, max) + 1);
                Spread(floors, Draw(pool, count, rng), emptierFirst: true, rng);
            }
            return floors;
        }

        /// <summary>
        /// 풀에서 가중치에 따라 count개를 뽑는다. 한 번 나온 것은 풀의 나머지가 다 나올 때까지 다시 나오지 않는다.
        /// 가중치가 0 이하인 것은 나오지 않으며, 뽑을 수 있는 것이 없으면 빈 목록을 돌려준다.
        /// </summary>
        public static List<T> Draw<T>(IReadOnlyList<(T item, float weight)> pool, int count, DungeonRandom rng)
        {
            var drawn = new List<T>();
            var weights = new float[0];
            while (drawn.Count < count)
            {
                if (!weights.Any(w => w > 0f)) weights = pool.Select(e => e.weight).ToArray(); // 다 나왔으면 다시 채운다
                int pick = LayoutStage.WeightedChoice(weights, rng);
                if (pick < 0) break;
                weights[pick] = 0f;
                drawn.Add(pool[pick].item);
            }
            return drawn;
        }

        /// <summary>items를 서로 다른 층에 하나씩, 무작위 순서로 돌아가며 놓는다. emptierFirst면 아이템이 적은 층부터.</summary>
        private static void Spread<T>(List<T>[] floors, List<T> items, bool emptierFirst, DungeonRandom rng)
        {
            var order = Enumerable.Range(0, floors.Length).ToList();
            rng.Shuffle(order);
            // OrderBy는 같은 값의 순서를 지키므로, 개수가 같은 층끼리는 위에서 섞은 순서 그대로다
            if (emptierFirst) order = order.OrderBy(f => floors[f].Count).ToList();

            for (int i = 0; i < items.Count; i++)
                floors[order[i % order.Count]].Add(items[i]);
        }
    }
}
