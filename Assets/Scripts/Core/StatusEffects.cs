using System;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 액터에 걸리는 상태이상. Combatant가 하나씩 들고 있다.
    ///
    ///   - 둔화(Slow) 스택: 냉기 장판 위에 있으면 턴마다 +1, 밖에 있으면 턴마다 -1.
    ///                      스택당 속도가 줄고, MaxSlowStacks에 도달하면 빙결로 바뀐다(스택 초기화).
    ///   - 빙결(Frozen):    자기 차례가 오면 행동 대신 1턴을 소모 (ConsumeIncapacitatedTurn).
    ///   - 마비(Paralyzed): 빙결과 같은 행동 불가. 마비 가스 장판 위에 있는 동안 계속 갱신된다.
    ///                      (빙결과 달리 불로 풀리지 않는다)
    ///   - 맹독(Venom):     몸에 남는 지속 피해. 자기 행동이 끝날 때마다 피해 (TickVenom).
    ///   - 가스 면역:       정화 포션. 독/마비 가스 장판의 효과를 받지 않는다.
    ///   - 정신감응:        시야와 상관없이 층의 모든 몬스터가 보인다 (FogOfWar).
    ///   - 투명:            몬스터가 플레이어를 감지하지 못한다. 공격/투척하면 풀린다.
    ///   - 부양:            떠 있어서 함정을 밟지 않는다. 내려앉을 때 그 칸의 함정이 발동.
    ///                      (독 "장판"은 TileEffectManager가 관리 - 그 위에 있을 때만 피해)
    ///
    /// 빙결/맹독의 시간 기준은 "그 액터 자신의 행동 1회"이고, 둔화 스택 증감은
    /// 장판 판정과 같이 TileEffectManager의 턴 틱에서 일어난다.
    ///
    /// 실제 피해 적용은 여기서 하지 않는다. 피해는 반드시 PlayerController/MonsterController의
    /// TakeDamage(DamageSource) 경로를 타야 DamageEvents/처치 보상이 일관되게 처리되므로,
    /// 여기서는 "얼마를, 누구 책임으로" 줄지만 계산해서 돌려준다.
    /// </summary>
    public class StatusEffects
    {
        /// <summary>이 스택에 도달하면 빙결된다.</summary>
        public const int MaxSlowStacks = 3;
        /// <summary>둔화 스택 1당 속도 감소 비율.</summary>
        public const float SlowPerStack = 0.25f;

        public int SlowStacks { get; private set; }
        public int FrozenTurns { get; private set; }
        public int ParalyzedTurns { get; private set; }
        public int GasImmuneTurns => gasImmuneTurns;
        public int MindVisionTurns => mindVisionTurns;
        public int InvisibleTurns => invisibleTurns;
        public int LevitatingTurns => levitatingTurns;

        public int VenomTurns { get; private set; }
        public int VenomDamage { get; private set; }
        /// <summary>맹독을 건 행위자 (처치 보상 귀속용). null이면 자연 발생.</summary>
        public ITurnActor VenomInstigator { get; private set; }

        public bool IsSlowed => SlowStacks > 0;
        public bool IsFrozen => FrozenTurns > 0;
        public bool IsParalyzed => ParalyzedTurns > 0;
        /// <summary>빙결이든 마비든 이번 차례에 행동할 수 없는 상태.</summary>
        public bool IsIncapacitated => IsFrozen || IsParalyzed;
        public bool IsGasImmune => GasImmuneTurns > 0;
        public bool HasMindVision => MindVisionTurns > 0;
        public bool IsInvisible => InvisibleTurns > 0;
        public bool IsLevitating => LevitatingTurns > 0;
        public bool IsVenomed => VenomTurns > 0 && VenomDamage > 0;

        /// <summary>속도 배율. 둔화 스택마다 SlowPerStack씩 감소 (1스택 75%, 2스택 50%).</summary>
        public float SpeedMultiplier => Mathf.Max(0f, 1f - SlowStacks * SlowPerStack);

        /// <summary>상태가 바뀔 때마다 발생 (시각 표시/HUD 갱신용).</summary>
        public event Action Changed;

        // ── 둔화 / 빙결 ─────────────────────────────────────────

        /// <summary>
        /// 둔화 1스택 추가. MaxSlowStacks에 도달하면 freezeTurns만큼 빙결되고 스택은 0으로 초기화.
        /// 이미 얼어 있으면 아무 일도 없다. 반환값: 이번에 빙결됐으면 true.
        /// </summary>
        public bool AddSlowStack(int freezeTurns)
        {
            if (IsFrozen) return false;

            SlowStacks++;
            if (SlowStacks >= MaxSlowStacks)
            {
                SlowStacks = 0;
                FrozenTurns = Mathf.Max(1, freezeTurns);
                Changed?.Invoke();
                return true;
            }
            Changed?.Invoke();
            return false;
        }

        /// <summary>둔화 1스택 감소 (냉기 장판 밖에서 턴마다).</summary>
        public void DecaySlowStack()
        {
            if (SlowStacks <= 0) return;
            SlowStacks--;
            Changed?.Invoke();
        }

        /// <summary>즉시 빙결 (개발 콘솔 등). 이미 얼어 있으면 더 긴 쪽으로 갱신.</summary>
        public void ApplyFreeze(int turns)
        {
            if (turns <= 0) return;
            SlowStacks = 0;
            FrozenTurns = Mathf.Max(FrozenTurns, turns);
            Changed?.Invoke();
        }

        /// <summary>빙결/둔화 즉시 해제 (화염에 닿으면 녹는 등).</summary>
        public void Thaw()
        {
            if (FrozenTurns == 0 && SlowStacks == 0) return;
            FrozenTurns = 0;
            SlowStacks = 0;
            Changed?.Invoke();
        }

        // ── 마비 ───────────────────────────────────────────────

        /// <summary>마비 부여. 이미 마비 중이면 더 긴 쪽으로 갱신 (가스 위에 있으면 매 턴 갱신됨).</summary>
        public void ApplyParalysis(int turns)
        {
            if (turns <= 0 || ParalyzedTurns >= turns) return;
            ParalyzedTurns = turns;
            Changed?.Invoke();
        }

        // ── 행동 불가 공통 ──────────────────────────────────────

        /// <summary>
        /// 자기 차례 시작 시 호출. 빙결/마비 상태면 각각 1턴씩 소모하고 true(= 이번 행동 불가)를 반환.
        /// </summary>
        public bool ConsumeIncapacitatedTurn()
        {
            if (!IsIncapacitated) return false;
            if (FrozenTurns > 0) FrozenTurns--;
            if (ParalyzedTurns > 0) ParalyzedTurns--;
            Changed?.Invoke();
            return true;
        }

        // ── 가스 면역 ───────────────────────────────────────────

        /// <summary>가스(독/마비 장판) 면역 부여. 겹치면 더 긴 쪽으로.</summary>
        public void ApplyGasImmunity(int turns) => Extend(ref gasImmuneTurns, turns);

        // ── 시간제 버프 (정신감응 / 투명 / 부양) ───────────────────

        /// <summary>정신감응 부여. 겹치면 더 긴 쪽으로.</summary>
        public void ApplyMindVision(int turns) => Extend(ref mindVisionTurns, turns);

        /// <summary>투명 부여. 겹치면 더 긴 쪽으로.</summary>
        public void ApplyInvisibility(int turns) => Extend(ref invisibleTurns, turns);

        /// <summary>부양 부여. 겹치면 더 긴 쪽으로.</summary>
        public void ApplyLevitation(int turns) => Extend(ref levitatingTurns, turns);

        /// <summary>투명 해제 (공격/투척 시). 투명 상태였으면 true.</summary>
        public bool BreakInvisibility()
        {
            if (invisibleTurns <= 0) return false;
            invisibleTurns = 0;
            Changed?.Invoke();
            return true;
        }

        /// <summary>TickTimers로 끝나는 시간제 효과 종류.</summary>
        public enum TimedEffect { GasImmune, MindVision, Invisible, Levitating }

        /// <summary>시간제 효과가 시간이 다 돼서 끝났을 때 발생 (부양이 끝나 착지 등).</summary>
        public event Action<TimedEffect> Expired;

        /// <summary>자기 행동이 끝날 때 호출 - 시간제 효과(가스 면역, 정신감응, 투명, 부양) 카운트다운.</summary>
        public void TickTimers()
        {
            bool changed = false;
            bool gas = Countdown(ref gasImmuneTurns, ref changed);
            bool mind = Countdown(ref mindVisionTurns, ref changed);
            bool invis = Countdown(ref invisibleTurns, ref changed);
            bool lev = Countdown(ref levitatingTurns, ref changed);
            if (changed) Changed?.Invoke();

            if (gas) Expired?.Invoke(TimedEffect.GasImmune);
            if (mind) Expired?.Invoke(TimedEffect.MindVision);
            if (invis) Expired?.Invoke(TimedEffect.Invisible);
            if (lev) Expired?.Invoke(TimedEffect.Levitating);
        }

        // 시간제 효과 공통 처리 (ref로 넘기려고 필드로 둔다)
        private int gasImmuneTurns, mindVisionTurns, invisibleTurns, levitatingTurns;

        private void Extend(ref int field, int turns)
        {
            if (turns <= 0 || field >= turns) return;
            field = turns;
            Changed?.Invoke();
        }

        /// <summary>1 감소. 이번에 0이 됐으면 true.</summary>
        private static bool Countdown(ref int field, ref bool changed)
        {
            if (field <= 0) return false;
            field--;
            changed = true;
            return field == 0;
        }

        // ── 맹독 ───────────────────────────────────────────────

        /// <summary>
        /// 맹독 부여. 겹치면 지속시간/피해량은 각각 큰 쪽으로 갱신하고, 촉발자는 최근에 건 쪽으로.
        /// (화염 타일의 귀속 규칙과 동일)
        /// </summary>
        public void ApplyVenom(int damagePerTurn, int turns, ITurnActor instigator)
        {
            if (damagePerTurn <= 0 || turns <= 0) return;
            VenomTurns = Mathf.Max(VenomTurns, turns);
            VenomDamage = Mathf.Max(VenomDamage, damagePerTurn);
            VenomInstigator = instigator;
            Changed?.Invoke();
        }

        /// <summary>맹독 해제 (해독 등).</summary>
        public void CureVenom()
        {
            if (VenomTurns == 0 && VenomDamage == 0) return;
            VenomTurns = 0;
            VenomDamage = 0;
            VenomInstigator = null;
            Changed?.Invoke();
        }

        /// <summary>
        /// 자기 행동이 끝날 때 호출. 맹독 상태면 이번에 받을 피해량(>0)과 출처를 돌려주고
        /// 지속시간을 1 줄인다. 호출한 쪽이 TakeDamage(amount, source)로 적용할 것.
        /// </summary>
        public int TickVenom(out DamageSource source)
        {
            source = DamageSource.Venom(VenomInstigator);
            if (!IsVenomed) return 0;

            int amount = VenomDamage;
            VenomTurns--;
            if (VenomTurns <= 0) CureVenom();
            else Changed?.Invoke();
            return amount;
        }

        /// <summary>모든 상태이상 해제.</summary>
        public void ClearAll()
        {
            Thaw();
            CureVenom();
            if (ParalyzedTurns == 0 && gasImmuneTurns == 0 && mindVisionTurns == 0
                && invisibleTurns == 0 && levitatingTurns == 0) return;
            ParalyzedTurns = 0;
            gasImmuneTurns = mindVisionTurns = invisibleTurns = levitatingTurns = 0;
            Changed?.Invoke();
        }

        /// <summary>HUD 표시용 짧은 라벨. 상태이상이 없으면 빈 문자열.</summary>
        public string Label()
        {
            string s = "";
            if (IsFrozen) s += $"빙결({FrozenTurns}) ";
            else if (IsSlowed) s += $"둔화 {SlowStacks}/{MaxSlowStacks} ";
            if (IsParalyzed) s += $"마비({ParalyzedTurns}) ";
            if (IsVenomed) s += $"맹독({VenomTurns}) ";
            if (IsGasImmune) s += $"정화({GasImmuneTurns}) ";
            if (HasMindVision) s += $"정신감응({MindVisionTurns}) ";
            if (IsInvisible) s += $"투명({InvisibleTurns}) ";
            if (IsLevitating) s += $"부양({LevitatingTurns}) ";
            return s.TrimEnd();
        }
    }
}
