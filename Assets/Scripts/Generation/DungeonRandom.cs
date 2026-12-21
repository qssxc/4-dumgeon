using System.Collections.Generic;

namespace DungeonCore
{
    /// <summary>
    /// 생성·스폰 전용 난수. seed로 만든 System.Random을 감싸서, 같은 seed면 항상 같은 결과가 나온다.
    /// 전역 UnityEngine.Random을 건드리지 않으므로 다른 시스템(전투 등)과 난수가 섞이지 않는다.
    /// </summary>
    public sealed class DungeonRandom
    {
        private readonly System.Random rng;

        public DungeonRandom(int seed)
        {
            rng = new System.Random(seed);
        }

        /// <summary>[minInclusive, maxExclusive) 범위의 정수.</summary>
        public int Range(int minInclusive, int maxExclusive) => rng.Next(minInclusive, maxExclusive);

        /// <summary>[0, 1) 범위의 실수. 1은 나오지 않으므로 Value() &lt; 1은 항상 참.</summary>
        public double Value() => rng.NextDouble();

        /// <summary>리스트를 제자리에서 섞는다 (Fisher-Yates).</summary>
        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
