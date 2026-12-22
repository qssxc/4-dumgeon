using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>방 모양(RoomShape)과 그것을 쓰는 StandardRoom·ShapeStage 테스트.</summary>
    public class RoomShapeTests
    {
        private const int MaxSize = 13;

        private static IEnumerable<RoomShape> AllShapes => RoomShapeCatalog.Create(new RoomShapeWeights()).Select(s => s.shape);

        /// <summary>바닥 '#', 벽 '.'. 첫 줄이 가장 위.</summary>
        private static string Draw(RoomShape shape, int w, int h, int rotation = 0)
        {
            var tiles = new HashSet<Vector2Int>(shape.GetTiles(new RectInt(0, 0, w, h), rotation));
            return string.Join("\n", Enumerable.Range(0, h).Select(r =>
                new string(Enumerable.Range(0, w).Select(x => tiles.Contains(new Vector2Int(x, h - 1 - r)) ? '#' : '.').ToArray())));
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

        // ───────────── 모양 ─────────────

        [Test]
        public void Shapes_LookAsIntended()
        {
            Assert.AreEqual(Rows("..###..", ".#####.", "#######", "#######", "#######", ".#####.", "..###.."), Draw(new CircleShape(), 7, 7));
            Assert.AreEqual(Rows("######", "######", "######", "...###", "...###", "...###"), Draw(new LShape(), 6, 6));
            Assert.AreEqual(Rows("######", "######", "######", "..##..", "..##..", "..##.."), Draw(new TShape(), 6, 6));
            Assert.AreEqual(Rows("..##..", "..##..", "######", "######", "..##..", "..##.."), Draw(new CrossShape(), 6, 6));
            Assert.AreEqual(Rows("##..##", "##..##", "##..##", "######", "######", "######"), Draw(new UShape(), 6, 6));
            Assert.AreEqual(Rows("#######", "#######", "##...##", "##...##", "##...##", "#######", "#######"), Draw(new RingShape(), 7, 7));
            Assert.AreEqual(Rows("###", "###"), Draw(new RectangleShape(), 3, 2));
        }

        [Test]
        public void Rotation_TurnsClockwise()
        {
            // ㄱ자형의 벽 구석: 왼쪽 아래 → 왼쪽 위 → 오른쪽 위 → 오른쪽 아래
            var corners = new[] { new Vector2Int(0, 0), new Vector2Int(0, 7), new Vector2Int(5, 7), new Vector2Int(5, 0) };
            for (int r = 0; r < 4; r++)
            {
                var tiles = new LShape().GetTiles(new RectInt(0, 0, 6, 8), r);
                CollectionAssert.AreEqual(new[] { corners[r] }, corners.Where(c => !tiles.Contains(c)), $"회전 {r}");
            }
        }

        [Test]
        public void EveryShape_IsConnectedAndSpansItsBounds_AtAnySizeAndRotation()
        {
            foreach (var shape in AllShapes)
            for (int w = shape.MinSize; w <= MaxSize; w++)
            for (int h = shape.MinSize; h <= MaxSize; h++)
            for (int r = 0; r < 4; r++)
            {
                string at = $"{shape.GetType().Name} {w}x{h} 회전 {r}";
                var b = new RectInt(3, 5, w, h);
                var tiles = new HashSet<Vector2Int>(shape.GetTiles(b, r));

                Assert.IsTrue(IsConnected(tiles), $"{at}: 바닥이 끊김\n{Draw(shape, w, h, r)}");
                Assert.AreEqual((b.xMin, b.xMax - 1, b.yMin, b.yMax - 1),
                    (tiles.Min(t => t.x), tiles.Max(t => t.x), tiles.Min(t => t.y), tiles.Max(t => t.y)),
                    $"{at}: 영역을 다 쓰지 않거나 벗어남");
            }
        }

        // ───────────── StandardRoom ─────────────

        [Test]
        public void StandardRoom_ConnectsADoorAnywhereOnItsWalls()
        {
            foreach (var shape in AllShapes)
            foreach (var (w, h) in new[] { (7, 7), (8, 11), (11, 8) })
            for (int r = 0; r < 4; r++)
            {
                var b = new RectInt(2, 2, w, h);
                var doors = Enumerable.Range(b.xMin, w).SelectMany(x => new[] { new Vector2Int(x, b.yMin - 1), new Vector2Int(x, b.yMax) })
                    .Concat(Enumerable.Range(b.yMin, h).SelectMany(y => new[] { new Vector2Int(b.xMin - 1, y), new Vector2Int(b.xMax, y) }));

                foreach (var door in doors)
                {
                    var room = new StandardRoom(b, new RoomShapeChoice(shape, r));
                    room.SetConnectedDoors(new[] { door });
                    var canvas = new DungeonCanvas(w + 4, h + 4);
                    room.Paint(canvas);
                    var floor = new HashSet<Vector2Int>(canvas.GetFloorTiles());

                    Assert.IsTrue(floor.All(b.Contains), $"{shape.GetType().Name} {door}: 영역 밖을 팜");
                    floor.Add(door);
                    Assert.IsTrue(IsConnected(floor), $"{shape.GetType().Name} {w}x{h} 회전 {r}: 문 {door}가 방과 안 이어짐");
                }
            }
        }

        [Test]
        public void StandardRoom_SpawnPointsAreDistinctFloorTiles()
        {
            foreach (var shape in AllShapes)
            for (int r = 0; r < 4; r++)
            {
                var b = new RectInt(0, 0, 9, 7);
                var points = new StandardRoom(b, new RoomShapeChoice(shape, r)).GetContentSpawnPoints(3, new DungeonRandom(r));
                Assert.AreEqual(3, points.Distinct().Count(), shape.GetType().Name);
                CollectionAssert.IsSubsetOf(points, shape.GetTiles(b, r), shape.GetType().Name);
            }
        }

        // ───────────── 생성 ─────────────

        [Test]
        public void Generation_UsesEveryShape_OnlyWhereItFits()
        {
            var seen = new HashSet<System.Type>();
            for (int seed = 0; seed < 50; seed++)
                foreach (var room in new DungeonGenerator().Generate(new GenerationSettings(), seed, depth: 1).Rooms.OfType<StandardRoom>())
                {
                    seen.Add(room.Shape.GetType());
                    Assert.IsTrue(room.Shape.Fits(room.Bounds), $"seed {seed}: {room.Shape.GetType().Name} {room.Bounds}");
                }
            CollectionAssert.AreEquivalent(AllShapes.Select(s => s.GetType()), seen);
        }

        [Test]
        public void EachShapeAlone_KeepsWholeDungeonReachable()
        {
            var only = new Dictionary<string, RoomShapeWeights>
            {
                ["circle"] = new RoomShapeWeights { rectangle = 0, lShape = 0, tShape = 0, cross = 0, uShape = 0, ring = 0 },
                ["lShape"] = new RoomShapeWeights { rectangle = 0, circle = 0, tShape = 0, cross = 0, uShape = 0, ring = 0 },
                ["tShape"] = new RoomShapeWeights { rectangle = 0, circle = 0, lShape = 0, cross = 0, uShape = 0, ring = 0 },
                ["cross"] = new RoomShapeWeights { rectangle = 0, circle = 0, lShape = 0, tShape = 0, uShape = 0, ring = 0 },
                ["uShape"] = new RoomShapeWeights { rectangle = 0, circle = 0, lShape = 0, tShape = 0, cross = 0, ring = 0 },
                ["ring"] = new RoomShapeWeights { rectangle = 0, circle = 0, lShape = 0, tShape = 0, cross = 0, uShape = 0 },
            };
            foreach (var (name, weights) in only)
                for (int seed = 0; seed < 40; seed++)
                {
                    var settings = new GenerationSettings { shapeWeights = weights, extraLoopChance = 1f };
                    var d = new DungeonGenerator().Generate(settings, seed, depth: 1);
                    Assert.AreEqual(d.Map.GetAllWalkableTiles().Count, MapAnalysis.Reachable(d.Map, d.Entrance.Center).Count,
                        $"{name} seed {seed}: 못 가는 칸이 있음");
                }
        }
    }
}
