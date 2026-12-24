using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    public enum PassageKind
    {
        Tunnel,    // TunnelRoom: 중심으로 모이는 길
        Perimeter, // PerimeterRoom: 가장자리를 따라 도는 길
        Ring,      // RingTunnelRoom: 가운데 기둥을 도는 고리
    }

    /// <summary>
    /// fromDepth층부터 (다음 항목의 층 전까지) 쓰는 통로 종류별 등장 가중치.
    /// 0이면 안 나온다. 전부 0이거나 영역이 작아 맞는 종류가 없으면 기본 통로가 된다.
    /// </summary>
    [System.Serializable]
    public class PassageWeights
    {
        [Min(1)] public int fromDepth = 1;
        [Min(0f)] public float tunnel = 1f;
        [Min(0f)] public float perimeter;
        [Min(0f)] public float ring;
    }

    /// <summary>통로 종류 목록. 새 종류는 PassageKind·PassageWeights에 더하고 아래 두 함수에 한 줄씩 추가한다.</summary>
    public static class PassageCatalog
    {
        /// <summary>
        /// Shattered Pixel Dungeon의 구역(5층 단위)별 비율. 원작의 다리·산책로·고리 다리는 낭떠러지
        /// 지형이 없는 이 게임에선 바닥 모양이 기본 통로·가장자리·고리와 같으므로 그쪽에 합쳤다.
        /// </summary>
        public static PassageWeights[] CreateDefaultWeights() => new[]
        {
            new PassageWeights { fromDepth = 1,  tunnel = 21, perimeter = 2,  ring = 3 },
            new PassageWeights { fromDepth = 6,  tunnel = 0,  perimeter = 25, ring = 0 },
            new PassageWeights { fromDepth = 11, tunnel = 12, perimeter = 5,  ring = 8 },
            new PassageWeights { fromDepth = 16, tunnel = 0,  perimeter = 21, ring = 4 },
            new PassageWeights { fromDepth = 21, tunnel = 19, perimeter = 2,  ring = 5 },
        };

        /// <summary>depth층에서 bounds에 쓸 수 있는 종류별 가중치. 인덱스 = PassageKind, 안 맞는 종류는 0.</summary>
        public static float[] WeightsFor(IReadOnlyList<PassageWeights> table, int depth, RectInt bounds)
        {
            PassageWeights row = null;
            foreach (var w in table)
                if (w.fromDepth <= depth && (row == null || w.fromDepth >= row.fromDepth)) row = w;
            if (row == null) return new float[3];

            int size = Mathf.Min(bounds.width, bounds.height);
            return new[]
            {
                row.tunnel,
                size >= PerimeterRoom.MinSize ? row.perimeter : 0f,
                size >= RingTunnelRoom.MinSize ? row.ring : 0f,
            };
        }

        public static PassageRoom Create(PassageKind kind, RectInt bounds) => kind switch
        {
            PassageKind.Perimeter => new PerimeterRoom(bounds),
            PassageKind.Ring => new RingTunnelRoom(bounds),
            _ => new TunnelRoom(bounds),
        };
    }
}
