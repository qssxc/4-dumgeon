using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 바닥에 숨어 있는 함정의 월드 표현. 상태는 세 단계:
    ///   Hidden    - 바닥과 구분 안 됨(렌더러 꺼서 안 보임)
    ///   Detected  - 플레이어가 근처(탐지 반경)에서 시야로 발견 → 표시됨. 안개 밑에 그려져 지형처럼 기억된다.
    ///   Triggered - 밟아서 발동됨 → 터진 자국만 남고 더는 작동 안 함.
    ///
    /// 발동 시점: PlayerController가 이동을 마친 직후 FindAt(pos)?.OnSteppedOn(player) 호출.
    /// 탐지: 매 턴 RunDetection()이 모든 함정을 훑어 조건을 만족하면 Detected로 전환.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TrapController : MonoBehaviour
    {
        public enum State { Hidden, Detected, Triggered }

        private static readonly List<TrapController> all = new();
        public static IReadOnlyList<TrapController> All => all;

        public TrapData Data { get; private set; }
        public Vector2Int GridPosition { get; private set; }
        public State CurrentState { get; private set; } = State.Hidden;

        private SpriteRenderer spriteRenderer;

        public void Init(TrapData data, Vector2Int pos)
        {
            Data = data;
            GridPosition = pos;
            transform.position = GridUtils.GridToWorld(pos);

            spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.sortingOrder = -3; // 바닥(-4) 위, 안개(0) 아래
            spriteRenderer.enabled = false;  // 처음엔 숨김
            RefreshVisual();

            all.Add(this);
        }

        public static TrapController FindAt(Vector2Int pos)
        {
            foreach (var t in all)
                if (t != null && t.GridPosition == pos && t.CurrentState != State.Triggered)
                    return t;
            return null;
        }

        /// <summary>
        /// 모든 함정에 대해 탐지를 시도. 플레이어가 탐지 반경 안 + 시야가 트이면 Detected로.
        /// 매 턴(그리고 레벨 시작 시) DungeonBootstrap이 호출.
        /// </summary>
        public static void RunDetection(Vector2Int playerPos, DungeonMap map, int detectionRadius)
        {
            foreach (var t in all)
            {
                if (t == null || t.CurrentState != State.Hidden) continue;
                if (GridUtils.ChebyshevDistance(playerPos, t.GridPosition) > detectionRadius) continue;
                if (!GridUtils.HasLineOfSight(map, playerPos, t.GridPosition)) continue;

                t.CurrentState = State.Detected;
                t.RefreshVisual();
            }
        }

        /// <summary>플레이어가 이 칸을 밟았을 때 호출. 발동되지 않았으면 효과 적용.</summary>
        public void OnSteppedOn(PlayerController player)
        {
            if (CurrentState == State.Triggered) return;

            CurrentState = State.Triggered;
            RefreshVisual();

            switch (Data.type)
            {
                case TrapType.Fire:
                    MessageLog.Post($"{Data.trapName} 발동! 화염이 번진다!", MessageLog.Bad);
                    if (TileEffectManager.Instance != null)
                        TileEffectManager.Instance.IgniteArea(GridPosition, Data.fireRadius, Data.fireDuration, player); // 밟은 사람이 촉발자
                    break;

                case TrapType.Freeze:
                    MessageLog.Post($"{Data.trapName} 발동! 냉기가 퍼진다!", MessageLog.Bad);
                    if (TileEffectManager.Instance != null)
                        TileEffectManager.Instance.FrostArea(GridPosition, Data.statusRadius, Data.statusDuration, player);
                    break;

                case TrapType.Poison:
                    MessageLog.Post($"{Data.trapName} 발동! 독기가 퍼진다!", MessageLog.Bad);
                    if (TileEffectManager.Instance != null)
                        TileEffectManager.Instance.PoisonArea(GridPosition, Data.statusRadius,
                            Data.statusDuration, Data.poisonDamage, player); // 밟은 사람이 촉발자 (주변 몬스터 처치 보상)
                    break;

                default: // Damage
                    MessageLog.Post($"{Data.trapName} 발동!", MessageLog.Bad); // 피해량은 CombatLog가 이어서 띄운다
                    player.TakeDamage(Data.damage, DamageSource.Trap(player));
                    break;
            }
        }

        // 흰 사각형 스프라이트 + 색 틴트 방식(바닥 렌더러와 동일).
        // 커스텀 스프라이트가 지정되면 아트가 그대로 나오도록 틴트는 흰색 기준.
        private Sprite SpriteForState() => CurrentState == State.Triggered
            ? (Data.triggeredSprite != null ? Data.triggeredSprite : SpriteUtils.GetSharedWhiteSquare())
            : (Data.detectedSprite != null ? Data.detectedSprite : SpriteUtils.GetSharedWhiteSquare());

        private Color BaseDisplayColor()
        {
            if (CurrentState == State.Triggered)
                return Data.triggeredSprite != null ? Color.white : Data.triggeredColor;
            return Data.detectedSprite != null ? Color.white : Data.detectedColor;
        }

        /// <summary>현재 상태의 스프라이트/색을 적용. 미탐지 함정은 숨긴 채로 둔다(바닥처럼 보임).</summary>
        private void RefreshVisual()
        {
            if (spriteRenderer == null || CurrentState == State.Hidden) return;
            spriteRenderer.sprite = SpriteForState();
            spriteRenderer.color = BaseDisplayColor();
            spriteRenderer.enabled = true;
        }

        /// <summary>레벨 전환 시 현재 층의 함정을 전부 정리.</summary>
        public static void DestroyAll()
        {
            foreach (var t in new List<TrapController>(all))
                if (t != null) Destroy(t.gameObject);
            all.Clear();
        }

        private void OnDestroy()
        {
            all.Remove(this);
        }
    }
}
