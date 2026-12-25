using System;
using UnityEngine;
using TMPro;

namespace DungeonCore
{
    /// <summary>
    /// 게임 씬의 UI 구성 담당. DungeonBootstrap은 "언제" 붙일지만 알리고,
    /// 어떤 화면(HUD/대기 버튼/인벤토리/특성/일시정지/게임오버/메시지 로그)을 어떻게 붙이는지는 여기서 처리한다.
    /// 재시작/메인메뉴 같은 씬 전환은 이벤트로 Bootstrap에 넘긴다.
    /// </summary>
    public class GameUIInstaller : MonoBehaviour
    {
        public event Action OnRestart;
        public event Action OnToMenu;

        private PauseMenu pauseMenu;
        private GameOverUI gameOverUI;

        /// <summary>UI 폰트를 전역 지정 (uGUI/OnGUI/TMP 전부 여기서 가져감). 다른 UI 생성보다 먼저 호출.</summary>
        public static void ApplyFonts(Font uiFont, TMP_FontAsset uiFontTMP)
        {
            UIFont.SetOverride(uiFont);
            UIFont.SetTMPOverride(uiFontTMP);
        }

        /// <summary>플레이어 생성 직후 1회: 플레이어에 붙는 화면들 + 일시정지 메뉴 + 메시지 로그.</summary>
        public void InstallPlayerUI(PlayerController player)
        {
            var inventoryScreen = player.gameObject.AddComponent<InventoryScreen>();
            inventoryScreen.player = player;

            var hud = player.gameObject.AddComponent<PlayerHUD>();
            hud.player = player;

            var waitButton = player.gameObject.AddComponent<WaitButton>();
            waitButton.player = player;

            var talentScreen = player.gameObject.AddComponent<TalentScreen>();
            talentScreen.player = player;

            // ESC 일시정지 메뉴 (계속/재시작/메인) - 게임오버와 같은 전환 로직 재활용
            if (pauseMenu == null)
            {
                pauseMenu = gameObject.AddComponent<PauseMenu>();
                pauseMenu.OnRestart += () => OnRestart?.Invoke();
                pauseMenu.OnToMenu += () => OnToMenu?.Invoke();
            }

            // 화면 메시지 로그와, 거기에 전투 결과를 적는 CombatLog
            if (MessageLog.Instance == null)
            {
                gameObject.AddComponent<MessageLog>().player = player;
                gameObject.AddComponent<CombatLog>();
            }
        }

        /// <summary>
        /// 게임오버 화면 표시. 진행 중인 불/몬스터 정리는 하지 않고 화면만 덮는다
        /// (플레이어 입력은 PlayerController가 isDead로 이미 막음).
        /// </summary>
        public void ShowGameOver(int depth, int goldEarned)
        {
            PrepareGameOverUI();
            gameOverUI.Show(depth, goldEarned);
        }

        /// <summary>최종 보스 처치 후 클리어 화면 표시.</summary>
        public void ShowVictory(int depth, int goldEarned)
        {
            PrepareGameOverUI();
            gameOverUI.ShowVictory(depth, goldEarned);
        }

        private void PrepareGameOverUI()
        {
            if (gameOverUI == null)
            {
                gameOverUI = gameObject.AddComponent<GameOverUI>();
                gameOverUI.OnRestart += () => OnRestart?.Invoke();
                gameOverUI.OnToMenu += () => OnToMenu?.Invoke();
            }
            // 게임이 끝난 뒤에는 ESC 일시정지가 결과 화면 위에 겹치지 않도록 막는다
            if (pauseMenu != null)
            {
                pauseMenu.Hide();
                pauseMenu.Suppressed = true;
            }
        }
    }
}
