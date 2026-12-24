using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 인벤토리에 실제로 들어가는 아이템 한 덩어리(스택 포함).
    /// 감정 여부는 이 인스턴스가 아니라 IdentifyManager가 ItemData 단위로 관리한다 -
    /// "포션 A 하나"가 아니라 "포션이라는 종류 전체"가 감정되는 것이므로.
    /// </summary>
    public class ItemInstance
    {
        public readonly ItemData data;
        public int quantity;

        // 개별 상태 - 같은 종류라도 인스턴스마다 다를 수 있음 (강화 수치, 저주 여부)
        public int enhanceLevel;   // +N 강화 수치 (음수면 약화)
        public bool isCursed;      // 저주받으면 착용 시 해제 불가
        public bool curseKnown;    // 저주 여부를 플레이어가 아는지 (착용하거나 감정하면 드러남)

        public ItemInstance(ItemData data, int quantity = 1)
        {
            this.data = data;
            this.quantity = quantity;
        }

        // data를 서브클래스로 캐스팅하는 편의 프로퍼티 (해당 타입이 아니면 null)
        public EquipmentData AsEquipment => data as EquipmentData;
        public ConsumableData AsConsumable => data as ConsumableData;

        /// <summary>
        /// 아이템을 스폰할 때 사용하는 팩토리. 장비면 ItemData 설정에 따라
        /// 강화 수치와 저주 여부를 랜덤으로 굴린다. 소비 아이템은 그냥 기본 인스턴스.
        /// </summary>
        public static ItemInstance Create(ItemData data, int quantity = 1)
        {
            var instance = new ItemInstance(data, quantity);

            if (data is EquipmentData eq)
            {
                if (eq.maxEnhance != 0 || eq.minEnhance != 0)
                    instance.enhanceLevel = UnityEngine.Random.Range(eq.minEnhance, eq.maxEnhance + 1);

                instance.isCursed = UnityEngine.Random.value < eq.curseChance;
            }

            return instance;
        }

        public bool IsIdentified => data.identifiedByDefault || IdentifyManager.Instance.IsIdentified(data);

        /// <summary>이번 판 이 아이템에 배정된 겉모습 (미감정 표시용). 감정 불필요/미배정이면 null.</summary>
        public AppearanceData Appearance => IdentifyManager.Instance.GetAppearance(data);

        /// <summary>플레이어에게 실제로 보여줄 이름. 미감정이면 겉모습 이름, 감정됐으면 정체 이름 + 강화 수치.</summary>
        public string DisplayName
        {
            get
            {
                if (!IsIdentified)
                {
                    var ap = Appearance;
                    return ap != null ? ap.unidentifiedName : $"이름 모를 {data.itemType}";
                }

                string prefix = enhanceLevel > 0 ? $"+{enhanceLevel} " : enhanceLevel < 0 ? $"{enhanceLevel} " : "";
                string curseMark = (curseKnown && isCursed) ? " (저주)" : "";
                return $"{prefix}{data.itemName}{curseMark}";
            }
        }

        /// <summary>
        /// 화면에 보여줄 아이콘. 겉모습(Appearance)이 배정된 아이템(포션/스크롤 등)은
        /// 감정 여부와 상관없이 그 겉모습 이미지를 유지한다 (원작처럼 '빨간 물약' 모습은 그대로,
        /// 이름만 정체가 드러남). 겉모습이 없는 아이템(장비 등)은 정체 아이콘을 쓴다.
        /// </summary>
        public Sprite DisplayIcon
        {
            get
            {
                var ap = Appearance;
                if (ap != null && ap.icon != null)
                    return ap.icon;
                return data.icon;
            }
        }

        /// <summary>아이콘이 없을 때 쓸 대표 색. 겉모습이 배정됐으면 감정 후에도 그 색을 유지.</summary>
        public Color DisplayColor
        {
            get
            {
                var ap = Appearance;
                if (ap != null)
                    return ap.color;
                return Color.white;
            }
        }

        // 강화 수치가 반영된 실제 장비 보너스. 장비가 아니면 0.
        // 강화는 원래 가진 능력치에만 1당 +1 (힘반지는 공격만, 수호반지는 방어만). 반지는 공격과 방어가 모두
        // 합산되므로, 없는 능력치까지 올리면 강화 한 번에 무기나 방어구의 두 배를 얻게 된다.
        public int EffectiveAttackBonus => WithEnhance(AsEquipment?.attackBonus ?? 0);
        public int EffectiveDefenseBonus => WithEnhance(AsEquipment?.defenseBonus ?? 0);

        private int WithEnhance(int bonus) => bonus != 0 ? bonus + enhanceLevel : 0;

        /// <summary>이 아이템을 감정 상태로 확정 (사용, 감정 스크롤 등에서 호출).</summary>
        public void Identify()
        {
            IdentifyManager.Instance.MarkIdentified(data);
        }

        // ---------------- 대상 아이템 선택 (주문서) ----------------

        /// <summary>읽은 뒤 인벤토리에서 대상 아이템을 하나 골라야 하는 소비 아이템인지 (감정/강화 주문서 등).</summary>
        public bool NeedsItemTarget => data is ItemTargetScrollData;

        /// <summary>대상 선택 화면에 띄울 안내 문구.</summary>
        public string TargetPrompt => (data as ItemTargetScrollData)?.TargetPrompt ?? "대상을 고르세요";

        /// <summary>candidate를 이 아이템(주문서)의 대상으로 고를 수 있는지. 자기 자신은 제외.</summary>
        public bool CanTarget(ItemInstance candidate) =>
            candidate != null && candidate != this && data is ItemTargetScrollData scroll && scroll.CanTarget(candidate);

        /// <summary>
        /// 아이템 사용의 진입점. 무기/방어구는 장착(소모되지 않음),
        /// 그 외(포션/스크롤 등)는 효과를 적용하고 하나 줄어든다.
        /// target은 주문서처럼 대상 아이템이 필요한 경우에만 쓰며, null이면
        /// "대상 선택을 취소함"으로 보고 효과 없이 소모된다 (원작식).
        /// 반드시 턴 처리(PlayerController.TakeTurn) 안에서 호출할 것.
        /// </summary>
        public bool Use(PlayerController user, ItemInstance target = null)
        {
            Identify(); // 원작처럼 사용하는 순간 그 종류 전체가 감정됨

            bool isEquipment = data.IsEquipment;
            if (isEquipment)
            {
                // 이미 착용 중인 걸 다시 누르면 해제 시도
                if (user.Equipment.IsEquipped(this))
                {
                    var removed = user.Equipment.UnequipItem(this);
                    if (removed == null)
                        MessageLog.Post($"{DisplayName}은(는) 저주받아 벗을 수 없다!", MessageLog.Bad);
                    else
                        Debug.Log($"{DisplayName} 해제");
                    return true;
                }

                // 교체할 슬롯이 저주 장비로 막혀있으면 착용 불가
                var blocker = user.Equipment.GetBlockingCursedItem(this);
                if (blocker != null)
                {
                    blocker.curseKnown = true;
                    MessageLog.Post($"{blocker.DisplayName}이(가) 저주받아 벗을 수 없어 교체 불가!", MessageLog.Bad);
                    return true;
                }

                var previous = user.Equipment.Equip(this);
                if (previous != null)
                    Debug.Log($"{previous.DisplayName} 해제하고 {DisplayName} 장착");
                else
                    Debug.Log($"{DisplayName} 장착");

                if (isCursed)
                    MessageLog.Post($"장착하는 순간 몸에 달라붙었다... {DisplayName}은(는) 저주받았다!", MessageLog.Bad);

                Debug.Log($"현재 공격력 {user.Combatant.attack}, 방어력 {user.Combatant.defense}");
                return true; // 장비는 인벤토리에서 사라지지 않음
            }

            Debug.Log($"{DisplayName} 사용");
            ApplyEffect(user, target);
            user.Inventory.Remove(this, 1);
            return true;
        }

        /// <summary>
        /// 소비 효과 적용. 효과 내용은 데이터 클래스(HealPotionData, FoodData 등)가 직접 구현한다.
        /// </summary>
        private void ApplyEffect(PlayerController user, ItemInstance target)
        {
            if (data is ItemTargetScrollData scroll)
                scroll.ReadOn(this, target);
            else if (AsConsumable is { } consumable)
                consumable.Consume(user, this);
            else
                Debug.Log("이 아이템은 별다른 효과가 없다");
        }

        /// <summary>이 아이템이 target 타일로 던져져 깨졌을 때 호출. 효과는 데이터 클래스가 결정.</summary>
        public void OnThrownTo(PlayerController thrower, Vector2Int target)
        {
            if (AsConsumable is { } consumable)
                consumable.OnThrown(thrower, target, this);
            else
                Debug.Log($"{DisplayName}을(를) 던졌지만 별 효과가 없다");
        }
    }
}
