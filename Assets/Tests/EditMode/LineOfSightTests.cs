using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>GridUtils.HasLineOfSight: 벽과 문(시야 차단 칸)의 시야 규칙.</summary>
    public class LineOfSightTests
    {
        /// <summary>
        /// 한 줄짜리 복도: x=0..8 바닥, x=4가 문.
        /// </summary>
        private static DungeonMap Corridor(bool doorAt4)
        {
            var floor = new HashSet<Vector2Int>();
            for (int x = 0; x <= 8; x++) floor.Add(new Vector2Int(x, 0));
            var blockers = doorAt4 ? new[] { new Vector2Int(4, 0) } : null;
            return new DungeonMap(9, 1, floor, blockers);
        }

        private static Vector2Int V(int x) => new Vector2Int(x, 0);

        [Test]
        public void OpenCorridor_SeesEnd()
        {
            Assert.IsTrue(GridUtils.HasLineOfSight(Corridor(false), V(0), V(8)));
        }

        [Test]
        public void Door_IsVisibleButHidesWhatIsBehindIt()
        {
            var map = Corridor(true);
            Assert.IsTrue(GridUtils.HasLineOfSight(map, V(0), V(4)), "문 칸 자체는 보여야 함");
            Assert.IsFalse(GridUtils.HasLineOfSight(map, V(0), V(5)), "문 바로 뒤는 안 보여야 함");
            Assert.IsFalse(GridUtils.HasLineOfSight(map, V(8), V(0)), "반대 방향도 마찬가지");
        }

        [Test]
        public void StandingOnDoor_SeesBothSides()
        {
            var map = Corridor(true);
            Assert.IsTrue(GridUtils.HasLineOfSight(map, V(4), V(0)));
            Assert.IsTrue(GridUtils.HasLineOfSight(map, V(4), V(8)));
        }

        [Test]
        public void Door_StaysWalkable()
        {
            var map = Corridor(true);
            Assert.IsTrue(map.IsWalkable(V(4)));
            Assert.IsTrue(map.BlocksSight(V(4)));
            Assert.IsFalse(map.BlocksSight(V(3)));
            Assert.IsTrue(map.BlocksSight(new Vector2Int(3, 1)), "바닥이 아닌 칸(벽)은 시야를 가림");
        }
    }
}
