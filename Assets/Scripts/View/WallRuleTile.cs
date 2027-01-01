using UnityEngine;
using UnityEngine.Tilemaps;

namespace DungeonCore
{
    /// <summary>
    /// 옆 칸에 바닥이 있는지 보고 그림을 고르는 벽 타일.
    /// 기본 RuleTile은 "같은 타일인가"만 확인해서 바닥과 맵 바깥의 빈 칸을 구분하지 못하므로 Floor 조건을 더했다.
    /// 바닥과 벽이 같은 타일맵에 있어야 하고, 벽은 바닥을 다 칠한 뒤에 칠해야 한다 (나중에 칠한 바닥은 옆의 벽을 바꾸지 않는다).
    /// 규칙은 WallRules 에셋 한 벌뿐이고, 테마마다 RuleOverrideTile로 그림만 바꾼다.
    /// 위에서부터 처음 맞는 규칙을 쓰므로 바닥이 많이 닿는 규칙일수록 위에 둔다.
    /// </summary>
    public class WallRuleTile : RuleTile<WallRuleTile.Neighbor>
    {
        public class Neighbor : RuleTile.TilingRuleOutput.Neighbor
        {
            public const int Floor = 3; // Inspector의 규칙 그림에는 숫자 3으로 표시된다
        }

        public override bool RuleMatch(int neighbor, TileBase other) =>
            neighbor == Neighbor.Floor ? other != null && !IsWall(other) : base.RuleMatch(neighbor, other);

        private static bool IsWall(TileBase tile) =>
            tile is WallRuleTile || (tile is RuleOverrideTile themed && themed.m_InstanceTile is WallRuleTile);
    }
}
