using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace DungeonCore
{
    /// <summary>문 그림 한 벌. 문이 난 벽의 방향에 따라 정면과 측면을 나눈다.</summary>
    [System.Serializable]
    public struct DoorSprites
    {
        [Tooltip("위아래로 지나는 문 (가로로 뻗은 벽에 난 문).")]
        public Sprite front;
        [Tooltip("좌우로 지나는 문 (세로로 뻗은 벽에 난 문).")]
        public Sprite side;

        /// <summary>그 칸의 문에 쓸 그림. 없으면 null.</summary>
        public Sprite At(DungeonMap map, Vector2Int pos) => IsSide(map, pos) ? side : front;

        /// <summary>좌우로 지나는 문인지. 문은 벽 한 칸에 나므로 지나는 방향의 두 칸만 바닥이다.</summary>
        public static bool IsSide(DungeonMap map, Vector2Int pos) =>
            map.IsFloor(pos + Vector2Int.left) && map.IsFloor(pos + Vector2Int.right);
    }

    /// <summary>
    /// 던전 테마 하나의 그림 묶음. 시작 층부터 다음 테마의 시작 층 전까지 쓰인다.
    /// 비어 있는 그림은 기존 색 사각형으로 표시되므로 준비된 것부터 하나씩 채우면 된다.
    /// 그림 한 장이 한 칸(1유닛)을 채워야 하므로 Pixels Per Unit을 타일의 픽셀 크기와 같게 맞춘다 (16x16 타일이면 16).
    /// 우클릭 > Create > Dungeon > Theme 으로 에셋 생성 후 DungeonBootstrap의 themes에 추가.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Theme", fileName = "NewTheme")]
    public class DungeonThemeData : ScriptableObject
    {
        public string themeName = "";
        [Tooltip("이 층부터 다음 테마의 시작 층 전까지 적용.")]
        public int minDepth = 1;

        [Header("바닥·벽")]
        [Tooltip("바닥 변형. 여러 장이면 칸마다 섞어 쓴다. 채우면 방 종류별 디버그 색은 표시되지 않는다.")]
        public Sprite[] floorSprites;
        [Tooltip("벽. 옆 칸의 바닥을 보고 그림을 고르는 타일로, WallRules를 바탕으로 한 RuleOverrideTile에서 19장의 그림만 바꾼다.")]
        public TileBase wallTile;
        [Tooltip("상점 방 바닥. 비우면 바닥 그림에 상점 색을 입힌다.")]
        public Sprite shopFloorSprite;

        [Header("문·계단 (바닥 위에 겹쳐 그림)")]
        public DoorSprites door;
        [Tooltip("누가 서 있는 동안 닫힌 문 대신 그린다. 지나가는 길은 투명하게 비워 두면 바닥이 보인다.")]
        public DoorSprites openDoor;
        [Tooltip("잠긴 동안 닫힌 문 위에 겹쳐 그린다.")]
        public DoorSprites lockedDoor;
        public Sprite stairsSprite;
        [Tooltip("보스가 살아 있어 내려갈 수 없는 동안 계단 대신 그린다.")]
        public Sprite lockedStairsSprite;

        /// <summary>그 칸에 쓸 바닥 그림. 같은 칸이면 항상 같은 그림이고, 바닥 그림이 없으면 null.</summary>
        public Sprite FloorSpriteAt(Vector2Int pos)
        {
            if (floorSprites == null || floorSprites.Length == 0) return null;
            return floorSprites[(int)(Hash(pos) % (uint)floorSprites.Length)];
        }

        /// <summary>depth층에 쓸 테마. 해당하는 테마가 없으면 null.</summary>
        public static DungeonThemeData ForDepth(IEnumerable<DungeonThemeData> themes, int depth) =>
            themes.Where(t => t != null && t.minDepth <= depth).OrderBy(t => t.minDepth).LastOrDefault();

        /// <summary>좌표를 섞은 값. 곱하고 XOR만 하면 변형이 4장일 때 4칸마다 같은 무늬가 반복되어 한 번 더 섞는다.</summary>
        private static uint Hash(Vector2Int pos)
        {
            unchecked
            {
                uint h = (uint)(pos.x * 73856093) ^ (uint)(pos.y * 19349663);
                h = (h ^ (h >> 13)) * 0x5bd1e995;
                return h ^ (h >> 15);
            }
        }
    }
}
