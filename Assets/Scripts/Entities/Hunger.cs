using System;
using UnityEngine;

namespace DungeonCore
{
    public enum HungerState
    {
        Satiated,  // 배부름 - 정상
        Hungry,    // 배고픔 - 경고만 (페널티 없음)
        Starving,  // 굶주림 - 주기적으로 체력 감소
    }

    /// <summary>포만감 수치 설정. PlayerController 인스펙터에서 조절.</summary>
    [Serializable]
    public class HungerSettings
    {
        [Tooltip("최대 포만감. 새 게임은 가득 찬 상태로 시작.")]
        public int maxSatiety = 450;
        [Tooltip("포만감이 이 값 이하가 되면 '배고픔'.")]
        public int hungryThreshold = 150;
        [Tooltip("플레이어 행동 1회마다 줄어드는 포만감.")]
        public int decayPerTurn = 1;
        [Tooltip("굶주림 상태에서 이 턴마다 한 번 피해.")]
        public int starveDamageInterval = 5;
        [Tooltip("굶주림 피해량.")]
        public int starveDamage = 1;
    }

    /// <summary>
    /// 플레이어의 포만감을 관리하는 순수 데이터·로직 클래스 (Progression과 같은 조합 패턴).
    /// 플레이어가 행동할 때마다 Tick()으로 감소하고, 0이 되면 굶주림 피해를 요청한다.
    /// 실제 피해 적용은 OnStarveDamage 구독자(PlayerController)가 DamageEvents 경로로 처리.
    /// </summary>
    public class Hunger
    {
        private readonly HungerSettings settings;
        private int starveCounter;

        public int Satiety { get; private set; }
        public int MaxSatiety => settings.maxSatiety;
        public float Ratio => settings.maxSatiety > 0 ? Mathf.Clamp01((float)Satiety / settings.maxSatiety) : 0f;

        public HungerState State =>
            Satiety <= 0 ? HungerState.Starving :
            Satiety <= settings.hungryThreshold ? HungerState.Hungry :
            HungerState.Satiated;

        /// <summary>상태가 바뀔 때 (이전, 이후).</summary>
        public event Action<HungerState, HungerState> OnStateChanged;

        /// <summary>굶주림으로 피해를 받아야 할 때. 피해량 전달.</summary>
        public event Action<int> OnStarveDamage;

        public Hunger(HungerSettings settings)
        {
            this.settings = settings ?? new HungerSettings();
            Satiety = this.settings.maxSatiety;
        }

        /// <summary>플레이어 행동 1회분 시간 경과.</summary>
        public void Tick()
        {
            var before = State;
            Satiety = Mathf.Max(0, Satiety - settings.decayPerTurn);
            NotifyIfChanged(before);

            if (State != HungerState.Starving)
            {
                starveCounter = 0;
                return;
            }

            starveCounter++;
            if (starveCounter >= Mathf.Max(1, settings.starveDamageInterval))
            {
                starveCounter = 0;
                OnStarveDamage?.Invoke(settings.starveDamage);
            }
        }

        /// <summary>음식 섭취. 최대치를 넘지 않음. 실제 회복량 반환.</summary>
        public int Eat(int amount)
        {
            var before = State;
            int prev = Satiety;
            Satiety = Mathf.Clamp(Satiety + amount, 0, settings.maxSatiety);
            NotifyIfChanged(before);
            return Satiety - prev;
        }

        /// <summary>개발 콘솔용 직접 설정.</summary>
        public void Set(int value)
        {
            var before = State;
            Satiety = Mathf.Clamp(value, 0, settings.maxSatiety);
            NotifyIfChanged(before);
        }

        private void NotifyIfChanged(HungerState before)
        {
            var after = State;
            if (after != before) OnStateChanged?.Invoke(before, after);
        }

        public static string Label(HungerState s) => s switch
        {
            HungerState.Hungry => "배고픔",
            HungerState.Starving => "굶주림",
            _ => "배부름",
        };
    }
}
