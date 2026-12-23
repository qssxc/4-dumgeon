using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 읽은 뒤 인벤토리에서 대상 아이템을 하나 고르는 주문서의 베이스 (abstract).
    /// 선택 화면은 PlayerController.RequestUseItem이 띄우고, 실제 효과는 턴 처리 안에서 ReadOn으로 적용된다.
    /// </summary>
    public abstract class ItemTargetScrollData : ScrollData
    {
        /// <summary>대상 선택 화면에 띄울 안내 문구.</summary>
        public abstract string TargetPrompt { get; }

        /// <summary>candidate를 대상으로 고를 수 있는지 (주문서 자신은 ItemInstance.CanTarget이 제외).</summary>
        public abstract bool CanTarget(ItemInstance candidate);

        /// <summary>대상에 효과 적용. target이 null(선택 취소)이거나 부적합하면 헛되이 소모된다.</summary>
        public void ReadOn(ItemInstance scroll, ItemInstance target)
        {
            if (!scroll.CanTarget(target))
            {
                MessageLog.Post($"{scroll.DisplayName}의 마력이 허공으로 흩어졌다.", MessageLog.Bad);
                return;
            }
            Affect(target);
        }

        protected abstract void Affect(ItemInstance target);

        public sealed override void Consume(PlayerController user, ItemInstance item) => ReadOn(item, null);
    }
}
