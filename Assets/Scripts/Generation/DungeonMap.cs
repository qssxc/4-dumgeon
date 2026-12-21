using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 한 층의 지형 데이터. 세 겹으로 나뉜다.
    ///   - 바닥(floor): 생성 때 정해지고 바뀌지 않는 지형. 렌더링은 이것만 본다.
    ///   - 시야 차단 칸(sight blockers): 지나갈 수는 있지만 너머를 볼 수 없는 바닥 (예: 문). 고정.
    ///   - 막힌 칸(blocked): 바닥이지만 지금은 지나갈 수 없는 칸 (예: 잠긴 문). 게임 중 풀릴 수 있다.
    /// 이동·경로탐색·몬스터는 IsWalkable(바닥이면서 막히지 않음)만 보면 되고, 막힌 칸이 무엇인지는 모른다.
    /// </summary>
    public class DungeonMap
    {
        public readonly int width;
        public readonly int height;
        private readonly HashSet<Vector2Int> floorTiles;
        private readonly HashSet<Vector2Int> sightBlockers;
        private readonly HashSet<Vector2Int> blockedTiles = new();

        /// <summary>
        /// 생성 결과(DungeonCanvas의 바닥 칸)로 맵을 만든다.
        /// sightBlockers: 지나갈 수는 있지만 너머를 볼 수 없는 칸 (예: 문).
        /// </summary>
        public DungeonMap(int width, int height, HashSet<Vector2Int> generatedFloorTiles,
                          IEnumerable<Vector2Int> sightBlockers = null)
        {
            this.width = width;
            this.height = height;
            floorTiles = new HashSet<Vector2Int>(generatedFloorTiles);
            this.sightBlockers = sightBlockers != null
                ? new HashSet<Vector2Int>(sightBlockers)
                : new HashSet<Vector2Int>();
        }

        /// <summary>지형상 바닥인지 (막힘 여부와 무관). 바닥/벽을 그릴 때 사용.</summary>
        public bool IsFloor(Vector2Int pos)
        {
            return floorTiles.Contains(pos);
        }

        /// <summary>지금 지나갈 수 있는지: 바닥이면서 막히지 않은 칸.</summary>
        public bool IsWalkable(Vector2Int pos)
        {
            return floorTiles.Contains(pos) && !blockedTiles.Contains(pos);
        }

        /// <summary>지금 막혀 있는 바닥 칸인지 (예: 잠긴 문).</summary>
        public bool IsBlocked(Vector2Int pos)
        {
            return blockedTiles.Contains(pos);
        }

        /// <summary>바닥 칸을 지나갈 수 없게 막는다. 바닥이 아닌 칸이면 아무 일도 없다.</summary>
        public void SetBlocked(Vector2Int pos)
        {
            if (floorTiles.Contains(pos)) blockedTiles.Add(pos);
        }

        /// <summary>막힌 칸을 다시 지나갈 수 있게 한다.</summary>
        public void ClearBlocked(Vector2Int pos)
        {
            blockedTiles.Remove(pos);
        }

        /// <summary>
        /// 이 칸 너머를 볼 수 없는지 (벽, 막힌 칸, 또는 문처럼 시야를 가리는 칸).
        /// 칸 자체는 보인다 - 가려지는 건 그 뒤쪽이다 (GridUtils.HasLineOfSight 참고).
        /// </summary>
        public bool BlocksSight(Vector2Int pos)
        {
            return !IsWalkable(pos) || sightBlockers.Contains(pos);
        }

        /// <summary>지형상 바닥 칸 전부 (막힌 칸 포함). 렌더링용.</summary>
        public IReadOnlyCollection<Vector2Int> GetAllFloorTiles()
        {
            return floorTiles;
        }

        /// <summary>
        /// 지금 지나갈 수 있는 칸 전부 (막힌 칸 제외). 스폰 위치·이동 그래프 계산용.
        /// </summary>
        public IReadOnlyCollection<Vector2Int> GetAllWalkableTiles()
        {
            if (blockedTiles.Count == 0) return floorTiles;
            var result = new HashSet<Vector2Int>(floorTiles);
            result.ExceptWith(blockedTiles);
            return result;
        }
    }
}
