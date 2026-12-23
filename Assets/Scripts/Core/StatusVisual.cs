using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 상태이상의 시각 표시. 액터 스프라이트에 색조를 입힌다
    /// (빙결=하늘색, 마비=노란색, 맹독=보라색, 둔화=스택만큼 옅은 하늘색).
    /// 여러 개가 겹치면 빙결 > 마비 > 맹독 > 둔화 순 (행동 불가가 가장 중요한 정보라서).
    /// 투명은 색조와 별개로 반투명(알파)으로 표시한다.
    ///
    /// 스프라이트 색을 직접 바꾸면 HitFlash가 플래시 후 원래 색으로 덮어쓰므로,
    /// HitFlash.RestColor(평상시 색)를 바꾸는 방식으로 협력한다.
    /// 액터(플레이어/몬스터)의 SpriteRenderer + HitFlash와 같은 오브젝트에 붙여서 Bind 호출.
    /// </summary>
    [RequireComponent(typeof(HitFlash))]
    public class StatusVisual : MonoBehaviour
    {
        private static readonly Color FrozenTint = new Color(0.55f, 0.8f, 1f);
        private static readonly Color VenomTint = new Color(0.8f, 0.5f, 1f);
        private static readonly Color ParalyzedTint = new Color(1f, 0.95f, 0.45f);
        private const float InvisibleAlpha = 0.35f;

        private HitFlash hitFlash;
        private StatusEffects status;
        private Color originalColor;

        /// <summary>표시할 상태를 연결. 층 전환 등으로 다시 호출돼도 안전.</summary>
        public void Bind(StatusEffects target)
        {
            if (hitFlash == null)
            {
                hitFlash = GetComponent<HitFlash>();
                originalColor = hitFlash.RestColor; // 상태이상 없는 원래 색 (최초 1회만 기억)
            }

            if (status != null) status.Changed -= Refresh;
            status = target;
            if (status != null) status.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            if (hitFlash == null) return;

            Color tint = Color.white;
            if (status != null && status.IsFrozen) tint = FrozenTint;
            else if (status != null && status.IsParalyzed) tint = ParalyzedTint;
            else if (status != null && status.IsVenomed) tint = VenomTint;
            else if (status != null && status.IsSlowed)
                tint = Color.Lerp(Color.white, FrozenTint, (float)status.SlowStacks / StatusEffects.MaxSlowStacks);

            if (status != null && status.IsInvisible) tint.a = InvisibleAlpha;

            hitFlash.RestColor = originalColor * tint;
        }

        private void OnDestroy()
        {
            if (status != null) status.Changed -= Refresh;
        }
    }
}
