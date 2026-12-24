using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>아이템 풀 하나: 나올 수 있는 아이템과 가중치. 어디서 몇 개를 뽑을지는 ItemSpawnTable이 정한다.</summary>
    [CreateAssetMenu(menuName = "Dungeon/Item Pool", fileName = "NewItemPool")]
    public class ItemPoolData : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public ItemData item;
            [Tooltip("이 풀 안에서의 등장 비율(상대값). 클수록 자주 나오고, 0이면 나오지 않는다.")]
            [Min(0f)] public float weight = 1f;
        }

        [SerializeField] private List<Entry> entries = new();

        /// <summary>비어 있는 칸을 뺀 (아이템, 가중치) 목록.</summary>
        public List<(ItemData item, float weight)> Candidates =>
            entries.Where(e => e.item != null).Select(e => (e.item, e.weight)).ToList();

        /// <summary>가중치에 따라 count개를 뽑는다. 풀의 아이템이 다 나오기 전에는 같은 아이템이 겹치지 않는다.</summary>
        public List<ItemData> Draw(int count, DungeonRandom rng) => ItemSectionPlanner.Draw(Candidates, count, rng);
    }
}
