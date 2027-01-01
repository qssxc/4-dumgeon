using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>FogShading: 칸 상태에서 안개를 어떻게 칠하는지. 특히 벽이 본 쪽 절반만 드러나는지.</summary>
    public class FogShadingTests
    {
        private const int Radius = 7; // DungeonBootstrap의 visionRadius와 같은 값

        /// <summary>
        /// 글자 하나가 한 칸, 첫 줄이 가장 위.
        /// 바닥은 o 보임 / e 탐험함 / . 못 봄, 벽은 O 보임 / E 탐험함 / # 못 봄, 문은 d 보임 / k 탐험함 / + 못 봄.
        /// 결과는 한 칸을 2x2 글자로 그린다: V 보임 / x 탐험함 / - 못 봄.
        /// </summary>
        private static string Shade(params string[] rows)
        {
            int width = rows[0].Length, height = rows.Length;
            var cells = new Dictionary<Vector2Int, char>();
            for (int r = 0; r < height; r++)
            for (int x = 0; x < width; x++)
                cells[new Vector2Int(x, height - 1 - r)] = rows[r][x];

            HashSet<Vector2Int> Where(string chars) =>
                new HashSet<Vector2Int>(cells.Where(c => chars.Contains(c.Value)).Select(c => c.Key));

            var map = new DungeonMap(width, height, Where("oe.dk+"), Where("dk+"));
            var visible = Where("oOd");
            var explored = Where("oOdeEk");

            return string.Join("\n", Enumerable.Range(0, height * 2).Select(r =>
                new string(Enumerable.Range(0, width * 2).Select(x =>
                {
                    int y = height * 2 - 1 - r;
                    var corner = new Vector2Int(x % 2 == 0 ? -1 : 1, y % 2 == 0 ? -1 : 1);
                    return FogShading.At(map, new Vector2Int(x / 2, y / 2), corner, visible, explored) switch
                    {
                        FogState.Visible => 'V',
                        FogState.Explored => 'x',
                        _ => '-',
                    };
                }).ToArray())));
        }

        private static string Rows(params string[] rows) => string.Join("\n", rows);

        [Test]
        public void Floor_IsSameInAllCorners()
        {
            Assert.AreEqual(Rows("VVxx--", "VVxx--"), Shade("oe."));
        }

        [Test]
        public void ThinWall_ShowsOnlySeenSide()
        {
            Assert.AreEqual(Rows("VVV---", "VVV---"), Shade("oO."), "왼쪽 방에서 보면 왼쪽 절반만");
            Assert.AreEqual(Rows("---VVV", "---VVV"), Shade(".Oo"), "오른쪽 방에서 보면 오른쪽 절반만");
            Assert.AreEqual(Rows("--", "--", "--", "VV", "VV", "VV"), Shade(".", "O", "o"), "아래쪽 방에서 보면 아래쪽 절반만");
        }

        [Test]
        public void ThinWall_RemembersEachSideSeparately()
        {
            Assert.AreEqual(Rows("xxx---", "xxx---"), Shade("eE."), "왼쪽만 본 적 있음");
            Assert.AreEqual(Rows("VVVxxx", "VVVxxx"), Shade("oOe"), "반대편은 예전에 봄");
            Assert.AreEqual(Rows("VVVVVV", "VVVVVV"), Shade("oOo"), "벽 끝에서 양쪽이 다 보임");
        }

        [Test]
        public void RoomWall_ShowsRoomSideAndInnerCorners()
        {
            Assert.AreEqual(Rows(
                "--------",
                "-VVVVVV-",
                "-VVVVVV-",
                "-VVVVVV-",
                "-VVVVVV-",
                "--------"), Shade(
                "OOOO",
                "OooO",
                "OOOO"));
        }

        [Test]
        public void ProtrudingCorner_ShowsBothFaces()
        {
            // ㄱ자 방의 튀어나온 모서리: 바닥에 닿지 않는 오른쪽 위 조각만 가려진다
            Assert.AreEqual(Rows(
                "VVV---",
                "VVV---",
                "VVV---",
                "VVVVVV",
                "VVVVVV",
                "VVVVVV"), Shade(
                "oO#",
                "oOO",
                "ooo"));
        }

        [Test]
        public void Pillar_HidesFarSide()
        {
            // 왼쪽에서 본 기둥: 뒤쪽 바닥이 안 보이면 뒤쪽 절반도 어둡다
            Assert.AreEqual(Rows(
                "VVVVVV",
                "VVVVVV",
                "VVV---",
                "VVV---",
                "VVVVVV",
                "VVVVVV"), Shade(
                "ooo",
                "oO.",
                "ooo"));
        }

        [Test]
        public void Wall_FollowsTouchingFloor_EvenIfNotSeenItself()
        {
            Assert.AreEqual(Rows("VVV-", "VVV-"), Shade("o#"));
            Assert.AreEqual(Rows("VVV-", "VVV-"), Shade("oE"));
            Assert.AreEqual(Rows("xxx-", "xxx-"), Shade("e#"));
            Assert.AreEqual(Rows("----", "----"), Shade(".O"), "닿은 바닥을 못 봤으면 벽만 보여도 가려짐");
        }

        [Test]
        public void Corridor_LightsWallsAlongVisibleFloor()
        {
            // 1칸 폭 복도의 왼쪽 끝에 서 있다. 3칸 떨어진 벽부터는 벽 자체가 안 보이는 것으로 판정된다
            var map = new DungeonMap(12, 3, new HashSet<Vector2Int>(Enumerable.Range(0, 12).Select(x => new Vector2Int(x, 1))));
            var visible = VisibleFrom(map, new Vector2Int(0, 1));
            Assert.IsFalse(visible.Contains(new Vector2Int(5, 2)), "전제: 벽 자체는 안 보임");

            for (int x = 0; x < 12; x++)
            {
                var expected = x <= Radius ? FogState.Visible : FogState.Hidden;
                Assert.AreEqual(expected, FogShading.At(map, new Vector2Int(x, 2), new Vector2Int(-1, -1), visible, visible), $"위쪽 벽 {x}");
                Assert.AreEqual(expected, FogShading.At(map, new Vector2Int(x, 0), new Vector2Int(-1, 1), visible, visible), $"아래쪽 벽 {x}");
                Assert.AreEqual(FogState.Hidden, FogShading.At(map, new Vector2Int(x, 2), new Vector2Int(-1, 1), visible, visible), $"바깥쪽 {x}");
            }
        }

        [Test]
        public void Door_IsBrightOnSeenSideAndDimOnTheOther()
        {
            Assert.AreEqual(Rows("VVVx--", "VVVx--"), Shade("od."), "반대편을 못 봤어도 문 전체는 알아볼 수 있음");
            Assert.AreEqual(Rows("VVVxxx", "VVVxxx"), Shade("ode"), "반대편은 예전에 봄");
            Assert.AreEqual(Rows("VVVVVV", "VVVVVV"), Shade("odo"), "문 위에 서면 양쪽이 다 보임");
            Assert.AreEqual(Rows("xxxx--", "xxxx--"), Shade("ek."), "기억 속의 문");
            Assert.AreEqual(Rows("VVx-", "VVx-"), Shade("o+"), "못 본 문은 바닥에 닿은 쪽만 어둡게");
            Assert.AreEqual(Rows("----", "----"), Shade(".+"), "못 본 바닥 옆의 못 본 문");
        }

        [Test]
        public void WallBesideDoor_StaysDarkBehindTheDoor()
        {
            Assert.AreEqual(Rows(
                "------",
                "------",
                "--xx--",
                "VVVVVV",
                "VVVVVV",
                "VVVVVV"), Shade(
                "#.#",
                "OdO",
                "ooo"));
        }

        [Test]
        public void LockedDoor_IsShadedLikeDoorUntilOpened()
        {
            var left = new Vector2Int(0, 0);
            var door = new Vector2Int(1, 0);
            var right = new Vector2Int(2, 0);
            var map = new DungeonMap(3, 1, new HashSet<Vector2Int> { left, door, right });
            var seen = new HashSet<Vector2Int> { left, door };
            var farSide = new Vector2Int(1, 1);

            map.SetBlocked(door);
            Assert.AreEqual(FogState.Explored, FogShading.At(map, door, farSide, seen, seen));
            map.ClearBlocked(door);
            Assert.AreEqual(FogState.Visible, FogShading.At(map, door, farSide, seen, seen));
        }

        /// <summary>실제 던전을 돌아다니며, 바닥은 전과 같고 벽은 본 적 없는 바닥 쪽으로 드러나지 않는지 확인한다.</summary>
        [Test]
        public void GeneratedDungeon_NeverRevealsUnseenSide([NUnit.Framework.Range(1, 10)] int depth)
        {
            var map = new DungeonGenerator().Generate(new GenerationSettings(), 1000 + depth, depth).Map;
            var explored = new HashSet<Vector2Int>();

            foreach (var player in map.GetAllWalkableTiles().OrderBy(t => t.x).ThenBy(t => t.y).Where((_, i) => i % 29 == 0))
            {
                var visible = VisibleFrom(map, player);
                explored.UnionWith(visible);

                var cells = new HashSet<Vector2Int>(explored);
                foreach (var cell in explored) cells.UnionWith(GridUtils.Directions8.Select(d => cell + d));

                foreach (var cell in cells)
                foreach (var corner in FogShading.Corners)
                {
                    var state = FogShading.At(map, cell, corner, visible, explored);
                    if (!map.BlocksSight(cell))
                    {
                        var expected = visible.Contains(cell) ? FogState.Visible
                            : explored.Contains(cell) ? FogState.Explored : FogState.Hidden;
                        Assert.AreEqual(expected, state, $"바닥 {cell}");
                        continue;
                    }

                    if (map.IsFloor(cell))
                    {
                        if (!visible.Contains(cell)) Assert.AreNotEqual(FogState.Visible, state, $"안 보이는 문 {cell}이 밝음");
                        if (explored.Contains(cell)) Assert.AreNotEqual(FogState.Hidden, state, $"탐험한 문 {cell}이 가려짐");
                        continue;
                    }

                    if (state == FogState.Hidden) continue;
                    var seen = state == FogState.Visible ? visible : explored;
                    foreach (var side in new[] { cell + new Vector2Int(corner.x, 0), cell + new Vector2Int(0, corner.y) })
                        Assert.IsFalse(!map.BlocksSight(side) && !seen.Contains(side), $"벽 {cell} {corner}: 못 본 바닥 {side} 쪽이 드러남");
                }
            }
        }

        /// <summary>FogOfWar와 같은 방법으로 보이는 칸을 구한다.</summary>
        private static HashSet<Vector2Int> VisibleFrom(DungeonMap map, Vector2Int player)
        {
            var result = new HashSet<Vector2Int>();
            for (int dx = -Radius; dx <= Radius; dx++)
            for (int dy = -Radius; dy <= Radius; dy++)
            {
                var pos = player + new Vector2Int(dx, dy);
                if (pos == player || GridUtils.HasLineOfSight(map, player, pos)) result.Add(pos);
            }
            return result;
        }
    }
}
