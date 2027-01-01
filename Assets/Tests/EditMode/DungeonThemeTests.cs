using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>층별 테마 선택, 바닥 변형 배치, 실제 테마 에셋과 씬 연결을 확인한다.</summary>
    public class DungeonThemeTests
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private readonly List<Object> created = new();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        private DungeonThemeData Theme(int minDepth, int floorVariants = 0)
        {
            var theme = ScriptableObject.CreateInstance<DungeonThemeData>();
            created.Add(theme);
            theme.minDepth = minDepth;
            theme.floorSprites = Enumerable.Range(0, floorVariants).Select(_ => NewSprite()).ToArray();
            return theme;
        }

        private Sprite NewSprite()
        {
            var texture = new Texture2D(1, 1);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1);
            created.Add(sprite);
            created.Add(texture);
            return sprite;
        }

        [Test]
        public void DoorSprites_FollowTheWallTheDoorIsIn()
        {
            var sprites = new DoorSprites { front = NewSprite(), side = NewSprite() };
            var door = Vector2Int.one;
            DungeonMap Passage(Vector2Int dir) => new DungeonMap(3, 3, new HashSet<Vector2Int> { door - dir, door, door + dir });

            Assert.AreSame(sprites.front, sprites.At(Passage(Vector2Int.up), door), "위아래로 지나는 문은 정면");
            Assert.AreSame(sprites.side, sprites.At(Passage(Vector2Int.right), door), "좌우로 지나는 문은 측면");
            Assert.IsNull(default(DoorSprites).At(Passage(Vector2Int.right), door), "그림이 없으면 null");
        }

        private static List<DungeonThemeData> ThemeAssets() =>
            AssetDatabase.FindAssets("t:DungeonThemeData")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<DungeonThemeData>)
                .ToList();

        [Test]
        public void ForDepth_PicksTheLatestStartedTheme_IgnoringOrderAndEmptySlots()
        {
            var first = Theme(3);
            var second = Theme(6);
            var themes = new[] { second, null, first };

            Assert.IsNull(DungeonThemeData.ForDepth(themes, 2), "첫 테마 시작 전에는 테마 없음");
            Assert.AreSame(first, DungeonThemeData.ForDepth(themes, 3));
            Assert.AreSame(first, DungeonThemeData.ForDepth(themes, 5));
            Assert.AreSame(second, DungeonThemeData.ForDepth(themes, 6));
            Assert.AreSame(second, DungeonThemeData.ForDepth(themes, 20));
        }

        [Test]
        public void FloorSprite_IsNull_WhenThemeHasNoFloorArt()
        {
            var theme = Theme(1);
            Assert.IsNull(theme.FloorSpriteAt(Vector2Int.zero));
            theme.floorSprites = null;
            Assert.IsNull(theme.FloorSpriteAt(Vector2Int.zero));
        }

        [Test]
        public void FloorVariants_AreStable_EvenlyUsed_AndDoNotRepeatEveryFewTiles()
        {
            const int size = 40, variants = 4;
            var theme = Theme(1, variants);
            var tiles = (from x in Enumerable.Range(-size / 2, size) from y in Enumerable.Range(-size / 2, size) select new Vector2Int(x, y)).ToList();

            foreach (var t in tiles)
                Assert.AreSame(theme.FloorSpriteAt(t), theme.FloorSpriteAt(t));

            foreach (var group in tiles.GroupBy(theme.FloorSpriteAt))
                Assert.That(group.Count() / (float)tiles.Count, Is.InRange(0.15f, 0.35f), "변형마다 비슷하게 쓰여야 함");
            Assert.AreEqual(variants, tiles.Select(theme.FloorSpriteAt).Distinct().Count());

            // 무작위면 옆으로 옮긴 칸과 같은 그림일 확률은 1/4. 무늬가 반복되면 1에 가까워진다.
            for (int shift = 1; shift <= 8; shift++)
                foreach (var dir in new[] { Vector2Int.right, Vector2Int.up })
                    Assert.Less(tiles.Count(t => theme.FloorSpriteAt(t) == theme.FloorSpriteAt(t + dir * shift)) / (float)tiles.Count, 0.45f, $"{dir} {shift}칸마다 반복됨");
        }

        [TestCase(1, 4, "Theme1_DirtCave")]
        [TestCase(5, 5, "Theme1_DirtCave_Boss")]
        [TestCase(6, 10, "Theme2_StonePrison")]
        [TestCase(11, 15, "Theme3_SandRuins")]
        [TestCase(16, 20, "Theme4_Temple")]
        public void ThemeAssets_CoverEveryFloor(int from, int to, string expected)
        {
            for (int depth = from; depth <= to; depth++)
                Assert.AreEqual(expected, DungeonThemeData.ForDepth(ThemeAssets(), depth).name, $"{depth}층");
        }

        [Test]
        public void ThemeAssets_AreNamed_AndUsedByTheGameScene()
        {
            var assets = ThemeAssets();
            CollectionAssert.AllItemsAreUnique(assets.Select(t => t.minDepth), "시작 층이 겹치면 한쪽 테마가 나오지 않음");

            var sceneDependencies = AssetDatabase.GetDependencies(ScenePath);
            foreach (var theme in assets)
            {
                Assert.IsNotEmpty(theme.themeName, theme.name);
                CollectionAssert.Contains(sceneDependencies, AssetDatabase.GetAssetPath(theme), "DungeonBootstrap의 themes에 빠져 있음");
            }
        }
    }
}
