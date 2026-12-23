using System;

namespace DungeonCore
{
    /// <summary>
    /// 플레이어의 소지 골드를 관리하는 순수 데이터·로직 클래스 (Hunger/Progression과 같은 조합 패턴).
    /// 런 전체에 걸쳐 유지되며, 인벤토리 슬롯을 차지하지 않는다.
    /// </summary>
    public class Wallet
    {
        public int Gold { get; private set; }

        /// <summary>이번 런에서 주운 골드 총합 (지출과 무관). 게임오버 화면 등 기록용.</summary>
        public int TotalEarned { get; private set; }

        /// <summary>골드가 바뀔 때 (변화량, 변화 후 잔액).</summary>
        public event Action<int, int> OnChanged;

        public Wallet(int startingGold = 0)
        {
            Gold = Math.Max(0, startingGold);
        }

        public void Add(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            TotalEarned += amount;
            OnChanged?.Invoke(amount, Gold);
        }

        /// <summary>잔액이 충분하면 차감하고 true. 부족하면 아무것도 안 하고 false.</summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || amount > Gold) return false;
            if (amount == 0) return true;
            Gold -= amount;
            OnChanged?.Invoke(-amount, Gold);
            return true;
        }

        /// <summary>개발 콘솔용 직접 설정 (획득 기록에는 반영하지 않음).</summary>
        public void Set(int value)
        {
            int prev = Gold;
            Gold = Math.Max(0, value);
            if (Gold != prev) OnChanged?.Invoke(Gold - prev, Gold);
        }
    }
}
