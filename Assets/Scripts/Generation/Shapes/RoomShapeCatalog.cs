using System.Collections.Generic;

namespace DungeonCore
{
    /// <summary>
    /// 일반 방 모양별 등장 가중치. 클수록 자주 나오고 0이면 안 나온다.
    /// 전부 0이거나 방이 작아 맞는 모양이 없으면 사각형이 된다.
    /// </summary>
    [System.Serializable]
    public class RoomShapeWeights
    {
        [UnityEngine.Min(0f)] public float rectangle = 3f;
        [UnityEngine.Min(0f)] public float circle = 1f;
        [UnityEngine.Min(0f)] public float lShape = 1f; // ㄱ자형
        [UnityEngine.Min(0f)] public float tShape = 1f; // ㅜ자형
        [UnityEngine.Min(0f)] public float cross = 1f;  // 십자형
        [UnityEngine.Min(0f)] public float uShape = 1f; // ㄷ자형
        [UnityEngine.Min(0f)] public float ring = 1f;   // ㅁ자형
    }

    /// <summary>
    /// 일반 방에 쓰는 모양 목록. 새 모양은 RoomShapeWeights에 가중치를 더하고 여기에 한 줄 추가한다.
    /// 순서를 바꾸면 같은 seed에서 뽑히는 모양이 달라진다.
    /// </summary>
    public static class RoomShapeCatalog
    {
        public static readonly RoomShape Rectangle = new RectangleShape();

        public static IReadOnlyList<(RoomShape shape, float weight)> Create(RoomShapeWeights weights) =>
            new (RoomShape, float)[]
            {
                (Rectangle, weights.rectangle),
                (new CircleShape(), weights.circle),
                (new LShape(), weights.lShape),
                (new TShape(), weights.tShape),
                (new CrossShape(), weights.cross),
                (new UShape(), weights.uShape),
                (new RingShape(), weights.ring),
            };
    }
}
