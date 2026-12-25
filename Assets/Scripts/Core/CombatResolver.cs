using UnityEngine;

namespace DungeonCore
{
    public readonly struct CombatResult
    {
        public readonly bool didHit;
        public readonly int damage;      // 방어 차감 후 최종 피해
        public readonly bool isCrit;     // 치명타였는지 (기습이면 항상 true)
        public readonly bool isSurprise; // 대상이 공격자를 인지하지 못한 상태였는지 (확정 명중)
        public readonly int blocked;     // 방어로 막아낸 양

        public CombatResult(bool didHit, int damage, bool isCrit = false, bool isSurprise = false, int blocked = 0)
        {
            this.didHit = didHit;
            this.damage = damage;
            this.isCrit = isCrit;
            this.isSurprise = isSurprise;
            this.blocked = blocked;
        }
    }

    /// <summary>
    /// 전투 계산만 담당하는 정적 클래스. HP 차감이나 연출은 여기서 하지 않는다.
    /// (호출부인 PlayerController/MonsterController가 결과를 받아서 처리)
    ///
    /// 픽셀던전(Char.hit / Char.attack) 방식:
    ///   1) 명중: Random(정확도) >= Random(회피). 기습이면 회피 0 → 확정 명중.
    ///   2) 피해: 공격력 ±30% 범위에서 가운데가 잘 나오는 롤.
    ///   3) 치명타: critChance 확률(기습이면 확정)로 피해 x critMultiplier.
    ///   4) 방어: 0~방어력 사이 랜덤만큼 차감 (평균은 예전 공식의 방어력/2와 같음). 최소 1.
    /// </summary>
    public static class CombatResolver
    {
        private const float DamageSpread = 0.3f; // 공격력 대비 피해 편차

        /// <param name="surprise">대상이 공격자를 인지하지 못함(잠듦/배회 중) → 확정 명중 + 확정 치명타.</param>
        public static CombatResult Resolve(Combatant attacker, Combatant defender, bool surprise = false)
        {
            if (!surprise && !RollHit(attacker.accuracy, defender.evasion))
                return new CombatResult(false, 0);

            int raw = RollDamage(attacker.attack);

            bool crit = surprise || Random.value < attacker.critChance;
            if (crit)
                raw = Mathf.Max(raw + 1, Mathf.RoundToInt(raw * attacker.critMultiplier));

            return ApplyArmor(raw, defender, crit, surprise);
        }

        /// <summary>
        /// 회피 판정 없이 반드시 맞는 공격 (예고 범위공격처럼 자리를 옮겨서 피하는 것). 치명타도 없다.
        /// </summary>
        public static CombatResult ResolveUnavoidable(Combatant attacker, Combatant defender, float damageMultiplier) =>
            ApplyArmor(Mathf.RoundToInt(RollDamage(attacker.attack) * damageMultiplier), defender);

        private static CombatResult ApplyArmor(int raw, Combatant defender, bool crit = false, bool surprise = false)
        {
            int armorRoll = Random.Range(0, Mathf.Max(0, defender.defense) + 1);
            int damage = Mathf.Max(1, raw - armorRoll);
            return new CombatResult(true, damage, crit, surprise, raw - damage);
        }

        /// <summary>Random(정확도) >= Random(회피). 정확도 a, 회피 e(a≥e)일 때 명중률 = 1 - e/(2a).</summary>
        public static bool RollHit(int accuracy, int evasion)
        {
            if (evasion <= 0) return true;
            if (accuracy <= 0) return false;
            return Random.value * accuracy >= Random.value * evasion;
        }

        /// <summary>
        /// 공격력 기준 [atk-편차, atk+편차] 범위의 피해. 두 번 굴려 평균내서 가운데 값이 잘 나온다
        /// (픽셀던전 NormalIntRange). 최소 1.
        /// </summary>
        public static int RollDamage(int attack)
        {
            int spread = Mathf.Max(1, Mathf.RoundToInt(attack * DamageSpread));
            int min = Mathf.Max(1, attack - spread);
            int max = Mathf.Max(min, attack + spread);
            return (Random.Range(min, max + 1) + Random.Range(min, max + 1)) / 2;
        }
    }
}
