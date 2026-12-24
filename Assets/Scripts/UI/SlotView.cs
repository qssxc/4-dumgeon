using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace DungeonCore
{
    /// <summary>
    /// 인벤토리/장비 슬롯 하나를 표현하는 UI 요소. 런타임에 코드로 생성된다.
    /// 아이콘, (선택) 이름 라벨, 선택 하이라이트, 클릭 콜백을 담당.
    /// 슬롯이 '무엇을' 담는지는 몰라도 되고 ItemInstance만 받아서 표시한다.
    /// </summary>
    public class SlotView : MonoBehaviour, IPointerClickHandler
    {
        public int Index { get; private set; }
        public ItemInstance Item { get; private set; }

        private Image background;
        private Image iconImage;
        private TextMeshProUGUI labelText;
        private Action<int> onClick;
        private string emptyLabel; // 비어 있을 때 보일 글자 (장비 칸은 "무기" 등, 가방 칸은 없음)

        private static readonly Color NormalColor = new Color(0.15f, 0.15f, 0.18f, 0.9f);
        private static readonly Color SelectedColor = new Color(0.35f, 0.5f, 0.7f, 0.95f);
        private static readonly Color EquippedTint = new Color(0.25f, 0.4f, 0.25f, 0.95f);

        public static SlotView Create(Transform parent, int index, Vector2 size, Action<int> onClick, string emptyLabel = "")
        {
            var go = new GameObject($"Slot_{index}", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var slot = go.AddComponent<SlotView>();
            slot.Index = index;
            slot.onClick = onClick;
            slot.emptyLabel = emptyLabel;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            slot.background = go.AddComponent<Image>();
            slot.background.color = NormalColor;

            // 아이콘
            var iconGO = new GameObject("Icon", typeof(RectTransform));
            iconGO.transform.SetParent(go.transform, false);
            slot.iconImage = iconGO.AddComponent<Image>();
            slot.iconImage.preserveAspect = true;
            var iconRt = iconGO.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0f);
            iconRt.anchorMax = new Vector2(1f, 1f);
            iconRt.offsetMin = new Vector2(6, 6);
            iconRt.offsetMax = new Vector2(-6, -6);
            slot.iconImage.enabled = false;

            // 이름/수량 라벨 (슬롯 하단)
            var labelGO = new GameObject("Label", typeof(RectTransform));
            labelGO.transform.SetParent(go.transform, false);
            slot.labelText = labelGO.AddComponent<TextMeshProUGUI>();
            UIFont.ApplyTMP(slot.labelText);
            slot.labelText.fontSize = 11;
            slot.labelText.alignment = TextAlignmentOptions.Bottom;
            slot.labelText.color = Color.white;
            slot.labelText.enableWordWrapping = true; // 긴 이름은 칸 안에서 위로 줄을 늘린다 (옆 칸을 덮지 않게)
            slot.labelText.overflowMode = TextOverflowModes.Overflow;
            slot.labelText.text = emptyLabel;
            var labelRt = labelGO.GetComponent<RectTransform>();
            labelRt.anchorMin = new Vector2(0f, 0f);
            labelRt.anchorMax = new Vector2(1f, 0f);
            labelRt.sizeDelta = new Vector2(0, 16);
            labelRt.anchoredPosition = new Vector2(0, 2);

            return slot;
        }

        public void SetItem(ItemInstance item, bool isEquipped)
        {
            Item = item;

            if (item == null)
            {
                iconImage.enabled = false;
                labelText.text = emptyLabel; // 버리거나 다 쓴 아이템의 이름이 남지 않도록
                background.color = NormalColor;
                return;
            }

            if (item.DisplayIcon != null)
            {
                iconImage.sprite = item.DisplayIcon;
                iconImage.color = Color.white;
                iconImage.enabled = true;
            }
            else if (item.DisplayColor != Color.white)
            {
                // 아이콘 없고 미감정 겉모습 색이 있으면 색 사각형으로 표시
                iconImage.sprite = null;
                iconImage.color = item.DisplayColor;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.enabled = false;
            }

            string qty = item.data.stackable && item.quantity > 1 ? $" x{item.quantity}" : "";
            labelText.text = KeepWordsWhole($"{item.DisplayName}{qty}");
            background.color = isEquipped ? EquippedTint : NormalColor;
        }

        /// <summary>TMP는 한글을 글자 사이 아무 데서나 줄바꿈하므로, 띄어쓰기에서만 바뀌도록 단어마다 묶는다.</summary>
        private static string KeepWordsWhole(string text) => $"<nobr>{text.Replace(" ", "</nobr> <nobr>")}</nobr>";

        /// <summary>선택 상태를 반영해 배경색 갱신 (아이템/장착 상태와 함께 재계산).</summary>
        public void Refresh(bool isSelected, bool isEquipped)
        {
            if (isSelected)
                background.color = SelectedColor;
            else if (Item != null && isEquipped)
                background.color = EquippedTint;
            else
                background.color = NormalColor;
        }

        /// <summary>대상 선택 중 고를 수 없는 슬롯을 흐리게 표시.</summary>
        public void SetDimmed(bool dimmed)
        {
            var group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                if (!dimmed) return;
                group = gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = dimmed ? 0.35f : 1f;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // 좌클릭만 - 우클릭은 대상 선택 취소 등에 쓰이므로 슬롯 사용으로 새지 않게
            if (eventData.button != PointerEventData.InputButton.Left) return;
            onClick?.Invoke(Index);
        }

        public RectTransform RectTransform => (RectTransform)transform;
    }
}
