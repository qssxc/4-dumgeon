using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 곧 공격이 떨어질 칸을 바닥에 표시한다 (범위공격 예고). 어두운 칸에 밝은 테두리를 둘러 방 바닥색과 상관없이
    /// 눈에 띄게 한다. 다음 턴에 떨어지면 노란 테두리가 빠르게, 아직 여유가 있으면 주황 테두리가 천천히 깜박인다.
    /// 피해는 주지 않고 칸만 기억한다. 공격할 몬스터가 죽거나 사라지면(층 이동 포함) 스스로 없어진다.
    /// </summary>
    public class AttackWarning : MonoBehaviour
    {
        private static readonly List<AttackWarning> all = new();
        public static IReadOnlyList<AttackWarning> All => all;

        private static readonly Color ImminentColor = new Color(1f, 0.95f, 0.3f);
        private static readonly Color PendingColor = new Color(1f, 0.6f, 0.15f);
        private static readonly Color StrikeColor = new Color(1f, 0.95f, 0.7f);
        private const float MinAlpha = 0.55f, MaxAlpha = 1f;
        private const float StrikeSeconds = 0.18f;
        private const float TileScale = 0.94f; // 칸 사이가 살짝 비어야 몇 칸인지 세기 쉽다

        private static Sprite frameSprite;

        /// <summary>공격이 떨어지는 턴 (TurnManager.TurnCount 기준).</summary>
        public int StrikeTurn { get; private set; }

        private readonly Dictionary<Vector2Int, SpriteRenderer> tiles = new();
        private MonsterController owner;
        private bool striking;

        public static AttackWarning Create(MonsterController owner, IEnumerable<Vector2Int> area, int strikeTurn)
        {
            var warning = new GameObject("AttackWarning").AddComponent<AttackWarning>();
            warning.owner = owner;
            warning.StrikeTurn = strikeTurn;
            foreach (var pos in area) warning.tiles[pos] = warning.CreateTile(pos);

            // 정확한 시야는 턴이 끝날 때 FogOfWar가 다시 정한다. 그 전까지 벽 너머 칸이 비쳐 보이지 않게만 한다
            Vector2Int eye = owner.Player.GridPosition;
            warning.ApplyVisibility(pos => GridUtils.HasLineOfSight(owner.Map, eye, pos));
            return warning;
        }

        public bool Covers(Vector2Int pos) => tiles.ContainsKey(pos);

        /// <summary>fog of war: 지금 보이는 칸의 표시만 켠다.</summary>
        public void ApplyVisibility(Func<Vector2Int, bool> isVisible)
        {
            foreach (var kv in tiles) kv.Value.enabled = isVisible(kv.Key);
        }

        /// <summary>공격이 떨어지는 번쩍임. 끝나면 표시가 사라진다.</summary>
        public IEnumerator PlayStrike()
        {
            striking = true;
            foreach (var tile in tiles.Values) tile.sprite = SpriteUtils.GetSharedWhiteSquare();
            for (float t = 0f; t < StrikeSeconds; t += Time.deltaTime)
            {
                SetColor(StrikeColor, Mathf.Lerp(0.9f, 0f, t / StrikeSeconds));
                yield return null;
            }
            Destroy(gameObject);
        }

        private void Awake() => all.Add(this);
        private void OnDestroy() => all.Remove(this);

        private void Update()
        {
            if (owner == null || !owner.IsAlive)
            {
                Destroy(gameObject);
                return;
            }
            if (striking) return;

            bool imminent = TurnManager.Instance.TurnCount >= StrikeTurn - 1;
            float wave = (Mathf.Sin(Time.time * (imminent ? 10f : 4f)) + 1f) / 2f;
            SetColor(imminent ? ImminentColor : PendingColor, Mathf.Lerp(MinAlpha, MaxAlpha, wave));
        }

        private void SetColor(Color color, float alpha)
        {
            color.a = alpha;
            foreach (var tile in tiles.Values) tile.color = color;
        }

        private SpriteRenderer CreateTile(Vector2Int pos)
        {
            var go = new GameObject("WarningTile");
            go.transform.SetParent(transform);
            go.transform.position = GridUtils.GridToWorld(pos);
            go.transform.localScale = Vector3.one * (GridUtils.CellSize * TileScale);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetFrameSprite();
            sr.color = Color.clear;
            // 안개(0) 위라 시야 경계에서도 테두리가 흐려지지 않는다 (안 보이는 칸은 ApplyVisibility가 끈다).
            // 아이템(3)과 액터(4~5)는 가리지 않는다
            sr.sortingOrder = 2;
            return sr;
        }

        /// <summary>흰 테두리에 속이 어두운 칸. 색을 곱해 쓰므로 테두리만 그 색으로 밝게 보인다.</summary>
        private static Sprite GetFrameSprite()
        {
            if (frameSprite != null) return frameSprite;

            const int size = 16, border = 2;
            var inside = new Color(0.15f, 0.12f, 0.15f, 0.75f);
            var texture = new Texture2D(size, size) { filterMode = FilterMode.Point };
            for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            {
                bool onBorder = Mathf.Min(x, y) < border || Mathf.Max(x, y) >= size - border;
                texture.SetPixel(x, y, onBorder ? Color.white : inside);
            }
            texture.Apply();
            frameSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return frameSprite;
        }
    }
}
