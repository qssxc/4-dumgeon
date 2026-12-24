using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 완성된 맵의 이동 그래프 분석. 이동 규칙은 플레이어/몬스터와 같다:
    /// 8방향, 단 대각선은 양옆 두 칸이 모두 벽이면 막힘 (GridUtils.IsDiagonalBlocked).
    ///
    /// avoid: 들어가지 않을 칸(예: 함정). 벽이 아니라 바닥이므로 대각선 옆칸 판정에서는
    /// 열린 칸으로 본다 - 플레이어가 함정 옆을 대각선으로 비켜 지나갈 수 있는 것과 같다.
    /// </summary>
    public static class MapAnalysis
    {
        /// <summary>p에서 한 번에 이동할 수 있는 칸들 (avoid 칸으로는 들어가지 않음).</summary>
        public static List<Vector2Int> Neighbors(DungeonMap map, Vector2Int p, ISet<Vector2Int> avoid = null)
        {
            var result = new List<Vector2Int>(8);
            foreach (var dir in GridUtils.Directions8)
            {
                var n = p + dir;
                if (!CanEnter(map, n, avoid)) continue;
                if (GridUtils.IsDiagonalBlocked(map, p, dir)) continue;
                result.Add(n);
            }
            return result;
        }

        private static bool CanEnter(DungeonMap map, Vector2Int p, ISet<Vector2Int> avoid) =>
            map.IsWalkable(p) && (avoid == null || !avoid.Contains(p));

        /// <summary>
        /// 길목(단절점): 그 칸을 피해서는 나머지 칸끼리 서로 못 가게 되는 칸.
        /// 함정을 여기 두면 플레이어가 피할 수 없다. avoid 칸은 이미 피하는 칸으로 보고 계산한다.
        /// Tarjan 알고리즘을 반복문으로 구현 (맵이 커도 재귀 스택 걱정 없음).
        /// </summary>
        public static HashSet<Vector2Int> FindChokepoints(DungeonMap map, ISet<Vector2Int> avoid = null)
        {
            var tiles = map.GetAllWalkableTiles()
                .Where(t => avoid == null || !avoid.Contains(t))
                .OrderBy(t => t.x).ThenBy(t => t.y);

            var disc = new Dictionary<Vector2Int, int>();
            var low = new Dictionary<Vector2Int, int>();
            var parent = new Dictionary<Vector2Int, Vector2Int>();
            var neighbors = new Dictionary<Vector2Int, List<Vector2Int>>();
            var cut = new HashSet<Vector2Int>();
            var stack = new List<(Vector2Int node, int next)>();
            int time = 0;

            List<Vector2Int> NeighborsOf(Vector2Int p)
            {
                if (!neighbors.TryGetValue(p, out var list))
                    neighbors[p] = list = Neighbors(map, p, avoid);
                return list;
            }

            foreach (var root in tiles)
            {
                if (disc.ContainsKey(root)) continue;

                disc[root] = low[root] = time++;
                stack.Add((root, 0));
                int rootChildren = 0;

                while (stack.Count > 0)
                {
                    int top = stack.Count - 1;
                    var (u, next) = stack[top];
                    var nbrs = NeighborsOf(u);

                    if (next < nbrs.Count)
                    {
                        stack[top] = (u, next + 1);
                        var v = nbrs[next];
                        if (!disc.ContainsKey(v))
                        {
                            parent[v] = u;
                            disc[v] = low[v] = time++;
                            stack.Add((v, 0));
                            if (u == root) rootChildren++;
                        }
                        else if (!parent.TryGetValue(u, out var pu) || v != pu)
                        {
                            low[u] = Mathf.Min(low[u], disc[v]);
                        }
                    }
                    else
                    {
                        stack.RemoveAt(top);
                        if (stack.Count == 0) break;
                        var p = stack[stack.Count - 1].node;
                        low[p] = Mathf.Min(low[p], low[u]);
                        if (p != root && low[u] >= disc[p]) cut.Add(p);
                    }
                }

                if (rootChildren > 1) cut.Add(root);
            }
            return cut;
        }

        /// <summary>start에서 avoid 칸을 밟지 않고 이동해서 닿는 칸 전부.</summary>
        public static HashSet<Vector2Int> Reachable(DungeonMap map, Vector2Int start, ISet<Vector2Int> avoid = null) =>
            new HashSet<Vector2Int>(Distances(map, start, avoid).Keys);

        /// <summary>start에서 avoid 칸을 밟지 않고 걸어서 닿는 칸마다의 최소 걸음 수 (start는 0). 닿지 못하는 칸은 들어 있지 않다.</summary>
        public static Dictionary<Vector2Int, int> Distances(DungeonMap map, Vector2Int start, ISet<Vector2Int> avoid = null)
        {
            var steps = new Dictionary<Vector2Int, int>();
            if (!CanEnter(map, start, avoid)) return steps;

            var queue = new Queue<Vector2Int>();
            steps[start] = 0;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var n in Neighbors(map, cur, avoid))
                    if (steps.TryAdd(n, steps[cur] + 1)) queue.Enqueue(n);
            }
            return steps;
        }

        /// <summary>
        /// start에서 걸어서 가장 가까운, accept를 만족하는 칸 (start 자신도 후보). 걸음 수가 같으면 대각선보다 옆 칸이 먼저다.
        /// 벽이나 잠긴 문 너머처럼 걸어서 닿지 못하는 칸은 고르지 않는다. 없으면 null.
        /// </summary>
        public static Vector2Int? NearestTile(DungeonMap map, Vector2Int start, Func<Vector2Int, bool> accept) =>
            Distances(map, start)
                .OrderBy(t => t.Value).ThenBy(t => GridUtils.ManhattanDistance(start, t.Key))
                .Where(t => accept(t.Key))
                .Select(t => (Vector2Int?)t.Key)
                .FirstOrDefault();
    }
}
