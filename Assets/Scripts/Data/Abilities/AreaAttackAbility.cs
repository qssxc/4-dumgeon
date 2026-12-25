using System.Collections;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 예고 범위공격 (보스용). 칠 범위를 바닥에 먼저 표시하고, 정해진 턴이 지나면 그 칸들을 친다.
    /// 범위는 표시한 순간에 고정되므로 그 사이에 벗어나면 맞지 않고, 남아 있으면 회피 판정 없이 반드시 맞는다.
    ///
    /// 준비하는 동안 몬스터는 제자리에 멈춰 있고, 죽으면 공격도 취소된다. 얼거나 마비되면 풀릴 때까지 미뤄진다.
    /// 한 몬스터에 여러 개를 넣어도 한 번에 하나씩만 준비한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Monster Ability/Area Attack", fileName = "NewAreaAttack")]
    public class AreaAttackAbility : MonsterAbility
    {
        [Header("범위")]
        public AttackAreaShape shape = AttackAreaShape.AroundSelf;
        [Min(1), Tooltip("원이면 반지름(1 = 둘레 8칸), 직선이면 길이.")]
        public int size = 1;
        [Min(1), Tooltip("플레이어가 이 거리(체비셰프) 안에 있을 때만 사용. 범위에 플레이어가 들어오지 않으면 거리와 상관없이 쓰지 않는다.")]
        public int castRange = 5;

        [Header("타이밍 (턴)")]
        [Min(1), Tooltip("표시한 뒤 공격까지 플레이어가 움직일 수 있는 횟수. 1 = 바로 다음 턴에 공격.")]
        public int warningTurns = 1;
        [Min(0), Tooltip("공격한 뒤 다시 쓸 수 있을 때까지의 턴 수.")]
        public int cooldown = 4;
        [Range(0f, 1f), Tooltip("쓸 수 있는 행동마다 실제로 쓸 확률. 낮을수록 언제 쓸지 예측하기 어렵다.")]
        public float chance = 0.5f;

        [Header("피해")]
        [Min(0f), Tooltip("공격력에 곱하는 배율. 방어력은 일반 공격과 똑같이 적용된다.")]
        public float damageMultiplier = 1.5f;

        /// <summary>몬스터마다 따로 갖는 진행 상태.</summary>
        private class Progress
        {
            public AttackWarning warning; // 준비 중인 공격 (없으면 null)
            public int readyTurn;         // 이 턴부터 다시 쓸 수 있다
        }

        public override IEnumerator OverrideAct(MonsterController self)
        {
            var progress = self.GetAbilityState<Progress>(this);
            if (progress.warning != null)
                return TurnManager.Instance.TurnCount >= progress.warning.StrikeTurn ? Strike(self, progress) : Hold();

            if (!CanStart(self, progress)) return null;
            var area = AttackArea.Tiles(self.Map, shape, self.GridPosition, self.Player.GridPosition, size);
            if (!area.Contains(self.Player.GridPosition) || Random.value >= chance) return null;

            // 이번 턴의 플레이어 행동은 이미 정해졌으니, 표시를 보고 고른 행동은 다음 턴부터 센다
            progress.warning = AttackWarning.Create(self, area, TurnManager.Instance.CurrentTurn + warningTurns);
            self.FacePlayer();
            MessageLog.Post($"{Josa.IGa(self.Combatant.displayName)} {Josa.EulReul(abilityName)} 준비한다!", MessageLog.Bad);
            return Hold();
        }

        private bool CanStart(MonsterController self, Progress progress)
        {
            if (self.State != MonsterState.Hunting || !self.SeesPlayer) return false;
            if (TurnManager.Instance.TurnCount < progress.readyTurn) return false;
            if (GridUtils.ChebyshevDistance(self.GridPosition, self.Player.GridPosition) > castRange) return false;

            foreach (var other in self.Data.abilities)
                if (other is AreaAttackAbility area && self.GetAbilityState<Progress>(area).warning != null)
                    return false; // 다른 범위공격을 준비하는 중
            return true;
        }

        /// <summary>제자리에서 힘을 모으며 행동 하나를 보낸다.</summary>
        private static IEnumerator Hold() { yield break; }

        private IEnumerator Strike(MonsterController self, Progress progress)
        {
            var warning = progress.warning;
            progress.warning = null;
            progress.readyTurn = TurnManager.Instance.TurnCount + cooldown;

            yield return self.StartCoroutine(self.PlayAttackAnimation());

            var player = self.Player;
            if (warning.Covers(player.GridPosition))
            {
                var hit = CombatResolver.ResolveUnavoidable(self.Combatant, player.Combatant, damageMultiplier);
                player.TakeDamage(hit.damage, new DamageSource(self, DamageKind.Ability, hit)); // 메시지는 CombatLog가 띄운다
            }
            else
            {
                CombatLog.PostAreaDodged(self, abilityName);
            }

            yield return self.StartCoroutine(warning.PlayStrike());
        }
    }
}
