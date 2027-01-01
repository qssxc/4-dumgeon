using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>안개 한 조각의 상태.</summary>
    public enum FogState
    {
        Hidden,   // 본 적 없음 - 까맣게 덮는다
        Explored, // 본 적 있지만 지금은 안 보임 - 어둡게
        Visible,  // 지금 보임 - 안개 없음
    }

    /// <summary>
    /// 칸 상태(지금 보이는 칸, 탐험한 칸)에서 안개를 어떻게 칠할지 정한다. 한 칸을 2x2 조각으로 나눈다.
    ///   - 바닥: 네 조각이 항상 같다.
    ///   - 벽:   본 바닥에 닿은 조각만 드러난다. 방 쪽 절반만 밝고, 양쪽이 바닥인 얇은 벽도 반대편 절반은 가려진다.
    ///           벽 자체가 보이는 칸인지는 따지지 않는다. 복도처럼 벽을 스치듯 보는 곳에서는 몇 칸만 떨어져도
    ///           벽이 안 보이는 것으로 판정되어, 바닥만 밝고 벽은 끊겨 보이기 때문이다.
    ///   - 문처럼 시야를 가리는 바닥: 벽처럼 본 쪽만 밝고, 나머지는 문이 있다는 것을 알 수 있게 어둡게 남긴다.
    ///           아직 못 본 문도 본 바닥에 닿은 쪽은 어둡게 보여, 밝은 벽 사이가 까맣게 비지 않는다. 벽과 달리 밝히지는
    ///           않는다 - 문 위에는 몬스터가 있을 수 있는데, 안 보이는 칸이 밝으면 비어 있는 것처럼 보인다.
    /// 어느 칸이 보이는지는 여기서 정하지 않는다 (FogOfWar.CanSee).
    /// </summary>
    public static class FogShading
    {
        /// <summary>한 칸을 가로세로 몇 조각으로 나누는지.</summary>
        public const int Split = 2;

        /// <summary>한 칸을 이루는 네 조각의 방향. x는 왼쪽 -1 / 오른쪽 1, y는 아래 -1 / 위 1.</summary>
        public static readonly Vector2Int[] Corners =
        {
            new Vector2Int(-1, -1),
            new Vector2Int(1, -1),
            new Vector2Int(-1, 1),
            new Vector2Int(1, 1),
        };

        /// <summary>한 조각의 상태. corner는 Corners 중 하나이고, visible은 explored에도 들어 있어야 한다.</summary>
        public static FogState At(DungeonMap map, Vector2Int cell, Vector2Int corner,
            HashSet<Vector2Int> visible, HashSet<Vector2Int> explored)
        {
            if (!map.IsFloor(cell))
            {
                if (TouchesSeenFloor(map, cell, corner, visible)) return FogState.Visible;
                return TouchesSeenFloor(map, cell, corner, explored) ? FogState.Explored : FogState.Hidden;
            }

            bool isDoor = map.BlocksSight(cell);
            if (visible.Contains(cell) && (!isDoor || TouchesSeenFloor(map, cell, corner, visible)))
                return FogState.Visible;
            return explored.Contains(cell) || (isDoor && TouchesSeenFloor(map, cell, corner, explored))
                ? FogState.Explored
                : FogState.Hidden;
        }

        /// <summary>
        /// 그 조각이 seen에 든 바닥에 닿아 있는지. 못 본 바닥에도 함께 닿아 있으면 아니다.
        /// 문은 바닥으로 치지 않는다 - 문 너머는 안 보이므로 문 옆벽의 뒤쪽 절반까지 밝아지면 안 된다.
        /// </summary>
        private static bool TouchesSeenFloor(DungeonMap map, Vector2Int cell, Vector2Int corner, HashSet<Vector2Int> seen)
        {
            var beside = cell + new Vector2Int(corner.x, 0);
            var above = cell + new Vector2Int(0, corner.y);
            bool besideOpen = !map.BlocksSight(beside);
            bool aboveOpen = !map.BlocksSight(above);

            // 방 안쪽 모서리의 벽은 대각선으로만 바닥에 닿는다
            if (!besideOpen && !aboveOpen) return !map.BlocksSight(cell + corner) && seen.Contains(cell + corner);

            // 두 면이 다 바닥이면(기둥, 튀어나온 벽 끝) 둘 다 봤어야 한다. 하나만 보고 드러내면 안 보이는 쪽까지 밝아진다
            return (!besideOpen || seen.Contains(beside)) && (!aboveOpen || seen.Contains(above));
        }
    }
}
