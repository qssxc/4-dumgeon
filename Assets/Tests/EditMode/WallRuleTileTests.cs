using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 벽 규칙 에셋이 주변 8칸의 바닥에 맞는 그림을 고르는지, 테마의 벽에 빠진 그림이 없는지 확인한다.
    /// (RuleTile은 다른 어셈블리에 있어 테스트에서 직접 쓸 수 없으므로 TileBase로 칠하고 결과 그림을 읽는다)
    /// </summary>
    public class WallRuleTileTests
    {
        private const string RulesPath = "Assets/Data/theme/WallRules.asset";

        // 그림 이름에 쓰는 순서. 비트 0~3은 상하좌우, 4~7은 대각선
        private static readonly (string name, Vector3Int offset)[] Around =
        {
            ("N", new Vector3Int(0, 1)), ("E", new Vector3Int(1, 0)), ("S", new Vector3Int(0, -1)), ("W", new Vector3Int(-1, 0)),
            ("NE", new Vector3Int(1, 1)), ("SE", new Vector3Int(1, -1)), ("SW", new Vector3Int(-1, -1)), ("NW", new Vector3Int(-1, 1)),
        };

        private GameObject grid;
        private Tilemap map;
        private Tile floor;

        [SetUp]
        public void CreateTilemap()
        {
            grid = new GameObject("Grid", typeof(Grid));
            var go = new GameObject("Terrain");
            go.transform.SetParent(grid.transform);
            map = go.AddComponent<Tilemap>();
            floor = ScriptableObject.CreateInstance<Tile>();
        }

        [TearDown]
        public void DestroyTilemap()
        {
            Object.DestroyImmediate(grid);
            Object.DestroyImmediate(floor);
        }

        /// <summary>가운데에 벽을 놓고 mask에 해당하는 주변 칸은 바닥, 나머지는 벽이나 빈 칸으로 채웠을 때 가운데 벽의 그림.</summary>
        private Sprite SpriteFor(TileBase wall, int mask, bool wallsElsewhere)
        {
            map.ClearAllTiles();
            for (int i = 0; i < Around.Length; i++)
                if ((mask & 1 << i) != 0) map.SetTile(Around[i].offset, floor);
            map.SetTile(Vector3Int.zero, wall);
            for (int i = 0; i < Around.Length; i++)
                if (wallsElsewhere && (mask & 1 << i) == 0) map.SetTile(Around[i].offset, wall);
            return map.GetSprite(Vector3Int.zero);
        }

        private static string Names(int mask, int from) =>
            string.Concat(Enumerable.Range(from, 4).Where(i => (mask & 1 << i) != 0).Select(i => Around[i].name));

        [Test]
        public void Rules_PickTheSpriteMatchingTheFloorAround([Values] bool wallsElsewhere)
        {
            var rules = AssetDatabase.LoadAssetAtPath<TileBase>(RulesPath);
            Assert.IsNotNull(rules, "벽 규칙 에셋을 찾을 수 없음");

            for (int mask = 0; mask < 256; mask++)
            {
                var sprite = SpriteFor(rules, mask, wallsElsewhere);
                string sides = Names(mask, 0), corners = Names(mask, 4);
                string info = $"상하좌우 바닥 [{sides}], 대각선 바닥 [{corners}]";

                if (sides != "") Assert.AreEqual($"Wall_{sides}", sprite != null ? sprite.name : null, info);
                else if (corners == "") Assert.IsNull(sprite, "바닥에 닿지 않는 벽은 그리지 않음");
                else
                {
                    // 대각선이 여러 개면 그중 하나의 모서리 그림으로 대신한다
                    Assert.IsNotNull(sprite, info);
                    CollectionAssert.Contains(Around.Skip(4).Where((_, i) => (mask & 16 << i) != 0).Select(a => $"Corner_{a.name}"), sprite.name, info);
                }
            }
        }

        private static IEnumerable<DungeonThemeData> ThemesWithWalls() =>
            AssetDatabase.FindAssets("t:DungeonThemeData")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<DungeonThemeData>)
                .Where(t => t.wallTile != null);

        [Test]
        public void ThemeWalls_ShareTheRules_AndHaveEverySprite()
        {
            var rules = AssetDatabase.LoadAssetAtPath<TileBase>(RulesPath);
            foreach (var theme in ThemesWithWalls())
            {
                var source = new SerializedObject(theme.wallTile).FindProperty("m_Tile");
                Assert.AreSame(rules, source?.objectReferenceValue, $"{theme.name}: 벽은 WallRules의 RuleOverrideTile이어야 함");

                for (int mask = 1; mask < 256; mask++)
                    Assert.IsNotNull(SpriteFor(theme.wallTile, mask, wallsElsewhere: true), $"{theme.name}: 상하좌우 [{Names(mask, 0)}], 대각선 [{Names(mask, 4)}]");
            }
        }
    }
}
