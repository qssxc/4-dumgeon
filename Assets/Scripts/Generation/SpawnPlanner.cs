using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>스폰 개수·규칙. DungeonBootstrap 인스펙터 값에서 채운다.</summary>
    public struct SpawnRules
    {
        public int MonsterCount;
        public int TrapCount;
        public int FoodCount;
        public int ItemCount; // 일반 방에 놓을 아이템 수. 보물방·금고방의 확정 아이템은 여기에 들어가지 않는다
        public int EntranceSafeRadius; // 시작 지점에서 이 맨해튼 거리 이내엔 몬스터/함정 금지
        public int GoldPileCount;
        public Room ReservedRoom; // 상점처럼 따로 꾸미는 방. 이 안에는 아무것도 놓지 않는다 (없으면 null)
    }

    /// <summary>무엇을 어디에 놓을지(위치만). 어떤 몬스터/아이템인지는 DungeonBootstrap이 고른다.</summary>
    public class SpawnPlan
    {
        public readonly List<Vector2Int> Monsters = new();
        public readonly List<Vector2Int> Items = new(); // 일반 방 아이템 (SpawnRules.ItemCount개)
        public readonly List<(Vector2Int position, Room room)> RewardItems = new(); // 확정 아이템 방(보물방·금고방)의 아이템
        public readonly List<Vector2Int> Food = new();
        public readonly List<Vector2Int> Traps = new();
        public readonly List<Vector2Int> Keys = new(); // 잠긴 문 하나당 열쇠 하나
        public readonly List<Vector2Int> Gold = new();
        public readonly List<Vector2Int> TreasureGold = new(); // 보물방 중앙 옆의 큰 더미
    }

    /// <summary>
    /// 층의 스폰 위치를 정한다. 씬/프리팹과 무관한 순수 계산이라 테스트할 수 있고,
    /// 같은 던전·seed면 항상 같은 계획이 나온다. 정하는 순서와 규칙:
    ///   1. 몬스터: MonsterTiles(Room.AllowsMonsters인 방 또는 문 칸, 계단 제외) 중 시작 지점에서 EntranceSafeRadius 초과.
    ///      게임 중 다시 나타나는 몬스터(MonsterRespawner)도 같은 MonsterTiles를 쓴다.
    ///   2. 아이템: 확정 아이템 방(Room.GuaranteesItem)에는 Room.RollItemCount개.
    ///      그와 별개로 ItemCount개를 나머지 방에 하나씩 돌아가며 놓는다 (방이 모자라면 한 바퀴 더).
    ///      이쪽은 필수 아이템이 들어 있으므로 입구에서 (잠긴 문을 지나지 않고) 닿는 칸에만 둔다.
    ///      자리는 방이 정한다 (입구·통로 방은 위치를 안 줌).
    ///   3. 음식: 입구에서 (잠긴 문을 지나지 않고) 닿는 칸 중 시작 지점·계단·아이템 칸 제외 (입구 방 허용).
    ///      굶지 않게 하는 최소 공급이라 열쇠가 필요한 곳에는 두지 않는다.
    ///   4. 열쇠: 잠긴 문마다 하나. 입구에서 (잠긴 문을 지나지 않고) 걸어서 닿는 칸 중
    ///      시작 지점·계단·문·아이템·음식 칸 제외, 가능하면 시작 지점 근처(EntranceSafeRadius)도 제외.
    ///      잠긴 문이 없으면 난수를 쓰지 않으므로 다른 스폰 결과에 영향이 없다.
    ///   5. 골드: 시작 지점·계단·아이템·음식·열쇠 칸 제외. 보물방에는 중앙 옆에 큰 더미를 하나 더.
    ///   6. 함정: Room.AllowsTraps인 방, 반경·계단·문·다른 스폰 칸 제외 + 길목 제외.
    ///      함정을 하나 놓을 때마다 그 칸을 피할 칸으로 보고 길목을 다시 계산하므로,
    ///      함정을 전부 피해서도 맵 전체를 돌아다닐 수 있다.
    /// ReservedRoom 안에는 1~6 모두 놓지 않는다.
    /// </summary>
    public static class SpawnPlanner
    {
        public static SpawnPlan Plan(GeneratedDungeon dungeon, SpawnRules rules, DungeonRandom rng)
        {
            var plan = new SpawnPlan();
            var map = dungeon.Map;
            var start = dungeon.Entrance.Center;
            var stairs = dungeon.Exit.StairsPosition;

            var allTiles = SortedWalkableTiles(map);
            var roomAt = RoomsByTile(dungeon);

            bool Reserved(Vector2Int t) => rules.ReservedRoom != null && rules.ReservedRoom.Bounds.Contains(t);
            bool NearStart(Vector2Int t) => GridUtils.ManhattanDistance(t, start) <= rules.EntranceSafeRadius;
            bool TrapsAllowed(Vector2Int t) => !roomAt.TryGetValue(t, out var r) || r.AllowsTraps;

            // 1) 몬스터
            var monsterCandidates = MonsterTiles(dungeon, rules.ReservedRoom).Where(t => !NearStart(t)).ToList();
            rng.Shuffle(monsterCandidates);
            plan.Monsters.AddRange(monsterCandidates.Take(Mathf.Max(0, rules.MonsterCount)));

            // 잠긴 문은 막힌 칸이라 그 안쪽은 빠진다 (잠긴 문이 없으면 모든 칸)
            var reachable = MapAnalysis.Reachable(map, start);

            // 2) 아이템 - 확정 아이템 방
            var itemRooms = dungeon.Rooms.Where(r => r != rules.ReservedRoom).ToList();
            foreach (var room in itemRooms.Where(r => r.GuaranteesItem))
                foreach (var p in room.GetContentSpawnPoints(room.RollItemCount(rng), rng))
                    if (map.IsWalkable(p) && p != stairs)
                        plan.RewardItems.Add((p, room));

            // 2) 아이템 - 나머지 방. 방마다 자리를 넉넉히 받아 두고 하나씩 돌아가며 쓴다
            var spotsByRoom = itemRooms.Where(r => !r.GuaranteesItem)
                .Select(r => new Queue<Vector2Int>(
                    r.GetContentSpawnPoints(rules.ItemCount, rng).Where(p => reachable.Contains(p) && p != stairs)))
                .ToList();
            rng.Shuffle(spotsByRoom);
            while (plan.Items.Count < rules.ItemCount && spotsByRoom.Any(q => q.Count > 0))
                foreach (var spots in spotsByRoom)
                    if (spots.Count > 0 && plan.Items.Count < rules.ItemCount)
                        plan.Items.Add(spots.Dequeue());

            var itemSet = new HashSet<Vector2Int>(plan.Items.Concat(plan.RewardItems.Select(r => r.position)));

            // 3) 음식
            var foodCandidates = allTiles
                .Where(t => !Reserved(t) && reachable.Contains(t) && t != start && t != stairs && !itemSet.Contains(t))
                .ToList();
            rng.Shuffle(foodCandidates);
            plan.Food.AddRange(foodCandidates.Take(Mathf.Max(0, rules.FoodCount)));

            var doors = new HashSet<Vector2Int>(dungeon.Doors.Select(d => d.Position));

            // 4) 열쇠
            if (dungeon.LockedDoors.Count > 0)
            {
                var taken = new HashSet<Vector2Int>(itemSet.Concat(plan.Food));
                var keyCandidates = allTiles
                    .Where(t => !Reserved(t) && reachable.Contains(t) && t != start && t != stairs && !doors.Contains(t) && !taken.Contains(t))
                    .ToList();
                var awayFromStart = keyCandidates.Where(t => !NearStart(t)).ToList();
                if (awayFromStart.Count >= dungeon.LockedDoors.Count) keyCandidates = awayFromStart;
                rng.Shuffle(keyCandidates);
                plan.Keys.AddRange(keyCandidates.Take(dungeon.LockedDoors.Count));
            }

            // 5) 골드
            if (rules.GoldPileCount > 0)
            {
                var taken = new HashSet<Vector2Int>(itemSet.Concat(plan.Food).Concat(plan.Keys));
                var goldCandidates = allTiles
                    .Where(t => !Reserved(t) && t != start && t != stairs && !taken.Contains(t))
                    .ToList();
                rng.Shuffle(goldCandidates);
                plan.Gold.AddRange(goldCandidates.Take(rules.GoldPileCount));

                foreach (var room in dungeon.Rooms.OfType<TreasureRoom>())
                {
                    // 중앙은 아이템 자리이므로 옆 칸 중 걸을 수 있는 곳에
                    foreach (var dir in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                    {
                        var pos = room.Center + dir;
                        if (!map.IsWalkable(pos) || pos == stairs || taken.Contains(pos)) continue;
                        plan.TreasureGold.Add(pos);
                        break;
                    }
                }
            }

            // 6) 함정
            var occupied = new HashSet<Vector2Int>(plan.Monsters.Concat(itemSet).Concat(plan.Food).Concat(plan.Keys)
                .Concat(plan.Gold).Concat(plan.TreasureGold));
            var trapCandidates = allTiles
                .Where(t => !Reserved(t) && TrapsAllowed(t) && !NearStart(t) && t != stairs && !occupied.Contains(t) && !doors.Contains(t))
                .ToList();
            rng.Shuffle(trapCandidates);

            var traps = new HashSet<Vector2Int>();
            var chokepoints = MapAnalysis.FindChokepoints(map);
            foreach (var t in trapCandidates)
            {
                if (traps.Count >= rules.TrapCount) break;
                if (chokepoints.Contains(t)) continue;

                traps.Add(t);
                plan.Traps.Add(t);
                chokepoints = MapAnalysis.FindChokepoints(map, traps); // 이 함정도 피한다고 보고 다시 계산
            }

            return plan;
        }

        /// <summary>
        /// 몬스터를 놓아도 되는 칸: Room.AllowsMonsters인 방이나 방 밖(문 칸)의 걸을 수 있는 칸.
        /// 계단과 reservedRoom(상점 등) 안은 뺀다. 순서는 항상 같다.
        /// </summary>
        public static List<Vector2Int> MonsterTiles(GeneratedDungeon dungeon, Room reservedRoom = null)
        {
            var roomAt = RoomsByTile(dungeon);
            return SortedWalkableTiles(dungeon.Map)
                .Where(t => t != dungeon.Exit.StairsPosition
                            && (!roomAt.TryGetValue(t, out var room) || (room.AllowsMonsters && room != reservedRoom)))
                .ToList();
        }

        /// <summary>걸을 수 있는 칸 전부. 정렬해서 HashSet 순회 순서와 무관하게 결정적으로 만든다.</summary>
        private static List<Vector2Int> SortedWalkableTiles(DungeonMap map) =>
            map.GetAllWalkableTiles().OrderBy(t => t.x).ThenBy(t => t.y).ToList();

        /// <summary>칸 -> 그 칸을 포함하는 방 (문 칸은 어느 방에도 속하지 않아 빠진다).</summary>
        private static Dictionary<Vector2Int, Room> RoomsByTile(GeneratedDungeon dungeon)
        {
            var roomAt = new Dictionary<Vector2Int, Room>();
            foreach (var room in dungeon.Rooms)
                for (int x = room.Bounds.xMin; x < room.Bounds.xMax; x++)
                for (int y = room.Bounds.yMin; y < room.Bounds.yMax; y++)
                    roomAt[new Vector2Int(x, y)] = room;
            return roomAt;
        }
    }
}
