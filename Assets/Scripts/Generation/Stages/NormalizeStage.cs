using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 4단계: 좌표 정규화. 배치는 원점 기준이라 음수 좌표가 생기므로,
    /// 모든 방을 margin만큼 여백을 두고 양수 영역으로 옮기고 맵 크기를 정한다.
    /// Room 인스턴스를 만들기 전에 처리하므로 방을 다시 만들 필요가 없다.
    /// </summary>
    internal static class NormalizeStage
    {
        public static Vector2Int Apply(RoomLayout layout, int margin)
        {
            int minX = layout.Bounds.Min(b => b.xMin);
            int minY = layout.Bounds.Min(b => b.yMin);
            int maxX = layout.Bounds.Max(b => b.xMax);
            int maxY = layout.Bounds.Max(b => b.yMax);
            var offset = new Vector2Int(-minX + margin, -minY + margin);

            for (int i = 0; i < layout.Count; i++)
            {
                var b = layout.Bounds[i];
                layout.Bounds[i] = new RectInt(b.x + offset.x, b.y + offset.y, b.width, b.height);
            }

            return new Vector2Int((maxX - minX) + margin * 2, (maxY - minY) + margin * 2);
        }
    }
}
