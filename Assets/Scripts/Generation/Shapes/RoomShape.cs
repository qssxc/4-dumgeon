using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 방의 바닥 모양 (사각형, 원형, ㄱ자형 등). 방의 역할(입구·보물방 등)과는 무관하게
    /// "배정된 영역 중 어느 칸이 바닥인가"만 정한다. 새 모양 = 이 클래스의 서브클래스 + RoomShapeCatalog에 등록.
    ///
    /// 규칙: 바닥은 상하좌우로 하나로 이어져 있어야 한다. 문 자리가 바닥이 아니어도 되며,
    /// 그럴 땐 방(StandardRoom)이 문에서 가장 가까운 바닥까지 길을 뚫는다.
    /// </summary>
    public abstract class RoomShape
    {
        /// <summary>이 모양이 알아볼 수 있게 나오는 최소 한 변 길이.</summary>
        public abstract int MinSize { get; }

        /// <summary>
        /// 회전하지 않은 w x h 영역에서 (x, y)가 바닥인지. 왼쪽 아래가 (0, 0), y는 위로 증가.
        /// </summary>
        protected abstract bool IsFloor(int x, int y, int w, int h);

        public bool Fits(RectInt bounds) => bounds.width >= MinSize && bounds.height >= MinSize;

        /// <summary>bounds 안의 바닥 칸 전부 (x, y 순). rotation: 시계 방향 90도 회전 횟수 (0~3).</summary>
        public List<Vector2Int> GetTiles(RectInt bounds, int rotation)
        {
            int w = bounds.width, h = bounds.height;
            var tiles = new List<Vector2Int>();
            for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                // 돌아간 뒤의 칸 (x, y)가 원래 모양의 어느 칸이었는지 되짚는다
                bool floor = (rotation & 3) switch
                {
                    1 => IsFloor(h - 1 - y, x, h, w),
                    2 => IsFloor(w - 1 - x, h - 1 - y, w, h),
                    3 => IsFloor(y, w - 1 - x, h, w),
                    _ => IsFloor(x, y, w, h),
                };
                if (floor) tiles.Add(new Vector2Int(bounds.xMin + x, bounds.yMin + y));
            }
            return tiles;
        }
    }

    /// <summary>일반 방 하나에 배정된 모양과 회전.</summary>
    public readonly struct RoomShapeChoice
    {
        public readonly RoomShape Shape;
        public readonly int Rotation;

        public RoomShapeChoice(RoomShape shape, int rotation)
        {
            Shape = shape;
            Rotation = rotation;
        }
    }
}
