using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 가장 흔한 방. 바닥 모양은 RoomShape가 정한다 (기본은 꽉 찬 사각형).
    /// 모양 때문에 문 자리가 벽이 되면, 그 문에서 가장 가까운 바닥까지 한 칸 폭의 길을 뚫는다.
    /// </summary>
    public class StandardRoom : Room
    {
        public RoomShape Shape { get; }

        private readonly List<Vector2Int> shapeTiles;
        private readonly HashSet<Vector2Int> doorPaths = new();

        public StandardRoom(RectInt bounds) : this(bounds, new RoomShapeChoice(RoomShapeCatalog.Rectangle, 0)) { }

        public StandardRoom(RectInt bounds, RoomShapeChoice choice) : base(bounds)
        {
            Shape = choice.Shape;
            shapeTiles = choice.Shape.GetTiles(bounds, choice.Rotation);
        }

        public override void SetConnectedDoors(IEnumerable<Vector2Int> doorPositions)
        {
            doorPaths.Clear();
            foreach (var door in doorPositions)
            {
                var entry = ClampInside(door);
                var nearest = shapeTiles.OrderBy(t => GridUtils.ManhattanDistance(t, entry)).First();
                AddPath(entry, nearest);
            }
        }

        private void AddPath(Vector2Int from, Vector2Int to)
        {
            var p = from;
            doorPaths.Add(p);
            while (p != to)
            {
                if (p.x != to.x) p.x += p.x < to.x ? 1 : -1;
                else p.y += p.y < to.y ? 1 : -1;
                doorPaths.Add(p);
            }
        }

        public override void Paint(DungeonCanvas canvas)
        {
            foreach (var t in shapeTiles) canvas.Carve(t);
            foreach (var t in doorPaths) canvas.Carve(t);
        }

        /// <summary>모양의 바닥 칸 중 영역 가장자리를 뺀 곳에서 고른다 (벽 속에 아이템이 놓이지 않도록).</summary>
        public override List<Vector2Int> GetContentSpawnPoints(int count, DungeonRandom rng)
        {
            var points = shapeTiles
                .Where(t => t.x > Bounds.xMin && t.x < Bounds.xMax - 1 && t.y > Bounds.yMin && t.y < Bounds.yMax - 1)
                .ToList();
            rng.Shuffle(points);
            return points.Take(count).ToList();
        }
    }
}
