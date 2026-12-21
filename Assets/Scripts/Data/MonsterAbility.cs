using System.Collections;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 몬스터 특수 능력의 베이스 (픽셀던전식 "몬스터 = 수치 + 규칙 하나").
    /// TalentData와 같은 패턴: 능력 하나 = 에셋 하나 = 클래스 하나, MonsterData.abilities에 끼워 조합한다.
    ///
    /// 에셋은 여러 몬스터가 공유하므로 능력 안에 런타임 상태(쿨다운, 광폭화 여부 등)를 두지 말 것.
    /// 몬스터별 상태는 self.GetAbilityState&lt;T&gt;(this)로 꺼내 쓴다.
    ///
    /// 훅 호출 시점 (MonsterController):
    ///   OnSpawn            Init 끝 (스폰 직후)
    ///   AttackBonus/...    공격·방어력 조회 시마다 합산 (광폭화 등 조건부 스탯)
    ///   OverrideAct        매 행동 시작 시. IEnumerator를 돌려주면 그 행동을 대신 수행 (기 모으기, 소환, 순간이동...)
    ///   OnAttackHit        이 몬스터의 공격(근접/원거리)이 플레이어에게 명중한 뒤 (흡혈, 독, 절도...)
    ///   ModifyIncomingDamage  피해 적용 직전, 능력 순서대로 체인 (저항, 면역, 보호막...)
    ///   OnDamaged          피해 적용 후 살아 있을 때 (분열, 광폭화 진입 연출...)
    ///   OnDeath            HP 0이 된 직후, 오브젝트 파괴 전 (사망 폭발, 드랍...)
    /// </summary>
    public abstract class MonsterAbility : ScriptableObject
    {
        public string abilityName = "능력";
        [TextArea] public string description = "";

        public virtual void OnSpawn(MonsterController self) { }

        public virtual int AttackBonus(MonsterController self) => 0;
        public virtual int DefenseBonus(MonsterController self) => 0;

        /// <summary>
        /// 이번 행동을 가로챌지 결정. null이면 기본 AI가 행동한다.
        /// 가로챈 경우 행동 시간을 바꾸려면 코루틴 안에서 self.SetActionTime(...)을 호출.
        /// </summary>
        public virtual IEnumerator OverrideAct(MonsterController self) => null;

        public virtual void OnAttackHit(MonsterController self, PlayerController target, in CombatResult result, bool ranged) { }

        public virtual int ModifyIncomingDamage(MonsterController self, int amount, DamageSource source) => amount;

        public virtual void OnDamaged(MonsterController self, int amount, DamageSource source) { }

        public virtual void OnDeath(MonsterController self, DamageSource source) { }
    }
}
