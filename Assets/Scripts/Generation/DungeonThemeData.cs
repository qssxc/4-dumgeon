using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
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
        public Sprite wallSprite;
        [Tooltip("상점 방 바닥. 비우면 바닥 그림에 상점 색을 입힌다.")]
        public Sprite shopFloorSprite;

        [Header("문·계단 (바닥 위에 겹쳐 그림)")]
        public Sprite doorSprite;
        [Tooltip("일반 문 위에 겹쳐 그려지고, 열면 사라진다.")]
        public Sprite lockedDoorSprite;
        public Sprite stairsSprite;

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
