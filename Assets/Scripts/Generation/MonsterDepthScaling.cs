using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 층이 깊어질 때 일반 몬스터에 곱하는 배율 한 줄. 같은 몬스터가 6층부터 끝까지 나오므로 에셋을 늘리는 대신
    /// 보스 구간마다 배율로 강하게 한다. 보스는 에셋에 적힌 수치를 그대로 쓴다.
    /// </summary>
    [Serializable]
    public class MonsterDepthScaling
    {
        [Tooltip("이 층부터 다음 줄의 층 전까지 적용.")]
        public int minDepth = 1;
        public float hp = 1f;
        public float attack = 1f;
        [Tooltip("정확도에 더하는 값. 플레이어 회피는 레벨마다 1씩 오르므로, 올리지 않으면 깊은 층일수록 맞히지 못한다.")]
        public int accuracy = 0;

        public int ScaleHP(int value) => Mathf.Max(1, Mathf.RoundToInt(value * hp));
        public int ScaleAttack(int value) => Mathf.RoundToInt(value * attack);
        public int ScaleAccuracy(int value) => value + accuracy;

        /// <summary>
        /// 기본 배율. 5층마다 힘포션 2개와 강화 주문서 3장을 쓴다고 보고, 강화하지 않으면
        /// 층마다 잃는 체력이 자연 회복과 회복포션으로 채우는 양(약 30)과 비슷해지도록 맞춘 값이다.
        /// </summary>
        public static List<MonsterDepthScaling> CreateDefaults() => new()
        {
            new() { minDepth = 6, hp = 1.6f, attack = 1.4f, accuracy = 6 },
            new() { minDepth = 11, hp = 2.4f, attack = 1.8f, accuracy = 10 },
            new() { minDepth = 16, hp = 2.8f, attack = 2.2f, accuracy = 14 },
        };

        /// <summary>depth층에 적용할 줄. 해당하는 줄이 없으면 배율 없음.</summary>
        public static MonsterDepthScaling ForDepth(IEnumerable<MonsterDepthScaling> table, int depth) =>
            table.Where(s => s.minDepth <= depth).OrderBy(s => s.minDepth).LastOrDefault() ?? new MonsterDepthScaling();
    }
}
