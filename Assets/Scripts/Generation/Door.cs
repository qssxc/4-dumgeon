using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 두 방 사이의 문. 문 칸은 두 방 사이 벽 1칸 위에 있다 (어느 방의 Bounds에도 속하지 않음).
    /// 어떤 방끼리 잇는지 알 수 있어야 특수방(잠긴 방, 비밀 통로 등)이 자기 문을 찾을 수 있다.
    /// </summary>
    public readonly struct Door
    {
        public readonly Vector2Int Position;
        public readonly Room A;
        public readonly Room B;

        public Door(Vector2Int position, Room a, Room b)
        {
            Position = position;
            A = a;
            B = b;
        }

        /// <summary>
        /// 통로와 통로가 만나는 자리라 문짝 없이 뚫려 있는지. 긴 복도가 문으로 토막 나지 않도록
        /// 이런 자리는 시야를 가리지 않고 화면에도 문으로 그리지 않는다.
        /// </summary>
        public bool IsOpen => A.Category == RoomCategory.Tunnel && B.Category == RoomCategory.Tunnel;

        public bool Connects(Room room) => room == A || room == B;

        /// <summary>room의 반대편 방. room이 이 문에 붙어 있지 않으면 null.</summary>
        public Room Other(Room room) => room == A ? B : room == B ? A : null;
    }
}
