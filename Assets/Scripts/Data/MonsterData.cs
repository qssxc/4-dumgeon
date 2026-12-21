using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 몬스터의 정적 수치. 코드에 하드코딩하지 않고 에셋으로 관리해서
    /// 재컴파일 없이 밸런스 조정이 가능하게 함.
    /// 우클릭 > Create > Dungeon > Monster 로 에셋 생성 가능.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Monster", fileName = "NewMonster")]
    public class MonsterData : ScriptableObject
    {
        public string monsterName = "Rat";
        public int maxHP = 10;
        public int attack = 3;
        public int defense = 1;

        [Header("전투 판정")]
        [Tooltip("명중: Random(정확도) >= Random(대상 회피). 플레이어 기본 회피 3 기준 10이면 약 85%.")]
        public int accuracy = 10;
        [Tooltip("회피. 플레이어 기본 정확도 10 기준 3이면 피격률 약 85%. 잠들었거나 플레이어를 인지 못하면 0 취급(기습).")]
        public int evasion = 3;
        [Range(0f, 1f)] public float critChance = 0f;
        public float critMultiplier = 1.5f;

        [Header("이동 / 감지 / 보상")]
        [Tooltip("전체 템포(에너지 충전량). 100 = 표준. 이동/공격 모두에 영향.")]
        public int speed = 100;
        [Tooltip("이동만 빠르게/느리게. 2 = 이동 2배속(한 칸에 0.5턴). 공격 속도에는 영향 없음.")]
        public float moveSpeed = 1f;
        [Tooltip("공격 1회에 드는 시간. 0.5 = 공격 2배속, 1.5 = 느린 공격. 이동 속도에는 영향 없음.")]
        public float attackDelay = 1f;
        [Tooltip("시야 거리(체비셰프). 이 거리 안이고 벽에 가리지 않아야 플레이어를 발견할 수 있다(확률 판정).")]
        public int detectRange = 5;
        [Range(0f, 1f)]
        [Tooltip("층 생성 시 잠든 상태로 배치될 확률. 나머지는 배회 상태로 시작.")]
        public float spawnAsleepChance = 0.6f;
        public int xpReward = 5;      // 처치 시 플레이어가 얻는 경험치

        [Header("골드 드랍")]
        [Range(0f, 1f)] public float goldDropChance = 0.5f; // 사망 시 골드를 떨어뜨릴 확률
        public int goldMin = 1;
        public int goldMax = 5;
        public Sprite sprite;         // 없으면 MonsterController가 색 사각형으로 대체

        [Header("특수 능력")]
        [Tooltip("MonsterAbility 에셋 목록. 위에서부터 순서대로 훅이 호출된다.")]
        public System.Collections.Generic.List<MonsterAbility> abilities = new();

        [Header("AI / 행동")]
        public MonsterBehavior behavior = MonsterBehavior.MeleeChaser;
        public int attackRange = 1;      // 원거리 적의 사거리 (Ranged일 때 사용, 체비셰프 거리)
        public Color projectileColor = new Color(0.8f, 0.4f, 1f); // 투사체 색 (스프라이트 없을 때)

        [Header("외형")]
        [Tooltip("스프라이트 크기 배율. 보스는 1.5 정도로 키워서 구분.")]
        public float spriteScale = 1f;
        [Tooltip("스프라이트 색 틴트. 전용 스프라이트가 없는 보스를 일반 몬스터와 구분할 때 사용.")]
        public Color tint = Color.white;

        [Header("보스")]
        [Tooltip("보스 여부. 보스층에만 1마리 배치되고, 살아 있는 동안 계단이 잠긴다.")]
        public bool isBoss = false;

        [Header("애니메이션 (선택)")]
        public Sprite[] idleFrames;
        public Sprite[] walkFrames;
        public Sprite[] attackFrames;
        public float idleFps = 4f;
        public float walkAnimSeconds = 0.25f;
        public float attackAnimSeconds = 0.3f;
    }
}
