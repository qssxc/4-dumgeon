using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DungeonCore
{
    /// <summary>
    /// 우하단에 항상 떠 있는 대기 버튼 (Canvas). 한 번 누를 때마다 제자리에서 한 턴을 보낸다 (스페이스 키와 같음).
    /// 지금 대기할 수 있는지는 PlayerController.TryWait이 판단하므로 여기서는 눌렸다고 알리기만 한다.
    /// </summary>
    public class WaitButton : MonoBehaviour
    {
        public PlayerController player;

        private static readonly Color ButtonColor = new Color(0.2f, 0.22f, 0.28f, 0.9f);

        private void Start()
        {
            BuildUI();
        }

        private void BuildUI()
        {
            var canvasGO = new GameObject("WaitButtonCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50; // HUD와 같은 층 - 인벤토리/특성 창보다는 아래
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f; // HUD와 같은 기준

            var buttonGO = new GameObject("WaitButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGO.transform.SetParent(canvasGO.transform, false);
            buttonGO.GetComponent<Image>().color = ButtonColor;
            var rt = buttonGO.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-24, 24);
            rt.sizeDelta = new Vector2(180, 64);

            var button = buttonGO.GetComponent<Button>();
            // 누른 뒤 선택된 채로 남으면 Enter가 버튼을 다시 누르므로 키보드 탐색에서 뺀다
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => player.TryWait());

            var textGO = new GameObject("Text", typeof(RectTransform));
            textGO.transform.SetParent(buttonGO.transform, false);
            var text = textGO.AddComponent<TextMeshProUGUI>();
            UIFont.ApplyTMP(text);
            text.fontSize = 22;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = "대기 (Space)";
            var trt = textGO.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
        }
    }
}
