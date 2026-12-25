using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>범위공격이 덮는 모양. 에셋에는 정수로 저장되므로 새 값은 항상 맨 뒤에 추가할 것.</summary>
    public enum AttackAreaShape
    {
        AroundSelf,   // 공격자를 중심으로 한 원
        AroundTarget, // 대상이 서 있는 칸을 중심으로 한 원
        Line,         // 공격자에서 대상 쪽으로 뻗는 한 칸 폭의 직선 (대상 뒤까지 이어진다)
    }

    /// <summary>
    /// 범위공격이 덮는 칸을 계산한다. 벽과 문 너머로는 퍼지지 않는다 (GridUtils.HasLineOfSight와 같은 규칙).
    /// </summary>
    public static class AttackArea
    {
        /// <param name="size">원이면 반지름, 직선이면 길이.</param>
        public static HashSet<Vector2Int> Tiles(DungeonMap map, AttackAreaShape shape,
            Vector2Int self, Vector2Int target, int size) => shape switch
            {
                AttackAreaShape.AroundTarget => Circle(map, target, size),
                AttackAreaShape.Line => Line(map, self, target, size),
                _ => Circle(map, self, size),
            };

        /// <summary>
        /// 중심과 그 둘레의 원. 반지름 1은 둘레 8칸을 모두 덮고, 2부터는 모서리가 깎여 둥글어진다.
        /// </summary>
        public static HashSet<Vector2Int> Circle(DungeonMap map, Vector2Int center, int radius)
        {
            var tiles = new HashSet<Vector2Int>();
            for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (dx * dx + dy * dy > radius * (radius + 1)) continue;
                var pos = center + new Vector2Int(dx, dy);
                if (map.IsWalkable(pos) && GridUtils.HasLineOfSight(map, center, pos)) tiles.Add(pos);
            }
            return tiles;
        }

        /// <summary>from 다음 칸부터 through를 지나 length칸까지의 직선. 벽 앞이나 문 칸에서 멈춘다.</summary>
        public static HashSet<Vector2Int> Line(DungeonMap map, Vector2Int from, Vector2Int through, int length)
        {
            var tiles = new HashSet<Vector2Int>();
            Vector2Int d = through - from;
            int steps = GridUtils.ChebyshevDistance(from, through);
            if (steps == 0) return tiles;

            for (int i = 1; i <= length; i++)
            {
                var pos = from + new Vector2Int(
                    Mathf.RoundToInt((float)i * d.x / steps),
                    Mathf.RoundToInt((float)i * d.y / steps));
                if (!map.IsWalkable(pos)) break;
                tiles.Add(pos);
                if (map.BlocksSight(pos)) break;
            }
            return tiles;
        }
    }
}
