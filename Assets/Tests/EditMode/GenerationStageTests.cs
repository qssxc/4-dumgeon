using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 생성 단계(Stages/)를 하나씩 직접 호출하는 단위 테스트.
    /// 손으로 만든 입력은 정확한 값을, 무작위 입력은 항상 지켜야 할 조건을 검사한다.
    /// </summary>
    public class GenerationStageTests
    {
        private const int SeedCount = 100;

        private static readonly Vector2Int[] Dirs4 =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
        };

        private static RoomLayout MakeLayout(params RectInt[] bounds)
        {
            var layout = new RoomLayout();
            foreach (var b in bounds)
            {
                int i = layout.AddRoom(b);
                layout.Contents.Add(i);
            }
            return layout;
        }

        private static void MakeTunnel(RoomLayout layout, int index)
        {
            layout.Contents.Remove(index);
            layout.Tunnels.Add(index);
        }

        // ═════════════ LoopStage.AreAdjacent ═════════════

        [TestCase(6, 0, ExpectedResult = true, TestName = "AreAdjacent_RightWithOneWallGap")]
        [TestCase(0, 6, ExpectedResult = true, TestName = "AreAdjacent_AboveWithOneWallGap")]
        [TestCase(-6, 0, ExpectedResult = true, TestName = "AreAdjacent_LeftWithOneWallGap")]
        [TestCase(6, 4, ExpectedResult = true, TestName = "AreAdjacent_OneTileOverlap")]
        [TestCase(5, 0, ExpectedResult = false, TestName = "AreAdjacent_TouchingWithoutWall")]
        [TestCase(7, 0, ExpectedResult = false, TestName = "AreAdjacent_TwoTileGap")]
        [TestCase(6, 5, ExpectedResult = false, TestName = "AreAdjacent_CornerOnly")]
        public bool AreAdjacent(int bx, int by)
        {
            var a = new RectInt(0, 0, 5, 5);
            var b = new RectInt(bx, by, 5, 5);
            Assert.AreEqual(LoopStage.AreAdjacent(a, b), LoopStage.AreAdjacent(b, a), "대칭이어야 함");
            return LoopStage.AreAdjacent(a, b);
        }

        // ═════════════ BuildStage.ComputeDoorPosition ═════════════

        [TestCase(6, 2, 5, 3, TestName = "Door_Right")]
        [TestCase(-6, 2, -1, 3, TestName = "Door_Left")]
        [TestCase(1, 6, 2, 5, TestName = "Door_Above")]
        [TestCase(1, -6, 2, -1, TestName = "Door_Below")]
        [TestCase(6, 4, 5, 4, TestName = "Door_OneTileOverlap")]
        public void ComputeDoorPosition_IsCenterOfSharedWall(int bx, int by, int doorX, int doorY)
        {
            var a = new RectInt(0, 0, 5, 5);
            var b = new RectInt(bx, by, 5, 5);
            var expected = new Vector2Int(doorX, doorY);
            Assert.AreEqual(expected, BuildStage.ComputeDoorPosition(a, b));
            Assert.AreEqual(expected, BuildStage.ComputeDoorPosition(b, a), "대칭이어야 함");
        }

        // ═════════════ LayoutStage 기하 ═════════════

        [TestCase(6, 0, ExpectedResult = false, TestName = "Collides_OneWallGap_IsFree")]
        [TestCase(20, 20, ExpectedResult = false, TestName = "Collides_FarAway_IsFree")]
        [TestCase(5, 0, ExpectedResult = true, TestName = "Collides_TouchingEdge")]
        [TestCase(5, 5, ExpectedResult = true, TestName = "Collides_TouchingCorner")]
        [TestCase(2, 2, ExpectedResult = true, TestName = "Collides_Overlapping")]
        public bool CollidesWithAny(int cx, int cy)
        {
            var layout = MakeLayout(new RectInt(0, 0, 5, 5));
            return LayoutStage.CollidesWithAny(new RectInt(cx, cy, 3, 3), layout);
        }

        [Test]
        public void ComputeCandidateBounds_IsAlwaysAdjacentToSource()
        {
            var prev = new RectInt(10, 10, 6, 8);
            for (int seed = 0; seed < SeedCount; seed++)
            {
                var rng = new DungeonRandom(seed);
                foreach (var dir in GridUtils.Directions4)
                {
                    int w = rng.Range(3, 12), h = rng.Range(3, 12);
                    var c = LayoutStage.ComputeCandidateBounds(prev, dir, w, h, rng);

                    Assert.AreEqual((w, h), (c.width, c.height), $"seed {seed} dir {dir}: 크기");
                    Assert.IsTrue(LoopStage.AreAdjacent(prev, c), $"seed {seed} dir {dir}: {c}가 {prev}와 인접하지 않음");

                    var toward = c.center - prev.center;
                    Assert.Greater(Vector2.Dot(toward, dir), 0f, $"seed {seed} dir {dir}: 반대 방향에 배치됨");
                }
            }
        }

        [Test]
        public void TryPlaceRoom_AddsAdjacentRoomAndEdge()
        {
            for (int seed = 0; seed < SeedCount; seed++)
            {
                var rng = new DungeonRandom(seed);
                var layout = MakeLayout(new RectInt(0, 0, 6, 6), new RectInt(-20, -20, 4, 4));

                Assert.IsTrue(LayoutStage.TryPlaceRoom(layout, rng, 0, 4, 8, out int idx), $"seed {seed}");
                Assert.AreEqual(2, idx);
                Assert.AreEqual(3, layout.Count);
                Assert.AreEqual(1, layout.Edges.Count);
                Assert.AreEqual((0, 2), (layout.Edges[0].A, layout.Edges[0].B));

                var placed = layout.Bounds[idx];
                Assert.IsTrue(LoopStage.AreAdjacent(layout.Bounds[0], placed), $"seed {seed}: 인접 아님");
                Assert.IsTrue(placed.width is >= 4 and <= 8 && placed.height is >= 4 and <= 8, $"seed {seed}: 크기 {placed.size}");

                var others = MakeLayout(layout.Bounds[0], layout.Bounds[1]);
                Assert.IsFalse(LayoutStage.CollidesWithAny(placed, others), $"seed {seed}: 기존 방과 붙음");
            }
        }

        [Test]
        public void TryPlaceRoom_FailsWhenSurrounded()
        {
            // 가운데 방의 네 변을 모두 다른 방이 벽 1칸 거리로 둘러싸면 붙일 자리가 없다
            var layout = MakeLayout(
                new RectInt(0, 0, 3, 3),
                new RectInt(-30, -30, 63, 29), // 아래
                new RectInt(-30, 4, 63, 29),   // 위
                new RectInt(-30, 0, 29, 3),    // 왼쪽
                new RectInt(4, 0, 29, 3));     // 오른쪽

            Assert.IsFalse(LayoutStage.TryPlaceRoom(layout, new DungeonRandom(0), 0, 3, 5, out _));
            Assert.AreEqual(5, layout.Count, "실패하면 방을 추가하지 않아야 함");
            Assert.IsEmpty(layout.Edges);
        }

        // ═════════════ LayoutStage.WeightedChoice ═════════════

        [Test]
        public void WeightedChoice_ReturnsMinusOne_WhenNoPositiveWeight()
        {
            Assert.AreEqual(-1, LayoutStage.WeightedChoice(new float[0], new DungeonRandom(0)));
            Assert.AreEqual(-1, LayoutStage.WeightedChoice(new[] { 0f, 0f }, new DungeonRandom(0)));
            Assert.AreEqual(-1, LayoutStage.WeightedChoice(new[] { -1f, 0f }, new DungeonRandom(0)));
        }

        [Test]
        public void WeightedChoice_OnlyPicksPositiveWeights()
        {
            var weights = new[] { 0f, -2f, 1f, 0f, 3f };
            var picked = new HashSet<int>();
            for (int seed = 0; seed < SeedCount; seed++)
                picked.Add(LayoutStage.WeightedChoice(weights, new DungeonRandom(seed)));

            CollectionAssert.AreEquivalent(new[] { 2, 4 }, picked);
        }

        // ═════════════ LayoutStage.Build ═════════════

        [Test]
        public void LayoutBuild_ProducesConnectedTreeWithValidTunnels()
        {
            var settings = new GenerationSettings();
            for (int seed = 0; seed < SeedCount; seed++)
            {
                var layout = LayoutStage.Build(settings, new DungeonRandom(seed));
                string at = $"seed {seed}";

                Assert.AreEqual(0, layout.EntranceIndex, at);
                Assert.AreEqual(layout.Count - 1, layout.Edges.Count, $"{at}: 루프 전에는 트리여야 함");
                Assert.AreEqual(layout.Count, RoleStage.ComputeBfsDistances(layout, 0).Count, $"{at}: 연결 안 된 방 있음");

                Assert.IsEmpty(layout.Contents.Intersect(layout.Tunnels), $"{at}: 콘텐츠이면서 통로인 방");
                Assert.AreEqual(layout.Count, layout.Contents.Count + layout.Tunnels.Count, $"{at}: 분류 안 된 방");
                Assert.AreEqual(layout.Contents.Count, layout.Contents.Distinct().Count(), $"{at}: 콘텐츠 중복");
                Assert.GreaterOrEqual(layout.Contents.Count, settings.roomCount, at);

                foreach (var e in layout.Edges)
                    Assert.IsTrue(LoopStage.AreAdjacent(layout.Bounds[e.A], layout.Bounds[e.B]), $"{at}: 연결 {e.A}-{e.B}가 인접하지 않음");

                foreach (int t in layout.Tunnels)
                {
                    int degree = layout.Edges.Count(e => e.A == t || e.B == t);
                    Assert.AreEqual(2, degree, $"{at}: 통로 {t}의 연결 {degree}개");
                    var b = layout.Bounds[t];
                    Assert.IsTrue(b.width >= settings.tunnelMinSize && b.width <= settings.tunnelMaxSize
                               && b.height >= settings.tunnelMinSize && b.height <= settings.tunnelMaxSize,
                        $"{at}: 통로 {t} 크기 {b.size}");
                }
            }
        }

        // ═════════════ LoopStage.Apply ═════════════

        private static RoomLayout MakeLoopLayout()
        {
            // 0-1 가로 인접(이미 연결), 0-2 세로 인접(미연결), 1-2는 인접 아님, 3은 1 오른쪽에 붙은 통로
            var layout = MakeLayout(
                new RectInt(0, 0, 5, 5),
                new RectInt(6, 0, 5, 5),
                new RectInt(0, 6, 5, 5),
                new RectInt(12, 0, 3, 3));
            MakeTunnel(layout, 3);
            layout.Edges.Add(new RoomEdge(0, 1));
            return layout;
        }

        [Test]
        public void LoopStage_ConnectsAdjacentContentRooms_AndSkipsTunnels()
        {
            var layout = MakeLoopLayout();
            LoopStage.Apply(layout, 1f, new DungeonRandom(0));

            var pairs = layout.Edges.Select(e => (e.A, e.B)).ToList();
            CollectionAssert.AreEquivalent(new[] { (0, 1), (0, 2) }, pairs);
        }

        [Test]
        public void LoopStage_SkipsNoLoopRooms()
        {
            var layout = MakeLoopLayout();
            LoopStage.Apply(layout, 1f, new DungeonRandom(0), new HashSet<int> { 2 });
            Assert.AreEqual(1, layout.Edges.Count, "2번 방은 루프 제외라 0-2 연결이 생기면 안 됨");
        }

        [Test]
        public void LoopStage_AddsNothing_WhenChanceIsZero()
        {
            var layout = MakeLoopLayout();
            LoopStage.Apply(layout, 0f, new DungeonRandom(0));
            Assert.AreEqual(1, layout.Edges.Count);
        }

        // ═════════════ RoleStage ═════════════

        private static RoomLayout MakeChainLayout()
        {
            // 0-1-2-3 일렬 연결
            var layout = MakeLayout(
                new RectInt(0, 0, 5, 5), new RectInt(6, 0, 5, 5),
                new RectInt(12, 0, 5, 5), new RectInt(18, 0, 5, 5));
            for (int i = 0; i < 3; i++) layout.Edges.Add(new RoomEdge(i, i + 1));
            return layout;
        }

        [Test]
        public void ComputeBfsDistances_CountsEdgeHops_AndOmitsUnreachable()
        {
            var layout = MakeChainLayout();
            layout.AddRoom(new RectInt(40, 40, 3, 3)); // 4: 연결 없음

            var dist = RoleStage.ComputeBfsDistances(layout, 0);
            CollectionAssert.AreEquivalent(
                new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2, [3] = 3 }, dist);

            layout.Edges.Add(new RoomEdge(0, 3)); // 루프가 생기면 최단 거리로
            Assert.AreEqual(1, RoleStage.ComputeBfsDistances(layout, 0)[3]);
        }

        private static readonly SpecialRoomType[] NoSpecials = new SpecialRoomType[0];
        private static SpecialRoomType[] Treasure(float chance) => new SpecialRoomType[] { new TreasureRoomType(chance) };

        [Test]
        public void RoleStage_ExitIsFarthestContentRoom()
        {
            var layout = MakeChainLayout();
            Assert.AreEqual(3, RoleStage.Assign(layout, NoSpecials, 1, new DungeonRandom(0)).Exit);

            MakeTunnel(layout, 3); // 통로는 출구가 될 수 없다
            Assert.AreEqual(2, RoleStage.Assign(layout, NoSpecials, 1, new DungeonRandom(0)).Exit);
        }

        [Test]
        public void RoleStage_SpecialChance_ControlsSpecialRoom()
        {
            for (int seed = 0; seed < SeedCount; seed++)
            {
                var layout = MakeChainLayout();
                var none = RoleStage.Assign(layout, Treasure(0f), 1, new DungeonRandom(seed));
                var some = RoleStage.Assign(layout, Treasure(1f), 1, new DungeonRandom(seed));

                Assert.IsEmpty(none.Special, $"seed {seed}");
                Assert.AreEqual(1, some.Special.Count, $"seed {seed}");
                var (room, type) = some.Special.Single();
                Assert.IsTrue(room is 1 or 2, $"seed {seed}: 보물방 {room}");
                Assert.IsInstanceOf<TreasureRoomType>(type);
            }
        }

        [Test]
        public void RoleStage_NoSpecial_WhenNoSpareContentRoom()
        {
            var layout = MakeLayout(new RectInt(0, 0, 5, 5), new RectInt(6, 0, 5, 5));
            layout.Edges.Add(new RoomEdge(0, 1));
            Assert.IsEmpty(RoleStage.Assign(layout, Treasure(1f), 1, new DungeonRandom(0)).Special);
        }

        // ═════════════ NormalizeStage ═════════════

        [Test]
        public void NormalizeStage_ShiftsToMarginAndSizesMap()
        {
            var layout = MakeLayout(new RectInt(-3, -2, 4, 4), new RectInt(2, 5, 3, 3));

            var size = NormalizeStage.Apply(layout, 2);

            Assert.AreEqual(new RectInt(2, 2, 4, 4), layout.Bounds[0]);
            Assert.AreEqual(new RectInt(7, 9, 3, 3), layout.Bounds[1]);
            Assert.AreEqual(new Vector2Int(12, 14), size);
        }

        // ═════════════ BuildStage ═════════════

        [Test]
        public void BuildStage_BuildsRoomsDoorsAndTunnelPath()
        {
            // 입구(0) - 통로(1) - 출구(2) 가로 일렬
            var layout = MakeLayout(
                new RectInt(2, 2, 5, 5),
                new RectInt(8, 2, 3, 3),
                new RectInt(12, 2, 5, 5));
            MakeTunnel(layout, 1);
            layout.Edges.Add(new RoomEdge(0, 1));
            layout.Edges.Add(new RoomEdge(1, 2));
            var roles = new RoomRoles { Entrance = 0, Exit = 2 };

            var d = BuildStage.Build(layout, roles, new Vector2Int(19, 9));

            Assert.IsInstanceOf<EntranceRoom>(d.Rooms[0]);
            Assert.IsInstanceOf<TunnelRoom>(d.Rooms[1]);
            Assert.IsInstanceOf<ExitRoom>(d.Rooms[2]);
            Assert.AreSame(d.Rooms[0], d.Entrance);
            Assert.AreSame(d.Rooms[2], d.Exit);
            CollectionAssert.AreEqual(new[] { new Vector2Int(7, 3), new Vector2Int(11, 3) }, d.Doors.Select(x => x.Position));
            Assert.AreSame(d.Rooms[0], d.Doors[0].A);
            Assert.AreSame(d.Rooms[1], d.Doors[0].B);
            Assert.AreSame(d.Rooms[2], d.Doors[1].Other(d.Rooms[1]));

            Assert.AreEqual((19, 9), (d.Map.width, d.Map.height));
            // 입구 25 + 출구 25 + 문 2 + 통로 한 줄 3
            Assert.AreEqual(55, d.Map.GetAllWalkableTiles().Count);
            for (int x = 8; x <= 10; x++)
                Assert.IsTrue(d.Map.IsWalkable(new Vector2Int(x, 3)), $"통로 ({x},3)");
            Assert.IsFalse(d.Map.IsWalkable(new Vector2Int(8, 2)), "통로 영역의 나머지는 벽");
        }

        [Test]
        public void BuildStage_AssignsTreasureAndStandardRooms()
        {
            var layout = MakeChainLayout();
            NormalizeStage.Apply(layout, 2);
            var roles = new RoomRoles { Entrance = 0, Exit = 3 };
            roles.Special[1] = new TreasureRoomType(1f);

            var d = BuildStage.Build(layout, roles, new Vector2Int(30, 10));

            Assert.IsInstanceOf<TreasureRoom>(d.Rooms[1]);
            Assert.IsInstanceOf<StandardRoom>(d.Rooms[2]);
            foreach (var door in d.Doors.Select(x => x.Position))
                Assert.AreEqual(2, d.Rooms.Count(r => Dirs4.Any(dir => r.Bounds.Contains(door + dir))), $"문 {door}");
        }
    }
}
