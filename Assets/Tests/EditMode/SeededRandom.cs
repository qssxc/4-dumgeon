using System;
using Random = UnityEngine.Random;

namespace DungeonCore.Tests
{
    /// <summary>
    /// using 블록 동안 전역 UnityEngine.Random을 seed로 고정하고, 끝나면 원래 상태로 되돌린다.
    /// (생성기가 RNG를 주입받게 되면 이 도우미는 필요 없어진다.)
    /// </summary>
    internal readonly struct SeededRandom : IDisposable
    {
        private readonly Random.State saved;

        public SeededRandom(int seed)
        {
            saved = Random.state;
            Random.InitState(seed);
        }

        public void Dispose() => Random.state = saved;
    }
}
