using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>범위공격이 덮는 칸의 규칙을 확인한다.</summary>
    public class AttackAreaTests
    {
        private static Vector2Int V(int x, int y) => new(x, y);

        /// <summary>벽 없는 정사각형 방. walls는 바닥에서 빼고, doors는 지나갈 수 있지만 시야를 가린다.</summary>
        private static DungeonMap Room(int size, Vector2Int[] walls = null, Vector2Int[] doors = null)
        {
            var floor = new HashSet<Vector2Int>();
            for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                floor.Add(V(x, y));
            if (walls != null) floor.ExceptWith(walls);
            return new DungeonMap(size, size, floor, doors);
        }

        [TestCase(1, 9)]
        [TestCase(2, 21)] // 5x5에서 모서리 4칸이 빠진다
        public void Circle_CoversTheRoundedNeighbourhood(int radius, int expected)
        {
            var tiles = AttackArea.Circle(Room(11), V(5, 5), radius);
            Assert.AreEqual(expected, tiles.Count);
            foreach (var dir in GridUtils.Directions8) Assert.IsTrue(tiles.Contains(V(5, 5) + dir), $"{dir}");
        }

        [Test]
        public void Circle_DoesNotReachBehindWallsOrDoors()
        {
            var tiles = AttackArea.Circle(Room(11, walls: new[] { V(6, 5) }, doors: new[] { V(4, 5) }), V(5, 5), 2);
            Assert.IsFalse(tiles.Contains(V(6, 5)), "벽");
            Assert.IsFalse(tiles.Contains(V(7, 5)), "벽 너머");
            Assert.IsTrue(tiles.Contains(V(4, 5)), "문 칸");
            Assert.IsFalse(tiles.Contains(V(3, 5)), "문 너머");
        }

        [Test]
        public void Line_GoesThroughTheTargetToFullLength()
        {
            CollectionAssert.AreEquivalent(
                new[] { V(3, 5), V(4, 5), V(5, 5), V(6, 5) },
                AttackArea.Line(Room(11), V(2, 5), V(4, 5), 4));
        }

        [Test]
        public void Line_StopsAtWallsAndDoors()
        {
            var room = Room(11, walls: new[] { V(5, 5) }, doors: new[] { V(2, 7) });
            CollectionAssert.AreEquivalent(new[] { V(3, 5), V(4, 5) }, AttackArea.Line(room, V(2, 5), V(3, 5), 6), "벽 앞까지");
            CollectionAssert.AreEquivalent(new[] { V(2, 6), V(2, 7) }, AttackArea.Line(room, V(2, 5), V(2, 6), 6), "문 칸까지");
        }

        [Test]
        public void Line_AtAnyAngle_IsUnbrokenAndHitsTheTarget()
        {
            var room = Room(21);
            var from = V(10, 10);
            for (int x = 5; x <= 15; x++)
            for (int y = 5; y <= 15; y++)
            {
                var target = V(x, y);
                if (target == from) continue;
                var line = AttackArea.Line(room, from, target, 7);
                Assert.AreEqual(7, line.Count, $"{target}");
                Assert.IsTrue(line.Contains(target), $"{target}");
                Assert.IsTrue(line.All(t => GridUtils.ChebyshevDistance(from, t) == 1
                    || line.Any(o => GridUtils.ChebyshevDistance(o, t) == 1
                        && GridUtils.ChebyshevDistance(o, from) == GridUtils.ChebyshevDistance(t, from) - 1)), $"끊김: {target}");
            }
        }
    }
}
