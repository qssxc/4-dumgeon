using System.Collections.Generic;
using System.Linq;

namespace DungeonCore
{
    /// <summary>
    /// 5단계: 일반 방 모양 지정. 입구·출구·특수방·통로는 자기 모양을 스스로 그리므로 제외한다.
    /// 배치·역할·루프가 끝난 뒤 난수를 쓰므로, 모양을 추가하거나 가중치를 바꿔도 같은 seed의 방 배치·역할·문은 그대로다.
    /// </summary>
    internal static class ShapeStage
    {
        public static Dictionary<int, RoomShapeChoice> Assign(RoomLayout layout, RoomRoles roles,
            IReadOnlyList<(RoomShape shape, float weight)> shapes, DungeonRandom rng)
        {
            var result = new Dictionary<int, RoomShapeChoice>();
            foreach (int i in layout.Contents)
            {
                if (i == roles.Entrance || i == roles.Exit || roles.Special.ContainsKey(i)) continue;

                var bounds = layout.Bounds[i];
                var weights = shapes.Select(s => s.shape.Fits(bounds) ? s.weight : 0f).ToArray();
                int pick = LayoutStage.WeightedChoice(weights, rng);
                var shape = pick >= 0 ? shapes[pick].shape : RoomShapeCatalog.Rectangle;
                result[i] = new RoomShapeChoice(shape, rng.Range(0, 4));
            }
            return result;
        }
    }
}
