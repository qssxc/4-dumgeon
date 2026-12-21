namespace DungeonCore
{
    /// <summary>
    /// 생성기 전용 난수. seed로 만든 System.Random을 감싸서, 같은 seed면 항상 같은 던전이 나온다.
    /// 전역 UnityEngine.Random을 건드리지 않으므로 다른 시스템(전투, 스폰 등)과 난수가 섞이지 않는다.
    /// </summary>
    internal sealed class DungeonRandom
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
    }
}
