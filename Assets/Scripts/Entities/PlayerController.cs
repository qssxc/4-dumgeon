using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DungeonCore
{
    /// <summary>
    /// 플레이어 입력을 받아서 "액션"으로 변환하고, TurnManager에게 턴 처리를 요청한다.
    /// 실제 이동/공격 실행은 TakeTurn()에서 일어난다 (입력 시점과 실행 시점을 분리).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class PlayerController : MonoBehaviour, ITurnActor
    {
        [SerializeField] private int maxHP = 20;
        [SerializeField] private int attack = 5;
        [SerializeField] private int defense = 2;

        [Header("전투 판정")]
        [SerializeField] private int accuracy = 10;
        [SerializeField] private int evasion = 3;
        [SerializeField, Range(0f, 1f)] private float critChance = 0.05f;
        [SerializeField] private float critMultiplier = 1.5f;
        [Tooltip("레벨업마다 정확도/회피 증가량 (픽셀던전은 각 +1).")]
        [SerializeField] private int accuracyPerLevel = 1;
        [SerializeField] private int evasionPerLevel = 1;
        [SerializeField] private float moveAnimSeconds = 0.05f; // 이동 1칸 애니메이션 시간. 작을수록 빠릿함.
        [SerializeField] private Color fallbackColor = Color.cyan;
        [Header("애니메이션 타이밍")]
        [SerializeField] private float walkAnimSeconds = 0.25f;   // 걷기 프레임 재생 시간 (이동 연출과 별개, 늘리면 느려짐)
        [SerializeField] private float attackAnimSeconds = 0.3f;  // 공격 프레임 재생 시간

        // 외형/애니메이션 프레임은 CharacterClassData로부터 주입받음 (클래스마다 다르므로)
        private Sprite[] walkFrames;
        private Sprite[] attackFrames;

        private SpriteAnimator spriteAnimator;
        private HitFlash hitFlash;
        private ThrowTargeting throwTargeting;
        private TalentScreen talentScreen;

        [Header("클릭 이동")]
        [Tooltip("자동 이동 중, 이 반경 안에 몬스터가 들어오면 안전을 위해 멈춘다.")]
        [SerializeField] private int autoMoveAlertRadius = 4;

        [Header("은신")]
        [Tooltip("몬스터 발견 판정의 분모에 더해진다. 높을수록 몰래 지나가기 쉽다 (픽셀던전 기본 1).")]
        [SerializeField] private int stealth = 1;
        public int Stealth => stealth;
        private readonly System.Collections.Generic.Queue<Vector2Int> autoPath = new(); // 클릭 목적지까지의 남은 경로

        /// <summary>상호작용 키(E)를 눌렀을 때 발생. 계단 등은 이 이벤트를 구독해서 처리.</summary>
        public event Action OnInteractPressed;

        /// <summary>플레이어가 사망했을 때 한 번 발생. 게임오버 처리가 구독.</summary>
        public event Action OnDied;
        private bool isDead;

        /// <summary>개발용 무적 모드. 콘솔에서 토글. 켜지면 데미지를 받지 않음.</summary>
        public bool GodMode { get; set; }

        public Combatant Combatant { get; private set; }
        public Vector2Int GridPosition { get; private set; }
        public Inventory Inventory { get; private set; }
        public Equipment Equipment { get; private set; }
        public Progression Progression { get; private set; }
        public TalentSet Talents { get; private set; }
        private CharacterClassData appliedClass; // 특성 목록 등을 Init에서 쓰기 위해 보관

        [SerializeField] private int hpPerLevel = 3; // 레벨업 시 최대 체력 증가량

        [Header("포만감")]
        [SerializeField] private HungerSettings hungerSettings = new();
        public Hunger Hunger { get; private set; }

        [Header("자연 회복")]
        [Tooltip("이 턴(행동)마다 한 번 회복. 0 이하면 자연 회복 없음.")]
        [SerializeField] private int regenInterval = 10;
        [Tooltip("한 번에 회복하는 체력.")]
        [SerializeField] private int regenAmount = 1;
        private int regenCounter;

        [Header("골드")]
        [SerializeField] private int startingGold = 0;
        public Wallet Wallet { get; private set; }

        private DungeonMap map;
        private Vector2Int stairsPosition; // 이번 층의 계단 칸 (버린 아이템이 계단을 덮지 않도록)

        // 대기 중인 액션 (입력 시점에 결정, TakeTurn에서 실행)
        private enum ActionType { None, Move, Attack, UseItem, Throw, Unlock, Wait, Drop }
        private ActionType pendingAction = ActionType.None;
        private Vector2Int pendingTarget;
        private Vector2Int pendingMoveDir;  // 이동/공격 방향 (좌우 플립용)
        private ItemInstance pendingUseItem;     // 사용할 아이템 (인덱스가 아니라 인스턴스로 - 대상 선택 중 순서가 바뀌어도 안전)
        private ItemInstance pendingUseTarget;   // 주문서 대상 아이템 (취소했으면 null)
        private InventoryScreen inventoryScreen; // 주문서 대상 선택 UI
        private ItemInstance pendingThrowItem;   // 던질 아이템 (조준 확정 시 결정)
        private Vector2Int pendingThrowTarget;   // 던질 목표 타일
        private ItemInstance pendingDropItem;    // 버릴 아이템

        // --- ITurnActor ---
        public int Speed => Mathf.RoundToInt((100 + (Combatant?.SpeedBonus ?? 0) + (Talents?.SpeedBonus ?? 0))
                                             * (Combatant?.Status.SpeedMultiplier ?? 1f)); // 둔화 스택만큼 감속
        public float Energy { get; set; }
        public float LastActionTime => 1f; // 플레이어 행동은 모두 표준 시간 (속도는 Speed/신속으로 조절)
        public bool IsAlive => Combatant.IsAlive;
        public bool WaitsForInput => true;

        /// <summary>
        /// 선택된 캐릭터 클래스의 외형(스프라이트/애니메이션)을 플레이어에 적용.
        /// Init() 전에 호출해야 한다 (보통 DungeonBootstrap이 플레이어 생성 직후 호출).
        /// classData가 null이면 아무 것도 안 하고 기존 외형/색 사각형으로 동작.
        /// </summary>
        public void ApplyClass(CharacterClassData classData)
        {
            if (classData == null) return;
            appliedClass = classData; // Init에서 특성 세트 구성에 사용

            walkFrames = classData.walkFrames;
            attackFrames = classData.attackFrames;

            // 정지 시 보여줄 스프라이트 결정: baseSprite가 없으면 idle/walk 첫 프레임으로 폴백.
            // (baseSprite를 비우고 애니메이션 프레임만 채운 캐릭터도 생성 즉시 올바른 이미지가 뜨도록)
            Sprite restSprite = classData.baseSprite;
            if (restSprite == null && classData.idleFrames != null && classData.idleFrames.Length > 0)
                restSprite = classData.idleFrames[0];
            if (restSprite == null && classData.walkFrames != null && classData.walkFrames.Length > 0)
                restSprite = classData.walkFrames[0];

            var spriteRenderer = GetComponent<SpriteRenderer>();
            if (restSprite != null)
                spriteRenderer.sprite = restSprite;

            var animator = GetComponent<SpriteAnimator>();
            if (animator != null)
            {
                // 기본 스프라이트를 먼저 알려주고(프리팹 idle 루프가 덮어쓰지 않도록),
                // idle 프레임은 조건 없이 적용한다(없으면 내부에서 루프를 멈추고 기본 스프라이트로 복귀).
                animator.SetBaseSprite(restSprite);
                animator.SetIdleFrames(classData.idleFrames, classData.idleFps);
            }

            // 나중에 스탯도 반영하려면 여기서 classData.startingHP 등을 사용
        }

        public void Init(DungeonMap dungeonMap, Vector2Int startPos, Vector2Int stairsPos)
        {
            map = dungeonMap;
            stairsPosition = stairsPos;
            GridPosition = startPos;
            transform.position = GridUtils.GridToWorld(startPos);

            // Init()은 층 이동 시에도 다시 호출됨 - Combatant/Inventory/Equipment는 런 전체에
            // 걸쳐 유지돼야 하므로 최초 1회만 생성 (안 그러면 층마다 체력/소지품이 초기화됨)
            if (Equipment == null)
                Equipment = new Equipment();
            if (Combatant == null)
            {
                Combatant = new Combatant("Player", maxHP, attack, defense)
                {
                    baseAccuracy = accuracy,
                    baseEvasion = evasion,
                    critChance = critChance,
                    critMultiplier = critMultiplier,
                };
                // 장비 + 특성 보너스를 함께 합산 (Talents는 아래에서 생성되므로 null 방어)
                Combatant.SetBonusProviders(
                    () => Equipment.TotalAttackBonus + (Talents?.AttackBonus ?? 0),
                    () => Equipment.TotalDefenseBonus + (Talents?.DefenseBonus ?? 0));
            }
            if (Inventory == null)
                Inventory = new Inventory();
            if (Progression == null)
            {
                Progression = new Progression();
                Progression.OnLevelUp += HandleLevelUp;
                DamageEvents.Killed += HandleKill; // 직접/간접 처치 보상 (최초 1회 구독, OnDestroy에서 해제)
            }
            if (Hunger == null)
            {
                Hunger = new Hunger(hungerSettings);
                Hunger.OnStateChanged += HandleHungerStateChanged;
                Hunger.OnStarveDamage += amount => TakeDamage(amount, new DamageSource(null, DamageKind.Hunger));
            }
            if (Wallet == null)
                Wallet = new Wallet(startingGold);
            if (Talents == null)
                Talents = new TalentSet(appliedClass != null ? appliedClass.talents : null, this, Progression);

            var spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer.sprite == null)
                spriteRenderer.sprite = SpriteUtils.CreateSolidSprite(fallbackColor);
            spriteRenderer.sortingOrder = 5; // 바닥/벽보다 항상 위에 그려지도록

            spriteAnimator = GetComponent<SpriteAnimator>(); // 없으면 null - 애니메이션 없이 동작

            hitFlash = GetComponent<HitFlash>();
            if (hitFlash == null) hitFlash = gameObject.AddComponent<HitFlash>();

            // 빙결/독 색조 표시 (HitFlash의 평상시 색을 바꾸는 방식)
            var statusVisual = GetComponent<StatusVisual>();
            if (statusVisual == null) statusVisual = gameObject.AddComponent<StatusVisual>();
            statusVisual.Bind(Combatant.Status);
            Combatant.Status.Expired -= OnStatusExpired; // Init이 다시 불려도 중복 구독 안 되게
            Combatant.Status.Expired += OnStatusExpired;

            throwTargeting = GetComponent<ThrowTargeting>();
            if (throwTargeting == null) throwTargeting = gameObject.AddComponent<ThrowTargeting>();

            inventoryScreen = GetComponent<InventoryScreen>(); // DungeonBootstrap이 Init 전에 붙여둠
            talentScreen = GetComponent<TalentScreen>();

            TurnManager.Instance.Register(this);
        }

        private void Update()
        {
            // 대기 키는 턴이 처리되는 중에도 읽는다 - 자동 이동 중에 눌러도 멈출 수 있게 (대기할 수 있는지는 TryWait이 판단)
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                TryWait();
                return;
            }

            if (!CanTakeInput()) return;

            // 얼었거나 마비면 입력을 받지 않고 그대로 턴을 흘려보낸다 (TakeTurn에서 1턴 소모)
            if (Combatant.Status.IsIncapacitated)
            {
                autoPath.Clear();
                pendingAction = ActionType.None;
                TurnManager.Instance.RequestProcessTurn();
                return;
            }

            // 인벤토리/특성 창이나 콘솔이 열려 있으면 그 화면이 키를 쓰므로 게임 조작은 막는다 (자동 이동도 중단)
            if (IsScreenOpen)
            {
                autoPath.Clear();
                return;
            }

            // 상호작용(계단 등)은 턴을 소모하는 이동/공격과 별개로 취급
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                // 상점 상품 위라면 구매가 우선, 아니면 계단 등 외부 상호작용
                if (!TryBuyAt(GridPosition))
                    OnInteractPressed?.Invoke();
            }

            int itemSlot = ReadItemSlotInput();
            if (itemSlot >= 0)
            {
                bool throwMode = Keyboard.current != null &&
                    (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);

                if (throwMode)
                    TryThrowItem(itemSlot);
                else
                    TryUseItem(itemSlot);
                return; // 같은 프레임에 이동 입력까지 처리하지 않도록
            }

            // 키보드 이동(홀드) - 누르는 즉시 자동 이동을 취소하고 수동 조작 우선
            Vector2Int dir = ReadDirectionInput();
            if (dir != Vector2Int.zero)
            {
                autoPath.Clear();
                TryDecideAction(dir);
                return;
            }

            // 좌클릭: 클릭한 타일까지의 경로를 계산해 자동 이동 시작 (UI 위 클릭은 무시)
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !IsPointerOverUI())
                HandleClickToMove();

            // 자동 이동 경로가 있으면 한 칸 진행
            StepAutoMove();
        }

        /// <summary>새 행동을 받을 수 있는 때인지. 키 입력(Update), 대기 버튼(TryWait), 버리기(RequestDropItem)가 같은 조건을 쓴다.</summary>
        private bool CanTakeInput()
        {
            if (isDead) return false; // 사망하면 입력을 받지 않음
            if (PauseMenu.IsOpen) return false; // 일시정지 중에는 입력 차단
            if (GameOverUI.IsShowing) return false; // 클리어 화면 등이 떠 있으면 입력 차단
            if (TurnManager.Instance == null) return false;
            if (TurnManager.Instance.State != TurnState.WaitingForPlayerInput) return false;

            // 조준 모드 중에는 이동/사용 입력을 막음 (ThrowTargeting이 마우스 입력을 처리)
            if (throwTargeting != null && throwTargeting.IsAiming) return false;

            // 주문서 대상 선택 중에도 막음 (InventoryScreen이 키보드/클릭을 처리)
            return !InventoryScreen.IsSelecting;
        }

        /// <summary>
        /// 제자리에서 한 턴을 보낸다 (스페이스 키와 대기 버튼 공통). 자동 이동 중이었으면 그 자리에 멈춘다.
        /// 턴 처리 중이거나 다른 화면이 열려 있는 등 지금 행동할 수 없으면 턴을 쓰지 않고 false.
        /// </summary>
        public bool TryWait()
        {
            autoPath.Clear();
            if (!CanTakeInput() || IsScreenOpen || Combatant.Status.IsIncapacitated) return false;

            pendingAction = ActionType.Wait;
            TurnManager.Instance.RequestProcessTurn();
            return true;
        }

        /// <summary>키 입력을 가져가는 화면(인벤토리, 특성, 개발 콘솔)이 열려 있는지.</summary>
        private bool IsScreenOpen =>
            DevConsole.IsOpen
            || (inventoryScreen != null && inventoryScreen.IsOpen)
            || (talentScreen != null && talentScreen.IsOpen);

        /// <summary>마우스가 버튼이나 창 같은 UI 위에 있는지 (이때의 클릭은 타일을 누른 것이 아니다).</summary>
        public static bool IsPointerOverUI()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        /// <summary>클릭한 타일로 가는 경로를 계산해 autoPath에 담는다.</summary>
        private void HandleClickToMove()
        {
            var cam = Camera.main;
            if (cam == null || map == null) return;

            Vector3 world = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            Vector2Int goal = GridUtils.WorldToGrid(world);

            autoPath.Clear();
            if (goal == GridPosition) return;

            // 목적지에 몬스터가 있으면(또는 못 걷는 칸이면) 무시 - 자동 이동은 전투로 돌진하지 않음
            if (!map.IsWalkable(goal) || MonsterController.FindAt(goal) != null) return;

            var path = Pathfinder.FindPath(map, GridPosition, goal, t => MonsterController.FindAt(t) != null);
            if (path == null) return;

            foreach (var step in path)
                autoPath.Enqueue(step);
        }

        /// <summary>자동 이동 경로를 한 칸 소비. 몬스터가 근처에 있거나 길이 막히면 중단.</summary>
        private void StepAutoMove()
        {
            if (autoPath.Count == 0) return;

            // 안전장치: 근처에 몬스터가 있으면 멈춘다(블라인드 돌진 방지)
            if (MonsterNearby(autoMoveAlertRadius))
            {
                autoPath.Clear();
                return;
            }

            Vector2Int next = autoPath.Peek();
            Vector2Int dir = next - GridPosition;

            // 다음 칸이 막혔으면(몬스터가 들어왔거나 등) 중단
            if (!map.IsWalkable(next) || MonsterController.FindAt(next) != null
                || GridUtils.IsDiagonalBlocked(map, GridPosition, dir))
            {
                autoPath.Clear();
                return;
            }

            autoPath.Dequeue();
            TryDecideAction(dir);
        }

        private bool MonsterNearby(int radius)
        {
            foreach (var m in MonsterController.All)
                if (m != null && m.IsAlive && GridUtils.ChebyshevDistance(GridPosition, m.GridPosition) <= radius)
                    return true;
            return false;
        }

        /// <summary>이번 프레임에 눌린 숫자키(1~9)를 슬롯 인덱스(0~8)로 변환. 없으면 -1.</summary>
        private int ReadItemSlotInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return -1;

            var digitKeys = new[]
            {
                kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key,
                kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key,
            };

            for (int i = 0; i < digitKeys.Length; i++)
                if (digitKeys[i].wasPressedThisFrame)
                    return i;

            return -1;
        }

        private void TryThrowItem(int slotIndex)
        {
            if (Inventory == null) return;
            if (slotIndex < 0 || slotIndex >= Inventory.Items.Count) return;

            var item = Inventory.Items[slotIndex];
            if (!item.data.throwable)
            {
                Debug.Log($"{item.DisplayName}은(는) 던질 수 없다");
                return;
            }

            if (throwTargeting == null)
            {
                Debug.LogWarning("ThrowTargeting 컴포넌트가 없습니다.");
                return;
            }

            Debug.Log($"{item.DisplayName} 던지기 - 목표 타일을 클릭하세요 (우클릭/ESC 취소)");
            throwTargeting.BeginAiming(
                onConfirm: target => OnThrowConfirmed(item, target),
                onCancel: () => Debug.Log("던지기 취소"));
        }

        /// <summary>조준 확정 - 던지기를 대기 액션으로 등록만 하고, 실제 실행은 TakeTurn에서.</summary>
        private void OnThrowConfirmed(ItemInstance item, Vector2Int target)
        {
            pendingAction = ActionType.Throw;
            pendingThrowItem = item;
            pendingThrowTarget = target;
            TurnManager.Instance.RequestProcessTurn(); // 던지기도 턴 소모
        }

        /// <summary>던지기 실행 (TakeTurn 안에서 호출). 감정 → 효과 발동 → 인벤토리에서 1개 제거.</summary>
        private void ExecuteThrow(ItemInstance item, Vector2Int target)
        {
            // 조준~실행 사이에 아이템이 사라졌으면(다 써버림 등) 취소
            if (item == null || item.quantity <= 0 || !System.Linq.Enumerable.Contains(Inventory.Items, item)) return;

            UpdateFacing(target - GridPosition);
            item.Identify();
            Debug.Log($"{item.DisplayName}을(를) {target}에 던짐");

            item.OnThrownTo(this, target); // 화염 등 효과를 대상 타일에 발동
            Inventory.Remove(item, 1);
        }

        private void TryUseItem(int slotIndex)
        {
            if (Inventory == null) return;
            if (slotIndex < 0 || slotIndex >= Inventory.Items.Count) return; // 빈 슬롯이면 아무 일도 안 일어남

            RequestUseItem(Inventory.Items[slotIndex]);
        }

        /// <summary>
        /// 아이템 사용 요청의 단일 진입점 (숫자키, 인벤토리 화면 공통). 실제 사용은 TakeTurn에서.
        /// 대상이 필요한 주문서는 먼저 정체를 드러내고 대상 선택 UI를 연다 - 원작처럼
        /// 선택을 취소해도 주문서는 소모되고 턴이 지난다.
        /// 요청을 받아들였으면 true (턴 처리 중 등으로 거부되면 false).
        /// </summary>
        public bool RequestUseItem(ItemInstance item)
        {
            if (isDead || item == null || Inventory == null) return false;
            if (TurnManager.Instance == null || TurnManager.Instance.State != TurnState.WaitingForPlayerInput) return false;
            if (InventoryScreen.IsSelecting) return false;
            if (Combatant.Status.IsIncapacitated) return false; // 빙결/마비 중에는 인벤토리 화면에서도 쓸 수 없다

            // 열쇠는 사용하는 아이템이 아니다 - 그냥 쓰면 효과 없이 사라지므로 막고 방법만 알려 준다
            if (item.data is KeyData)
            {
                MessageLog.Post("잠긴 문에 다가가 부딪히면 열쇠로 연다.");
                return false;
            }

            if (item.NeedsItemTarget)
            {
                item.Identify(); // 읽는 순간 정체가 드러남 (취소해도 이미 알게 됨)
                MessageLog.Post($"{item.DisplayName}을(를) 읽었다.");

                bool anyTarget = false;
                foreach (var candidate in Inventory.Items)
                    if (item.CanTarget(candidate)) { anyTarget = true; break; }

                if (!anyTarget || inventoryScreen == null)
                {
                    QueueUseItem(item, null); // 고를 게 없으면 바로 헛되이 소모
                    return true;
                }

                inventoryScreen.BeginItemSelect(
                    item.TargetPrompt,
                    item.CanTarget,
                    onConfirm: target => QueueUseItem(item, target),
                    onCancel: () => QueueUseItem(item, null));
                return true;
            }

            QueueUseItem(item, null);
            return true;
        }

        private void QueueUseItem(ItemInstance item, ItemInstance target)
        {
            pendingAction = ActionType.UseItem;
            pendingUseItem = item;
            pendingUseTarget = target;
            TurnManager.Instance.RequestProcessTurn();
        }

        /// <summary>
        /// 아이템 버리기 요청 (인벤토리 화면의 버리기 키). 실제로 내려놓는 것은 TakeTurn에서.
        /// 버릴 수 없으면(벗을 수 없는 저주 장비, 놓을 칸 없음) 이유만 알리고 턴은 쓰지 않는다.
        /// 요청을 받아들였으면 true.
        /// </summary>
        public bool RequestDropItem(ItemInstance item)
        {
            if (item == null || !CanTakeInput() || Combatant.Status.IsIncapacitated) return false;
            if (!CanDrop(item, out _)) return false;

            pendingAction = ActionType.Drop;
            pendingDropItem = item;
            TurnManager.Instance.RequestProcessTurn();
            return true;
        }

        /// <summary>item을 지금 버릴 수 있는지. 되면 놓을 칸을 tile로 돌려주고, 안 되면 이유를 알린다.</summary>
        private bool CanDrop(ItemInstance item, out Vector2Int tile)
        {
            tile = GridPosition;
            if (item.isCursed && Equipment.IsEquipped(item))
            {
                MessageLog.Post($"{item.DisplayName}은(는) 저주받아 벗을 수 없으니 버릴 수도 없다!", MessageLog.Bad);
                return false;
            }

            var nearest = MapAnalysis.NearestTile(map, GridPosition, IsEmptyTile);
            if (nearest == null)
            {
                MessageLog.Post("내려놓을 빈 칸이 없어 버릴 수 없다.", MessageLog.Bad);
                return false;
            }
            tile = nearest.Value;
            return true;
        }

        /// <summary>버린 아이템을 놓을 수 있는 빈 칸인지. 한 칸에 하나만 놓고, 계단과 함정·몬스터가 있는 칸은 피한다.</summary>
        private bool IsEmptyTile(Vector2Int pos) =>
            pos != stairsPosition
            && ItemPickup.FindAt(pos) == null // 상점 상품도 ItemPickup이다
            && GoldPickup.FindAt(pos) == null
            && TrapController.FindAt(pos) == null
            && MonsterController.FindAt(pos) == null;

        /// <summary>
        /// 버리기 실행 (TakeTurn 안에서 호출). 착용 중이면 벗고, 묶음째 바닥에 내려놓는다.
        /// 줍기는 이동을 마쳤을 때만 일어나므로 발밑에 놓아도 곧바로 다시 줍지 않는다.
        /// </summary>
        private void ExecuteDrop(ItemInstance item)
        {
            // 요청~실행 사이에 아이템이 사라졌거나 버릴 수 없게 됐으면 취소
            if (item == null || !System.Linq.Enumerable.Contains(Inventory.Items, item)) return;
            if (!CanDrop(item, out var tile)) return;

            Equipment.UnequipItem(item); // 착용 중이 아니면 아무 일도 없다
            Inventory.RemoveStack(item);
            ItemPickup.Spawn(item, tile);

            string where = tile == GridPosition ? "" : " - 발밑에 자리가 없어 가까운 빈 칸에 놓았다.";
            MessageLog.Post($"버림: {item.DisplayName} (x{item.quantity}){where}");
        }

        private Vector2Int ReadDirectionInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return Vector2Int.zero; // 키보드 미연결 등 예외 상황 방어

            bool up = kb.upArrowKey.isPressed || kb.wKey.isPressed;
            bool down = kb.downArrowKey.isPressed || kb.sKey.isPressed;
            bool left = kb.leftArrowKey.isPressed || kb.aKey.isPressed;
            bool right = kb.rightArrowKey.isPressed || kb.dKey.isPressed;

            // 누르고 있는 동안 계속 이동한다(홀드 이동). 턴이 처리되는 동안엔
            // State가 Processing이라 Update가 입력을 안 받으므로, 연속 이동 속도는
            // 턴/애니메이션 길이로 자연스럽게 조절된다(너무 빠르지 않게).
            int x = 0, y = 0;
            if (up && !down) y = 1;
            else if (down && !up) y = -1;
            if (left && !right) x = -1;
            else if (right && !left) x = 1;

            // 예: Up을 누르고 있는 상태에서 Right를 새로 누르면 (1,1) 대각선이 됨
            return new Vector2Int(x, y);
        }

        private void TryDecideAction(Vector2Int dir)
        {
            Vector2Int target = GridPosition + dir;

            // 대각선인데 양옆이 벽으로 막혀있으면 코너 컷팅이므로 무시
            if (GridUtils.IsDiagonalBlocked(map, GridPosition, dir))
                return;

            var monsterAtTarget = MonsterController.FindAt(target);
            if (monsterAtTarget != null)
            {
                pendingAction = ActionType.Attack;
                pendingTarget = target;
                pendingMoveDir = dir;
                UpdateFacing(dir); // 공격은 방향을 즉시 반영 (애니메이션 전에)
                TurnManager.Instance.RequestProcessTurn();
                return;
            }

            // 잠긴 문: 열쇠가 있으면 한 턴 써서 열고, 없으면 알려만 준다 (턴 소모 없음)
            if (LockedDoorController.FindAt(target) != null)
            {
                if (FindKey() == null)
                {
                    MessageLog.Post("문이 잠겨 있다. 열쇠가 필요하다.", MessageLog.Bad);
                    return;
                }
                pendingAction = ActionType.Unlock;
                pendingTarget = target;
                pendingMoveDir = dir;
                UpdateFacing(dir);
                TurnManager.Instance.RequestProcessTurn();
                return;
            }

            if (map.IsWalkable(target))
            {
                pendingAction = ActionType.Move;
                pendingTarget = target;
                pendingMoveDir = dir;
                TurnManager.Instance.RequestProcessTurn();
            }
            // 벽이면 아무 일도 안 일어남 (턴 소모 없음) - 오조작에 턴 낭비하지 않도록
        }

        public IEnumerator TakeTurn(TurnManager manager)
        {
            // 빙결/마비: 결정해 둔 행동이 있어도 실행하지 못하고 1턴을 소모한다
            var st = Combatant.Status;
            bool wasFrozen = st.IsFrozen;
            if (st.ConsumeIncapacitatedTurn())
            {
                pendingAction = ActionType.None;
                pendingThrowItem = null;
                pendingUseItem = null;
                pendingUseTarget = null;
                pendingDropItem = null;
                if (st.IsIncapacitated)
                    MessageLog.Post(st.IsFrozen ? "몸이 얼어붙어 움직일 수 없다!" : "몸이 마비되어 움직일 수 없다!", MessageLog.Bad);
                else
                    MessageLog.Post(wasFrozen ? "얼음이 녹아 다시 움직일 수 있다." : "마비가 풀려 다시 움직일 수 있다.", MessageLog.Good);
            }

            switch (pendingAction)
            {
                case ActionType.Wait:
                    break; // 아무것도 하지 않고 턴만 보낸다

                case ActionType.Move:
                    GridPosition = pendingTarget;
                    UpdateFacing(pendingMoveDir);
                    if (spriteAnimator != null && walkFrames != null && walkFrames.Length > 0)
                        StartCoroutine(spriteAnimator.PlayOnce(walkFrames, walkAnimSeconds));
                    yield return StartCoroutine(AnimateMoveTo(pendingTarget));
                    TryPickupGoldAt(GridPosition);
                    TryPickupItemAt(GridPosition);
                    if (!st.IsLevitating) // 부양 중엔 함정을 밟지 않는다 (착지할 때 발동)
                        TrapController.FindAt(GridPosition)?.OnSteppedOn(this); // 밟은 즉시 함정 발동
                    break;

                case ActionType.Attack:
                    BreakInvisibility();
                    // 대상 쪽으로 살짝 돌진(bump) - 타격감
                    yield return StartCoroutine(BumpToward(pendingMoveDir));

                    if (spriteAnimator != null && attackFrames != null && attackFrames.Length > 0)
                        yield return StartCoroutine(spriteAnimator.PlayOnce(attackFrames, attackAnimSeconds));

                    var target = MonsterController.FindAt(pendingTarget);
                    if (target != null)
                    {
                        // 나를 인지하지 못한(잠듦/배회 중) 적은 기습: 확정 명중 + 확정 치명타
                        bool surprise = !target.IsAwareOfPlayer;
                        var result = CombatResolver.Resolve(Combatant, target.Combatant, surprise);
                        if (result.didHit)
                        {
                            // 특성(IDamageTalent)으로 피해 보정 - 첫 공격 보너스 등
                            var info = new AttackInfo(target, !target.HasBeenHitByPlayer, result.isSurprise, result.isCrit);
                            int finalDamage = Talents != null ? Talents.ModifyDamage(result.damage, info) : result.damage;
                            target.HasBeenHitByPlayer = true;

                            if (result.isSurprise)
                                MessageLog.Post($"기습! {target.Combatant.displayName}에게 {finalDamage} 피해", MessageLog.Highlight);
                            else if (result.isCrit)
                                MessageLog.Post($"치명타! {target.Combatant.displayName}에게 {finalDamage} 피해", MessageLog.Highlight);

                            // 처치 시 보상은 DamageEvents.Killed 구독(HandleKill)에서 처리
                            target.TakeDamage(finalDamage, DamageSource.Melee(this));
                        }
                        else
                        {
                            Debug.Log("플레이어의 공격이 빗나감");
                        }
                    }
                    break;

                case ActionType.Throw:
                    BreakInvisibility();
                    ExecuteThrow(pendingThrowItem, pendingThrowTarget);
                    pendingThrowItem = null;
                    break;

                case ActionType.Unlock:
                    yield return StartCoroutine(BumpToward(pendingMoveDir));
                    var door = LockedDoorController.FindAt(pendingTarget);
                    var key = FindKey();
                    if (door != null && key != null)
                    {
                        string keyName = key.DisplayName;
                        Inventory.Remove(key, 1);
                        door.Unlock();
                        MessageLog.Post($"{keyName}로 잠긴 문을 열었다.", MessageLog.Good);
                    }
                    break;

                case ActionType.UseItem:
                    // 요청~실행 사이에 아이템이 사라졌으면 무시
                    if (pendingUseItem != null && System.Linq.Enumerable.Contains(Inventory.Items, pendingUseItem))
                        pendingUseItem.Use(this, pendingUseTarget);
                    pendingUseItem = null;
                    pendingUseTarget = null;
                    break;

                case ActionType.Drop:
                    ExecuteDrop(pendingDropItem);
                    pendingDropItem = null;
                    break;
            }

            pendingAction = ActionType.None;
            Combatant.OnTurnPassed(); // 신속 등 임시 버프 카운트다운
            Hunger?.Tick();           // 행동 1회 = 포만감 감소 (굶주리면 피해)
            TickVenom();              // 행동 1회 = 맹독 피해 1회
            TickRegen();              // 피해를 모두 적용한 뒤 자연 회복
            Combatant.Status.TickTimers(); // 가스 면역 등 시간제 효과 카운트다운
            yield return null;
        }

        /// <summary>
        /// 이동/공격 방향에 따라 스프라이트 좌우를 뒤집는다 (회전이 아니라 flipX).
        /// 좌우 성분이 있을 때만 갱신하고, 순수 상하 이동은 기존 방향을 유지한다.
        /// </summary>
        private void UpdateFacing(Vector2Int dir)
        {
            if (dir.x == 0) return; // 위/아래만 움직이면 바라보는 방향 유지

            var sr = GetComponent<SpriteRenderer>();
            sr.flipX = dir.x < 0; // 왼쪽으로 가면 뒤집음 (원본 스프라이트가 오른쪽을 본다고 가정)
        }

        private IEnumerator AnimateMoveTo(Vector2Int gridPos)
        {
            Vector3 startPos = transform.position;
            Vector3 endPos = GridUtils.GridToWorld(gridPos);
            float t = 0f;
            while (t < moveAnimSeconds)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(startPos, endPos, t / moveAnimSeconds);
                yield return null;
            }
            transform.position = endPos;
        }

        /// <summary>공격 시 대상 방향으로 살짝 나갔다 돌아오는 돌진 모션(타격감).</summary>
        private IEnumerator BumpToward(Vector2Int dir)
        {
            Vector3 start = transform.position;
            Vector3 offset = ((Vector3)(Vector2)dir).normalized * 0.28f;
            Vector3 peak = start + offset;
            float half = 0.06f;

            float t = 0f;
            while (t < half) { t += Time.deltaTime; transform.position = Vector3.Lerp(start, peak, t / half); yield return null; }
            t = 0f;
            while (t < half) { t += Time.deltaTime; transform.position = Vector3.Lerp(peak, start, t / half); yield return null; }
            transform.position = start;
        }

        /// <summary>인벤토리의 열쇠 (없으면 null).</summary>
        private ItemInstance FindKey()
        {
            if (Inventory == null) return null;
            foreach (var item in Inventory.Items)
                if (item.data is KeyData) return item;
            return null;
        }

        /// <summary>
        /// 발밑 상점 상품 구매 시도. 상품이 없으면 false(다른 상호작용으로 넘김).
        /// 상품이 있으면 성공/실패와 무관하게 true. 구매는 턴을 소모하지 않는다.
        /// </summary>
        private bool TryBuyAt(Vector2Int pos)
        {
            var pickup = ItemPickup.FindAt(pos);
            if (pickup == null || !pickup.IsForSale) return false;

            if (Wallet.Gold < pickup.Price)
            {
                MessageLog.Post($"골드가 부족하다. ({Wallet.Gold}/{pickup.Price})", MessageLog.Bad);
                return true;
            }
            string name = pickup.Item.DisplayName;
            int price = pickup.Price;
            if (!Inventory.TryAdd(pickup.Item))
            {
                MessageLog.Post("인벤토리가 가득 찼습니다.", MessageLog.Bad);
                return true;
            }

            Wallet.TrySpend(price);
            MessageLog.Post($"구매: {name} (-{price}골드, 남은 골드 {Wallet.Gold})", MessageLog.Good);
            Destroy(pickup.gameObject);
            return true;
        }

        /// <summary>골드는 인벤토리 공간과 무관하게 밟으면 자동 획득.</summary>
        private void TryPickupGoldAt(Vector2Int pos)
        {
            var gold = GoldPickup.FindAt(pos);
            if (gold == null) return;

            Wallet.Add(gold.Amount);
            MessageLog.Post($"골드 {gold.Amount} 획득 (소지 {Wallet.Gold})", MessageLog.Good);
            Destroy(gold.gameObject);
        }

        private void TryPickupItemAt(Vector2Int pos)
        {
            var pickup = ItemPickup.FindAt(pos);
            if (pickup == null) return;

            if (pickup.IsForSale)
            {
                // 상품은 밟아도 줍지 않음 - 가격 안내만 하고 E로 구매
                string afford = Wallet.Gold >= pickup.Price ? "E: 구매" : "골드 부족";
                MessageLog.Post($"{pickup.Item.DisplayName} - {pickup.Price}골드 ({afford}, 소지 {Wallet.Gold})", MessageLog.Highlight);
                return;
            }

            int quantity = pickup.Item.quantity; // TryAdd가 가진 묶음에 합친 만큼 줄이므로 미리 적어 둔다
            if (Inventory.TryAdd(pickup.Item))
            {
                Debug.Log($"{pickup.Item.DisplayName} 획득 (x{quantity})");
                MessageLog.Post($"획득: {pickup.Item.DisplayName} (x{quantity})", MessageLog.Good);
                Destroy(pickup.gameObject);
            }
            else
            {
                Debug.Log("인벤토리가 가득 차서 주울 수 없습니다.");
                MessageLog.Post("인벤토리가 가득 찼습니다.", MessageLog.Bad);
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            // 레벨업 시 최대 체력 증가 + 그만큼 즉시 회복 (피해 상태여도 보상이 체감되도록)
            Combatant.maxHP += hpPerLevel;
            Combatant.Heal(hpPerLevel);
            Combatant.baseAccuracy += accuracyPerLevel;
            Combatant.baseEvasion += evasionPerLevel;

            Debug.Log($"레벨업! Lv.{newLevel} (최대 체력 {Combatant.maxHP}, 특성 포인트 {Progression.TalentPoints}개 보유)");
            MessageLog.Post($"레벨 업! Lv.{newLevel} (특성 포인트 +1)", MessageLog.Highlight);
        }

        /// <summary>
        /// 내가 촉발한 피해로 누군가 죽었을 때 보상. 직접 공격뿐 아니라 내가 던진/마신 화염,
        /// 내가 밟은 함정, (추후) 내가 건 독 등 Instigator가 나인 모든 처치가 대상.
        /// </summary>
        private void HandleKill(DamageEvent e)
        {
            if (!ReferenceEquals(e.Source.Instigator, this)) return;
            if (e.Victim is not MonsterController victim) return;

            string how = e.Source.Kind == DamageKind.Melee ? "" : $" [{KindLabel(e.Source.Kind)}]";
            Debug.Log($"{victim.Combatant.displayName} 처치!{how}");
            MessageLog.Post($"처치: {victim.Combatant.displayName}{how} (+{victim.Data.xpReward} XP)", MessageLog.Good);
            Progression.AddXP(victim.Data.xpReward);
            Talents?.DispatchKill(victim); // 처치 특성(IKillTalent) - 처치 시 회복 등
        }

        /// <summary>
        /// 행동 1회분 자연 회복. 굶주리는 동안에는 회복하지 않고,
        /// 체력이 가득 차 있으면 세지 않아 다친 뒤 항상 regenInterval턴을 채워야 회복된다.
        /// </summary>
        private void TickRegen()
        {
            if (isDead || !Combatant.IsAlive) return; // 같은 턴에 굶주림/독으로 죽었으면 되살리지 않음
            if (regenInterval <= 0
                || Combatant.currentHP >= Combatant.maxHP
                || Hunger?.State == HungerState.Starving)
            {
                regenCounter = 0;
                return;
            }

            if (++regenCounter < regenInterval) return;
            regenCounter = 0;
            Combatant.Heal(regenAmount);
        }

        private void HandleHungerStateChanged(HungerState before, HungerState after)
        {
            switch (after)
            {
                case HungerState.Hungry when before == HungerState.Satiated:
                    MessageLog.Post("배가 고프다.", MessageLog.Bad);
                    break;
                case HungerState.Starving:
                    MessageLog.Post("굶주리고 있다! 무언가 먹어야 한다.", MessageLog.Bad);
                    break;
                case HungerState.Satiated when before != HungerState.Satiated:
                    MessageLog.Post("배가 부르다.", MessageLog.Good);
                    break;
            }
        }

        private static string KindLabel(DamageKind kind) => kind switch
        {
            DamageKind.Ranged => "원거리",
            DamageKind.Fire => "화염",
            DamageKind.Trap => "함정",
            DamageKind.Poison => "독",
            DamageKind.Ability => "특수 능력",
            DamageKind.Venom => "맹독",
            _ => "기타",
        };

        private void OnDestroy()
        {
            DamageEvents.Killed -= HandleKill; // 정적 이벤트라 씬 재시작 시 남지 않도록 해제
            if (Combatant != null) Combatant.Status.Expired -= OnStatusExpired;
        }

        /// <summary>공격/투척하면 투명이 풀린다.</summary>
        private void BreakInvisibility()
        {
            if (Combatant.Status.BreakInvisibility())
                MessageLog.Post("공격하는 순간 모습이 드러났다!", MessageLog.Bad);
        }

        /// <summary>시간제 효과가 끝났을 때 알림. 부양이 끝나면 그 자리 함정을 밟는다.</summary>
        private void OnStatusExpired(StatusEffects.TimedEffect effect)
        {
            switch (effect)
            {
                case StatusEffects.TimedEffect.GasImmune:
                    MessageLog.Post("정화의 기운이 사라졌다.");
                    break;
                case StatusEffects.TimedEffect.MindVision:
                    MessageLog.Post("정신감응이 끝났다.");
                    break;
                case StatusEffects.TimedEffect.Invisible:
                    MessageLog.Post("다시 모습이 드러났다.");
                    break;
                case StatusEffects.TimedEffect.Levitating:
                    MessageLog.Post("땅에 내려앉았다.");
                    if (IsAlive) TrapController.FindAt(GridPosition)?.OnSteppedOn(this);
                    break;
            }
        }

        /// <summary>맹독 상태면 피해 1회 적용 (자기 행동이 끝날 때마다).</summary>
        private void TickVenom()
        {
            if (!IsAlive) return;
            var status = Combatant.Status;
            int dmg = status.TickVenom(out var source);
            if (dmg <= 0) return;

            MessageLog.Post($"맹독이 퍼진다! {dmg} 피해", MessageLog.Bad);
            TakeDamage(dmg, source);
            if (IsAlive && !status.IsVenomed)
                MessageLog.Post("맹독이 모두 빠졌다.", MessageLog.Good);
        }

        public void TakeDamage(int amount) => TakeDamage(amount, DamageSource.Unknown);

        public void TakeDamage(int amount, DamageSource source)
        {
            if (isDead) return;
            if (GodMode) return; // 무적 모드면 데미지 무시

            Combatant.TakeDamage(amount);
            hitFlash?.Flash();
            CameraFollow.Instance?.Shake(); // 플레이어가 맞으면 화면 흔들림

            bool killed = !Combatant.IsAlive;
            DamageEvents.Raise(new DamageEvent(this, amount, source, killed));

            if (killed)
            {
                isDead = true;
                Debug.Log("플레이어 사망! 게임오버");
                TurnManager.Instance?.Unregister(this); // 더 이상 턴을 받지 않음
                OnDied?.Invoke();
            }
        }
    }
}
