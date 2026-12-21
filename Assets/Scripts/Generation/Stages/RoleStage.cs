using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 3단계: 방 역할 지정. 입구는 LayoutStage가 정한 방, 출구는 연결 그래프에서
    /// 입구로부터 가장 먼 콘텐츠 방, 보물방은 확률적으로 나머지 콘텐츠 방 중 하나.
    /// </summary>
    internal static class RoleStage
    {
        public static RoomRoles Assign(RoomLayout layout, float treasureRoomChance, DungeonRandom rng)
        {
            int entrance = layout.EntranceIndex;
            int exit = FindFarthestContentRoom(layout, entrance);

            int? treasure = null;
            if (rng.Value() < treasureRoomChance)
            {
                treasure = layout.Contents
                    .Where(i => i != entrance && i != exit)
                    .OrderBy(_ => rng.Value())
                    .Select(i => (int?)i)
                    .FirstOrDefault();
            }

            return new RoomRoles { Entrance = entrance, Exit = exit, Treasure = treasure };
        }

        private static int FindFarthestContentRoom(RoomLayout layout, int start)
        {
            var contents = new HashSet<int>(layout.Contents);
            var dist = ComputeBfsDistances(layout, start);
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
