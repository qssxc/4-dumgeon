using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 콘텐츠 방 사이를 잇는 통로의 공통 부분. Shattered Pixel Dungeon의 통로 방 구성을 참고했다.
    /// 다른 방처럼 영역(Bounds)을 배정받지만 꽉 채우지 않고, 연결된 문들을 잇는 1칸 폭의 길만 판다.
    /// 길을 어떻게 낼지는 서브클래스가 정한다 (PaintPaths).
    /// </summary>
    public abstract class PassageRoom : Room
    {
        /// <summary>문으로 들어섰을 때 밟는 칸과, 그 문이 좌우 벽에 있는지.</summary>
        protected readonly struct Entry
        {
            public readonly Vector2Int Tile;
            public readonly bool OnSideWall;
            public Entry(Vector2Int tile, bool onSideWall) { Tile = tile; OnSideWall = onSideWall; }
        }

        private readonly List<Entry> entries = new();

        protected PassageRoom(RectInt bounds) : base(bounds) { }

        public override RoomCategory Category => RoomCategory.Tunnel;

        /// <summary>이 통로와 맞닿은 문 위치들을 등록. Paint() 전에 반드시 호출해야 함.</summary>
        public override void SetConnectedDoors(IEnumerable<Vector2Int> doorPositions)
        {
            entries.Clear();
            foreach (var door in doorPositions)
                entries.Add(new Entry(ClampInside(door), door.x < Bounds.xMin || door.x >= Bounds.xMax));
        }

        public sealed override void Paint(DungeonCanvas canvas)
        {
            if (entries.Count == 0)
                canvas.CarveRect(Bounds); // 안전장치: 문 정보 없이 호출되면 그냥 일반 방처럼 채움
            else
                PaintPaths(canvas, entries);
        }

        /// <summary>모든 entries가 하나로 이어지도록 길을 판다. entries는 1개 이상.</summary>
        protected abstract void PaintPaths(DungeonCanvas canvas, IReadOnlyList<Entry> entries);

        /// <summary>모든 문에서 대략 같은 거리에 있는 중심점 (문 위치의 평균).</summary>
        protected static Vector2Int AverageOf(IReadOnlyList<Entry> entries) => new Vector2Int(
            entries.Sum(e => e.Tile.x) / entries.Count,
            entries.Sum(e => e.Tile.y) / entries.Count);

        /// <summary>
        /// 문에서 to까지 한 번 꺾이는 길 (양 끝 포함). 문에서 벽과 수직으로 먼저 나아가므로
        /// 길이 벽을 따라 붙지 않는다.
        /// </summary>
        protected static IEnumerable<Vector2Int> ElbowPath(Entry from, Vector2Int to)
        {
            var p = from.Tile;
            yield return p;
            while (p != to)
            {
                bool moveX = from.OnSideWall ? p.x != to.x : p.y == to.y;
                if (moveX) p.x += p.x < to.x ? 1 : -1;
                else p.y += p.y < to.y ? 1 : -1;
                yield return p;
            }
        }

        public override List<Vector2Int> GetContentSpawnPoints(int count, DungeonRandom rng)
        {
            return new List<Vector2Int>(); // 통로에는 아이템을 두지 않음
        }
    }
}
