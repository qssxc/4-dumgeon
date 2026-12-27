using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 잠긴 문(LockedDoor)의 월드 표현. 일반 문(Door)과는 별개의 오브젝트로, 문 칸 위에 겹쳐 그려진다.
    /// 칸을 막는 것은 DungeonMap의 막힌 칸이 담당하고(생성 시 SetBlocked), 이 오브젝트는
    /// 모습과 "열기"만 맡는다: Unlock()하면 맵의 막힘을 풀고 사라진다.
    /// 지형처럼 취급해서 한 번 본 잠긴 문은 탐험 기억(어둡게)에 남는다.
    /// </summary>
    public class LockedDoorController : MonoBehaviour
    {
        private static readonly List<LockedDoorController> all = new();
        public static IReadOnlyList<LockedDoorController> All => all;

        public Vector2Int GridPosition { get; private set; }
        public Room Guards { get; private set; }

        private DungeonMap map;
        private SpriteRenderer spriteRenderer;
        private Color color;

        /// <summary>sprite가 null이면 fallbackColor 사각형으로 표시한다.</summary>
        public static LockedDoorController Create(LockedDoor door, DungeonMap map, Sprite sprite, Color fallbackColor, Transform parent)
        {
            var go = new GameObject("LockedDoor");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<LockedDoorController>();
            c.Init(door, map, sprite, fallbackColor);
            return c;
        }

        private void Init(LockedDoor door, DungeonMap dungeonMap, Sprite sprite, Color fallbackColor)
        {
            GridPosition = door.Position;
            Guards = door.Guards;
            map = dungeonMap;
            color = sprite != null ? Color.white : fallbackColor;
            transform.position = GridUtils.GridToWorld(GridPosition);

            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite != null ? sprite : SpriteUtils.GetSharedWhiteSquare();
            spriteRenderer.color = color;
            spriteRenderer.sortingOrder = 2; // 바닥(0)·일반 문(1) 위, 아이템(3)·액터 아래

            all.Add(this);
        }

        public static LockedDoorController FindAt(Vector2Int pos)
        {
            foreach (var d in all)
                if (d != null && d.GridPosition == pos)
                    return d;
            return null;
        }

        /// <summary>문을 연다: 맵의 막힘을 풀고 사라진다. 열쇠 확인·소모는 부르는 쪽(플레이어)이 한다.</summary>
        public void Unlock()
        {
            map.ClearBlocked(GridPosition);
            all.Remove(this);
            Destroy(gameObject);
        }

        /// <summary>fog of war 적용: 보이면 원색, 기억(explored)이면 어둡게, 아니면 숨김.</summary>
        public void ApplyVisibility(bool visibleNow, bool explored, float exploredDim)
        {
            if (spriteRenderer == null) return;

            bool seen = visibleNow || explored;
            spriteRenderer.enabled = seen;
            if (!seen) return;

            spriteRenderer.color = visibleNow
                ? color
                : new Color(color.r * exploredDim, color.g * exploredDim, color.b * exploredDim, color.a);
        }

        /// <summary>레벨 전환 시 현재 층의 잠긴 문을 전부 정리.</summary>
        public static void DestroyAll()
        {
            foreach (var d in new List<LockedDoorController>(all))
                if (d != null) Destroy(d.gameObject);
            all.Clear();
        }

        private void OnDestroy()
        {
            all.Remove(this);
        }
    }
}
