namespace DungeonCore
{
    /// <summary>
    /// 몬스터의 기본 행동 패턴. MonsterData.behavior로 지정하며,
    /// MonsterController.DecideAndAct()에서 분기한다.
    /// 새 패턴(소환사 등)을 추가할 때 여기에 값만 늘리면 된다.
    /// 에셋에는 정수로 저장되므로 새 값은 항상 맨 뒤에 추가할 것.
    /// </summary>
    public enum MonsterBehavior
    {
        MeleeChaser, // 근접: 다가가서 인접하면 때림 (기존 기본 동작)
        Ranged,      // 원거리: 사거리 안 + 시야 트이면 투사체 공격(붙어도 도망치지 않음), 아니면 접근
        Flee,        // 도망: 플레이어를 감지하면 멀어지는 쪽으로 이동, 궁지에 몰려 인접하면 반격
    }

    /// <summary>
    /// 몬스터의 인지 상태 (픽셀던전 Mob AI 상태 방식).
    /// 감지는 "시야 거리 안 + 벽에 안 막힘"일 때만 확률로 일어난다.
    /// </summary>
    public enum MonsterState
    {
        Sleeping,  // 제자리. 시야 안이면 매 행동 1/(거리+은신) 확률로 깨어남
        Wandering, // 목적지를 정해 돌아다님. 시야 안이면 1/(거리/2+은신) 확률로 발견
        Hunting,   // 추적/공격. 플레이어를 놓치면 마지막 목격 위치까지 가 본 뒤 Wandering
        Fleeing,   // 정해진 턴 동안 플레이어에게서 멀어짐. 막다른 곳이면 맞서 싸움 → Hunting (능력이 StartFleeing으로 진입)
    }
}
