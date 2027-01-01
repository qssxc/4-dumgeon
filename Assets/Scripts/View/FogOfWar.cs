using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 시야(fog of war). 플레이어 기준으로 매 턴 가시 영역을 다시 계산한다.
    /// 칸은 세 가지 상태:
    ///   - 보이는 중(visible): 원래 색 그대로
    ///   - 탐험함(explored): 한 번 본 적 있어 어둡게만 표시(기억)
    ///   - 미탐험(hidden): 까맣게 가림
    /// 지형(타일, 문, 함정, 장판)은 그 위를 덮는 안개 레이어(FogLayer)가 어둡게 하므로 따로 처리하지 않는다.
    /// 몬스터/바닥 아이템은 안개 위에 그려지고, "지금 보이는 칸"에 있을 때만 표시한다(기억에는 안 남김).
    ///
    /// MonoBehaviour가 아니라 평범한 클래스 - 층마다 새로 만들어 쓰고,
    /// 재계산 시점은 DungeonBootstrap이 TurnManager.OnTurnCompleted에 맞춰 호출한다.
    /// </summary>
    public class FogOfWar
    {
        private readonly DungeonMap map;
        private readonly PlayerController player;
        private readonly int radius;
        private readonly FogLayer layer;

        private readonly HashSet<Vector2Int> explored = new();
        private readonly HashSet<Vector2Int> visibleNow = new();
        private readonly HashSet<Vector2Int> uncovered = new(); // 안개가 걷힌 적 있는 칸: 탐험한 바닥과 그 둘레의 벽

        public FogOfWar(DungeonMap map, PlayerController player, int radius, FogLayer layer)
        {
            this.map = map;
            this.player = player;
            this.radius = Mathf.Max(1, radius);
            this.layer = layer;
        }

        /// <summary>플레이어 위치 기준으로 시야를 다시 계산하고 화면에 반영.</summary>
        public void Recompute()
        {
            if (player == null) return;

            visibleNow.Clear();
            Vector2Int p = player.GridPosition;

            // 반경 안의 칸들 중 시야가 트인(직선에 벽이 없는) 칸을 "보이는 중"으로.
            for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                var pos = new Vector2Int(p.x + dx, p.y + dy);
                if (CanSee(pos))
                {
                    visibleNow.Add(pos);
                    if (explored.Add(pos)) Uncover(pos);
                }
            }

            ApplyFog();
            ApplyEntities();
        }

        /// <summary>플레이어가 지금 서 있는 곳에서 그 칸이 보이는지 (반경 안이고 직선에 벽이나 문이 없음).</summary>
        public bool CanSee(Vector2Int pos)
        {
            Vector2Int p = player.GridPosition;
            if (GridUtils.ChebyshevDistance(p, pos) > radius) return false;
            return pos == p || GridUtils.HasLineOfSight(map, p, pos);
        }

        /// <summary>새로 탐험한 칸. 벽은 닿은 바닥에 따라 밝아지므로 바닥의 둘레까지 칠할 칸에 넣는다.</summary>
        private void Uncover(Vector2Int pos)
        {
            if (!map.IsFloor(pos)) return;
            uncovered.Add(pos);
            foreach (var dir in GridUtils.Directions8) uncovered.Add(pos + dir);
        }

        private void ApplyFog()
        {
            // 나머지 칸은 처음부터 가려져 있으므로 다시 칠하지 않아도 된다
            foreach (var cell in uncovered)
            foreach (var corner in FogShading.Corners)
                layer.Set(cell, corner, FogShading.At(map, cell, corner, visibleNow, explored));
            layer.Upload();
        }

        private void ApplyEntities()
        {
            // 몬스터/아이템은 "지금 보이는" 칸에 있을 때만 표시. 정신감응 중이면 몬스터는 전부 보인다.
            bool mindVision = player.Combatant != null && player.Combatant.Status.HasMindVision;
            foreach (var m in MonsterController.All)
                if (m != null) m.SetSeen(mindVision || visibleNow.Contains(m.GridPosition));

            foreach (var it in ItemPickup.All)
                if (it != null) it.SetSeen(visibleNow.Contains(it.GridPosition));

            foreach (var g in GoldPickup.All)
                if (g != null) g.SetSeen(visibleNow.Contains(g.GridPosition));

            foreach (var w in AttackWarning.All)
                if (w != null) w.ApplyVisibility(visibleNow.Contains);
        }
    }
}
