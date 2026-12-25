using System;

namespace DungeonCore
{
    /// <summary>피해의 종류. 메시지/저항/특성 판정 등에서 구분용.</summary>
    public enum DamageKind
    {
        Other,   // 출처 불명/개발 콘솔 등
        Melee,
        Ranged,
        Fire,
        Trap,
        Poison,
        Hunger,  // 굶주림 (촉발자 없음)
        Ability, // 몬스터 특수 능력 (사망 폭발 등)
        Venom,   // 맹독 (몸에 남는 지속 피해)
    }

    /// <summary>
    /// 피해의 출처. Instigator는 "이 피해를 촉발한 행위자"다.
    /// 직접 때린 경우뿐 아니라, 플레이어가 던진 화염 포션의 불, 플레이어가 밟은 함정,
    /// (나중에) 플레이어가 건 독처럼 간접 피해도 촉발한 행위자를 그대로 넘겨받는다.
    /// 그래야 처치 보상(경험치, 처치 특성)이 피해 경로와 상관없이 일관되게 지급된다.
    /// </summary>
    public readonly struct DamageSource
    {
        /// <summary>피해를 촉발한 행위자. null이면 자연 발생(누구의 책임도 아님).</summary>
        public readonly ITurnActor Instigator;
        public readonly DamageKind Kind;
        /// <summary>치명타였는지 (기습이면 항상 true). 직접 공격이 아니면 false.</summary>
        public readonly bool IsCrit;
        /// <summary>대상이 공격자를 인지하지 못한 채 맞았는지.</summary>
        public readonly bool IsSurprise;

        public DamageSource(ITurnActor instigator, DamageKind kind, CombatResult hit = default)
        {
            Instigator = instigator;
            Kind = kind;
            IsCrit = hit.isCrit;
            IsSurprise = hit.isSurprise;
        }

        public bool IsFromPlayer => Instigator is PlayerController;

        public static DamageSource Melee(ITurnActor by, CombatResult hit = default) => new(by, DamageKind.Melee, hit);
        public static DamageSource Ranged(ITurnActor by, CombatResult hit = default) => new(by, DamageKind.Ranged, hit);
        public static DamageSource Fire(ITurnActor by) => new(by, DamageKind.Fire);
        public static DamageSource Trap(ITurnActor by) => new(by, DamageKind.Trap);
        public static DamageSource Poison(ITurnActor by) => new(by, DamageKind.Poison);
        public static DamageSource Venom(ITurnActor by) => new(by, DamageKind.Venom);
        public static DamageSource Unknown => new(null, DamageKind.Other);
    }

    /// <summary>한 번의 피해 결과.</summary>
    public readonly struct DamageEvent
    {
        public readonly ITurnActor Victim;
        public readonly int Amount;
        public readonly DamageSource Source;
        public readonly bool Killed;

        public DamageEvent(ITurnActor victim, int amount, DamageSource source, bool killed)
        {
            Victim = victim;
            Amount = amount;
            Source = source;
            Killed = killed;
        }
    }

    /// <summary>
    /// 모든 액터 피해의 중앙 통지 허브. 피해를 입는 쪽(PlayerController/MonsterController의
    /// TakeDamage)이 발행하고, 보상/로그/업적 등은 여기를 구독한다.
    /// 정적 이벤트라 씬 재시작에도 남으므로, 구독자는 OnDestroy 등에서 반드시 해제할 것.
    /// </summary>
    public static class DamageEvents
    {
        /// <summary>피해가 적용될 때마다(사망 포함) 발생.</summary>
        public static event Action<DamageEvent> Damaged;

        /// <summary>피해로 대상이 사망했을 때 발생 (Damaged 다음에 한 번).</summary>
        public static event Action<DamageEvent> Killed;

        public static void Raise(in DamageEvent e)
        {
            Damaged?.Invoke(e);
            if (e.Killed) Killed?.Invoke(e);
        }
    }
}
