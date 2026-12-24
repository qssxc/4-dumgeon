using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 최소 AI: 플레이어가 감지 범위 안에 있으면 다가가고, 인접하면 공격.
    /// 플레이어와 같은 규칙(8방향 이동/공격, 코너 컷팅 금지)을 따른다.
    /// 추적은 Pathfinder(BFS)로 벽을 돌아가고, 경로가 없으면 거리를 줄이는 그리디로 폴백.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class MonsterController : MonoBehaviour, ITurnActor
    {
        private static readonly List<MonsterController> all = new();
        public static IReadOnlyList<MonsterController> All => all;

        [SerializeField] private Color fallbackColor = Color.red;

        public MonsterData Data { get; private set; }
        public Combatant Combatant { get; private set; }
        public Vector2Int GridPosition { get; private set; }
        public bool HasBeenHitByPlayer { get; set; } // 첫 공격 특성(FirstStrike) 판정용

        private DungeonMap map;
        private PlayerController player;
        private SpriteAnimator spriteAnimator;
        private SpriteRenderer spriteRenderer;
        private HealthBar healthBar;
        private HitFlash hitFlash;

        public int Speed => Mathf.RoundToInt(Data.speed * Combatant.Status.SpeedMultiplier); // 둔화 스택만큼 감속
        public float Energy { get; set; }
        public float LastActionTime { get; private set; } = 1f;
        public bool IsAlive => Combatant.IsAlive;
        public bool WaitsForInput => false;

        // ── 인지 상태 ──
        public MonsterState State { get; private set; }
        /// <summary>플레이어를 인지(추적) 중인지. 아니면 플레이어의 공격이 기습이 된다.</summary>
        public bool IsAwareOfPlayer => State == MonsterState.Hunting || State == MonsterState.Fleeing;
        private int fleeTurnsLeft;
        private bool alerted;              // 피격 등으로 경계 중: 다음 발견 판정이 확정 성공
        private Vector2Int? lastKnownPlayerPos; // Hunting 중 마지막으로 본 플레이어 위치
        private Vector2Int? wanderTarget;  // Wandering 목적지

        // ── 특수 능력 지원 ──
        /// <summary>능력(분열/소환 등)이 새 몬스터를 만들 때 쓰는 프리팹. DungeonBootstrap이 설정.</summary>
        public static MonsterController Prefab { get; set; }

        /// <summary>
        /// 이번 층의 일반 몬스터 배율. DungeonBootstrap이 층마다 정하고, 처음 배치·재출현·소환 중
        /// 어느 쪽으로 생기든 Init에서 똑같이 적용된다 (보스 제외).
        /// </summary>
        public static MonsterDepthScaling FloorScaling { get; set; } = new();

        public DungeonMap Map => map;
        public PlayerController Player => player;
        /// <summary>플레이어 시야에 보이는 중인지 (메시지/연출을 보일지 판단용).</summary>
        public bool IsSeenByPlayer => isSeen;

        private readonly Dictionary<MonsterAbility, object> abilityStates = new();

        /// <summary>
        /// 이 몬스터 개체 전용 능력 상태. 능력 에셋은 공유되므로 쿨다운 등은 여기에 둔다.
        /// 처음 요청 시 new T()로 생성.
        /// </summary>
        public T GetAbilityState<T>(MonsterAbility ability) where T : class, new()
        {
            if (abilityStates.TryGetValue(ability, out var s) && s is T typed) return typed;
            var created = new T();
            abilityStates[ability] = created;
            return created;
        }

        /// <summary>능력이 가로챈 행동의 소요 시간 (1 = 표준).</summary>
        public void SetActionTime(float time) => LastActionTime = Mathf.Max(0.1f, time);

        /// <summary>turns 행동 동안 도주. 막다른 곳에 몰리면 다시 맞서 싸운다.</summary>
        public void StartFleeing(int turns)
        {
            if (!IsAlive) return;
            State = MonsterState.Fleeing;
            fleeTurnsLeft = Mathf.Max(1, turns);
            alerted = false;
            lastKnownPlayerPos = player != null ? player.GridPosition : (Vector2Int?)null;
        }

        /// <summary>한 칸 이동(애니메이션 포함). 능력의 OverrideAct에서 사용. 행동 시간은 이동 기준.</summary>
        public IEnumerator StepTo(Vector2Int target) => MoveStep(target);

        /// <summary>즉시 위치 이동 (순간이동/점멸). 설 수 없는 칸이면 false.</summary>
        public bool TeleportTo(Vector2Int target)
        {
            if (!CanStandOn(target)) return false;
            GridPosition = target;
            transform.position = GridUtils.GridToWorld(target);
            return true;
        }

        /// <summary>
        /// 같은 층에 몬스터를 새로 만든다 (분열/소환). 칸이 비어 있지 않거나 프리팹이 없으면 null.
        /// </summary>
        public MonsterController SpawnMonster(MonsterData data, Vector2Int pos, MonsterState state = MonsterState.Hunting)
        {
            if (Prefab == null || data == null || !CanStandOn(pos)) return null;
            var m = Instantiate(Prefab);
            m.Init(data, map, player, pos, state);
            m.SetSeen(isSeen); // 다음 시야 갱신 전까지 부모와 같은 가시성
            return m;
        }

        /// <summary>
        /// initialState가 null이면 data.spawnAsleepChance로 Sleeping/Wandering을 굴린다.
        /// </summary>
        public void Init(MonsterData data, DungeonMap dungeonMap, PlayerController playerRef, Vector2Int startPos,
            MonsterState? initialState = null)
        {
            State = initialState ?? (Random.value < data.spawnAsleepChance ? MonsterState.Sleeping : MonsterState.Wandering);
            Data = data;
            map = dungeonMap;
            player = playerRef;
            GridPosition = startPos;
            var scaling = data.isBoss ? new MonsterDepthScaling() : FloorScaling;
            Combatant = new Combatant(data.monsterName, scaling.ScaleHP(data.maxHP), scaling.ScaleAttack(data.attack), data.defense)
            {
                baseAccuracy = scaling.ScaleAccuracy(data.accuracy),
                baseEvasion = data.evasion,
                critChance = data.critChance,
                critMultiplier = data.critMultiplier,
            };
            transform.position = GridUtils.GridToWorld(startPos);

            spriteRenderer = GetComponent<SpriteRenderer>();
            if (data.sprite != null)
                spriteRenderer.sprite = data.sprite;
            else if (spriteRenderer.sprite == null)
                spriteRenderer.sprite = SpriteUtils.CreateSolidSprite(fallbackColor);
            spriteRenderer.sortingOrder = 4; // 바닥/벽보다 위, 플레이어보다는 아래
            spriteRenderer.color = data.tint;
            transform.localScale = Vector3.one * Mathf.Max(0.1f, data.spriteScale);

            spriteAnimator = GetComponent<SpriteAnimator>(); // 없으면 null - 애니메이션 없이 동작
            if (spriteAnimator != null)
            {
                // 기본 스프라이트를 알려주고, idle 프레임은 조건 없이 적용(없으면 프리팹 루프를 멈추고 기본 스프라이트 유지)
                spriteAnimator.SetBaseSprite(spriteRenderer.sprite);
                spriteAnimator.SetIdleFrames(data.idleFrames, data.idleFps);
            }

            hitFlash = GetComponent<HitFlash>();
            if (hitFlash == null) hitFlash = gameObject.AddComponent<HitFlash>();
            hitFlash.RestColor = data.tint; // Awake 때는 틴트 적용 전이라, 상태이상 색조가 보스 색을 지우지 않게 알려 준다

            // 빙결/독 색조 표시
            var statusVisual = GetComponent<StatusVisual>();
            if (statusVisual == null) statusVisual = gameObject.AddComponent<StatusVisual>();
            statusVisual.Bind(Combatant.Status);

            // 머리 위 체력바 (피해를 입었을 때만 표시)
            healthBar = HealthBar.Create(transform, Combatant, yOffset: 0.6f);

            all.Add(this);
            TurnManager.Instance.Register(this);

            if (data.abilities != null && data.abilities.Count > 0)
            {
                Combatant.SetBonusProviders(
                    () => SumAbilities(a => a.AttackBonus(this)),
                    () => SumAbilities(a => a.DefenseBonus(this)));
                foreach (var a in data.abilities)
                    if (a != null) a.OnSpawn(this);
            }
        }

        private int SumAbilities(System.Func<MonsterAbility, int> f)
        {
            int sum = 0;
            foreach (var a in Data.abilities)
                if (a != null) sum += f(a);
            return sum;
        }

        /// <summary>피격 연출(스프라이트 플래시 + 스케일 펀치). 외부에서 피해를 입힐 때 호출.</summary>
        public void FlashHit() => hitFlash?.Flash();

        private bool isSeen = true; // fog 기준 현재 보이는지. 안 보이면 이동 애니메이션을 건너뛴다.

        /// <summary>fog of war: 시야 밖이면 스프라이트와 체력바를 숨긴다(행동 로직은 계속 돈다).</summary>
        public void SetSeen(bool seen)
        {
            isSeen = seen;
            if (spriteRenderer != null) spriteRenderer.enabled = seen;
            if (healthBar != null) healthBar.ForceHidden = !seen;
        }

        public static MonsterController FindAt(Vector2Int pos)
        {
            foreach (var m in all)
                if (m.IsAlive && m.GridPosition == pos)
                    return m;
            return null;
        }

        /// <summary>
        /// 행동 1회. 걸린 시간은 행동 종류에 따라 LastActionTime에 남긴다
        /// (이동 = 1/moveSpeed, 공격 = attackDelay, 그 외 = 1). TurnManager가 그만큼 에너지를 차감.
        /// </summary>
        public IEnumerator TakeTurn(TurnManager manager)
        {
            LastActionTime = 1f;
            // 빙결/마비: 이번 행동을 건너뛴다. 맹독은 행동 불가여도 돈다.
            if (!Combatant.Status.ConsumeIncapacitatedTurn())
            {
                if (!IsAlive || player == null || !player.Combatant.IsAlive) yield break;
                yield return StartCoroutine(DecideAndAct());
            }

            TickVenom();
            Combatant.Status.TickTimers();
        }

        /// <summary>맹독 상태면 피해 1회 적용 (자기 행동이 끝날 때마다). 처치 보상은 맹독을 건 쪽에 귀속.</summary>
        private void TickVenom()
        {
            if (!IsAlive) return;
            int dmg = Combatant.Status.TickVenom(out var source);
            if (dmg > 0) TakeDamage(dmg, source);
        }

        private float MoveTime => 1f / Mathf.Max(0.1f, Data.moveSpeed);
        private float AttackTime => Mathf.Max(0.1f, Data.attackDelay);

        /// <summary>
        /// 한 번의 행동. 인지 상태(Sleeping/Wandering/Hunting)에 따라 분기하고,
        /// Hunting 중 플레이어가 보이면 behavior에 따라 공격/접근한다.
        /// </summary>
        private IEnumerator DecideAndAct()
        {
            // 특수 능력이 이번 행동을 가로채면 그것만 수행 (기 모으기, 소환, 순간이동 등)
            if (Data.abilities != null)
            {
                foreach (var a in Data.abilities)
                {
                    if (a == null) continue;
                    var routine = a.OverrideAct(this);
                    if (routine != null)
                    {
                        yield return StartCoroutine(routine);
                        yield break;
                    }
                }
            }

            // 이미 추적 중이면 시야 거리에 여유를 줘서, 감지 거리 경계에서 바로 놓치지 않게 한다.
            bool canSee = CanSeePlayer(State == MonsterState.Hunting ? Data.detectRange + huntingSightBonus : Data.detectRange);
            int dist = GridUtils.ChebyshevDistance(GridPosition, player.GridPosition);

            switch (State)
            {
                case MonsterState.Sleeping:
                    // 깨어나는 데 행동 하나를 쓴다 (픽셀던전과 동일).
                    if (canSee && (alerted || Roll(dist + player.Stealth)))
                        Notice();
                    yield break;

                case MonsterState.Wandering:
                    if (canSee && (alerted || Roll(dist / 2 + player.Stealth)))
                    {
                        Notice();
                        break; // 발견한 행동에 바로 추적/공격 (아래 Hunting 처리로)
                    }
                    yield return StartCoroutine(WanderStep());
                    yield break;

                case MonsterState.Fleeing:
                    if (fleeTurnsLeft-- > 0 && TryFindRetreat(out var away))
                    {
                        yield return StartCoroutine(MoveStep(away));
                        yield break;
                    }
                    // 도주 시간이 끝났거나 막다른 곳 → 다시 추적 (이번 행동에 바로 맞서 싸움)
                    State = MonsterState.Hunting;
                    fleeTurnsLeft = 0;
                    break;
            }

            // ── Hunting ──
            if (!canSee)
            {
                // 놓침: 마지막 목격 위치까지 가 보고, 거기서도 못 찾거나 길이 없으면 배회로 복귀.
                if (lastKnownPlayerPos is Vector2Int last && last != GridPosition
                    && TryStepToward(last, out var next))
                {
                    yield return StartCoroutine(MoveStep(next));
                }
                else
                {
                    LoseTrack();
                }
                yield break;
            }

            lastKnownPlayerPos = player.GridPosition;
            switch (Data.behavior)
            {
                case MonsterBehavior.Ranged:
                    yield return StartCoroutine(ActRanged());
                    break;
                case MonsterBehavior.Flee:
                    yield return StartCoroutine(ActFlee());
                    break;
                default:
                    yield return StartCoroutine(ActMelee());
                    break;
            }
        }

        // ── 인지 ───────────────────────────────────────────────────────────

        [SerializeField] private int huntingSightBonus = 3; // 추적 중일 때 시야 거리 추가분

        /// <summary>range 안이고 벽에 가리지 않으면 true (체비셰프 거리, 플레이어 FOV와 같은 규칙).</summary>
        private bool CanSeePlayer(int range)
        {
            if (player.Combatant.Status.IsInvisible) return false; // 투명: 발견도 추적 유지도 못 한다
            int dist = GridUtils.ChebyshevDistance(GridPosition, player.GridPosition);
            if (dist > range) return false;
            return GridUtils.HasLineOfSight(map, GridPosition, player.GridPosition);
        }

        /// <summary>1/n 확률 판정 (n &lt;= 1이면 항상 성공).</summary>
        private static bool Roll(int n) => Random.Range(0, Mathf.Max(1, n)) == 0;

        /// <summary>플레이어를 발견 → Hunting.</summary>
        public void Notice()
        {
            bool wasSleeping = State == MonsterState.Sleeping;
            State = MonsterState.Hunting;
            alerted = false;
            wanderTarget = null;
            lastKnownPlayerPos = player.GridPosition;

            if (isSeen)
                MessageLog.Post(wasSleeping
                    ? $"{Combatant.displayName}이(가) 잠에서 깨어 당신을 발견했다!"
                    : $"{Combatant.displayName}이(가) 당신을 발견했다!", MessageLog.Bad);
        }

        /// <summary>추적 중 플레이어를 놓침 → 마지막 목격 위치 주변을 배회.</summary>
        private void LoseTrack()
        {
            State = MonsterState.Wandering;
            wanderTarget = null;
            lastKnownPlayerPos = null;
        }

        /// <summary>
        /// 피격 등으로 경계. 잠들어 있었으면 배회로 바뀌고, 다음 행동에 플레이어가 보이면 확정 발견.
        /// investigate가 주어지면(플레이어가 촉발한 피해 등) 그 위치를 살피러 간다.
        /// </summary>
        public void Alert(Vector2Int? investigate = null)
        {
            if (IsAwareOfPlayer) return;
            State = MonsterState.Wandering;
            alerted = true;
            if (investigate != null) wanderTarget = investigate;
        }

        // ── 근접(기본): 인접하면 공격, 아니면 다가감 ─────────────────────────
        private IEnumerator ActMelee()
        {
            if (IsAdjacentToPlayer())
            {
                yield return StartCoroutine(MeleeAttack());
                yield break;
            }
            yield return StartCoroutine(StepToward());
        }

        // ── 원거리: 사거리+시야 확보 시 투사체(바로 옆이어도 쏨), 아니면 접근 ───
        private IEnumerator ActRanged()
        {
            bool inRange = GridUtils.ChebyshevDistance(GridPosition, player.GridPosition) <= Data.attackRange;
            bool los = GridUtils.HasLineOfSight(map, GridPosition, player.GridPosition);

            if (inRange && los)
            {
                yield return StartCoroutine(RangedAttack());
                yield break;
            }

            // 사거리 밖이거나 시야가 막힘 -> 쏠 수 있는 위치로 접근
            yield return StartCoroutine(StepToward());
        }

        // ── 도망: 플레이어에게서 멀어지는 칸으로 이동, 궁지에 몰리면 반격 ──────
        // Flee 몬스터의 기본 행동.
        private IEnumerator ActFlee()
        {
            if (TryFindRetreat(out Vector2Int retreat))
            {
                yield return StartCoroutine(MoveStep(retreat));
                yield break;
            }

            // 물러날 곳이 없음 -> 인접해 있으면 어쩔 수 없이 근접 공격, 아니면 제자리 대기.
            if (IsAdjacentToPlayer())
                yield return StartCoroutine(MeleeAttack());
        }

        // ── 공통 행동 ──────────────────────────────────────────────────────

        /// <summary>인접한 플레이어를 근접 공격.</summary>
        private IEnumerator MeleeAttack()
        {
            LastActionTime = AttackTime;
            UpdateFacing(player.GridPosition - GridPosition);

            // 플레이어 쪽으로 살짝 돌진(bump)
            yield return StartCoroutine(BumpToward(player.GridPosition - GridPosition));

            if (spriteAnimator != null && Data.attackFrames != null && Data.attackFrames.Length > 0)
                yield return StartCoroutine(spriteAnimator.PlayOnce(Data.attackFrames, Data.attackAnimSeconds));

            var result = CombatResolver.Resolve(Combatant, player.Combatant);
            if (result.didHit)
            {
                if (result.isCrit)
                    MessageLog.Post($"{Combatant.displayName}의 치명타! {result.damage} 피해", MessageLog.Bad);
                player.TakeDamage(result.damage, DamageSource.Melee(this));
                DispatchAttackHit(result, ranged: false);
                Debug.Log($"{Combatant.displayName}이(가) 플레이어에게 {result.damage} 데미지!{(result.isCrit ? " (치명타)" : "")}");
            }
            else
            {
                Debug.Log($"{Combatant.displayName}의 공격이 빗나감");
            }
        }

        /// <summary>원거리 공격: 투사체를 날린 뒤 데미지 적용.</summary>
        private IEnumerator RangedAttack()
        {
            LastActionTime = AttackTime;
            UpdateFacing(player.GridPosition - GridPosition);

            if (spriteAnimator != null && Data.attackFrames != null && Data.attackFrames.Length > 0)
                yield return StartCoroutine(spriteAnimator.PlayOnce(Data.attackFrames, Data.attackAnimSeconds));

            // 투사체가 날아가는 연출(도착하면 데미지)
            yield return StartCoroutine(FireProjectile(GridPosition, player.GridPosition));

            var result = CombatResolver.Resolve(Combatant, player.Combatant);
            if (result.didHit)
            {
                if (result.isCrit)
                    MessageLog.Post($"{Combatant.displayName}의 치명타! {result.damage} 피해", MessageLog.Bad);
                player.TakeDamage(result.damage, DamageSource.Ranged(this));
                DispatchAttackHit(result, ranged: true);
                Debug.Log($"{Combatant.displayName}이(가) 원거리로 플레이어에게 {result.damage} 데미지!");
            }
            else
            {
                Debug.Log($"{Combatant.displayName}의 원거리 공격이 빗나감");
            }
        }

        /// <summary>작은 사각형 투사체를 from->to 월드 좌표로 날리는 간단한 연출.</summary>
        private IEnumerator FireProjectile(Vector2Int from, Vector2Int to)
        {
            var go = new GameObject("MonsterProjectile", typeof(SpriteRenderer));
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = SpriteUtils.CreateSolidSprite(Data.projectileColor);
            sr.sortingOrder = 6; // 몬스터/플레이어 위로 보이게
            go.transform.localScale = Vector3.one * 0.3f;

            Vector3 start = GridUtils.GridToWorld(from);
            Vector3 end = GridUtils.GridToWorld(to);
            go.transform.position = start;

            float duration = 0.18f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                go.transform.position = Vector3.Lerp(start, end, t / duration);
                yield return null;
            }
            Destroy(go);
        }

        /// <summary>
        /// 플레이어와 공격 가능한 인접 상태인지 (8방향, 플레이어와 동일 규칙).
        /// 대각선이라도 양옆이 모두 벽이면(코너) 공격할 수 없다.
        /// </summary>
        private bool IsAdjacentToPlayer()
        {
            if (GridUtils.ChebyshevDistance(GridPosition, player.GridPosition) != 1) return false;
            return !GridUtils.IsDiagonalBlocked(map, GridPosition, player.GridPosition - GridPosition);
        }

        /// <summary>
        /// 플레이어 쪽으로 한 칸 이동. BFS 경로(다른 몬스터는 우회)의 첫 칸으로 가고,
        /// 경로가 없으면(몬스터에 완전히 막힘 등) 거리를 줄이는 그리디 이동으로 폴백.
        /// </summary>
        private IEnumerator StepToward()
        {
            if (TryStepToward(player.GridPosition, out var next))
                yield return StartCoroutine(MoveStep(next));
        }

        /// <summary>
        /// goal 쪽으로 갈 다음 한 칸을 구한다. BFS 경로(다른 몬스터는 우회)의 첫 칸,
        /// 없으면 거리를 줄이는 그리디 칸. 한 칸도 가까워질 수 없으면 false.
        /// </summary>
        private bool TryStepToward(Vector2Int goal, out Vector2Int next)
        {
            next = GridPosition;

            var path = Pathfinder.FindPath(map, GridPosition, goal,
                t => t != GridPosition && FindAt(t) != null);
            if (path != null && path.Count > 0 && CanStepTo(path[0]))
            {
                next = path[0];
                return true;
            }

            int bestDist = GridUtils.ChebyshevDistance(GridPosition, goal);
            int bestManhattan = GridUtils.ManhattanDistance(GridPosition, goal);
            foreach (var dir in GridUtils.Directions8)
            {
                Vector2Int candidate = GridPosition + dir;
                if (!CanStepTo(candidate)) continue;

                int d = GridUtils.ChebyshevDistance(candidate, goal);
                int m = GridUtils.ManhattanDistance(candidate, goal);
                if (d < bestDist || (d == bestDist && m < bestManhattan))
                {
                    bestDist = d;
                    bestManhattan = m;
                    next = candidate;
                }
            }
            return next != GridPosition;
        }

        /// <summary>플레이어에게서 멀어지는 칸을 찾는다(도망). 찾으면 true.</summary>
        private bool TryFindRetreat(out Vector2Int result)
        {
            int curDist = GridUtils.ChebyshevDistance(GridPosition, player.GridPosition);
            int bestDist = curDist;
            result = GridPosition;

            foreach (var dir in GridUtils.Directions8)
            {
                Vector2Int candidate = GridPosition + dir;
                if (!CanStepTo(candidate)) continue;

                int d = GridUtils.ChebyshevDistance(candidate, player.GridPosition);
                if (d > bestDist)
                {
                    bestDist = d;
                    result = candidate;
                }
            }
            return result != GridPosition;
        }

        /// <summary>해당 칸으로 실제 이동(애니메이션 포함).</summary>
        private IEnumerator MoveStep(Vector2Int target)
        {
            LastActionTime = MoveTime;
            UpdateFacing(target - GridPosition);
            if (spriteAnimator != null && Data.walkFrames != null && Data.walkFrames.Length > 0)
                StartCoroutine(spriteAnimator.PlayOnce(Data.walkFrames, Data.walkAnimSeconds));
            GridPosition = target;
            yield return StartCoroutine(AnimateMoveTo(target));
        }

        /// <summary>그 칸에 설 수 있는지(벽 아님 + 다른 몬스터 없음 + 플레이어 칸 아님).</summary>
        private bool CanStandOn(Vector2Int pos)
        {
            if (!map.IsWalkable(pos)) return false;
            if (FindAt(pos) != null) return false;
            if (pos == player.GridPosition) return false;
            return true;
        }

        /// <summary>현재 위치에서 한 칸 이동 가능한지 (설 수 있음 + 대각선 코너 컷팅 아님).</summary>
        private bool CanStepTo(Vector2Int pos)
        {
            if (!CanStandOn(pos)) return false;
            return !GridUtils.IsDiagonalBlocked(map, GridPosition, pos - GridPosition);
        }

        [SerializeField] private int wanderTargetRadius = 10; // 배회 목적지를 고르는 반경(체비셰프)

        /// <summary>
        /// 배회: 목적지를 하나 정해 경로를 따라 걷고, 도착하거나 막히면 새 목적지를 고른다
        /// (픽셀던전 WANDERING과 동일 - 한 칸씩 랜덤으로 떠는 대신 방을 오간다).
        /// </summary>
        private IEnumerator WanderStep()
        {
            if (wanderTarget == null || wanderTarget.Value == GridPosition)
                wanderTarget = PickWanderTarget();
            if (wanderTarget == null) yield break;

            if (TryStepToward(wanderTarget.Value, out var next))
                yield return StartCoroutine(MoveStep(next));
            else
                wanderTarget = null; // 막힘 - 다음 행동에 다른 목적지
        }

        private Vector2Int? PickWanderTarget()
        {
            var candidates = new List<Vector2Int>();
            foreach (var t in map.GetAllWalkableTiles())
            {
                int d = GridUtils.ChebyshevDistance(GridPosition, t);
                if (d > 0 && d <= wanderTargetRadius) candidates.Add(t);
            }
            if (candidates.Count == 0) return null;
            return candidates[Random.Range(0, candidates.Count)];
        }

        /// <summary>이동/공격 방향에 따라 스프라이트 좌우 뒤집기 (좌우 성분 있을 때만).</summary>
        private void UpdateFacing(Vector2Int dir)
        {
            if (dir.x == 0) return;
            spriteRenderer.flipX = dir.x < 0;
        }

        private IEnumerator AnimateMoveTo(Vector2Int gridPos)
        {
            Vector3 endPos = GridUtils.GridToWorld(gridPos);

            // 화면 밖(안 보이는) 몬스터는 애니메이션을 기다리지 않고 즉시 이동 -
            // 턴당 '이동 후 멈추는 시간'을 크게 줄여준다(안 보이는 적을 기다릴 이유가 없음).
            if (!isSeen)
            {
                transform.position = endPos;
                yield break;
            }

            Vector3 startPos = transform.position;
            float duration = 0.05f; // 0.15 → 0.05 (약 3배 빠르게)
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(startPos, endPos, t / duration);
                yield return null;
            }
            transform.position = endPos;
        }

        /// <summary>공격 시 대상 방향으로 살짝 나갔다 돌아오는 돌진 모션(타격감).</summary>
        private IEnumerator BumpToward(Vector2Int dir)
        {
            Vector3 start = transform.position;
            Vector3 peak = start + ((Vector3)(Vector2)dir).normalized * 0.28f;
            float half = 0.06f;

            float t = 0f;
            while (t < half) { t += Time.deltaTime; transform.position = Vector3.Lerp(start, peak, t / half); yield return null; }
            t = 0f;
            while (t < half) { t += Time.deltaTime; transform.position = Vector3.Lerp(peak, start, t / half); yield return null; }
            transform.position = start;
        }

        /// <summary>
        /// 모든 피해의 단일 진입점(근접/원거리/화염/함정/독...). 피해 적용 → 연출 →
        /// DamageEvents 발행 → 사망 시 정리. 처치 보상은 여기서 주지 않고
        /// DamageEvents.Killed 구독자(플레이어)가 source.Instigator를 보고 처리한다.
        /// </summary>
        public void TakeDamage(int amount, DamageSource source)
        {
            if (!IsAlive) return; // 이미 죽은(파괴 대기 중) 몬스터에 중복 처치 방지

            // 능력의 피해 보정 (저항/면역/보호막) - 순서대로 체인
            if (Data.abilities != null)
                foreach (var a in Data.abilities)
                    if (a != null) amount = Mathf.Max(0, a.ModifyIncomingDamage(this, amount, source));

            Combatant.TakeDamage(amount);
            hitFlash?.Flash();
            Debug.Log($"{Combatant.displayName}이(가) {amount} 데미지 ({source.Kind})");

            bool killed = !Combatant.IsAlive;
            DamageEvents.Raise(new DamageEvent(this, amount, source, killed));

            if (killed)
            {
                // 사망 능력(폭발 등)은 파괴 전에 - 위치/데이터가 아직 유효하다
                if (Data.abilities != null)
                    foreach (var a in Data.abilities)
                        if (a != null) a.OnDeath(this, source);
                Die();
                return;
            }

            if (Data.abilities != null)
                foreach (var a in Data.abilities)
                    if (a != null) a.OnDamaged(this, amount, source);
            if (IsAlive) Alert(source.IsFromPlayer && player != null ? player.GridPosition : (Vector2Int?)null); // 맞으면 깨어나 경계 (다음 행동에 보이면 확정 발견)
        }

        private void DispatchAttackHit(in CombatResult result, bool ranged)
        {
            if (Data.abilities == null || player == null) return;
            foreach (var a in Data.abilities)
                if (a != null) a.OnAttackHit(this, player, result, ranged);
        }

        public void Die()
        {
            DropGold();
            Destroy(gameObject); // 실제 정리는 OnDestroy()에서 일괄 처리 (중복 방지)
        }

        /// <summary>사망 원인과 무관하게 MonsterData의 드랍 확률/범위대로 제자리에 골드를 떨군다.</summary>
        private void DropGold()
        {
            if (Data == null || Data.goldMax <= 0 || Random.value >= Data.goldDropChance) return;
            int lo = Mathf.Max(0, Mathf.Min(Data.goldMin, Data.goldMax));
            int amount = Random.Range(lo, Data.goldMax + 1);
            GoldPickup.Spawn(GridPosition, amount);
        }

        private void OnDestroy()
        {
            all.Remove(this);
            TurnManager.Instance?.Unregister(this); // Destroy()로 직접 없앨 때도 등록이 안 남도록
        }

        /// <summary>레벨 전환 시 현재 층의 몬스터를 전부 정리할 때 사용.</summary>
        public static void DestroyAll()
        {
            // 순회 중 리스트가 변경되므로 복사본으로 순회
            foreach (var monster in new List<MonsterController>(all))
                Destroy(monster.gameObject);
        }
    }
}
