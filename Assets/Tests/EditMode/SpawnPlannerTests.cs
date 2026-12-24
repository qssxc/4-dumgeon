using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>MapAnalysis(이동 그래프·걸음 수·길목)와 SpawnPlanner(스폰 위치 규칙) 테스트.</summary>
    public class SpawnPlannerTests
    {
        private const int SeedCount = 200;

        /// <summary>문자열 지도로 맵을 만든다. '.' = 바닥, 그 외 = 벽. 첫 줄이 가장 위(y 최대).</summary>
        internal static DungeonMap MakeMap(params string[] rows)
        {
            var floor = new HashSet<Vector2Int>();
            for (int r = 0; r < rows.Length; r++)
            for (int x = 0; x < rows[r].Length; x++)
                if (rows[r][x] == '.')
                    floor.Add(new Vector2Int(x, rows.Length - 1 - r));
            return new DungeonMap(rows.Max(r => r.Length), rows.Length, floor);
        }

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        // ═════════════ MapAnalysis ═════════════

        [Test]
        public void Neighbors_FollowDiagonalCornerRule()
        {
            // 양옆이 모두 벽인 대각선은 못 지나간다
            var closed = MakeMap("#.", ".#");
            Assert.IsEmpty(MapAnalysis.Neighbors(closed, V(0, 0)));

            // 한쪽이라도 열려 있으면 지나갈 수 있다
            var open = MakeMap("..", ".#");
            CollectionAssert.AreEquivalent(new[] { V(0, 1), V(1, 1) }, MapAnalysis.Neighbors(open, V(0, 0)));

            // avoid 칸으로는 들어가지 않지만, 바닥이므로 그 옆을 대각선으로 비켜 지나갈 수는 있다
            var avoid = new HashSet<Vector2Int> { V(0, 1) };
            CollectionAssert.AreEquivalent(new[] { V(1, 1) }, MapAnalysis.Neighbors(open, V(0, 0), avoid));
        }

        [Test]
        public void Distances_CountStepsAroundWalls()
        {
            var d = MapAnalysis.Distances(MakeMap(
                "...",
                ".#.",
                "..."), V(0, 0));

            Assert.AreEqual(8, d.Count);
            Assert.AreEqual(0, d[V(0, 0)]);
            Assert.AreEqual(1, d[V(0, 1)]);
            Assert.AreEqual(2, d[V(2, 1)], "모서리는 대각선으로 돈다");
            Assert.AreEqual(3, d[V(2, 2)], "가운데 벽은 돌아서 간다");
        }

        [Test]
        public void Distances_LeaveOutUnreachableTiles()
        {
            var map = MakeMap(".....");
            map.SetBlocked(V(2, 0));
            CollectionAssert.AreEquivalent(new[] { V(0, 0), V(1, 0) }, MapAnalysis.Distances(map, V(0, 0)).Keys);
        }

        [Test]
        public void NearestTile_IsOwnTile_ThenSides_ThenDiagonal_ThenNone()
        {
            // 한자리에서 아이템을 계속 버릴 때처럼, 고른 칸을 하나씩 채워 나간다
            var map = MakeMap("..", "..");
            var taken = new List<Vector2Int>();
            while (MapAnalysis.NearestTile(map, V(0, 0), t => !taken.Contains(t)) is { } tile) taken.Add(tile);

            Assert.AreEqual(4, taken.Count, "빈 칸이 없으면 null이어야 멈춘다");
            Assert.AreEqual(V(0, 0), taken[0]);
            CollectionAssert.AreEquivalent(new[] { V(1, 0), V(0, 1) }, taken.GetRange(1, 2));
            Assert.AreEqual(V(1, 1), taken[3]);
        }

        [Test]
        public void NearestTile_IsMeasuredOnFoot_AndNeverBehindALockedDoor()
        {
            // (0,2)는 바로 두 칸 위지만 벽을 돌아 6걸음, (3,0)은 3걸음
            var map = MakeMap(
                "....",
                "###.",
                "....");
            Assert.AreEqual(V(3, 0), MapAnalysis.NearestTile(map, V(0, 0), t => t == V(0, 2) || t == V(3, 0)));
            Assert.AreEqual(V(0, 2), MapAnalysis.NearestTile(map, V(0, 0), t => t == V(0, 2)));

            map.SetBlocked(V(3, 1));
            Assert.IsNull(MapAnalysis.NearestTile(map, V(0, 0), t => t == V(0, 2)));
        }

        [Test]
        public void FindChokepoints_OneWideCorridor_InnerTilesAreChokepoints()
        {
            var map = MakeMap(".....");
            CollectionAssert.AreEquivalent(new[] { V(1, 0), V(2, 0), V(3, 0) }, MapAnalysis.FindChokepoints(map));
        }

        [Test]
        public void FindChokepoints_TwoWideCorridor_HasNone()
        {
            var map = MakeMap(".....", ".....");
            Assert.IsEmpty(MapAnalysis.FindChokepoints(map));
        }

        [Test]
        public void FindChokepoints_DoorBetweenRooms_IsTheOnlyChokepoint()
        {
            var map = MakeMap(
                "...#...",
                ".......",
                "...#...");
            CollectionAssert.AreEquivalent(new[] { V(3, 1) }, MapAnalysis.FindChokepoints(map));
        }

        [Test]
        public void FindChokepoints_RespectsAvoidedTiles()
        {
            // 2칸 폭 통로라도 한 칸을 피하면 남은 칸이 길목이 된다
            var map = MakeMap("...", "...");
            Assert.IsEmpty(MapAnalysis.FindChokepoints(map));
            var avoid = new HashSet<Vector2Int> { V(1, 1) };
            CollectionAssert.AreEquivalent(new[] { V(1, 0) }, MapAnalysis.FindChokepoints(map, avoid));
        }

        [Test]
        public void FindChokepoints_MatchesBruteForce_OnGeneratedDungeons()
        {
            // 작은 seed 몇 개로 "칸 하나를 피해 보고 연결이 끊기는지" 전수 검사와 비교
            var settings = new GenerationSettings { roomCount = 4 };
            for (int seed = 0; seed < 5; seed++)
            {
                var map = new DungeonGenerator().Generate(settings, seed, depth: 1).Map;
                var tiles = map.GetAllWalkableTiles().ToList();

                var expected = new HashSet<Vector2Int>();
                foreach (var t in tiles)
                {
                    var avoid = new HashSet<Vector2Int> { t };
                    var start = tiles.First(o => o != t);
                    if (MapAnalysis.Reachable(map, start, avoid).Count != tiles.Count - 1)
                        expected.Add(t);
                }

                CollectionAssert.AreEquivalent(expected, MapAnalysis.FindChokepoints(map), $"seed {seed}");
            }
        }

        // ═════════════ SpawnPlanner ═════════════

        private static readonly SpawnRules Rules = new SpawnRules
        {
            MonsterCount = 12,
            TrapCount = 10,
            FoodCount = 2,
            ItemCount = 3,
            EntranceSafeRadius = 4,
        };

        private List<(int seed, GeneratedDungeon dungeon, SpawnPlan plan)> samples;

        [OneTimeSetUp]
        public void PlanSamples()
        {
            var settings = new GenerationSettings();
            samples = new List<(int, GeneratedDungeon, SpawnPlan)>();
            for (int seed = 0; seed < SeedCount; seed++)
            {
                var d = new DungeonGenerator().Generate(settings, seed, depth: 1);
                samples.Add((seed, d, SpawnPlanner.Plan(d, Rules, new DungeonRandom(seed))));
            }
        }

        private void ForEachSample(System.Func<GeneratedDungeon, SpawnPlan, string> check)
        {
            var failures = new List<string>();
            foreach (var (seed, d, plan) in samples)
            {
                string error = check(d, plan);
                if (error != null) failures.Add($"seed {seed}: {error}");
            }
            Assert.IsEmpty(failures, $"{failures.Count}/{SeedCount}개 seed 실패:\n" + string.Join("\n", failures.Take(10)));
        }

        /// <summary>일반 방 아이템 + 보물방·금고방의 확정 아이템.</summary>
        private static IEnumerable<Vector2Int> AllItems(SpawnPlan plan) =>
            plan.Items.Concat(plan.RewardItems.Select(r => r.position));

        private static bool InSafeZone(GeneratedDungeon d, Vector2Int t) =>
            d.Entrance.Bounds.Contains(t) || GridUtils.ManhattanDistance(t, d.Entrance.Center) <= Rules.EntranceSafeRadius;

        private static string CheckCommon(GeneratedDungeon d, List<Vector2Int> list, string what)
        {
            if (list.Distinct().Count() != list.Count) return $"{what} 위치 중복";
            var bad = list.FirstOrDefault(t => !d.Map.IsWalkable(t));
            if (list.Any(t => !d.Map.IsWalkable(t))) return $"{what} {bad}가 벽";
            if (list.Contains(d.Exit.StairsPosition)) return $"{what}가 계단 위";
            return null;
        }

        [Test]
        public void SameSeed_ProducesSamePlan()
        {
            var settings = new GenerationSettings();
            var d = new DungeonGenerator().Generate(settings, 5, depth: 1);
            var a = SpawnPlanner.Plan(d, Rules, new DungeonRandom(9));
            var b = SpawnPlanner.Plan(d, Rules, new DungeonRandom(9));
            CollectionAssert.AreEqual(a.Monsters, b.Monsters);
            CollectionAssert.AreEqual(a.Items, b.Items);
            CollectionAssert.AreEqual(a.RewardItems, b.RewardItems);
            CollectionAssert.AreEqual(a.Food, b.Food);
            CollectionAssert.AreEqual(a.Traps, b.Traps);
        }

        [Test]
        public void ZeroCounts_ProduceNoMonstersFoodOrTraps()
        {
            var d = samples[0].dungeon;
            var plan = SpawnPlanner.Plan(d, new SpawnRules { EntranceSafeRadius = 4 }, new DungeonRandom(0));
            Assert.IsEmpty(plan.Monsters);
            Assert.IsEmpty(plan.Food);
            Assert.IsEmpty(plan.Traps);
            Assert.IsEmpty(plan.Items);
            Assert.AreEqual(d.Rooms.Count(r => r.GuaranteesItem), plan.RewardItems.Count, "확정 아이템 방은 ItemCount와 무관");
        }

        [Test]
        public void Monsters_AreOutsideEntranceRoomAndSafeRadius()
        {
            ForEachSample((d, plan) =>
            {
                if (plan.Monsters.Count != Rules.MonsterCount) return $"몬스터 {plan.Monsters.Count}마리";
                var common = CheckCommon(d, plan.Monsters, "몬스터");
                if (common != null) return common;
                var bad = plan.Monsters.Where(t => InSafeZone(d, t)).ToList();
                return bad.Count == 0 ? null : $"몬스터가 입구 안전지대에 있음: {bad[0]}";
            });
        }

        [Test]
        public void Items_ExactCount_InsideOrdinaryRooms()
        {
            ForEachSample((d, plan) =>
            {
                if (plan.Items.Count != Rules.ItemCount) return $"아이템 {plan.Items.Count}개";
                var common = CheckCommon(d, plan.Items, "아이템");
                if (common != null) return common;

                foreach (var item in plan.Items)
                {
                    var room = d.Rooms.FirstOrDefault(r => r.Bounds.Contains(item));
                    if (room == null) return $"아이템 {item}가 방 밖";
                    if (room is EntranceRoom || room is PassageRoom || room.GuaranteesItem)
                        return $"아이템 {item}가 {room.GetType().Name}에 있음";
                }
                return null;
            });
        }

        [Test]
        public void Items_GoAroundTheRooms_BeforeSharingOne()
        {
            var rules = new SpawnRules { ItemCount = 12 }; // 아이템을 놓을 방보다 많다
            foreach (var (seed, d, _) in samples)
            {
                var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(seed));
                Assert.AreEqual(12, plan.Items.Count, $"seed {seed}");
                Assert.IsNull(CheckCommon(d, plan.Items, "아이템"), $"seed {seed}");

                var perRoom = d.Rooms.Where(r => (r is StandardRoom || r is ExitRoom) && !r.GuaranteesItem)
                    .Select(r => plan.Items.Count(r.Bounds.Contains)).ToList();
                Assert.LessOrEqual(perRoom.Max() - perRoom.Min(), 1, $"seed {seed}: 방마다 {string.Join(", ", perRoom)}개");
            }
        }

        [Test]
        public void RewardItems_AreInTheirOwnRoom()
        {
            ForEachSample((d, plan) =>
            {
                var common = CheckCommon(d, plan.RewardItems.Select(r => r.position).ToList(), "확정 아이템");
                if (common != null) return common;
                foreach (var (position, room) in plan.RewardItems)
                    if (!room.GuaranteesItem || !room.Bounds.Contains(position)) return $"확정 아이템 {position}가 제 방에 없음";

                var treasure = d.Rooms.OfType<TreasureRoom>().FirstOrDefault();
                if (treasure != null && !plan.RewardItems.Contains((treasure.Center, treasure))) return "보물방 중앙에 아이템 없음";
                return null;
            });
        }

        [Test]
        public void Food_AvoidsStartStairsAndItems()
        {
            ForEachSample((d, plan) =>
            {
                if (plan.Food.Count != Rules.FoodCount) return $"음식 {plan.Food.Count}개";
                var common = CheckCommon(d, plan.Food, "음식");
                if (common != null) return common;
                if (plan.Food.Contains(d.Entrance.Center)) return "음식이 시작 지점 위";
                if (plan.Food.Any(AllItems(plan).Contains)) return "음식이 아이템과 겹침";
                return null;
            });
        }

        [Test]
        public void Traps_AvoidSafeZoneDoorsAndOtherSpawns()
        {
            ForEachSample((d, plan) =>
            {
                if (plan.Traps.Count != Rules.TrapCount) return $"함정 {plan.Traps.Count}개";
                var common = CheckCommon(d, plan.Traps, "함정");
                if (common != null) return common;
                if (plan.Traps.Any(t => InSafeZone(d, t))) return "함정이 입구 안전지대에 있음";
                if (plan.Traps.Any(t => d.Doors.Any(door => door.Position == t))) return "함정이 문 위";
                var others = new HashSet<Vector2Int>(plan.Monsters.Concat(AllItems(plan)).Concat(plan.Food));
                if (plan.Traps.Any(others.Contains)) return "함정이 다른 스폰과 겹침";
                return null;
            });
        }

        [Test]
        public void Traps_NeverBlockAnyPath()
        {
            // 함정 칸을 전부 피해서도 나머지 바닥은 시작 지점에서 모두 닿아야 한다
            ForEachSample((d, plan) =>
            {
                var traps = new HashSet<Vector2Int>(plan.Traps);
                int open = d.Map.GetAllWalkableTiles().Count - traps.Count;
                int reached = MapAnalysis.Reachable(d.Map, d.Entrance.Center, traps).Count;
                return reached == open ? null : $"함정 때문에 {open - reached}칸이 고립됨";
            });
        }

        [Test]
        public void Gold_AvoidsOtherPickupsAndTraps()
        {
            var rules = Rules;
            rules.GoldPileCount = 4;
            int treasureRooms = 0;
            foreach (var (seed, d, _) in samples)
            {
                var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(seed));
                Assert.AreEqual(4, plan.Gold.Count, $"seed {seed}: 골드 더미 수");
                Assert.IsNull(CheckCommon(d, plan.Gold, "골드"), $"seed {seed}");
                Assert.IsNull(CheckCommon(d, plan.TreasureGold, "보물방 골드"), $"seed {seed}");

                int treasures = d.Rooms.OfType<TreasureRoom>().Count();
                treasureRooms += treasures;
                Assert.AreEqual(treasures, plan.TreasureGold.Count, $"seed {seed}: 보물방마다 큰 더미 하나");

                var gold = plan.Gold.Concat(plan.TreasureGold).ToList();
                var others = new HashSet<Vector2Int>(AllItems(plan).Concat(plan.Food).Concat(plan.Keys).Concat(plan.Traps));
                Assert.IsFalse(gold.Any(others.Contains), $"seed {seed}: 골드가 다른 스폰과 겹침");
            }
            Assert.Greater(treasureRooms, 0, "표본에 보물방이 없어 큰 더미를 확인하지 못함");
        }

        [Test]
        public void ReservedRoom_StaysEmpty()
        {
            var settings = new GenerationSettings();
            int checkedCount = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                var d = new DungeonGenerator().Generate(settings, seed, depth: 6); // 상점이 나오는 층
                var shop = d.Rooms.OfType<StandardRoom>().OrderByDescending(r => r.Bounds.width * r.Bounds.height).FirstOrDefault();
                if (shop == null) continue;
                checkedCount++;

                var rules = Rules;
                rules.GoldPileCount = 4;
                rules.ReservedRoom = shop;
                var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(seed));
                var all = plan.Monsters.Concat(AllItems(plan)).Concat(plan.Food).Concat(plan.Keys)
                    .Concat(plan.Gold).Concat(plan.TreasureGold).Concat(plan.Traps);
                Assert.IsFalse(all.Any(shop.Bounds.Contains), $"seed {seed}: 예약된 방 안에 스폰됨");
                Assert.AreEqual(d.LockedDoors.Count, plan.Keys.Count, $"seed {seed}: 잠긴 문마다 열쇠 하나");
                Assert.AreEqual(rules.ItemCount, plan.Items.Count, $"seed {seed}: 상점이 있어도 아이템 수는 그대로");
            }
            Assert.Greater(checkedCount, 0);
        }
    }
}
