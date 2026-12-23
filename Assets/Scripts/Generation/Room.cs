using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    public enum RoomCategory
    {
        Standard,
        Entrance,
        Exit,
        Tunnel,
        Special, // 보물방·금고방 등 RoleStage가 SpecialRoomType으로 지정하는 방
    }

    /// <summary>
    /// 방 하나의 추상 표현. 생성기(LayoutStage)가 배정한 영역(bounds) 안에서
    /// 실제로 어떤 모양을 그릴지는 서브클래스가 각자 책임진다.
    /// 이렇게 분리하면 "보물방은 항상 기둥이 있다" 같은 일관성을
    /// 타입 단위로 보장할 수 있다.
    /// </summary>
    public abstract class Room
    {
        public RectInt Bounds { get; }

        /// <summary>디버그 표시·통계용 분류. 새 특수방은 Special로 두면 렌더러를 고치지 않아도 표시된다.</summary>
        public virtual RoomCategory Category => RoomCategory.Standard;

        /// <summary>이 방 안에 몬스터를 스폰해도 되는지.</summary>
        public virtual bool AllowsMonsters => true;

        /// <summary>이 방 안에 함정을 스폰해도 되는지.</summary>
        public virtual bool AllowsTraps => true;

        /// <summary>
        /// true면 이 방만의 아이템이 반드시 놓인다 (개수는 RollItemCount, 위치는 GetContentSpawnPoints).
        /// 대신 층마다 일반 방에 나눠 놓는 아이템(SpawnRules.ItemCount)은 이 방에 오지 않는다.
        /// </summary>
        public virtual bool GuaranteesItem => false;

        /// <summary>GuaranteesItem인 방에 아이템을 몇 개 놓을지. 기본 1개.</summary>
        public virtual int RollItemCount(DungeonRandom rng) => 1;

        protected Room(RectInt bounds)
        {
            Bounds = bounds;
        }

        public Vector2Int Center =>
            new Vector2Int(Bounds.x + Bounds.width / 2, Bounds.y + Bounds.height / 2);

        /// <summary>
        /// 이 방에 붙은 문 위치들을 알려 준다. BuildStage가 Paint 전에 호출한다.
        /// 영역을 꽉 채우지 않는 방은 여기서 받은 문들이 바닥과 이어지도록 그려야 한다.
        /// </summary>
        public virtual void SetConnectedDoors(IEnumerable<Vector2Int> doorPositions) { }

        /// <summary>문은 영역 바로 바깥(벽 틈)에 있으므로, 그 문으로 들어섰을 때 밟는 영역 안쪽 칸을 구한다.</summary>
        protected Vector2Int ClampInside(Vector2Int doorPos) => new Vector2Int(
            Mathf.Clamp(doorPos.x, Bounds.xMin, Bounds.xMax - 1),
            Mathf.Clamp(doorPos.y, Bounds.yMin, Bounds.yMax - 1));

        /// <summary>이 방의 모양을 캔버스에 그린다. 서브클래스마다 다르게 구현.</summary>
        public abstract void Paint(DungeonCanvas canvas);

        /// <summary>아이템을 놓을 후보 위치 (SpawnPlanner가 사용). 기본은 방 가장자리를 뺀 내부 랜덤 지점.</summary>
        public virtual List<Vector2Int> GetContentSpawnPoints(int count, DungeonRandom rng)
        {
            var points = new List<Vector2Int>();
            int attempts = 0;
            while (points.Count < count && attempts < count * 10)
            {
                attempts++;
                var p = new Vector2Int(
                    rng.Range(Bounds.xMin + 1, Bounds.xMax - 1),
                    rng.Range(Bounds.yMin + 1, Bounds.yMax - 1)
                );
                if (!points.Contains(p)) points.Add(p);
            }
            return points;
        }
    }
}
