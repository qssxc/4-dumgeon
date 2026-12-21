using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 1단계: 방 배치. 원작 Pixel Dungeon의 Builder.placeRoom()을 참고한 자유배치.
    /// 이전 방의 벽 위 무작위 지점(anchor)을 새 방도 포함하도록 붙여나가므로
    /// 문 자리가 항상 보장되면서도 방끼리 격자에 맞춰 정렬되지 않는다.
    ///
    /// 통로(TunnelRoom)는 "콘텐츠 방 - 통로 체인 - 콘텐츠 방"이 확정될 때만 통로로 확정하고,
    /// 체인이 막히면 만들어진 칸을 버리지 않고 콘텐츠 방으로 편입한다 (막다른 통로 방지).
    /// </summary>
    internal static class LayoutStage
    {
        private const int MaxIterations = 5000;
        private const int AttemptsPerDirection = 6;

        public static RoomLayout Build(GenerationSettings settings)
        {
            var layout = new RoomLayout();

            // 입구를 원점에 배치
            int entranceSize = Random.Range(settings.contentMinSize, settings.contentMaxSize + 1);
            layout.EntranceIndex = layout.AddRoom(new RectInt(0, 0, entranceSize, entranceSize));
            layout.Contents.Add(layout.EntranceIndex);

            int contentRemaining = settings.roomCount - 1;
            var pathWeights = (float[])settings.pathTunnelChances.Clone();
            int safety = 0;

            // 콘텐츠 방 배치 -> (필요시) 통로 체인 -> 체인 끝에 콘텐츠 방 확정 부착
            while (contentRemaining > 0 && safety < MaxIterations)
            {
                safety++;

                int sourceIndex = layout.Contents[Random.Range(0, layout.Contents.Count)];
                if (!TryPlaceRoom(layout, sourceIndex, settings.contentMinSize, settings.contentMaxSize, out int targetIndex))
                    continue;

                layout.Contents.Add(targetIndex);
                contentRemaining--;

                if (contentRemaining <= 0) break;

                int tunnelRun = WeightedChoice(pathWeights);
                if (tunnelRun < 0)
                {
                    pathWeights = (float[])settings.pathTunnelChances.Clone();
                    tunnelRun = WeightedChoice(pathWeights);
                }
                pathWeights[tunnelRun]--;

                if (tunnelRun <= 0) continue;

                var chain = new System.Collections.Generic.List<int>();
                int cursor = targetIndex;
                bool chainOk = true;
                for (int j = 0; j < tunnelRun; j++)
                {
                    if (!TryPlaceRoom(layout, cursor, settings.tunnelMinSize, settings.tunnelMaxSize, out int chainIdx))
                    {
                        chainOk = false;
                        break;
                    }
                    chain.Add(chainIdx);
                    cursor = chainIdx;
                }

                if (chainOk && TryPlaceRoom(layout, cursor, settings.contentMinSize, settings.contentMaxSize, out int finalIdx))
                {
                    foreach (var c in chain) layout.Tunnels.Add(c);
                    layout.Contents.Add(finalIdx);
                    contentRemaining--;
                }
                else
                {
                    foreach (var c in chain) layout.Contents.Add(c); // 실패분은 버리지 않고 콘텐츠로 편입
                }
            }

            return layout;
        }

        /// <summary>
        /// sourceIndex 방의 한쪽 벽에서 무작위 지점을 골라, 그 지점을 공유하도록 새 방을 배치한다.
        /// 4방향 x 여러 크기 시도 중 겹치지 않는 조합을 찾으면 성공하고 연결(edge)도 추가한다.
        /// </summary>
        internal static bool TryPlaceRoom(RoomLayout layout, int sourceIndex, int minSize, int maxSize, out int newIndex)
        {
            newIndex = -1;
            var prevBounds = layout.Bounds[sourceIndex];

            foreach (var dir in GridUtils.Directions4.OrderBy(_ => Random.value))
            {
                for (int attempt = 0; attempt < AttemptsPerDirection; attempt++)
                {
                    int w = Random.Range(minSize, maxSize + 1);
                    int h = Random.Range(minSize, maxSize + 1);
                    var candidate = ComputeCandidateBounds(prevBounds, dir, w, h);

                    if (CollidesWithAny(candidate, layout)) continue;

                    newIndex = layout.AddRoom(candidate);
                    layout.Edges.Add(new RoomEdge(sourceIndex, newIndex));
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// prev의 dir쪽 벽 위에서 anchor(무작위 지점)를 고르고, 그 지점이 새 방의
        /// 범위 안에도 들어가도록 새 방의 위치를 정한다. 두 방 사이엔 벽 1칸이 남고,
        /// 벽과 수직 방향으로 최소 1칸이 겹치므로 문이 생길 자리가 항상 있다.
        /// </summary>
        internal static RectInt ComputeCandidateBounds(RectInt prev, Vector2Int dir, int w, int h)
        {
            if (dir.x != 0)
            {
                int anchor = Random.Range(prev.yMin, prev.yMax);
                int offset = Random.Range(0, h);
                int yMin = anchor - offset;
                int xMin = dir.x > 0 ? prev.xMax + 1 : prev.xMin - w - 1;
                return new RectInt(xMin, yMin, w, h);
            }
            else
            {
                int anchor = Random.Range(prev.xMin, prev.xMax);
                int offset = Random.Range(0, w);
                int xMin = anchor - offset;
                int yMin = dir.y > 0 ? prev.yMax + 1 : prev.yMin - h - 1;
                return new RectInt(xMin, yMin, w, h);
            }
        }

        /// <summary>1칸 여유를 두고 검사해서 방끼리 우연히 딱 붙어버리는 걸 방지.</summary>
        internal static bool CollidesWithAny(RectInt candidate, RoomLayout layout)
        {
            var inflated = new RectInt(candidate.x - 1, candidate.y - 1, candidate.width + 2, candidate.height + 2);
            foreach (var b in layout.Bounds)
                if (inflated.Overlaps(b))
                    return true;
            return false;
        }

        /// <summary>원작의 Random.chances()에 대응. 모든 가중치가 0 이하면 -1 반환.</summary>
        internal static int WeightedChoice(float[] weights)
        {
            float total = 0f;
            foreach (var w in weights) total += Mathf.Max(0f, w);
            if (total <= 0f) return -1;

            float roll = Random.value * total;
            float cumulative = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                cumulative += Mathf.Max(0f, weights[i]);
                if (roll <= cumulative) return i;
            }
            return weights.Length - 1;
        }
    }
}
