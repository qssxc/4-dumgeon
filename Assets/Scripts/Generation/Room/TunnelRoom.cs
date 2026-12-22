using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>기본 통로. 모든 문을 중심점 하나로 잇는다. 문이 3개 이상이면 갈림길이 된다.</summary>
    public sealed class TunnelRoom : PassageRoom
    {
        public TunnelRoom(RectInt bounds) : base(bounds) { }

        protected override void PaintPaths(DungeonCanvas canvas, IReadOnlyList<Entry> entries)
        {
            var hub = AverageOf(entries);
            foreach (var entry in entries)
                foreach (var tile in ElbowPath(entry, hub))
                    canvas.Carve(tile);
        }
    }
}
