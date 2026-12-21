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
        public float ItemChancePerRoom;
        public int EntranceSafeRadius; // 시작 지점에서 이 맨해튼 거리 이내엔 몬스터/함정 금지
    }

    /// <summary>무엇을 어디에 놓을지(위치만). 어떤 몬스터/아이템인지는 DungeonBootstrap이 고른다.</summary>
    public class SpawnPlan
    {
        public readonly List<Vector2Int> Monsters = new();
        public readonly List<Vector2Int> Items = new();
        public readonly List<Vector2Int> Food = new();
        public readonly List<Vector2Int> Traps = new();
    }

    /// <summary>
    /// 층의 스폰 위치를 정한다. 씬/프리팹과 무관한 순수 계산이라 테스트할 수 있고,
    /// 같은 던전·seed면 항상 같은 계획이 나온다. 정하는 순서와 규칙:
    ///   1. 몬스터: 입구 방 밖, 시작 지점에서 EntranceSafeRadius 초과, 계단 제외
    ///   2. 아이템: 방마다 확률(보물방은 확정)로 방이 정한 위치 (입구·통로 방은 위치를 안 줌)
    ///   3. 음식: 시작 지점·계단·아이템 칸 제외 아무 곳 (입구 방 허용)
    ///   4. 함정: 몬스터와 같은 제외 + 문·다른 스폰 칸 제외 + 길목 제외.
    ///      함정을 하나 놓을 때마다 그 칸을 피할 칸으로 보고 길목을 다시 계산하므로,
    ///      함정을 전부 피해서도 맵 전체를 돌아다닐 수 있다.
    /// </summary>
    public static class SpawnPlanner
    {
        public static SpawnPlan Plan(GeneratedDungeon dungeon, SpawnRules rules, DungeonRandom rng)
        {
            var plan = new SpawnPlan();
            var map = dungeon.Map;
            var start = dungeon.Entrance.Center;
            var stairs = dungeon.Exit.StairsPosition;
            var entranceBounds = dungeon.Entrance.Bounds;

            // 정렬해서 HashSet 순회 순서와 무관하게 결정적으로 만든다
            var allTiles = map.GetAllWalkableTiles().OrderBy(t => t.x).ThenBy(t => t.y).ToList();

            bool IsSafeZone(Vector2Int t) =>
                entranceBounds.Contains(t) || GridUtils.ManhattanDistance(t, start) <= rules.EntranceSafeRadius;

            // 1) 몬스터
            var monsterCandidates = allTiles.Where(t => !IsSafeZone(t) && t != stairs).ToList();
            rng.Shuffle(monsterCandidates);
            plan.Monsters.AddRange(monsterCandidates.Take(Mathf.Max(0, rules.MonsterCount)));

            // 2) 아이템
            var itemSet = new HashSet<Vector2Int>();
            foreach (var room in dungeon.Rooms)
            {
                bool guaranteed = room is TreasureRoom;
                if (!guaranteed && rng.Value() >= rules.ItemChancePerRoom) continue;

                foreach (var p in room.GetContentSpawnPoints(1, rng))
                    if (map.IsWalkable(p) && p != stairs && itemSet.Add(p))
                        plan.Items.Add(p);
            }

            // 3) 음식
            var foodCandidates = allTiles.Where(t => t != start && t != stairs && !itemSet.Contains(t)).ToList();
            rng.Shuffle(foodCandidates);
            plan.Food.AddRange(foodCandidates.Take(Mathf.Max(0, rules.FoodCount)));

            // 4) 함정
            var occupied = new HashSet<Vector2Int>(plan.Monsters.Concat(plan.Items).Concat(plan.Food));
            var doors = new HashSet<Vector2Int>(dungeon.Doors.Select(d => d.Position));
            var trapCandidates = allTiles
                .Where(t => !IsSafeZone(t) && t != stairs && !occupied.Contains(t) && !doors.Contains(t))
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
    }
}
