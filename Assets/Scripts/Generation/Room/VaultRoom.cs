using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 금고방: 잠긴 문 너머의 보상방. 막다른 방에만 놓이고(VaultRoomType.Locked), 열쇠로 열어야 들어갈 수 있다.
    /// 몬스터·함정 없이 아이템 2~3개가 확정으로 놓인다 - 열쇠를 찾아온 보상.
    /// </summary>
    public class VaultRoom : Room
    {
        public VaultRoom(RectInt bounds) : base(bounds) { }

        public override RoomCategory Category => RoomCategory.Special;
        public override bool AllowsMonsters => false;
        public override bool AllowsTraps => false;
        public override bool GuaranteesItem => true;

        public override int RollItemCount(DungeonRandom rng) => rng.Range(2, 4); // 2~3개

        public override void Paint(DungeonCanvas canvas) => canvas.CarveRect(Bounds);
    }
}
