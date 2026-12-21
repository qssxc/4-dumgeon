using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 게임에서 쓰는 특수방 목록. 새 특수방은 여기에 한 줄 추가한다.
    /// 목록 순서 = 배정 순서 = 난수 소비 순서이므로, 기존 항목 사이에 끼워 넣으면 같은 seed의 던전이 바뀐다.
    /// </summary>
    public static class SpecialRoomCatalog
    {
        public static IReadOnlyList<SpecialRoomType> CreateDefault(GenerationSettings settings) => new SpecialRoomType[]
        {
            new TreasureRoomType(settings.treasureRoomChance),
        };
    }

    /// <summary>보물방: 아무 일반 방에나, 층당 최대 1개.</summary>
    public sealed class TreasureRoomType : SpecialRoomType
    {
        public TreasureRoomType(float chance) : base(chance) { }

        public override Room Create(RectInt bounds) => new TreasureRoom(bounds);
    }
}
