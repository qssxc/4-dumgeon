using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>몬스터 재출현 튜닝 값. DungeonBootstrap 인스펙터에서 조절한다.</summary>
    [Serializable]
    public class RespawnSettings
    {
        [Tooltip("이 턴마다 몬스터 수를 확인해서, 처음보다 줄었으면 한 마리를 채운다. 0이면 재출현 없음.")]
        public int interval = 50;
        [Tooltip("플레이어가 있는 곳에서 걸어서 이 칸 수 이상 떨어진 자리에만 나타난다.")]
        public int minDistance = 12;
    }

    /// <summary>
    /// 한 층의 몬스터 재출현. 언제, 어느 칸에 한 마리를 더 놓을지만 정하고
    /// 어떤 몬스터인지 골라 만드는 일은 DungeonBootstrap이 한다. 층마다 새로 만들어 쓴다.
    ///   - 때: 플레이어가 행동할 때마다 Tick. interval턴마다 확인해서 Limit보다 적으면 한 마리를 채운다.
    ///         그때 놓을 자리가 없으면 자리가 날 때까지 매 턴 다시 찾는다.
    ///   - 자리: 처음 배치와 같은 칸(SpawnPlanner.MonsterTiles) 중에서 플레이어로부터 걸어서
    ///           minDistance칸 이상 떨어진 곳. 잠긴 문 너머처럼 걸어서 닿지 못하는 곳은 빠진다.
    /// </summary>
    public class MonsterRespawner
    {
        private readonly DungeonMap map;
        private readonly IReadOnlyList<Vector2Int> tiles;
        private readonly RespawnSettings settings;
        private readonly DungeonRandom rng;

        /// <summary>채워 둘 몬스터 수. 살아 있는 몬스터가 이보다 적을 때만 새로 나타난다.</summary>
        public int Limit { get; }

        /// <summary>다음 확인까지 남은 턴.</summary>
        public int TurnsLeft { get; set; }

        public MonsterRespawner(DungeonMap map, IReadOnlyList<Vector2Int> tiles, int limit,
            RespawnSettings settings, DungeonRandom rng)
        {
            this.map = map;
            this.tiles = tiles;
            this.settings = settings;
            this.rng = rng;
            Limit = limit;
            TurnsLeft = settings.interval;
        }

        /// <summary>
        /// 한 턴 경과. 이번 턴에 몬스터가 나타날 칸을 돌려준다 (나타날 때가 아니면 null).
        /// isUnavailable: 지금 쓸 수 없는 칸인지 (다른 몬스터가 있거나 플레이어에게 보이는 칸).
        /// </summary>
        public Vector2Int? Tick(int aliveCount, Vector2Int playerPos, Func<Vector2Int, bool> isUnavailable)
        {
            if (settings.interval <= 0) return null;

            TurnsLeft = Mathf.Max(0, TurnsLeft - 1);
            if (TurnsLeft > 0) return null;

            Vector2Int? spot = null;
            if (aliveCount < Limit)
            {
                spot = PickTile(playerPos, isUnavailable);
                if (spot == null) return null; // TurnsLeft가 0인 채로 남아 다음 턴에 다시 찾는다
            }

            TurnsLeft = settings.interval;
            return spot;
        }

        private Vector2Int? PickTile(Vector2Int playerPos, Func<Vector2Int, bool> isUnavailable)
        {
            var distances = MapAnalysis.Distances(map, playerPos);
            var open = tiles
                .Where(t => distances.TryGetValue(t, out int d) && d >= settings.minDistance && !isUnavailable(t))
                .ToList();
            return open.Count > 0 ? open[rng.Range(0, open.Count)] : null;
        }
    }
}
