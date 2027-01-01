using System;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 맵 전체를 덮는 안개 한 장. 한 칸을 FogShading.Split으로 나눈 조각 하나가 텍스처의 픽셀 하나다.
    /// 지형보다 위, 물건과 캐릭터보다 아래에 그려지므로 지형은 자기 색을 바꾸지 않아도 어두워진다.
    /// 그리는 순서(sortingOrder)는 안개가 0이고, 안개에 가려지는 지형은 음수, 안개 위에 보이는 것은 양수를 쓴다:
    ///   바닥·벽 -4, 문·함정 -3, 계단·잠긴 문·화염/냉기 장판 -2, 가스 장판 -1
    ///   공격 예고 2, 아이템·골드 3, 몬스터 4, 플레이어 5, 투사체·가격표 6, 체력바 10
    /// </summary>
    public class FogLayer : MonoBehaviour
    {
        private const int SortingOrder = 0;

        // 색 공간이 선형이라 반투명도 선형 값으로 섞인다. 그대로 덮으면 어두운 색일수록 원래보다 더 어두워지므로
        // 아주 옅은 회색을 섞어, 색에 0.35를 곱한 것과 비슷하게 맞춘 값이다 (차이는 255단계 중 3 이내).
        private static readonly Color32 HiddenColor = new(0, 0, 0, 255);
        private static readonly Color32 ExploredColor = new(6, 6, 6, 229);
        private static readonly Color32 VisibleColor = new(0, 0, 0, 0);

        private const int Margin = 1; // 맵 가장자리에 붙은 바닥의 벽은 맵 바깥 칸에 그려진다

        private Texture2D texture;
        private Sprite sprite;
        private Color32[] pixels;

        /// <summary>전부 가려진 상태로 만든다. parent가 사라지면 함께 사라진다.</summary>
        public static FogLayer Create(DungeonMap map, Transform parent)
        {
            var go = new GameObject("Fog");
            go.transform.SetParent(parent, false);
            var layer = go.AddComponent<FogLayer>();
            layer.Init(map.width + Margin * 2, map.height + Margin * 2);
            return layer;
        }

        private void Init(int columns, int rows)
        {
            const int split = FogShading.Split;
            texture = new Texture2D(columns * split, rows * split, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Bilinear, // 이웃 조각과 섞여 시야 경계가 반 칸 폭으로 부드러워진다
                wrapMode = TextureWrapMode.Clamp,
            };
            pixels = new Color32[texture.width * texture.height];
            Array.Fill(pixels, HiddenColor);
            Upload();

            // 왼쪽 아래 칸의 중심이 (-Margin, -Margin)에 오도록 맞춘다
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero,
                split / GridUtils.CellSize, 0, SpriteMeshType.FullRect);
            transform.position = GridUtils.GridToWorld(new Vector2Int(-Margin, -Margin))
                                 - new Vector3(0.5f, 0.5f) * GridUtils.CellSize;

            var spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = SortingOrder;
        }

        /// <summary>한 조각의 상태를 바꾼다 (corner는 FogShading.At과 같다). 화면에는 Upload를 불러야 반영된다.</summary>
        public void Set(Vector2Int cell, Vector2Int corner, FogState state)
        {
            int x = (cell.x + Margin) * FogShading.Split + (corner.x > 0 ? 1 : 0);
            int y = (cell.y + Margin) * FogShading.Split + (corner.y > 0 ? 1 : 0);
            pixels[y * texture.width + x] = state switch
            {
                FogState.Visible => VisibleColor,
                FogState.Explored => ExploredColor,
                _ => HiddenColor,
            };
        }

        public void Upload()
        {
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false);
        }

        private void OnDestroy()
        {
            // 코드로 만든 텍스처와 스프라이트는 오브젝트가 사라져도 남으므로 직접 지운다
            Destroy(sprite);
            Destroy(texture);
        }
    }
}
