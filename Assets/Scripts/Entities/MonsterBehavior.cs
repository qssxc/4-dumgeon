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
        Ranged,      // 원거리: 사거리 안 + 시야 트이면 투사체 공격, 바로 옆에 붙으면 Flee처럼 물러남(카이팅)
        Flee,        // 도망: 플레이어를 감지하면 멀어지는 쪽으로 이동, 궁지에 몰려 인접하면 반격
    }
}
