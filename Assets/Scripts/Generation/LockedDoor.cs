using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 잠긴 문: 한 칸을 막아 어떤 방(Guards)에 못 들어가게 하는 게임 요소.
    /// 생성 구조를 기록하는 Door와는 별개다 - 지금은 잠긴 방의 문 칸 위에 놓이지만,
    /// Door를 참조하지도, Door가 이것을 알지도 않는다.
    /// 생성 시 그 칸은 DungeonMap에서 막힌 칸(SetBlocked)으로 표시되고, 열면 ClearBlocked로 풀린다.
    /// </summary>
    public readonly struct LockedDoor
    {
        public readonly Vector2Int Position;
        public readonly Room Guards; // 이 문이 막고 있는 방

        public LockedDoor(Vector2Int position, Room guards)
        {
            Position = position;
            Guards = guards;
        }
    }
}
