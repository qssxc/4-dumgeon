using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 7단계: 최종 결과 조립. 역할에 맞는 Room 인스턴스를 만들고, 연결마다 문 위치를 계산하고,
    /// 캔버스에 방과 문을 그려 DungeonMap으로 굳힌다. 난수를 쓰지 않는다.
    /// </summary>
    internal static class BuildStage
    {
        /// <param name="shapes">일반 방의 모양 (ShapeStage 결과). 없는 방은 사각형.</param>
        /// <param name="passages">통로의 종류 (PassageStage 결과). 없는 통로는 기본 통로.</param>
        public static GeneratedDungeon Build(RoomLayout layout, RoomRoles roles, Vector2Int mapSize,
                                             IReadOnlyDictionary<int, RoomShapeChoice> shapes = null,
                                             IReadOnlyDictionary<int, PassageKind> passages = null)
        {
            var rooms = new Room[layout.Count];
            for (int i = 0; i < layout.Count; i++)
                rooms[i] = CreateRoom(layout, roles, shapes, passages, i);

            // 문 위치 (실제 겹치는 구간의 중앙)
            var doors = new List<Door>();
            var doorsByRoom = new List<Vector2Int>[rooms.Length];
            for (int i = 0; i < rooms.Length; i++) doorsByRoom[i] = new List<Vector2Int>();

            foreach (var e in layout.Edges)
            {
                var doorPos = ComputeDoorPosition(layout.Bounds[e.A], layout.Bounds[e.B]);
                doors.Add(new Door(doorPos, rooms[e.A], rooms[e.B]));
                doorsByRoom[e.A].Add(doorPos);
                doorsByRoom[e.B].Add(doorPos);
            }

            // 영역을 꽉 채우지 않는 방(통로, 모양 있는 방)은 문까지 이어서 그려야 하므로 Paint 전에 문 목록 주입
            for (int i = 0; i < rooms.Length; i++)
                rooms[i].SetConnectedDoors(doorsByRoom[i]);

            var canvas = new DungeonCanvas(mapSize.x, mapSize.y);
            foreach (var room in rooms)
                room.Paint(canvas);
            foreach (var door in doors)
                canvas.Carve(door.Position);

            var map = new DungeonMap(mapSize.x, mapSize.y, canvas.GetFloorTiles(),
                                     sightBlockers: doors.Where(d => !d.IsOpen).Select(d => d.Position));
            var lockedDoors = CreateLockedDoors(layout, roles, rooms, doorsByRoom);
            foreach (var locked in lockedDoors)
                map.SetBlocked(locked.Position);

            return new GeneratedDungeon
            {
                Map = map,
                Rooms = rooms.ToList(),
                Entrance = (EntranceRoom)rooms[roles.Entrance],
                Exit = (ExitRoom)rooms[roles.Exit],
                Doors = doors,
                LockedDoors = lockedDoors,
            };
        }

        /// <summary>잠긴 특수방마다 그 방의 하나뿐인 문 칸에 잠긴 문을 만든다 (방 인덱스 순).</summary>
        private static List<LockedDoor> CreateLockedDoors(RoomLayout layout, RoomRoles roles, Room[] rooms,
                                                          List<Vector2Int>[] doorsByRoom)
        {
            var result = new List<LockedDoor>();
            foreach (var kv in roles.Special.OrderBy(kv => kv.Key))
            {
                if (!kv.Value.Locked) continue;
                var roomDoors = doorsByRoom[kv.Key];
                // RoleStage(막다른 방만)와 LoopStage(루프 제외)가 보장하는 조건 - 깨지면 생성기 버그
                if (roomDoors.Count != 1)
                    throw new System.InvalidOperationException(
                        $"잠긴 방 {layout.Bounds[kv.Key]}의 문이 {roomDoors.Count}개 (1개여야 함)");
                result.Add(new LockedDoor(roomDoors[0], rooms[kv.Key]));
            }
            return result;
        }

        private static Room CreateRoom(RoomLayout layout, RoomRoles roles,
                                       IReadOnlyDictionary<int, RoomShapeChoice> shapes,
                                       IReadOnlyDictionary<int, PassageKind> passages, int i)
        {
            var bounds = layout.Bounds[i];
            if (layout.Tunnels.Contains(i)) 
                return PassageCatalog.Create(
                    passages != null && passages.TryGetValue(i, out var kind) ? kind : PassageKind.Tunnel, bounds);
            if (i == roles.Entrance) return new EntranceRoom(bounds);
            if (i == roles.Exit) return new ExitRoom(bounds);
            if (roles.Special.TryGetValue(i, out var special)) return special.Create(bounds);
            if (shapes != null && shapes.TryGetValue(i, out var shape)) return new StandardRoom(bounds, shape);
            return new StandardRoom(bounds);
        }

        /// <summary>
        /// 벽 1칸을 사이에 둔 두 방의 문 위치. 실제 겹치는 구간의 중앙을 쓰므로
        /// 방 크기가 서로 달라도 항상 두 방 모두에 맞닿는 벽 칸이 나온다.
        /// </summary>
        internal static Vector2Int ComputeDoorPosition(RectInt a, RectInt b)
        {
            if (b.xMin > a.xMax) // b가 오른쪽
            {
                int yMin = Mathf.Max(a.yMin, b.yMin), yMax = Mathf.Min(a.yMax, b.yMax);
                int y = Mathf.Clamp((yMin + yMax - 1) / 2, yMin, yMax - 1);
                return new Vector2Int(a.xMax, y);
            }
            if (a.xMin > b.xMax) // b가 왼쪽
            {
                int yMin = Mathf.Max(a.yMin, b.yMin), yMax = Mathf.Min(a.yMax, b.yMax);
                int y = Mathf.Clamp((yMin + yMax - 1) / 2, yMin, yMax - 1);
                return new Vector2Int(b.xMax, y);
            }
            if (b.yMin > a.yMax) // b가 위
            {
                int xMin = Mathf.Max(a.xMin, b.xMin), xMax = Mathf.Min(a.xMax, b.xMax);
                int x = Mathf.Clamp((xMin + xMax - 1) / 2, xMin, xMax - 1);
                return new Vector2Int(x, a.yMax);
            }
            // b가 아래
            {
                int xMin = Mathf.Max(a.xMin, b.xMin), xMax = Mathf.Min(a.xMax, b.xMax);
                int x = Mathf.Clamp((xMin + xMax - 1) / 2, xMin, xMax - 1);
                return new Vector2Int(x, b.yMax);
            }
        }
    }
}
