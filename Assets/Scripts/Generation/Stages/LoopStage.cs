using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 3단계: 루프 연결. 벽 1칸을 사이에 두고 맞닿았지만 아직 안 이어진 콘텐츠 방 쌍을
    /// 확률적으로 추가 연결한다. 통로에는 루프를 붙이지 않고 (갈림길은 LayoutStage가 만든다),
    /// noLoops에 든 방(AllowLoops=false인 특수방)도 제외한다.
    /// </summary>
    internal static class LoopStage
    {
        public static void Apply(RoomLayout layout, float extraLoopChance, DungeonRandom rng, ISet<int> noLoops = null)
        {
            bool Excluded(int i) => layout.Tunnels.Contains(i) || (noLoops != null && noLoops.Contains(i));

            var existing = new HashSet<(int, int)>();
            foreach (var e in layout.Edges) existing.Add(Canonical(e.A, e.B));

            for (int i = 0; i < layout.Count; i++)
            {
                if (Excluded(i)) continue;
                for (int j = i + 1; j < layout.Count; j++)
                {
                    if (Excluded(j)) continue;

                    var key = Canonical(i, j);
                    if (existing.Contains(key)) continue;
                    if (!AreAdjacent(layout.Bounds[i], layout.Bounds[j])) continue;

                    if (rng.Value() < extraLoopChance)
                    {
                        layout.Edges.Add(new RoomEdge(i, j));
                        existing.Add(key);
                    }
                }
            }
        }

        private static (int, int) Canonical(int a, int b) => a < b ? (a, b) : (b, a);

        /// <summary>두 방이 정확히 1칸 벽을 사이에 두고, 겹치는 구간이 있는지 확인.</summary>
        internal static bool AreAdjacent(RectInt a, RectInt b)
        {
            bool horiz = (b.xMin == a.xMax + 1 || a.xMin == b.xMax + 1)
                         && Mathf.Max(a.yMin, b.yMin) < Mathf.Min(a.yMax, b.yMax);
            bool vert = (b.yMin == a.yMax + 1 || a.yMin == b.yMax + 1)
                        && Mathf.Max(a.xMin, b.xMin) < Mathf.Min(a.xMax, b.xMax);
            return horiz || vert;
        }
    }
}
