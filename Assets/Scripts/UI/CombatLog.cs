using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 전투 결과를 메시지 로그에 적는다. 피해는 종류와 상관없이 DamageEvents를 구독해 여기 한 곳에서 적으므로,
    /// 피해를 주는 쪽은 메시지를 따로 띄우지 않는다 (실제로 들어간 피해만, 처치 메시지보다 먼저 나온다).
    /// 피해가 없어 이벤트도 없는 빗나감은 공격한 쪽이 PostPlayerMiss/PostMonsterMiss/PostAreaDodged로 알린다.
    /// </summary>
    public class CombatLog : MonoBehaviour
    {
        private void OnEnable() => DamageEvents.Damaged += HandleDamaged;
        private void OnDisable() => DamageEvents.Damaged -= HandleDamaged; // 정적 이벤트라 씬 재시작 시 남지 않도록 해제

        private static void HandleDamaged(DamageEvent e)
        {
            if (e.Victim is PlayerController)
                MessageLog.Post(HurtMessage(e), MessageLog.Bad);
            // 몬스터가 불·가스로 입는 피해는 매 턴 여러 마리에게 생겨 로그를 덮으므로 적지 않는다 (처치는 따로 알림)
            else if (e.Victim is MonsterController monster && e.Source.IsFromPlayer && e.Source.Kind == DamageKind.Melee)
                PostPlayerHit(monster.Combatant.displayName, e);
        }

        private static void PostPlayerHit(string target, in DamageEvent e)
        {
            string hit = $"{target}에게 {e.Amount} 피해";
            if (e.Source.IsSurprise) MessageLog.Post($"기습! {hit}", MessageLog.Highlight);
            else if (e.Source.IsCrit) MessageLog.Post($"치명타! {hit}", MessageLog.Highlight);
            else MessageLog.Post(hit);
        }

        private static string HurtMessage(in DamageEvent e)
        {
            if (e.Source.Instigator is MonsterController attacker
                && e.Source.Kind is (DamageKind.Melee or DamageKind.Ranged or DamageKind.Ability))
                return $"{attacker.Combatant.displayName}의 {(e.Source.IsCrit ? "치명타" : "공격")}! {e.Amount} 피해";

            return e.Source.Kind switch
            {
                DamageKind.Fire => $"불길에 데었다! {e.Amount} 피해",
                DamageKind.Poison => $"독기를 들이마셨다! {e.Amount} 피해",
                DamageKind.Venom => $"맹독이 퍼진다! {e.Amount} 피해",
                DamageKind.Trap => $"함정에 당했다! {e.Amount} 피해",
                DamageKind.Hunger => $"굶주림에 몸이 상한다! {e.Amount} 피해",
                _ => $"{e.Amount} 피해를 입었다.",
            };
        }

        /// <summary>플레이어가 target을 공격했지만 빗나감.</summary>
        public static void PostPlayerMiss(MonsterController target) =>
            MessageLog.Post($"{Josa.IGa(target.Combatant.displayName)} 공격을 피했다.");

        /// <summary>attacker가 플레이어를 공격했지만 빗나감.</summary>
        public static void PostMonsterMiss(MonsterController attacker) =>
            MessageLog.Post($"{attacker.Combatant.displayName}의 공격이 빗나갔다.");

        /// <summary>플레이어가 attacker의 예고 범위공격에서 벗어남.</summary>
        public static void PostAreaDodged(MonsterController attacker, string attackName) =>
            MessageLog.Post($"{attacker.Combatant.displayName}의 {Josa.EulReul(attackName)} 피했다.");
    }
}
