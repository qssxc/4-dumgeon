using System;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 사망 시 뜨는 게임오버 화면 (OnGUI 기반, 메뉴 화면들과 같은 방식).
    /// 마지막 층 보스를 처치하고 계단을 타면 같은 화면을 클리어(승리) 모드로 띄운다.
    /// 다시 시작 / 메인으로 버튼을 제공하고, 각각 콜백으로 전달한다.
    /// </summary>
    public class GameOverUI : MonoBehaviour
    {
        public event Action OnRestart;
        public event Action OnToMenu;

        /// <summary>화면이 떠 있는 동안 true. PlayerController가 보고 입력을 막는다(클리어 후 이동 방지).</summary>
        public static bool IsShowing { get; private set; }

        private bool isVisible;
        private bool isVictory;
        private int reachedDepth = 1;
        private int goldEarned = -1; // -1이면 표시 안 함

        private void Awake() => IsShowing = false;   // 씬 재로드 시 정적 값 초기화
        private void OnDisable() => IsShowing = false;

        public void Show(int depth, int gold = -1)
        {
            isVisible = IsShowing = true;
            isVictory = false;
            reachedDepth = depth;
            goldEarned = gold;
        }

        /// <summary>최종 보스 처치 후 클리어 화면.</summary>
        public void ShowVictory(int depth, int gold = -1)
        {
            isVisible = IsShowing = true;
            isVictory = true;
            reachedDepth = depth;
            goldEarned = gold;
        }

        public void Hide() => isVisible = IsShowing = false;

        private void OnGUI()
        {
            if (!isVisible) return;

            // 사망: 붉은 기 도는 어두운 배경 / 클리어: 금빛 도는 어두운 배경
            GUI.color = isVictory ? new Color(0.08f, 0.06f, 0f, 0.85f) : new Color(0.1f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 52,
                fontStyle = FontStyle.Bold,
            };
            titleStyle.normal.textColor = isVictory ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.2f, 0.2f);
            GUI.Label(new Rect(0, Screen.height * 0.28f, Screen.width, 80),
                isVictory ? "DUNGEON CLEAR" : "YOU DIED", titleStyle);

            var subStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22,
            };
            GUI.Label(new Rect(0, Screen.height * 0.28f + 90, Screen.width, 40),
                isVictory ? $"지하 {reachedDepth}층 정복 완료!" : $"도달한 층: {reachedDepth}", subStyle);
            if (goldEarned >= 0)
                GUI.Label(new Rect(0, Screen.height * 0.28f + 130, Screen.width, 40),
                    $"모은 골드: {goldEarned}", subStyle);

            const float bw = 220f, bh = 56f;
            float bx = (Screen.width - bw) / 2f;
            float by = Screen.height * 0.55f;
            var buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22 };

            if (GUI.Button(new Rect(bx, by, bw, bh), "다시 시작", buttonStyle))
            {
                Hide();
                OnRestart?.Invoke();
            }

            if (GUI.Button(new Rect(bx, by + bh + 16, bw, bh), "메인으로", buttonStyle))
            {
                Hide();
                OnToMenu?.Invoke();
            }
        }
    }
}
