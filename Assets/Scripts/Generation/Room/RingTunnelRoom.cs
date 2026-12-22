using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>고리 통로. 기본 통로와 같지만 중심에 벽 기둥 하나를 두고 도는 3x3 고리가 있다.</summary>
    public sealed class RingTunnelRoom : PassageRoom
    {
        public const int MinSize = 3; // 고리 하나가 들어갈 크기

        public RingTunnelRoom(RectInt bounds) : base(bounds) { }

        protected override void PaintPaths(DungeonCanvas canvas, IReadOnlyList<Entry> entries)
        {
            // 고리가 영역을 벗어나지 않도록 중심을 가장자리에서 한 칸 이상 띄운다
            var average = AverageOf(entries);
            var pillar = new Vector2Int(
                Mathf.Clamp(average.x, Bounds.xMin + 1, Bounds.xMax - 2),
                Mathf.Clamp(average.y, Bounds.yMin + 1, Bounds.yMax - 2));

            foreach (var dir in GridUtils.Directions8)
                canvas.Carve(pillar + dir);

            // 기둥으로 가는 길은 기둥 직전 칸(고리)에서 끝난다
            foreach (var entry in entries)
                foreach (var tile in ElbowPath(entry, pillar))
                    if (tile != pillar) canvas.Carve(tile);
        }
    }
}
