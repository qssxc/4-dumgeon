using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>두 방(인덱스)을 잇는 연결. 실제 문 위치는 BuildStage에서 계산한다.</summary>
    internal readonly struct RoomEdge
    {
        public readonly int A, B;
        public RoomEdge(int a, int b) { A = a; B = b; }
    }

    /// <summary>
    /// 생성 단계들이 주고받는 중간 결과. Room 인스턴스를 만들기 전의 순수 데이터라
    /// 단계별로 따로 검사할 수 있다. 방은 인덱스로 가리킨다.
    /// </summary>
    internal class RoomLayout
    {
        /// <summary>방 영역. 인덱스 = 방 번호.</summary>
        public readonly List<RectInt> Bounds = new();

        /// <summary>방 사이 연결 (트리 + LoopStage가 추가한 루프).</summary>
        public readonly List<RoomEdge> Edges = new();

        /// <summary>통로(PassageRoom)로 확정된 방.</summary>
        public readonly HashSet<int> Tunnels = new();

        /// <summary>콘텐츠 방(통로가 아닌 방). 추가된 순서를 유지한다 - 난수 소비 순서가 이 순서에 의존.</summary>
        public readonly List<int> Contents = new();

        public int EntranceIndex;

        public int Count => Bounds.Count;

        public int AddRoom(RectInt bounds)
        {
            Bounds.Add(bounds);
            return Bounds.Count - 1;
        }
    }

    /// <summary>RoleStage가 정한 방 역할. 여기 없는 콘텐츠 방은 일반 방(StandardRoom)이 된다.</summary>
    internal class RoomRoles
    {
        public int Entrance;
        public int Exit;

        /// <summary>방 인덱스 -> 그 방에 배정된 특수방 종류.</summary>
        public readonly Dictionary<int, SpecialRoomType> Special = new();

        /// <summary>LoopStage가 연결을 추가하면 안 되는 방 (AllowLoops=false이거나 잠긴 특수방).</summary>
        public HashSet<int> RoomsWithoutLoops()
        {
            var set = new HashSet<int>();
            foreach (var kv in Special)
                if (!kv.Value.AllowLoops || kv.Value.Locked) set.Add(kv.Key);
            return set;
        }
    }
}
