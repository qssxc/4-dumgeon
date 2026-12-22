using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>통로(PassageRoom) 종류와 층별 비율, 갈림길 테스트.</summary>
    public class PassageTests
    {
        private static readonly PassageKind[] AllKinds = { PassageKind.Tunnel, PassageKind.Perimeter, PassageKind.Ring };

        private static HashSet<Vector2Int> Paint(PassageKind kind, RectInt bounds, params Vector2Int[] doors)
        {
            var room = PassageCatalog.Create(kind, bounds);
            room.SetConnectedDoors(doors);
            var canvas = new DungeonCanvas(bounds.xMax + 2, bounds.yMax + 2);
            room.Paint(canvas);
            return new HashSet<Vector2Int>(canvas.GetFloorTiles());
        }

        /// <summary>바닥 '#', 벽 '.'. 첫 줄이 가장 위.</summary>
        private static string Draw(PassageKind kind, RectInt b, params Vector2Int[] doors)
        {
            var tiles = Paint(kind, b, doors);
            return string.Join("\n", Enumerable.Range(0, b.height).Select(r => new string(Enumerable.Range(0, b.width)
                .Select(x => tiles.Contains(new Vector2Int(b.xMin + x, b.yMax - 1 - r)) ? '#' : '.').ToArray())));
        }

        private static string Rows(params string[] rows) => string.Join("\n", rows);

        private static bool IsConnected(HashSet<Vector2Int> tiles)
        {
            var visited = new HashSet<Vector2Int> { tiles.First() };
            var queue = new Queue<Vector2Int>(visited);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var dir in GridUtils.Directions4)
                    if (tiles.Contains(p + dir) && visited.Add(p + dir)) queue.Enqueue(p + dir);
            }
            return visited.Count == tiles.Count;
        }

        [Test]
        public void Passages_LookAsIntended()
        {
            var b = new RectInt(2, 2, 7, 7);
            var left = new Vector2Int(1, 3);   // 왼쪽 벽, 아래에서 둘째 칸
            var top = new Vector2Int(7, 9);    // 위쪽 벽, 오른쪽에서 둘째 칸
            var right = new Vector2Int(9, 5);  // 오른쪽 벽 가운데

            Assert.AreEqual(Rows(".....#.", ".....#.", ".....#.", "..####.", "..#....", "###....", "......."),
                Draw(PassageKind.Tunnel, b, left, top), "문에서 곧게 나와 중심에서 만남");
            Assert.AreEqual(Rows("######.", "#......", "#......", "#......", "#......", "#......", "......."),
                Draw(PassageKind.Perimeter, b, left, top), "왼쪽 위 모서리를 도는 쪽이 짧음");
            Assert.AreEqual(Rows(".......", ".......", ".......", "..#####", "..#.#..", "#####..", "......."),
                Draw(PassageKind.Ring, b, left, right), "기둥을 도는 고리를 거침");
            Assert.AreEqual(Rows("###", "#.#", "###"),
                Draw(PassageKind.Ring, new RectInt(2, 2, 3, 3), new Vector2Int(1, 3), new Vector2Int(5, 3)));
        }

        [Test]
        public void EveryKind_ConnectsAnyDoors_WithoutLeavingBounds()
        {
            foreach (var kind in AllKinds)
            foreach (var (w, h) in new[] { (3, 3), (3, 8), (8, 3), (5, 6), (8, 8) })
            for (int seed = 0; seed < 200; seed++)
            {
                var b = new RectInt(2, 2, w, h);
                var walls = Enumerable.Range(b.xMin, w).SelectMany(x => new[] { new Vector2Int(x, b.yMin - 1), new Vector2Int(x, b.yMax) })
                    .Concat(Enumerable.Range(b.yMin, h).SelectMany(y => new[] { new Vector2Int(b.xMin - 1, y), new Vector2Int(b.xMax, y) }))
                    .ToList();
                new DungeonRandom(seed).Shuffle(walls);
                var doors = walls.Take(1 + seed % 5).ToArray();
                string at = $"{kind} {w}x{h} 문 {string.Join(" ", doors)}";

                var floor = Paint(kind, b, doors);
                Assert.IsTrue(floor.All(b.Contains), $"{at}: 영역 밖을 팜");
                if (kind != PassageKind.Tunnel) Assert.Less(floor.Count, w * h, $"{at}: 가운데 벽이 안 남음");
                floor.UnionWith(doors);
                Assert.IsTrue(IsConnected(floor), $"{at}: 문이 안 이어짐\n{Draw(kind, b, doors)}");
            }
        }

        [TestCase(1, new[] { 21f, 2f, 3f })]
        [TestCase(5, new[] { 21f, 2f, 3f })]
        [TestCase(6, new[] { 0f, 25f, 0f })]
        [TestCase(15, new[] { 12f, 5f, 8f })]
        [TestCase(20, new[] { 0f, 21f, 4f })]
        [TestCase(99, new[] { 19f, 2f, 5f })]
        public void DefaultWeights_FollowDepth(int depth, float[] expected)
        {
            var table = PassageCatalog.CreateDefaultWeights();
            Assert.AreEqual(expected, PassageCatalog.WeightsFor(table, depth, new RectInt(0, 0, 5, 5)));
            Assert.AreEqual(new[] { expected[0], 0f, 0f }, PassageCatalog.WeightsFor(table, depth, new RectInt(0, 0, 2, 5)),
                "작은 영역에는 기본 통로만");
        }

        [Test]
        public void PassageStage_FallsBackToTunnel_WhenNothingIsAllowed()
        {
            var layout = new RoomLayout();
            layout.Tunnels.Add(layout.AddRoom(new RectInt(0, 0, 5, 5)));
            foreach (var table in new[] { new PassageWeights[0], new[] { new PassageWeights { tunnel = 0 } } })
                Assert.AreEqual(PassageKind.Tunnel, PassageStage.Assign(layout, table, 1, new DungeonRandom(0))[0]);
        }

        [Test]
        public void EachKindAlone_KeepsWholeDungeonReachable()
        {
            var tables = new (System.Type type, PassageWeights weights)[]
            {
                (typeof(TunnelRoom), new PassageWeights()),
                (typeof(PerimeterRoom), new PassageWeights { tunnel = 0, perimeter = 1 }),
                (typeof(RingTunnelRoom), new PassageWeights { tunnel = 0, ring = 1 }),
            };
            foreach (var (type, weights) in tables)
                for (int seed = 0; seed < 60; seed++)
                {
                    var settings = new GenerationSettings { passageWeights = new[] { weights } };
                    var d = new DungeonGenerator().Generate(settings, seed, depth: 1);
                    Assert.IsTrue(d.Rooms.OfType<PassageRoom>().All(r => r.GetType() == type), $"{type.Name} seed {seed}");
                    Assert.AreEqual(d.Map.GetAllWalkableTiles().Count, MapAnalysis.Reachable(d.Map, d.Entrance.Center).Count,
                        $"{type.Name} seed {seed}: 못 가는 칸이 있음");
                }
        }

        [Test]
        public void PassageKinds_DoNotAffectRoomsOrDoors()
        {
            for (int seed = 0; seed < 30; seed++)
            {
                GeneratedDungeon Make(PassageWeights w) => new DungeonGenerator().Generate(
                    new GenerationSettings { passageWeights = new[] { w } }, seed, depth: 1);
                var a = Make(new PassageWeights());
                var b = Make(new PassageWeights { tunnel = 0, ring = 1 });
                CollectionAssert.AreEqual(a.Rooms.Select(r => r.Bounds), b.Rooms.Select(r => r.Bounds), $"seed {seed}");
                CollectionAssert.AreEqual(a.Doors.Select(x => x.Position), b.Doors.Select(x => x.Position), $"seed {seed}");
                CollectionAssert.AreEqual(a.Rooms.OfType<StandardRoom>().Select(r => r.Shape.GetType()),
                    b.Rooms.OfType<StandardRoom>().Select(r => r.Shape.GetType()), $"seed {seed}");
            }
        }

        [Test]
        public void BranchChance_ControlsForkedPassages()
        {
            int Forks(float chance) => Enumerable.Range(0, 60).Sum(seed =>
            {
                var d = new DungeonGenerator().Generate(new GenerationSettings { passageBranchChance = chance }, seed, depth: 1);
                return d.Rooms.OfType<PassageRoom>().Count(p => d.Doors.Count(x => x.Connects(p)) > 2);
            });
            Assert.AreEqual(0, Forks(0f));
            Assert.Greater(Forks(1f), 20);
        }
    }
}
