using UnityEngine;

namespace DungeonCore
{
    /// <summary>특수방 후보가 될 수 있는 일반 방의 정보. SpecialRoomType.Fits가 보고 판단한다.</summary>
    public readonly struct RoomCandidate
    {
        public readonly RectInt Bounds;
        public readonly int DoorCount;            // 루프 연결 전 문 개수 (1이면 막다른 방)
        public readonly int DistanceFromEntrance; // 입구에서 문을 몇 번 지나야 하는지 (-1이면 닿지 않음)

        public RoomCandidate(RectInt bounds, int doorCount, int distanceFromEntrance)
        {
            Bounds = bounds;
            DoorCount = doorCount;
            DistanceFromEntrance = distanceFromEntrance;
        }
    }

    /// <summary>
    /// 특수방 한 종류의 정의: 언제(층·확률), 어디에(Fits), 무엇을(Create) 만들지.
    /// 새 특수방 추가 = Room 서브클래스 + 이 클래스의 서브클래스 + SpecialRoomCatalog에 등록.
    ///
    /// RoleStage는 목록 순서대로 종류마다 한 번씩: 층 조건 확인 → 확률 판정 → Fits를 만족하는
    /// 일반 방(입구·출구·이미 특수방인 방 제외, 잠긴 방이면 막다른 방만) 중 하나를 무작위로 고른다.
    /// 후보가 없으면 이번 층엔 없음.
    /// </summary>
    public abstract class SpecialRoomType
    {
        /// <summary>층마다 이 특수방이 생길 확률 (0~1).</summary>
        public float Chance { get; }

        /// <summary>이 층 이상에서만 등장.</summary>
        public virtual int MinDepth => 1;

        protected SpecialRoomType(float chance)
        {
            Chance = chance;
        }

        /// <summary>
        /// false면 루프 연결을 받지 않아 배치 당시 문 개수가 최종 문 개수가 된다.
        /// 예: 막다른 방(DoorCount == 1)에만 놓이는 금고방은 false로 둬야 문이 하나로 유지된다.
        /// </summary>
        public virtual bool AllowLoops => true;

        /// <summary>
        /// true면 잠긴 방: 막다른 방(DoorCount == 1)에만 놓이고 루프도 받지 않으며(AllowLoops와 무관),
        /// 그 하나뿐인 문 칸에 잠긴 문(LockedDoor)이 생긴다. 막다른 방이므로 잠가도
        /// 다른 방이나 출구로 가는 길은 절대 막히지 않는다.
        /// </summary>
        public virtual bool Locked => false;

        /// <summary>이 방을 특수방으로 쓸 수 있는지 (크기, 문 개수, 거리 등). 기본은 어디든 가능.</summary>
        public virtual bool Fits(RoomCandidate candidate) => true;

        /// <summary>지정된 영역으로 실제 Room을 만든다.</summary>
        public abstract Room Create(RectInt bounds);
    }
}
