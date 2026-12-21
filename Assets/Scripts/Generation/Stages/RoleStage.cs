using System.Collections.Generic;
using System.Linq;

namespace DungeonCore
{
    /// <summary>
    /// 2단계: 방 역할 지정 (루프 연결 전, 연결 구조가 트리일 때). 입구는 LayoutStage가 정한 방,
    /// 출구는 입구로부터 가장 먼 콘텐츠 방, 특수방은 특수방 목록의 각 종류가 조건에 맞는 콘텐츠 방에서 고른다.
    /// </summary>
    internal static class RoleStage
    {
        public static RoomRoles Assign(RoomLayout layout, IReadOnlyList<SpecialRoomType> specialRooms, int depth, DungeonRandom rng)
        {
            int entrance = layout.EntranceIndex;
            var dist = ComputeBfsDistances(layout, entrance);
            int exit = FindFarthestContentRoom(layout, dist, entrance);

            var roles = new RoomRoles { Entrance = entrance, Exit = exit };

            var doorCount = new int[layout.Count];
            foreach (var e in layout.Edges)
            {
                doorCount[e.A]++;
                doorCount[e.B]++;
            }

            foreach (var type in specialRooms)
            {
                if (depth < type.MinDepth) continue;
                if (rng.Value() >= type.Chance) continue;

                int? pick = layout.Contents
                    .Where(i => i != entrance && i != exit && !roles.Special.ContainsKey(i))
                    .Where(i => !type.Locked || doorCount[i] == 1) // 잠긴 방은 막다른 방에만
                    .Where(i => type.Fits(new RoomCandidate(layout.Bounds[i], doorCount[i], dist.TryGetValue(i, out int d) ? d : -1)))
                    .OrderBy(_ => rng.Value())
                    .Select(i => (int?)i)
                    .FirstOrDefault();

                if (pick.HasValue) roles.Special[pick.Value] = type;
            }

            return roles;
        }

        private static int FindFarthestContentRoom(RoomLayout layout, Dictionary<int, int> dist, int start)
        {
            var contents = new HashSet<int>(layout.Contents);
            int farthest = start;
            int best = -1;
            foreach (var kv in dist)
            {
                if (!contents.Contains(kv.Key)) continue;
                if (kv.Value > best)
                {
                    best = kv.Value;
                    farthest = kv.Key;
                }
            }
            return farthest;
        }

        /// <summary>start에서 각 방까지 연결(edge) 개수 기준 최단 거리.</summary>
        internal static Dictionary<int, int> ComputeBfsDistances(RoomLayout layout, int start)
        {
            var adjacency = new List<int>[layout.Count];
            for (int i = 0; i < layout.Count; i++) adjacency[i] = new List<int>();
            foreach (var e in layout.Edges)
            {
                adjacency[e.A].Add(e.B);
                adjacency[e.B].Add(e.A);
            }

            var dist = new Dictionary<int, int> { [start] = 0 };
            var queue = new Queue<int>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var neighbor in adjacency[current])
                {
                    if (dist.ContainsKey(neighbor)) continue;
                    dist[neighbor] = dist[current] + 1;
                    queue.Enqueue(neighbor);
                }
            }
            return dist;
        }
    }
}
