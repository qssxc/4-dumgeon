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
            new VaultRoomType(settings.vaultRoomChance),
        };
    }

    /// <summary>보물방: 아무 일반 방에나, 층당 최대 1개.</summary>
    public sealed class TreasureRoomType : SpecialRoomType
    {
        public TreasureRoomType(float chance) : base(chance) { }

        public override Room Create(RectInt bounds) => new TreasureRoom(bounds);
    }

    /// <summary>
    /// 금고방: 2층부터, 막다른 방에, 잠긴 문 너머로 (열쇠는 SpawnPlanner가 바깥에 놓는다).
    /// 1층에서는 확률 판정 전에 빠지므로 난수를 쓰지 않아 1층 던전은 금고방 추가 전과 같다.
    /// </summary>
    public sealed class VaultRoomType : SpecialRoomType
    {
        public VaultRoomType(float chance) : base(chance) { }

        public override int MinDepth => 2;
        public override bool Locked => true;

        /// <summary>
        /// 안쪽(가장자리 제외)이 3x3 이상인 방만 - 자리가 모자라 작게 놓인 방(예: 3x3)은
        /// 안쪽 칸이 1개뿐이라 아이템 2~3개가 들어가지 않는다.
        /// </summary>
        public override bool Fits(RoomCandidate c) => c.Bounds.width >= MinSize && c.Bounds.height >= MinSize;

        public const int MinSize = 5;

        public override Room Create(RectInt bounds) => new VaultRoom(bounds);
    }
}
