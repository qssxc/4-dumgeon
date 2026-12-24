using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 아이템이 어디서 몇 개 나오는지 정하는 표.
    ///   - 일반 방: 여러 층(기본 5층)을 한 구역으로 묶어 개수를 정하고 층마다 나눠 준다 (ItemSectionPlanner).
    ///     회복포션·힘포션처럼 꼭 나와야 하는 아이템의 빈도는 requiredItems에서 맞춘다.
    ///   - 보물방·금고방·상점: 구역 몫과 별개로 각자의 풀에서 뽑는다.
    /// 필수 아이템을 아래 풀에도 넣으면 그만큼 더 나올 수 있다. 개수를 정확히 지키려면 풀에는 넣지 않는다.
    /// 층마다 하나씩 놓는 식량과 열쇠·골드는 여기에 포함되지 않는다 (DungeonBootstrap).
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Item Spawn Table", fileName = "NewItemSpawnTable")]
    public class ItemSpawnTable : ScriptableObject
    {
        /// <summary>구역마다 정해진 개수만큼 나오는 아이템.</summary>
        [System.Serializable]
        public class RequiredItem
        {
            public ItemData item;
            [Tooltip("한 구역에 나오는 개수.")]
            [Min(0)] public int count = 1;
            [Tooltip("구역의 앞쪽 몇 개 층에만 놓을지. 4면 보스층을 빼고 놓는다. 0이면 모든 층.")]
            [Min(0)] public int firstFloors = 0;
            [Tooltip("몇 번째 구역에서만 나올지 (4 = 16~20층). 0이면 모든 구역.")]
            [Min(0)] public int onlySection = 0;
        }

        /// <summary>구역마다 풀에서 뽑는 개수.</summary>
        [System.Serializable]
        public class PoolDraw
        {
            public ItemPoolData pool;
            [Tooltip("한 구역에 나오는 최소 개수.")]
            [Min(0)] public int min = 1;
            [Tooltip("한 구역에 나오는 최대 개수. 최소와 같으면 항상 그 개수.")]
            [Min(0)] public int max = 1;
        }

        [Header("일반 방 - 개수는 모두 '한 구역에 몇 개'")]
        [Tooltip("한 구역의 층 수. 보스층 간격과 같게 두면 보스층까지가 한 구역이 된다.")]
        [SerializeField, Min(1)] private int floorsPerSection = 5;
        [Tooltip("구역마다 정확히 이 개수만큼 나온다. 같은 아이템은 되도록 서로 다른 층에 놓인다.")]
        [SerializeField] private List<RequiredItem> requiredItems = new();
        [Tooltip("구역마다 풀에서 최소~최대 개수를 뽑는다. 풀의 아이템이 다 나오기 전에는 같은 것이 또 나오지 않는다.")]
        [SerializeField] private List<PoolDraw> poolDraws = new();

        [Header("특수방·상점 - 구역 몫과 별개")]
        [Tooltip("보물방에서 나오는 아이템. 전용 풀이 없는 다른 확정 아이템 방도 이 풀을 쓴다.")]
        [SerializeField] private ItemPoolData treasurePool;
        [Tooltip("금고방(잠긴 방)에서 나오는 아이템.")]
        [SerializeField] private ItemPoolData vaultPool;
        [Tooltip("상점 상품. 확정으로 진열되는 음식 1개는 따로 놓인다.")]
        [SerializeField] private ItemPoolData shopPool;

        public ItemPoolData ShopPool => shopPool;

        /// <summary>확정 아이템 방(Room.GuaranteesItem)이 쓰는 풀.</summary>
        public ItemPoolData RewardPool(Room room) => room is VaultRoom ? vaultPool : treasurePool;

        /// <summary>depth층이 속한 구역의 첫 층.</summary>
        public int FirstDepthOfSection(int depth) => ItemSectionPlanner.FirstDepth(depth, floorsPerSection);

        /// <summary>depth층이 속한 구역의 층별 아이템 (일반 방 몫). [0]이 구역의 첫 층이다.</summary>
        public List<ItemData>[] PlanSection(int runSeed, int depth)
        {
            var rules = new ItemSectionRules<ItemData> { Floors = floorsPerSection };
            int section = (depth - 1) / floorsPerSection + 1;
            foreach (var r in requiredItems.Where(r => r.item != null && (r.onlySection == 0 || r.onlySection == section)))
                rules.Required.Add((r.item, r.count, r.firstFloors));
            foreach (var d in poolDraws.Where(d => d.pool != null))
                rules.Pools.Add((d.pool.Candidates, d.min, d.max));
            return ItemSectionPlanner.Plan(rules, runSeed, depth);
        }

        /// <summary>depth층의 일반 방에 놓을 아이템.</summary>
        public List<ItemData> FloorItems(int runSeed, int depth) =>
            PlanSection(runSeed, depth)[depth - FirstDepthOfSection(depth)];

        /// <summary>이 표와 풀에 있는 모든 아이템을 겹치지 않게 모은 목록. 순서는 항상 같다.</summary>
        public List<ItemData> AllItems() =>
            requiredItems.Select(r => r.item)
                .Concat(poolDraws.Select(d => d.pool).Append(treasurePool).Append(vaultPool).Append(shopPool)
                    .Where(p => p != null)
                    .SelectMany(p => p.Candidates.Select(c => c.item)))
                .Where(i => i != null)
                .Distinct()
                .ToList();
    }
}
