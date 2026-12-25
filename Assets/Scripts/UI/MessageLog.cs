using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace DungeonCore
{
    /// <summary>
    /// 화면 좌하단에 최근 이벤트를 몇 줄 띄우는 메시지 로그. 콘솔(Debug.Log)과 달리
    /// 테스터가 바로 볼 수 있다. 어디서든 MessageLog.Post("...")로 한 줄 추가.
    ///
    /// 코드로 Canvas를 생성하므로 에디터 세팅 불필요. 입력을 가로채지 않도록
    /// raycastTarget을 끄고 GraphicRaycaster/EventSystem도 쓰지 않는다.
    /// 오래된 줄은 서서히 사라지고, 같은 메시지가 이어지면 한 줄로 합쳐 "x3"처럼 횟수를 붙인다.
    /// </summary>
    public class MessageLog : MonoBehaviour
    {
        public static MessageLog Instance { get; private set; }

        public PlayerController player;

        // 색 규칙: 플레이어에게 어떤 일인지로 고른다
        public static readonly Color Neutral = Color.white;                      // 단순 안내, 평범한 공격, 빗나감
        public static readonly Color Good = new Color(0.5f, 0.9f, 0.5f);         // 이득 (획득, 회복, 처치)
        public static readonly Color Bad = new Color(1f, 0.5f, 0.45f);           // 피해, 위험, 할 수 없음
        public static readonly Color Highlight = new Color(1f, 0.9f, 0.4f);      // 눈여겨볼 일 (층 진입, 치명타·기습, 레벨 업)

        [SerializeField] private int maxLines = 7; // 몬스터 두세 마리와 싸울 때 한두 턴 분량
        [SerializeField] private float holdSeconds = 4f;   // 이 시간 동안은 완전 불투명
        [SerializeField] private float fadeSeconds = 1.5f; // 그 뒤 서서히 사라짐
        [SerializeField] private float lineHeight = 28f;
        [SerializeField] private float fontSize = 20f;

        private struct Entry
        {
            public string message;
            public string text; // 화면에 보일 글 (message + 횟수)
            public int count;
            public Color color;
            public float timeAdded;
        }

        private readonly List<Entry> entries = new();
        private float clock; // 줄이 사라지는 시간을 재는 시계 (창에 가려진 동안에는 멈춤)
        private TextMeshProUGUI[] lines;

        /// <summary>어디서든 호출 가능한 정적 진입점. Instance가 없으면 조용히 무시.</summary>
        public static void Post(string message, Color color)
        {
            if (Instance != null) Instance.Add(message, color);
        }

        public static void Post(string message) => Post(message, Neutral);

        private void Awake()
        {
            Instance = this;
            Build();
        }

        public void Add(string message, Color color)
        {
            int count = 1;
            int last = entries.Count - 1;
            if (last >= 0 && entries[last].message == message && entries[last].color == color)
            {
                count = entries[last].count + 1;
                entries.RemoveAt(last);
            }

            entries.Add(new Entry
            {
                message = message,
                text = count > 1 ? $"{message} x{count}" : message,
                count = count,
                color = color,
                timeAdded = clock,
            });
            if (entries.Count > maxLines) entries.RemoveAt(0);
        }

        /// <summary>인벤토리, 일시정지 등 로그를 덮는 창이 열려 있는지.</summary>
        private bool IsCovered => PauseMenu.IsOpen || (player != null && player.IsScreenOpen);

        private void Build()
        {
            var canvasGO = new GameObject("MessageLogCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50; // HUD 위, 인벤토리/특성 같은 모달 창(110)보다는 아래
            var scaler = canvasGO.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f; // 너비·높이 절반씩 반영 - 16:9 외 비율에서도 안정적

            lines = new TextMeshProUGUI[maxLines];
            for (int i = 0; i < maxLines; i++)
            {
                var go = new GameObject($"Line_{i}", typeof(RectTransform));
                go.transform.SetParent(canvasGO.transform, false);
                var text = go.AddComponent<TextMeshProUGUI>();
                UIFont.ApplyTMP(text);
                text.fontSize = fontSize;
                text.alignment = TextAlignmentOptions.BottomLeft;
                text.raycastTarget = false; // 입력 통과
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Overflow;
                text.text = "";

                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.sizeDelta = new Vector2(900, lineHeight);
                rt.anchoredPosition = new Vector2(24, 24 + i * lineHeight); // i=0이 가장 아래(최신)

                lines[i] = text;
            }
        }

        private void Update()
        {
            if (lines == null) return;

            // 창에 가려진 동안 뜬 메시지도 창을 닫은 뒤 읽을 수 있도록 시간을 멈춘다
            if (!IsCovered) clock += Time.deltaTime;

            // 완전히 사라진(hold+fade 초과) 오래된 줄 제거
            float now = clock;
            float total = holdSeconds + fadeSeconds;
            for (int i = entries.Count - 1; i >= 0; i--)
                if (now - entries[i].timeAdded > total)
                    entries.RemoveAt(i);

            for (int li = 0; li < maxLines; li++)
            {
                if (li < entries.Count)
                {
                    // li=0 = 가장 아래 = 최신 엔트리
                    var e = entries[entries.Count - 1 - li];
                    float age = now - e.timeAdded;
                    float alpha = age <= holdSeconds ? 1f : Mathf.Clamp01(1f - (age - holdSeconds) / fadeSeconds);
                    lines[li].text = e.text;
                    lines[li].color = new Color(e.color.r, e.color.g, e.color.b, alpha);
                }
                else
                {
                    lines[li].text = "";
                }
            }
        }
    }
}
