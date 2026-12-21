using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 바닥에 떨어진 골드 더미. ItemPickup과 달리 인벤토리를 거치지 않고, 밟으면 자동으로 지갑에 들어간다.
    /// 프리팹 없이 코드로 생성 (GoldPickup.Spawn). 같은 칸에 또 떨어지면 기존 더미에 합쳐진다.
    /// </summary>
    public class GoldPickup : MonoBehaviour
    {
        private static readonly List<GoldPickup> all = new();
        public static IReadOnlyList<GoldPickup> All => all;

        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.2f);
        private static Sprite sharedSprite;

        public int Amount { get; private set; }
        public Vector2Int GridPosition { get; private set; }

        private SpriteRenderer spriteRenderer;

        /// <summary>pos에 골드를 놓는다. 이미 더미가 있으면 합친다. amount가 0 이하면 아무것도 안 함.</summary>
        public static GoldPickup Spawn(Vector2Int pos, int amount)
        {
            if (amount <= 0) return null;

            var existing = FindAt(pos);
            if (existing != null)
            {
                existing.Amount += amount;
                existing.RefreshScale();
                return existing;
            }

            var go = new GameObject($"Gold ({pos.x},{pos.y})");
            var pickup = go.AddComponent<GoldPickup>();
            pickup.Init(pos, amount);
            return pickup;
        }

        private void Init(Vector2Int pos, int amount)
        {
            GridPosition = pos;
            Amount = amount;
            transform.position = GridUtils.GridToWorld(pos);

            if (sharedSprite == null) sharedSprite = SpriteUtils.CreateSolidSprite(GoldColor);
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sharedSprite;
            spriteRenderer.sortingOrder = 3; // 아이템과 같은 층 (바닥 위, 몬스터/플레이어 아래)
            RefreshScale();

            all.Add(this);
        }

        /// <summary>임시 표현: 많이 쌓일수록 조금 더 큰 사각형.</summary>
        private void RefreshScale()
        {
            float s = Amount >= 100 ? 0.55f : Amount >= 30 ? 0.45f : 0.35f;
            transform.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>fog of war: 시야 밖이면 숨긴다.</summary>
        public void SetSeen(bool seen)
        {
            if (spriteRenderer != null) spriteRenderer.enabled = seen;
        }

        public static GoldPickup FindAt(Vector2Int pos)
        {
            foreach (var g in all)
                if (g != null && g.GridPosition == pos)
                    return g;
            return null;
        }

        /// <summary>레벨 전환 시 현재 층의 골드를 전부 정리.</summary>
        public static void DestroyAll()
        {
            foreach (var g in new List<GoldPickup>(all))
                if (g != null) Destroy(g.gameObject);
            all.Clear();
        }

        private void OnDestroy()
        {
            all.Remove(this);
        }
    }
}
