using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 생성이 끝난 한 층의 읽기 전용 지형 데이터 (현재는 걸을 수 있는 칸 집합).
    /// 이동·시야·경로탐색·렌더링은 모두 이 클래스만 보고, 생성 방식은 몰라도 된다.
    /// </summary>
    public class DungeonMap
    {
        public readonly int width;
        public readonly int height;
        private readonly HashSet<Vector2Int> walkableTiles;

        /// <summary>생성 결과(DungeonCanvas의 바닥 칸)로 맵을 만든다.</summary>
        public DungeonMap(int width, int height, HashSet<Vector2Int> generatedFloorTiles)
        {
            this.width = width;
            this.height = height;
            walkableTiles = new HashSet<Vector2Int>(generatedFloorTiles);
        }

        public bool IsWalkable(Vector2Int pos)
        {
            return walkableTiles.Contains(pos);
        }

        public Vector2Int GetRandomWalkableTile()
        {
            int index = Random.Range(0, walkableTiles.Count);
            int i = 0;
            foreach (var tile in walkableTiles)
            {
                if (i == index) return tile;
                i++;
            }
            return Vector2Int.zero;
        }

        /// <summary>
        /// 던전 전체 바닥 타일 목록. 방 타입과 무관하게 몬스터를 맵 전체에
        /// 흩뿌리기 위해 사용 (특정 방에 종속시키지 않음).
        /// </summary>
        public IReadOnlyCollection<Vector2Int> GetAllWalkableTiles()
        {
            return walkableTiles;
        }
    }
}
