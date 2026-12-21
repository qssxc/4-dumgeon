using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>DungeonMap의 세 겹(바닥 / 시야 차단 / 막힘) 규칙.</summary>
    public class DungeonMapTests
    {
        private static Vector2Int V(int x) => new Vector2Int(x, 0);

        /// <summary>한 줄짜리 복도: x=0..4 바닥.</summary>
        private static DungeonMap Corridor()
        {
            var floor = new HashSet<Vector2Int>();
            for (int x = 0; x <= 4; x++) floor.Add(V(x));
            return new DungeonMap(5, 1, floor);
        }

        [Test]
        public void BlockedTile_IsFloorButNotWalkable()
        {
            var map = Corridor();
            map.SetBlocked(V(2));

            Assert.IsTrue(map.IsFloor(V(2)));
            Assert.IsTrue(map.IsBlocked(V(2)));
            Assert.IsFalse(map.IsWalkable(V(2)));
            Assert.IsTrue(map.BlocksSight(V(2)), "막힌 칸은 시야도 가림");
            Assert.IsFalse(GridUtils.HasLineOfSight(map, V(0), V(4)));
        }

        [Test]
        public void BlockedTile_IsLeftOutOfWalkableButNotFloorTiles()
        {
            var map = Corridor();
            map.SetBlocked(V(2));

            CollectionAssert.DoesNotContain(map.GetAllWalkableTiles(), V(2));
            Assert.AreEqual(4, map.GetAllWalkableTiles().Count);
            Assert.AreEqual(5, map.GetAllFloorTiles().Count);
        }

        [Test]
        public void BlockedTile_SplitsMovement()
        {
            var map = Corridor();
            map.SetBlocked(V(2));

            Assert.AreEqual(2, MapAnalysis.Reachable(map, V(0)).Count);
            Assert.AreEqual(2, MapAnalysis.Reachable(map, V(4)).Count);
        }

        [Test]
        public void ClearBlocked_RestoresWalkingAndSight()
        {
            var map = Corridor();
            map.SetBlocked(V(2));
            map.ClearBlocked(V(2));

            Assert.IsTrue(map.IsWalkable(V(2)));
            Assert.IsFalse(map.IsBlocked(V(2)));
            Assert.IsTrue(GridUtils.HasLineOfSight(map, V(0), V(4)));
            Assert.AreEqual(5, map.GetAllWalkableTiles().Count);
        }

        [Test]
        public void SetBlocked_IgnoresWalls()
        {
            var map = Corridor();
            map.SetBlocked(new Vector2Int(2, 1));

            Assert.IsFalse(map.IsBlocked(new Vector2Int(2, 1)));
            Assert.IsFalse(map.IsFloor(new Vector2Int(2, 1)));
        }
    }
}
