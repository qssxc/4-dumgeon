using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using static DungeonCore.Tests.SpawnPlannerTests;

namespace DungeonCore.Tests
{
    /// <summary>몬스터 재출현(MonsterRespawner)의 때와 자리 규칙.</summary>
    public class MonsterRespawnerTests
    {
        private static readonly Func<Vector2Int, bool> NothingInTheWay = _ => false;

        private static Vector2Int V(int x, int y = 0) => new Vector2Int(x, y);

        private static MonsterRespawner MakeRespawner(DungeonMap map, int limit = 1, int interval = 1, int minDistance = 3) =>
            new MonsterRespawner(map, map.GetAllWalkableTiles().ToList(), limit,
                new RespawnSettings { interval = interval, minDistance = minDistance }, new DungeonRandom(1));

        // ═════════════ 때 ═════════════

        [Test]
        public void SpawnsOne_EveryInterval_WhileBelowLimit()
        {
            var respawner = MakeRespawner(MakeMap(".........."), limit: 3, interval: 5);
            var turns = Enumerable.Range(1, 15).Where(_ => respawner.Tick(0, V(0), NothingInTheWay) != null);
            CollectionAssert.AreEqual(new[] { 5, 10, 15 }, turns.ToList());
        }

        [Test]
        public void FullFloor_IsCheckedAgainAfterAnotherInterval()
        {
            // 5턴째 확인 때 꽉 차 있었으면, 6턴째에 한 마리가 죽어도 채우는 건 10턴째
            var respawner = MakeRespawner(MakeMap(".........."), limit: 3, interval: 5);
            var turns = Enumerable.Range(1, 12).Where(t => respawner.Tick(t <= 5 ? 3 : 2, V(0), NothingInTheWay) != null);
            CollectionAssert.AreEqual(new[] { 10 }, turns.ToList());
        }

        [Test]
        public void NoFreeTile_IsRetriedEveryTurn()
        {
            // 8턴째에야 빈 칸이 생기면 바로 나타나고, 그다음은 다시 5턴 뒤
            var respawner = MakeRespawner(MakeMap(".........."), interval: 5);
            var turns = Enumerable.Range(1, 13).Where(t => respawner.Tick(0, V(0), _ => t < 8) != null);
            CollectionAssert.AreEqual(new[] { 8, 13 }, turns.ToList());
        }

        [Test]
        public void ZeroInterval_TurnsRespawnOff()
        {
            var respawner = MakeRespawner(MakeMap(".........."), interval: 0);
            Assert.IsFalse(Enumerable.Range(1, 100).Any(_ => respawner.Tick(0, V(0), NothingInTheWay) != null));
        }

        // ═════════════ 자리 ═════════════

        [Test]
        public void Tile_DistanceIsMeasuredOnFoot()
        {
            // (0,2)는 바로 두 칸 위지만 벽을 돌아 걸으면 10걸음이라, 10걸음 이상인 유일한 칸이다
            var map = MakeMap(
                "......",
                "#####.",
                "......");
            Assert.AreEqual(V(0, 2), MakeRespawner(map, minDistance: 10).Tick(0, V(0, 0), NothingInTheWay));
            Assert.IsNull(MakeRespawner(map, minDistance: 11).Tick(0, V(0, 0), NothingInTheWay));
        }

        [Test]
        public void Tile_BehindLockedDoor_IsUsedOnlyOnceOpened()
        {
            var map = MakeMap("..........");
            map.SetBlocked(V(5));
            var respawner = new MonsterRespawner(map, new[] { V(8) }, 1,
                new RespawnSettings { interval = 1, minDistance = 3 }, new DungeonRandom(1));

            Assert.IsNull(respawner.Tick(0, V(0), NothingInTheWay));
            map.ClearBlocked(V(5));
            Assert.AreEqual(V(8), respawner.Tick(0, V(0), NothingInTheWay));
        }

        [Test]
        public void Tile_SkipsUnavailableOnes()
        {
            var respawner = MakeRespawner(MakeMap(".........."));
            Assert.AreEqual(V(7), respawner.Tick(0, V(0), t => t != V(7)));
        }

        [Test]
        public void GeneratedDungeons_HaveAPlaceWhereverThePlayerIs()
        {
            // 기본값 그대로, 플레이어가 어느 방에 서 있어도 시야 밖에 자리가 있고 처음 배치 규칙을 지키는지
            const int visionRadius = 7;
            var settings = new RespawnSettings();
            int checkedCount = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                var d = new DungeonGenerator().Generate(new GenerationSettings(), seed, depth: 1 + seed % 20);
                var reserved = d.Rooms.OfType<StandardRoom>().FirstOrDefault(); // 상점 방 대신
                var tiles = SpawnPlanner.MonsterTiles(d, reserved);
                var walkable = MapAnalysis.Reachable(d.Map, d.Entrance.Center);

                foreach (var room in d.Rooms)
                {
                    var player = walkable.Where(room.Bounds.Contains).OrderBy(t => t.x).ThenBy(t => t.y).ToList();
                    if (player.Count == 0) continue; // 잠긴 방 안
                    var pos = player[player.Count / 2];
                    bool Seen(Vector2Int t) => GridUtils.ChebyshevDistance(pos, t) <= visionRadius && GridUtils.HasLineOfSight(d.Map, pos, t);

                    var respawner = new MonsterRespawner(d.Map, tiles, 1, settings, new DungeonRandom(seed)) { TurnsLeft = 1 };
                    var spot = respawner.Tick(0, pos, Seen);
                    string where = $"seed {seed}, 플레이어 {pos}({room.GetType().Name})";
                    Assert.IsNotNull(spot, $"{where}: 놓을 자리가 없음");

                    var t = spot.Value;
                    var home = d.Rooms.FirstOrDefault(r => r.Bounds.Contains(t));
                    Assert.IsTrue(home == null || home.AllowsMonsters, $"{where}: {t}는 몬스터를 두지 않는 {home?.GetType().Name}");
                    Assert.AreNotEqual(d.Exit.StairsPosition, t, $"{where}: 계단 위");
                    Assert.IsTrue(reserved == null || home != reserved, $"{where}: 예약된 방 안");
                    Assert.IsFalse(Seen(t), $"{where}: {t}는 보이는 칸");
                    Assert.GreaterOrEqual(MapAnalysis.Distances(d.Map, pos)[t], settings.minDistance, where);
                    checkedCount++;
                }
            }
            Assert.Greater(checkedCount, 400);
        }
    }
}
