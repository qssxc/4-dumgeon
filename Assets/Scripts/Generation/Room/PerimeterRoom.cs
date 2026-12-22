using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 가장자리 통로. 영역 테두리를 따라 도는 길로 문들을 잇는다. 가장 가까운 문끼리 짧은 쪽으로
    /// 차례로 이으므로, 필요한 만큼만 파이고 가운데는 벽으로 남는다.
    /// </summary>
    public sealed class PerimeterRoom : PassageRoom
    {
        public const int MinSize = 3; // 이보다 작으면 가운데 벽이 남지 않는다

        public PerimeterRoom(RectInt bounds) : base(bounds) { }

        protected override void PaintPaths(DungeonCanvas canvas, IReadOnlyList<Entry> entries)
        {
            var ring = BuildRing();
            var connected = new List<int> { ring.IndexOf(entries[0].Tile) };
            var waiting = new List<int>();
            for (int i = 1; i < entries.Count; i++) waiting.Add(ring.IndexOf(entries[i].Tile));
            canvas.Carve(entries[0].Tile);

            while (waiting.Count > 0)
            {
                int from = 0, to = 0, best = int.MaxValue;
                foreach (int c in connected)
                foreach (int w in waiting)
                {
                    int steps = ShortestSteps(c, w, ring.Count);
                    if (Mathf.Abs(steps) >= best) continue;
                    (from, to, best) = (c, w, Mathf.Abs(steps));
                }

                int step = ShortestSteps(from, to, ring.Count) < 0 ? -1 : 1;
                for (int i = 1; i <= best; i++)
                    canvas.Carve(ring[(from + step * i + ring.Count) % ring.Count]);

                waiting.Remove(to);
                connected.Add(to);
            }
        }

        /// <summary>테두리 칸을 한 바퀴 도는 순서로 나열. 이웃한 번호는 서로 맞닿은 칸이다.</summary>
        private List<Vector2Int> BuildRing()
        {
            int x0 = Bounds.xMin, x1 = Bounds.xMax - 1, y0 = Bounds.yMin, y1 = Bounds.yMax - 1;
            var ring = new List<Vector2Int>();
            for (int x = x0; x < x1; x++) ring.Add(new Vector2Int(x, y0));
            for (int y = y0; y < y1; y++) ring.Add(new Vector2Int(x1, y));
            for (int x = x1; x > x0; x--) ring.Add(new Vector2Int(x, y1));
            for (int y = y1; y > y0; y--) ring.Add(new Vector2Int(x0, y));
            return ring;
        }

        /// <summary>테두리를 짧은 쪽으로 돌 때의 칸 수. 음수면 반대 방향.</summary>
        private static int ShortestSteps(int from, int to, int count)
        {
            int forward = (to - from + count) % count;
            return forward <= count - forward ? forward : forward - count;
        }
    }
}
