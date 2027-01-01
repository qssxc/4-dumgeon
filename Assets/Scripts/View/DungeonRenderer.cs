using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace DungeonCore
{
    /// <summary>
    /// DungeonMap(로직 데이터)을 받아서 화면에 그리기만 하는 클래스.
    /// 생성 로직(DungeonGenerator)과는 완전히 분리되어 있음.
    /// 바닥과 벽은 타일맵 한 장에 칠하고, 그 위에 겹치는 문과 계단은 칸마다 오브젝트를 놓는다.
    /// 그림은 층의 테마(DungeonThemeData)에서 가져오고, 테마에 없는 그림은 아래 색의 사각형으로 대신한다.
    /// 시야에 따른 밝기는 다루지 않는다 - 위를 덮는 안개(FogLayer)가 맡고, 그리는 순서도 거기에 정리되어 있다.
    /// </summary>
    public class DungeonRenderer : MonoBehaviour
    {
        private Tilemap terrain; // 바닥과 벽. 벽 타일이 옆 칸의 바닥을 볼 수 있도록 한 장에 함께 칠한다
        private readonly Dictionary<Vector2Int, SpriteRenderer> doorOverlays = new();
        private SpriteRenderer stairsOverlay;
        private DungeonMap map;
        private DungeonThemeData theme;
        private readonly Dictionary<Sprite, Tile> tiles = new(); // 그림마다 하나씩 만들어 같은 그림을 쓰는 칸이 함께 쓴다

        [SerializeField] private Color floorColor = new Color(0.55f, 0.55f, 0.6f);
        [SerializeField] private Color wallColor = new Color(0.12f, 0.12f, 0.15f);

        [Header("디버그: 방 타입별 색 구분 (생성 검증용, 테마에 바닥 그림이 있으면 표시 안 함)")]
        [SerializeField] private Color entranceColor = new Color(0.3f, 0.9f, 0.3f);
        [SerializeField] private Color exitColor = new Color(0.9f, 0.3f, 0.3f);
        [SerializeField] private Color specialColor = new Color(0.95f, 0.85f, 0.2f); // 보물방 등 특수방
        [SerializeField] private Color tunnelColor = new Color(0.4f, 0.4f, 0.48f); // 통로 - 일반 방보다 살짝 어둡게
        [SerializeField] private Color doorColor = new Color(0.5f, 0.32f, 0.15f); // 나무문 느낌의 갈색
        [SerializeField] private Color openDoorColor = new Color(0.5f, 0.32f, 0.15f, 0.35f); // 열린 문 - 바닥이 비쳐 보이게
        [SerializeField] private Color stairsColor = new Color(0.15f, 0.2f, 0.5f); // 계단 - 짙은 남색으로 눈에 띄게
        [SerializeField] private Color lockedStairsColor = new Color(0.3f, 0.3f, 0.3f); // 잠긴 계단 - 꺼진 듯한 회색

        /// <summary>
        /// 방 타입별로 색을 구분하고, 방-통로 경계에 문을 표시해서 그림 -
        /// 입구/출구/보물방 배정과 방-통로 경계가 의도대로 됐는지 눈으로 검증할 수 있음.
        /// theme에 그림이 있으면 색 대신 그림으로 그린다 (theme이 null이면 전부 색으로).
        /// </summary>
        public void Render(GeneratedDungeon dungeon, DungeonThemeData theme)
        {
            map = dungeon.Map;
            this.theme = theme;
            terrain = CreateTilemap();
            RenderInternal(dungeon.Rooms, dungeon.Doors);

            // 계단은 출구 방 전체가 아니라 정확히 상호작용 가능한 그 한 칸에만 표시
            stairsOverlay = CreateOverlay(dungeon.Exit.StairsPosition, sortingOrder: -2, name: "Stairs");
            ShowStairs(locked: false);
        }

        /// <summary>occupied에 든 칸의 문은 열린 모습으로, 나머지는 닫힌 모습으로 그린다. 표시만 바꾸고 이동과 시야에는 영향이 없다.</summary>
        public void ShowDoors(ICollection<Vector2Int> occupied)
        {
            foreach (var (pos, overlay) in doorOverlays)
            {
                bool open = occupied.Contains(pos);
                var sprites = theme == null ? default : open ? theme.openDoor : theme.door;
                Draw(overlay, sprites.At(map, pos), open ? openDoorColor : doorColor);
            }
        }

        /// <summary>계단을 내려갈 수 있는 모습이나 잠긴 모습으로 그린다.</summary>
        public void ShowStairs(bool locked)
        {
            var sprite = theme == null ? null : locked ? theme.lockedStairsSprite : theme.stairsSprite;
            Draw(stairsOverlay, sprite, locked ? lockedStairsColor : stairsColor);
        }

        private void RenderInternal(List<Room> rooms, List<Door> doors)
        {
            var wallTile = theme != null ? theme.wallTile : null;

            // 방 타입별 타일 색 미리 계산 (복도 타일은 그냥 기본 floorColor 유지)
            var roomTileColor = new Dictionary<Vector2Int, Color>();
            if (rooms != null)
            {
                foreach (var room in rooms)
                {
                    Color c = GetRoomDebugColor(room);
                    if (c == floorColor) continue; // StandardRoom은 굳이 표시 안 함

                    for (int x = room.Bounds.xMin; x < room.Bounds.xMax; x++)
                    for (int y = room.Bounds.yMin; y < room.Bounds.yMax; y++)
                    {
                        var pos = new Vector2Int(x, y);
                        if (map.IsFloor(pos))
                            roomTileColor[pos] = c;
                    }
                }
            }

            // 통로끼리 만나는 뚫린 자리는 통로의 일부로 칠한다
            if (doors != null)
                foreach (var door in doors.Where(d => d.IsOpen))
                    roomTileColor[door.Position] = tunnelColor;

            // 바닥/벽은 지형(IsFloor) 기준 - 잠긴 문 같은 막힌 칸도 바닥으로 그리고,
            // 그 위의 모습은 막은 쪽(예: 잠긴 문 오브젝트)이 따로 그린다.
            foreach (var tile in map.GetAllFloorTiles())
            {
                Color color = roomTileColor.TryGetValue(tile, out var c) ? c : floorColor;
                var floorSprite = theme != null ? theme.FloorSpriteAt(tile) : null;
                SetFloor(tile, floorSprite, floorSprite != null ? Color.white : color);
            }

            // 바닥 타일 하나하나의 인접이 바닥이 아니면 그 자리에 벽을 그림
            var wallPositions = new HashSet<Vector2Int>();
            foreach (var tile in map.GetAllFloorTiles())
            {
                foreach (var dir in GridUtils.Directions8)
                {
                    var neighbor = tile + dir;
                    if (!map.IsFloor(neighbor))
                        wallPositions.Add(neighbor);
                }
            }

            // 벽 타일은 칠하는 순간 옆 칸을 보고 그림을 고르므로 바닥을 다 칠한 뒤에 칠한다
            foreach (var wallPos in wallPositions)
            {
                if (wallTile != null) terrain.SetTile((Vector3Int)wallPos, wallTile);
                else SetTile(wallPos, null, wallColor);
            }

            // 문은 바닥 위에 덧그림 (방-통로 경계를 시각적으로 명확히 구분)
            if (doors != null)
            {
                foreach (var door in doors.Where(d => !d.IsOpen))
                    doorOverlays[door.Position] = CreateOverlay(door.Position, sortingOrder: -3, name: "Door");
                ShowDoors(System.Array.Empty<Vector2Int>());
            }
        }

        private Color GetRoomDebugColor(Room room) => room.Category switch
        {
            RoomCategory.Entrance => entranceColor,
            RoomCategory.Exit => exitColor,
            RoomCategory.Special => specialColor,
            RoomCategory.Tunnel => tunnelColor,
            _ => floorColor,
        };

        private Tilemap CreateTilemap()
        {
            var grid = new GameObject("Grid").AddComponent<Grid>();
            grid.transform.SetParent(transform, false);
            grid.cellSize = Vector3.one * GridUtils.CellSize;
            // 타일맵은 칸의 왼쪽 아래 모서리가 좌표이고 GridUtils는 칸의 중심이 좌표라서 반 칸 옮겨 맞춘다
            grid.transform.localPosition = new Vector3(-0.5f, -0.5f) * GridUtils.CellSize;

            var go = new GameObject("Terrain");
            go.transform.SetParent(grid.transform, false);
            var map = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>().sortingOrder = -4;
            return map;
        }

        /// <summary>
        /// 바닥 한 칸을 칠한다. 이미 칠한 칸이면 바꾼다 (상점 방처럼 나중에 모습을 정하는 곳에서 사용).
        /// color는 그림에 곱해지므로 그림을 원래 색 그대로 보이려면 흰색. sprite가 null이면 color 사각형.
        /// </summary>
        public void SetFloor(Vector2Int gridPos, Sprite sprite, Color color) => SetTile(gridPos, sprite, color);

        private void SetTile(Vector2Int gridPos, Sprite sprite, Color color) =>
            terrain.SetTile(new TileChangeData((Vector3Int)gridPos, TileFor(sprite), color, Matrix4x4.identity), ignoreLockFlags: true);

        private Tile TileFor(Sprite sprite)
        {
            if (sprite == null) sprite = SpriteUtils.GetSharedWhiteSquare();
            if (!tiles.TryGetValue(sprite, out var tile))
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = sprite;
                tiles[sprite] = tile;
            }
            return tile;
        }

        private void OnDestroy()
        {
            // 코드로 만든 타일은 타일맵이 사라져도 남으므로 직접 지운다
            foreach (var tile in tiles.Values) Destroy(tile);
        }

        /// <summary>바닥 위에 겹치는 것(문, 계단)의 오브젝트를 만든다. 모습은 Draw로 정한다.</summary>
        private SpriteRenderer CreateOverlay(Vector2Int gridPos, int sortingOrder, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform);
            go.transform.position = GridUtils.GridToWorld(gridPos);

            var overlay = go.AddComponent<SpriteRenderer>();
            overlay.sortingOrder = sortingOrder;
            return overlay;
        }

        /// <summary>그림이 있으면 원래 색 그대로, 없으면 fallbackColor 사각형으로.</summary>
        private static void Draw(SpriteRenderer overlay, Sprite sprite, Color fallbackColor)
        {
            overlay.sprite = sprite != null ? sprite : SpriteUtils.GetSharedWhiteSquare();
            overlay.color = sprite != null ? Color.white : fallbackColor;
        }
    }
}
