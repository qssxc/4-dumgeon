using System.Collections.Generic;
using System.Linq;

namespace DungeonCore
{
    /// <summary>
    /// 6단계: 통로 종류 지정. 난수를 쓰는 마지막 단계라, 종류를 추가하거나 가중치를 바꿔도
    /// 같은 seed의 방 배치·역할·문·방 모양은 그대로다.
    /// </summary>
    internal static class PassageStage
    {
        public static Dictionary<int, PassageKind> Assign(RoomLayout layout, IReadOnlyList<PassageWeights> table,
                                                          int depth, DungeonRandom rng)
        {
            var result = new Dictionary<int, PassageKind>();
            foreach (int i in layout.Tunnels.OrderBy(i => i))
            {
                int pick = LayoutStage.WeightedChoice(PassageCatalog.WeightsFor(table, depth, layout.Bounds[i]), rng);
                result[i] = pick >= 0 ? (PassageKind)pick : PassageKind.Tunnel;
            }
            return result;
        }
    }
}
