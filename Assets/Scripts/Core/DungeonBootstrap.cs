using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace DungeonCore
{
    /// <summary>
    /// 씬 초기화 + 층 전환을 담당. DungeonGenerator로 던전을 만들고,
    /// 플레이어가 계단에서 상호작용(E)하면 현재 층을 정리하고 새 층을 생성한다.
    /// </summary>
    public class DungeonBootstrap : MonoBehaviour
    {
        [SerializeField] private GenerationSettings settings = new();

        [Tooltip("0이면 게임마다 무작위 seed. 0이 아니면 이 값으로 고정 - 층마다 항상 같은 던전이 나온다(디버깅용).")]
        [SerializeField] private int fixedRunSeed = 0;
        private int runSeed; // 이번 판의 seed. 층 seed = DungeonGenerator.FloorSeed(runSeed, 층)
        private const int SpawnSeedSalt = 0x2545F491; // 층 seed에서 스폰용 난수열을 갈라내는 값
        private readonly DungeonRandom consoleRng = new(System.Environment.TickCount); // 콘솔 spawn 전용 (재현 불필요)

        [SerializeField] private PlayerController playerPrefab;
        [SerializeField] private MonsterController monsterPrefab;

        [Header("몬스터 풀")]
        [Tooltip("스폰 후보 몬스터들. weight로 등장 비율, minDepth로 등장 시작 층을 조절.")]
        [SerializeField] private System.Collections.Generic.List<MonsterSpawnEntry> monsterPool = new();

        /// <summary>몬스터 풀 한 칸. 에셋 + 가중치 + 등장 층 범위.</summary>
        [System.Serializable]
        public class MonsterSpawnEntry
        {
            public MonsterData data;
            [Tooltip("등장 비율(상대값). 클수록 자주 나온다.")]
            public float weight = 1f;
            [Tooltip("이 층 이상에서만 등장. 1이면 1층부터.")]
            public int minDepth = 1;
            [Tooltip("이 층 이하에서만 등장. 0이면 상한 없음.")]
            public int maxDepth = 0;

            public bool CanSpawnAt(int depth) =>
                data != null && !data.isBoss && weight > 0f && depth >= minDepth && (maxDepth <= 0 || depth <= maxDepth);
        }

        [SerializeField] private int monsterCount = 12;

        [Header("층 구조 (오픈 베타1: 20층, 5층마다 보스)")]
        [Tooltip("마지막 층. 이 층의 보스를 잡고 계단을 타면 클리어.")]
        [SerializeField] private int maxDepth = 20;
        [Tooltip("이 간격마다 보스층 (5면 5/10/15/20층).")]
        [SerializeField] private int bossFloorInterval = 5;
        [Tooltip("보스층 순서대로의 보스. 0번 = 첫 보스층(5층), 1번 = 10층 ... 부족하면 마지막 보스를 반복.")]
        [SerializeField] private System.Collections.Generic.List<MonsterData> bosses = new();
        [Tooltip("보스층의 일반 몬스터 수 배율 (보스전에 집중하도록 줄임).")]
        [SerializeField, Range(0f, 1f)] private float bossFloorMonsterRatio = 0.5f;
        [SerializeField] private int entranceSafeRadius = 4; // 입구 주변 이만큼은 스폰 제외
        [Tooltip("층이 깊어질 때 일반 몬스터에 곱하는 배율. 보스에는 적용되지 않는다 (보스는 에셋 수치 그대로).")]
        [SerializeField] private List<MonsterDepthScaling> monsterScaling = MonsterDepthScaling.CreateDefaults();

        [Header("몬스터 재출현 (보스층 제외)")]
        [Tooltip("층에 처음 놓인 수보다 줄어들면 시간이 지나면서 다시 채워진다.")]
        [SerializeField] private RespawnSettings respawnSettings = new();
        private MonsterRespawner respawner; // 이번 층의 재출현 담당 (보스층은 null)
        private DungeonRandom spawnRng;     // 이번 층의 스폰 난수열 (재출현도 이어서 쓴다)

        [Header("던전 테마")]
        [Tooltip("층 구간별 던전 그림. 각 테마의 시작 층(minDepth)부터 다음 테마 전까지 쓴다. 비어 있는 그림은 색 사각형으로 표시.")]
        [SerializeField] private List<DungeonThemeData> themes = new();
        private DungeonThemeData currentTheme; // 이번 층의 테마 (해당하는 테마가 없으면 null)

        [Header("시야 (Fog of War)")]
        [Tooltip("플레이어가 볼 수 있는 반경(칸). 0 이하면 fog of war를 끈다.")]
        [SerializeField] private int visionRadius = 7;

        [Header("함정")]
        [SerializeField] private TrapController trapPrefab;
        [Tooltip("스폰 후보 함정들. weight로 등장 비율, minDepth로 등장 시작 층.")]
        [SerializeField] private System.Collections.Generic.List<TrapSpawnEntry> trapPool = new();
        [SerializeField] private int trapCount = 6;
        [Tooltip("이 반경 안 + 시야가 트이면 함정이 탐지된다. 시야 반경보다 작게.")]
        [SerializeField] private int trapDetectionRadius = 2;

        /// <summary>함정 풀 한 칸. 에셋 + 가중치 + 등장 시작 층.</summary>
        [System.Serializable]
        public class TrapSpawnEntry
        {
            public TrapData data;
            public float weight = 1f;
            public int minDepth = 1;
        }

        [Header("아이템")]
        [SerializeField] private ItemPickup itemPickupPrefab;
        [Tooltip("어디서 어떤 아이템이 몇 개 나오는지 정하는 표 (5층 단위 필수 아이템과 풀, 보물방·금고방·상점 풀).")]
        [SerializeField] private ItemSpawnTable itemTable;
        private System.Collections.Generic.List<ItemData> allItems = new(); // 이 게임에 나오는 모든 아이템 (감정 배정·콘솔용)
        [Tooltip("층마다 확정으로 놓이는 음식 후보. 굶어 죽지 않도록 최소 공급량을 보장.")]
        [SerializeField] private System.Collections.Generic.List<ItemData> foodPool = new();
        [SerializeField] private int foodPerFloor = 1;
        [Tooltip("잠긴 문마다 하나씩 놓이는 열쇠. 비우면 기본 열쇠(철 열쇠)를 코드로 만들어 쓴다.")]
        [SerializeField] private KeyData keyItem;
        [SerializeField] private Color lockedDoorColor = new Color(0.85f, 0.6f, 0.15f); // 일반 문(갈색)보다 밝은 놋쇠색
        [SerializeField] private System.Collections.Generic.List<AppearanceData> appearances = new();

        [Header("골드")]
        [Tooltip("층마다 바닥에 놓이는 골드 더미 수.")]
        [SerializeField] private int goldPilesPerFloor = 4;
        [Tooltip("1층 기준 더미 하나의 골드 범위 (최소~최대).")]
        [SerializeField] private Vector2Int goldPerPile = new Vector2Int(5, 15);
        [Tooltip("층이 1 깊어질 때마다 더미 골드에 곱해지는 증가율. 0.25면 층당 +25%.")]
        [SerializeField] private float goldDepthScaling = 0.25f;
        [Tooltip("보물방 중앙(아이템 자리 옆)에 추가로 놓이는 골드 배율.")]
        [SerializeField] private float treasureRoomGoldMultiplier = 3f;

        [Header("상점")]
        [Tooltip("상점이 등장하는 층 번호.")]
        [SerializeField] private System.Collections.Generic.List<int> shopDepths = new() { 6, 11, 16 };
        [Tooltip("상점에 진열되는 상품 수 (방 크기에 따라 줄어들 수 있음). 그중 1개는 음식 확정.")]
        [SerializeField] private int shopStockCount = 6;
        [Tooltip("층이 1 깊어질 때마다 상점 가격 가산율. 0.1이면 층당 +10%.")]
        [SerializeField] private float shopPriceDepthScaling = 0.1f;
        [SerializeField] private Color shopFloorColor = new Color(0.45f, 0.35f, 0.6f);

        private Room currentShopRoom; // 이번 층의 상점 방 (없으면 null)

        [Header("캐릭터 선택 (시연용)")]
        [SerializeField] private System.Collections.Generic.List<CharacterClassData> characterClasses = new();

        private DungeonRenderer currentRenderer;
        private PlayerController currentPlayer;
        private Vector2Int currentStairsPos;
        private int currentDepth = 1;
        private MonsterController currentBoss; // 이번 층 보스 (없거나 처치되면 null)
        private bool bossKillHooked;

        private FogOfWar currentFog;
        private bool fogHooked; // OnTurnCompleted 구독은 최초 1회만

        private CharacterSelectUI selectUI;
        private GameUIInstaller gameUI;
        private DevConsole devConsole;

        [Header("UI")]
        [SerializeField] private Font uiFont;            // OnGUI 화면용 (메뉴/콘솔 등). 비우면 OS 한글 폰트 폴백.
        [SerializeField] private TMP_FontAsset uiFontTMP; // Canvas UI(TMP)용. 한글 글리프 포함 TMP 폰트 에셋 지정.

        private void Start()
        {
            // 타이틀 화면은 이제 별도 MainMenu 씬 담당. Game 씬에 진입하면 캐릭터 선택부터 시작.

            // UI 폰트를 전역 지정 (uGUI/OnGUI 전부 여기서 가져감). 가장 먼저 설정.
            GameUIInstaller.ApplyFonts(uiFont, uiFontTMP);

            gameUI = gameObject.AddComponent<GameUIInstaller>();
            gameUI.OnRestart += RestartGame;
            gameUI.OnToMenu += ReturnToMenu;

            // 새 게임 시작 시 한 번만 초기화 - 층 전환마다 다시 부르면 감정 상태가 리셋되므로
            // GenerateLevel()이 아니라 여기(최초 1회만 실행되는 Start)에 둔다.
            if (itemTable != null) allItems = itemTable.AllItems();
            else Debug.LogWarning("itemTable이 비어 있어 식량과 열쇠 말고는 아이템이 나오지 않습니다. DungeonBootstrap 인스펙터에서 지정하세요.");
            allItems = allItems.Union(foodPool.Where(f => f != null)).ToList();
            IdentifyManager.CreateNew(allItems, appearances);
            if (keyItem == null) keyItem = KeyData.CreateDefault();

            runSeed = fixedRunSeed != 0 ? fixedRunSeed : new System.Random().Next(1, int.MaxValue);

            devConsole = gameObject.AddComponent<DevConsole>();
            RegisterConsoleCommands();

            selectUI = gameObject.AddComponent<CharacterSelectUI>();
            selectUI.classes = characterClasses;
            selectUI.OnClassChosen += OnCharacterChosen;
            selectUI.Show();
        }

        private void RegisterConsoleCommands()
        {
            devConsole.RegisterCommand("hp", "현재 체력 설정. 예: hp 5", args =>
            {
                RequirePlayer();
                int v = int.Parse(args[0]);
                currentPlayer.Combatant.currentHP = Mathf.Clamp(v, 0, currentPlayer.Combatant.maxHP);
                devConsole.Print($"체력 = {currentPlayer.Combatant.currentHP}/{currentPlayer.Combatant.maxHP}");
            });

            devConsole.RegisterCommand("maxhp", "최대 체력 설정. 예: maxhp 10", args =>
            {
                RequirePlayer();
                int v = Mathf.Max(1, int.Parse(args[0]));
                currentPlayer.Combatant.maxHP = v;
                currentPlayer.Combatant.currentHP = Mathf.Min(currentPlayer.Combatant.currentHP, v);
                devConsole.Print($"최대 체력 = {v}");
            });

            devConsole.RegisterCommand("heal", "체력을 최대치로 회복", _ =>
            {
                RequirePlayer();
                currentPlayer.Combatant.currentHP = currentPlayer.Combatant.maxHP;
                devConsole.Print($"체력 = {currentPlayer.Combatant.maxHP} (풀 회복)");
            });

            devConsole.RegisterCommand("damage", "플레이어에게 데미지. 예: damage 3", args =>
            {
                RequirePlayer();
                currentPlayer.TakeDamage(int.Parse(args[0]));
                devConsole.Print($"체력 = {currentPlayer.Combatant.currentHP}");
            });

            devConsole.RegisterCommand("atk", "기본 공격력 설정. 예: atk 10", args =>
            {
                RequirePlayer();
                currentPlayer.Combatant.baseAttack = int.Parse(args[0]);
                devConsole.Print($"공격력 = {currentPlayer.Combatant.attack}");
            });

            devConsole.RegisterCommand("def", "기본 방어력 설정. 예: def 5", args =>
            {
                RequirePlayer();
                currentPlayer.Combatant.baseDefense = int.Parse(args[0]);
                devConsole.Print($"방어력 = {currentPlayer.Combatant.defense}");
            });

            devConsole.RegisterCommand("god", "무적 모드 토글", _ =>
            {
                RequirePlayer();
                currentPlayer.GodMode = !currentPlayer.GodMode;
                devConsole.Print($"무적 모드: {(currentPlayer.GodMode ? "ON" : "OFF")}");
            });

            devConsole.RegisterCommand("kill", "현재 층의 몬스터 전부 제거", _ =>
            {
                MonsterController.DestroyAll();
                devConsole.Print("모든 몬스터 제거됨");
            });

            devConsole.RegisterCommand("respawn", "몬스터 재출현 상태 출력. 예: respawn 1 (다음 확인까지 남은 턴을 1로)", args =>
            {
                RequirePlayer();
                if (respawner == null) { devConsole.Print("보스층에는 몬스터 재출현이 없음"); return; }
                if (args.Length > 0) respawner.TurnsLeft = int.Parse(args[0]);
                devConsole.Print($"몬스터 {CountAliveMonsters()}/{respawner.Limit}마리, 다음 확인까지 {respawner.TurnsLeft}턴 " +
                                 $"(간격 {respawnSettings.interval}턴)");
            });

            devConsole.RegisterCommand("descend", "다음 층으로 즉시 이동", _ =>
            {
                if (currentDepth >= maxDepth) { devConsole.Print($"이미 마지막 층({maxDepth}층)"); return; }
                currentDepth++;
                devConsole.Print($"{currentDepth}층으로 이동");
                GenerateLevel();
            });

            devConsole.RegisterCommand("floor", "지정한 층으로 이동. 예: floor 5 (보스층 테스트용)", args =>
            {
                RequirePlayer();
                currentDepth = Mathf.Clamp(int.Parse(args[0]), 1, maxDepth);
                devConsole.Print($"{currentDepth}층으로 이동{(IsBossFloor(currentDepth) ? " (보스층)" : "")}");
                GenerateLevel();
            });

            devConsole.RegisterCommand("xp", "경험치 획득. 예: xp 50", args =>
            {
                RequirePlayer();
                currentPlayer.Progression.AddXP(int.Parse(args[0]));
                var p = currentPlayer.Progression;
                devConsole.Print($"Lv.{p.Level}  XP {p.CurrentXP}/{p.XpToNext}  특성P {p.TalentPoints}");
            });

            devConsole.RegisterCommand("talents", "보유 특성 목록(번호/레벨) 출력", _ =>
            {
                RequirePlayer();
                var t = currentPlayer.Talents;
                if (t == null || t.Count == 0) { devConsole.Print("특성 없음 (클래스에 특성 미설정)"); return; }
                devConsole.Print($"특성 포인트: {currentPlayer.Progression.TalentPoints}");
                for (int i = 0; i < t.Count; i++)
                {
                    var d = t.GetTalent(i);
                    devConsole.Print($"  {i}: {d.talentName} Lv.{t.GetLevel(i)}/{d.maxLevel} [{d.EffectSummary(System.Math.Max(1, t.GetLevel(i)))}]");
                }
            });

            devConsole.RegisterCommand("talent", "특성에 투자. 예: talent 0", args =>
            {
                RequirePlayer();
                int i = int.Parse(args[0]);
                if (currentPlayer.Talents.Invest(i))
                {
                    var d = currentPlayer.Talents.GetTalent(i);
                    devConsole.Print($"{d.talentName} → Lv.{currentPlayer.Talents.GetLevel(i)} / 공{currentPlayer.Combatant.attack} 방{currentPlayer.Combatant.defense}");
                }
                else devConsole.Print("투자 불가 (포인트 부족 또는 최대 레벨)");
            });

            devConsole.RegisterCommand("level", "현재 레벨/경험치/특성포인트 출력", _ =>
            {
                RequirePlayer();
                var p = currentPlayer.Progression;
                devConsole.Print($"Lv.{p.Level}  XP {p.CurrentXP}/{p.XpToNext}  특성P {p.TalentPoints} (총 지급 {p.TalentPointsAwarded}/{Progression.MaxTalentPoints})");
            });

            devConsole.RegisterCommand("hunger", "포만감 확인/설정. 예: hunger 0 (인자 없으면 출력)", args =>
            {
                RequirePlayer();
                var h = currentPlayer.Hunger;
                if (args.Length > 0) h.Set(int.Parse(args[0]));
                devConsole.Print($"포만감 {h.Satiety}/{h.MaxSatiety} ({Hunger.Label(h.State)})");
            });

            devConsole.RegisterCommand("gold", "골드 확인/설정. 예: gold 500 (인자 없으면 출력)", args =>
            {
                RequirePlayer();
                var w = currentPlayer.Wallet;
                if (args.Length > 0) w.Set(int.Parse(args[0]));
                devConsole.Print($"골드 {w.Gold} (이번 런 획득 {w.TotalEarned})");
            });

            devConsole.RegisterCommand("shop", "현재 층 상점 위치(방 범위) 출력", _ =>
            {
                RequirePlayer();
                if (currentShopRoom == null) { devConsole.Print($"이 층에는 상점이 없음 (상점 층: {string.Join(", ", shopDepths)})"); return; }
                devConsole.Print($"상점 위치: {currentShopRoom.Bounds}");
            });

            devConsole.RegisterCommand("freeze", "플레이어 빙결. 예: freeze 3 (기본 3턴)", args =>
            {
                RequirePlayer();
                int turns = args.Length > 0 ? int.Parse(args[0]) : 3;
                currentPlayer.Combatant.Status.ApplyFreeze(turns);
                devConsole.Print($"빙결 {turns}턴");
            });

            devConsole.RegisterCommand("venom", "플레이어 맹독. 예: venom 2 5 (턴당 피해, 턴 수)", args =>
            {
                RequirePlayer();
                int dmg = args.Length > 0 ? int.Parse(args[0]) : 2;
                int turns = args.Length > 1 ? int.Parse(args[1]) : 5;
                currentPlayer.Combatant.Status.ApplyVenom(dmg, turns, null);
                devConsole.Print($"맹독: 턴당 {dmg} 피해, {turns}턴");
            });

            devConsole.RegisterCommand("tile", "플레이어 주변에 장판 생성. 예: tile frost 2 5 (fire|frost|poison|paralytic, 반경, 턴)", args =>
            {
                RequirePlayer();
                var tiles = TileEffectManager.Instance;
                if (tiles == null) { devConsole.Print("TileEffectManager 없음"); return; }
                string kind = args.Length > 0 ? args[0].ToLower() : "frost";
                int radius = args.Length > 1 ? int.Parse(args[1]) : 2;
                int turns = args.Length > 2 ? int.Parse(args[2]) : 5;
                var at = currentPlayer.GridPosition;
                switch (kind)
                {
                    case "fire": tiles.IgniteArea(at, radius, turns, null); break;
                    case "poison": tiles.PoisonArea(at, radius, turns, 0, null); break;
                    case "paralytic": tiles.ParalyticArea(at, radius, turns, null); break;
                    default: tiles.FrostArea(at, radius, turns, null); kind = "frost"; break;
                }
                devConsole.Print($"{kind} 장판: 반경 {radius}, {turns}턴");
            });

            devConsole.RegisterCommand("cure", "플레이어 상태이상(둔화/빙결/마비/맹독) 해제", _ =>
            {
                RequirePlayer();
                currentPlayer.Combatant.Status.ClearAll();
                devConsole.Print("상태이상 해제");
            });

            devConsole.RegisterCommand("depth", "현재 층 번호와 테마 출력", _ =>
                devConsole.Print($"현재 층: {currentDepth}/{maxDepth}{(IsBossFloor(currentDepth) ? " (보스층)" : "")}, " +
                    $"테마: {(currentTheme != null ? currentTheme.themeName : "없음")}"));

            devConsole.RegisterCommand("seed", "seed 출력. 예: seed 1234 (판 seed를 바꾸고 현재 층을 다시 생성)", args =>
            {
                if (args.Length > 0)
                {
                    RequirePlayer();
                    runSeed = int.Parse(args[0]);
                    GenerateLevel();
                }
                devConsole.Print($"판 seed {runSeed} / {currentDepth}층 seed {DungeonGenerator.FloorSeed(runSeed, currentDepth)}");
            });

            devConsole.RegisterCommand("give", "아이템 지급. 예: give 0 (목록은 items), give 0 4 (4티어 장비. 생략하면 현재 층의 티어)", args =>
            {
                RequirePlayer();
                int idx = int.Parse(args[0]);
                if (idx < 0 || idx >= allItems.Count) { devConsole.Print("잘못된 번호 (items로 목록 확인)"); return; }
                int tier = args.Length > 1 ? Mathf.Clamp(int.Parse(args[1]), 1, EquipmentTiers.Max) : CurrentTier;
                var inst = ItemInstance.Create(allItems[idx], 1, tier);
                if (currentPlayer.Inventory.TryAdd(inst))
                    devConsole.Print($"지급: {allItems[idx].itemName}");
                else
                    devConsole.Print("인벤토리가 가득 참");
            });

            devConsole.RegisterCommand("items", "지급 가능한 아이템 목록(번호)", _ =>
            {
                for (int i = 0; i < allItems.Count; i++)
                    devConsole.Print($"  {i}: {allItems[i].itemName}");
            });

            devConsole.RegisterCommand("loot", "이 층이 속한 구역의 층별 아이템 출력 (일반 방만, 보물방·금고방·상점 제외)", _ =>
            {
                if (itemTable == null) { devConsole.Print("아이템 표가 없음"); return; }
                int depth = itemTable.FirstDepthOfSection(currentDepth);
                foreach (var items in itemTable.PlanSection(runSeed, currentDepth))
                {
                    devConsole.Print($"{(depth == currentDepth ? ">" : " ")} {depth}층: {string.Join(", ", items.Select(i => i.itemName))}");
                    depth++;
                }
            });

            devConsole.RegisterCommand("spawn", "플레이어 주변에 몬스터 스폰. 예: spawn 3", args =>
            {
                RequirePlayer();
                int n = args.Length > 0 ? int.Parse(args[0]) : 1;
                SpawnMonstersNear(currentPlayer.GridPosition, n);
                devConsole.Print($"몬스터 {n}마리 스폰");
            });
        }

        private void RequirePlayer()
        {
            if (currentPlayer == null)
                throw new System.Exception("아직 게임이 시작되지 않음 (캐릭터 선택 먼저)");
        }

        private CharacterClassData selectedClass;

        private void OnCharacterChosen(CharacterClassData chosenClass)
        {
            // 시연용이라 선택된 클래스의 스탯은 아직 반영하지 않지만, 외형은 적용됨.
            selectedClass = chosenClass;
            GenerateLevel();
        }

        private DungeonMap currentMap; // 콘솔 spawn 등에서 쓸 현재 층 맵 참조

        private void GenerateLevel()
        {
            var generator = new DungeonGenerator();
            GeneratedDungeon dungeon = generator.Generate(settings, DungeonGenerator.FloorSeed(runSeed, currentDepth), currentDepth);
            currentMap = dungeon.Map;

            // 이전 층 정리 (렌더러 오브젝트 + 몬스터 + 아이템 + 함정 전부)
            if (currentRenderer != null) Destroy(currentRenderer.gameObject);
            MonsterController.DestroyAll();
            ItemPickup.DestroyAll();
            GoldPickup.DestroyAll();
            TrapController.DestroyAll();
            LockedDoorController.DestroyAll();

            MonsterController.Prefab = monsterPrefab; // 능력(분열/소환)이 몬스터를 만들 때 사용
            MonsterController.FloorScaling = MonsterDepthScaling.ForDepth(monsterScaling, currentDepth);
            ItemPickup.Prefab = itemPickupPrefab;     // 플레이어가 아이템을 버릴 때 사용

            var renderer = new GameObject("DungeonRenderer").AddComponent<DungeonRenderer>();
            currentTheme = DungeonThemeData.ForDepth(themes, currentDepth);
            renderer.Render(dungeon, currentTheme);
            currentRenderer = renderer;

            // 잠긴 문은 일반 문과 별개 오브젝트로 그 위에 겹쳐 놓는다 (렌더러와 함께 정리되도록 자식으로)
            var lockedDoorSprites = currentTheme != null ? currentTheme.lockedDoor : default;
            foreach (var lockedDoor in dungeon.LockedDoors)
                LockedDoorController.Create(lockedDoor, dungeon.Map, lockedDoorSprites.At(dungeon.Map, lockedDoor.Position),
                    lockedDoorColor, renderer.transform);

            Vector2Int playerStart = dungeon.Entrance.Center;

            // 상점 방은 스폰보다 먼저 정해야 몬스터/함정/아이템 배치에서 제외할 수 있다
            currentShopRoom = shopDepths.Contains(currentDepth) ? PickShopRoom(dungeon) : null;
            if (currentShopRoom != null) TintShopRoom(renderer, dungeon, currentShopRoom);

            if (currentPlayer == null)
            {
                currentPlayer = Instantiate(playerPrefab);
                currentPlayer.OnInteractPressed += HandleInteract; // 플레이어는 층 전환에도 유지, 구독은 최초 1회만
                currentPlayer.OnDied += HandlePlayerDied;
                currentPlayer.ApplyClass(selectedClass);           // 선택된 클래스 외형 적용 (Init 전에)

                // HUD/인벤토리/특성/일시정지/메시지 로그 (최초 1회)
                gameUI.InstallPlayerUI(currentPlayer);
            }
            currentStairsPos = dungeon.Exit.StairsPosition;
            currentPlayer.Init(dungeon.Map, playerStart, currentStairsPos);

            // 타일 효과(화염 등) 매니저를 이번 층의 맵/플레이어에 연결
            if (TileEffectManager.Instance == null)
                gameObject.AddComponent<TileEffectManager>();
            TileEffectManager.Instance.Bind(dungeon.Map, currentPlayer);

            bool bossFloor = IsBossFloor(currentDepth);
            int floorMonsterCount = bossFloor ? Mathf.RoundToInt(monsterCount * bossFloorMonsterRatio) : monsterCount;

            // 스폰 위치는 SpawnPlanner가 정하고, 여기서는 어떤 몬스터/아이템인지 골라 생성만 한다.
            // 생성과 다른 난수열을 쓰도록 층 seed에서 파생 - 같은 seed면 스폰도 똑같이 재현된다.
            spawnRng = new DungeonRandom(dungeon.Seed ^ SpawnSeedSalt);
            var floorItems = itemPickupPrefab != null && itemTable != null
                ? itemTable.FloorItems(runSeed, currentDepth)
                : new List<ItemData>();
            var plan = SpawnPlanner.Plan(dungeon, new SpawnRules
            {
                MonsterCount = floorMonsterCount,
                TrapCount = trapPrefab != null && trapPool.Count > 0 ? trapCount : 0,
                FoodCount = itemPickupPrefab != null && foodPool.Count > 0 ? foodPerFloor : 0,
                ItemCount = floorItems.Count,
                EntranceSafeRadius = entranceSafeRadius,
                GoldPileCount = goldPilesPerFloor,
                ReservedRoom = currentShopRoom,
            }, spawnRng);

            SpawnMonsters(plan, dungeon.Map, spawnRng);
            currentBoss = bossFloor ? SpawnBoss(dungeon, plan, spawnRng) : null;
            SpawnItems(plan, floorItems, spawnRng);
            SpawnFood(plan, spawnRng);
            SpawnKeys(plan);
            SpawnGold(plan, spawnRng);
            SpawnTraps(plan, spawnRng);
            SpawnShopStock(dungeon.Map, spawnRng);
            respawner = bossFloor ? null : new MonsterRespawner(dungeon.Map,
                SpawnPlanner.MonsterTiles(dungeon, currentShopRoom), plan.Monsters.Count, respawnSettings, spawnRng);
            SetupCamera(currentPlayer.transform);

            SetupFog(dungeon.Map, renderer);

            var specials = dungeon.Rooms.Where(r => r.Category == RoomCategory.Special).Select(r => r.GetType().Name).ToList();
            int standardCount = dungeon.Rooms.Count(r => r.Category == RoomCategory.Standard);
            Debug.Log($"던전 생성 완료 ({currentDepth}층, 판 seed {runSeed}, 층 seed {dungeon.Seed}). 방 {dungeon.Rooms.Count}개 " +
                      $"(입구 1, 출구 1, 특수방 {specials.Count}{(specials.Count > 0 ? $"[{string.Join(", ", specials)}]" : "")}, 일반 {standardCount}), " +
                      $"잠긴 문 {dungeon.LockedDoors.Count}개, 몬스터 {floorMonsterCount}마리. WASD로 이동/공격, 스페이스로 대기, 계단에서 E로 다음 층.");

            MessageLog.Post($"지하 {currentDepth}/{maxDepth}층 진입", MessageLog.Highlight);
            if (currentBoss != null)
                MessageLog.Post($"보스층! {Josa.IGa(currentBoss.Combatant.displayName)} 계단을 지키고 있다.", MessageLog.Bad);
            if (currentShopRoom != null)
                MessageLog.Post("이 층 어딘가에 상점이 있다. (상품 위에서 E: 구매)", MessageLog.Highlight);
        }

        /// <summary>이번 층의 fog of war를 만들고 턴 종료마다 재계산되도록 연결.</summary>
        private void SetupFog(DungeonMap map, DungeonRenderer renderer)
        {
            currentFog = visionRadius > 0
                ? new FogOfWar(map, currentPlayer, visionRadius, FogLayer.Create(map, renderer.transform)) // 안개는 렌더러와 함께 정리된다
                : null; // 0 이하면 fog 비활성화(전체가 항상 보임)

            // 턴이 끝날 때마다(= 플레이어가 행동할 때마다) 탐지+시야 갱신. 구독은 최초 1회만.
            if (!fogHooked && TurnManager.Instance != null)
            {
                TurnManager.Instance.OnTurnCompleted += OnTurnTick;
                fogHooked = true;
            }

            RefreshView(); // 첫 장면부터 탐지/시야 적용
        }

        /// <summary>매 턴: 몬스터 재출현 → 함정 탐지·시야 재계산 (새 몬스터도 그 턴부터 시야 밖이면 숨겨진다).</summary>
        private void OnTurnTick()
        {
            TickRespawn();
            RefreshView();
        }

        /// <summary>함정 탐지 → 시야 재계산 → 문과 계단의 모습. (함정 탐지는 fog 사용 여부와 무관하게 동작)</summary>
        private void RefreshView()
        {
            if (currentMap == null || currentPlayer == null) return;
            TrapController.RunDetection(currentPlayer.GridPosition, currentMap, trapDetectionRadius);
            currentFog?.Recompute();

            // 안 보이는 몬스터가 선 문은 닫힌 채로 둔다. 열면 숨은 몬스터가 거기 있다는 것이 드러난다
            var occupied = MonsterController.All.Where(m => m.IsAlive && m.IsSeen).Select(m => m.GridPosition).ToHashSet();
            occupied.Add(currentPlayer.GridPosition);
            currentRenderer.ShowDoors(occupied);
            currentRenderer.ShowStairs(StairsLocked);
        }

        /// <summary>보스가 살아 있으면 계단이 잠겨 있다.</summary>
        private bool StairsLocked => currentBoss != null && currentBoss.IsAlive;

        private void SpawnTraps(SpawnPlan plan, DungeonRandom rng)
        {
            if (trapPrefab == null) return;
            foreach (var pos in plan.Traps)
            {
                var data = PickTrap(rng);
                if (data == null) break; // 현재 층에 등장 가능한 함정이 없음
                Instantiate(trapPrefab).Init(data, pos);
            }
        }

        private TrapData PickTrap(DungeonRandom rng) =>
            PickByWeight(trapPool.Where(e => e != null).Select(e => (e.data, e.weight, e.minDepth)), rng);

        /// <summary>
        /// 현재 층(currentDepth)에 등장 가능한 후보 중 weight에 비례해 하나를 뽑는다.
        /// minDepth 조건에 맞는 후보가 하나도 없으면 null.
        /// </summary>
        private T PickByWeight<T>(IEnumerable<(T data, float weight, int minDepth)> pool, DungeonRandom rng)
            where T : Object
        {
            var eligible = pool.Where(e => e.data != null && currentDepth >= e.minDepth && e.weight > 0f).ToList();
            double total = eligible.Sum(e => (double)e.weight);
            if (total <= 0) return null;

            double roll = rng.Value() * total;
            foreach (var e in eligible)
            {
                roll -= e.weight;
                if (roll < 0) return e.data;
            }
            return eligible[eligible.Count - 1].data; // 부동소수 오차 방어
        }

        private void HandleInteract()
        {
            if (currentPlayer.GridPosition != currentStairsPos) return;

            if (StairsLocked)
            {
                MessageLog.Post($"{Josa.EulReul(currentBoss.Combatant.displayName)} 쓰러뜨려야 계단이 열린다.", MessageLog.Bad);
                return;
            }

            // 마지막 층 보스까지 처치 → 클리어
            if (currentDepth >= maxDepth)
            {
                HandleVictory();
                return;
            }

            // 열쇠는 그 층 전용 - 내려가면 남은 열쇠는 버린다
            int leftoverKeys = currentPlayer.Inventory.RemoveAll(i => i.data is KeyData);
            if (leftoverKeys > 0)
                MessageLog.Post($"이 층의 열쇠 {leftoverKeys}개는 아래층에서 쓸모가 없어 두고 왔다.");

            currentDepth++;
            Debug.Log($"계단을 타고 {currentDepth}층으로 이동합니다.");
            GenerateLevel();
        }

        private void HandlePlayerDied()
        {
            gameUI.ShowGameOver(currentDepth, currentPlayer.Wallet?.TotalEarned ?? -1);
        }

        private void HandleVictory()
        {
            gameUI.ShowVictory(currentDepth, currentPlayer.Wallet?.TotalEarned ?? -1);
        }

        /// <summary>이번 층에서 나오는 무기/방어구의 티어.</summary>
        private int CurrentTier => EquipmentTiers.ForDepth(currentDepth, bossFloorInterval);

        /// <summary>보스층 여부. bossFloorInterval의 배수 층 (maxDepth 이하).</summary>
        private bool IsBossFloor(int depth) =>
            bossFloorInterval > 0 && depth > 0 && depth <= maxDepth && depth % bossFloorInterval == 0;

        /// <summary>해당 보스층의 보스 데이터. 목록이 모자라면 마지막 보스를 반복, 비어 있으면 null.</summary>
        private MonsterData BossForDepth(int depth)
        {
            if (bosses.Count == 0) return null;
            int index = Mathf.Clamp(depth / bossFloorInterval - 1, 0, bosses.Count - 1);
            return bosses[index];
        }

        /// <summary>
        /// 출구 방 안, 계단에 가장 가까운 빈 칸에 보스를 배치한다. 계단 칸 자체는 비워 둔다.
        /// 보스 데이터가 없으면 경고만 남기고 일반층처럼 진행.
        /// </summary>
        private MonsterController SpawnBoss(GeneratedDungeon dungeon, SpawnPlan plan, DungeonRandom rng)
        {
            var data = BossForDepth(currentDepth);
            if (data == null)
            {
                Debug.LogWarning($"{currentDepth}층은 보스층이지만 bosses 목록이 비어 있습니다. DungeonBootstrap 인스펙터에서 보스를 지정하세요.");
                return null;
            }

            Vector2Int stairs = dungeon.Exit.StairsPosition;
            // 정렬 후 섞어서 같은 seed면 같은 자리에 나오게 한다. 함정 칸은 다른 자리가 없을 때만 쓴다.
            var candidates = dungeon.Map.GetAllWalkableTiles()
                .Where(t => t != stairs && dungeon.Exit.Bounds.Contains(t) && MonsterController.FindAt(t) == null)
                .OrderBy(t => t.x).ThenBy(t => t.y)
                .ToList();
            rng.Shuffle(candidates);
            var spot = candidates
                .OrderBy(t => plan.Traps.Contains(t))
                .ThenBy(t => GridUtils.ChebyshevDistance(t, stairs))
                .Cast<Vector2Int?>()
                .FirstOrDefault();
            if (spot == null)
            {
                Debug.LogWarning("보스를 놓을 빈 칸을 출구 방에서 찾지 못했습니다.");
                return null;
            }

            if (!bossKillHooked)
            {
                DamageEvents.Killed += OnSomethingKilled;
                bossKillHooked = true;
            }

            var boss = Instantiate(monsterPrefab);
            // 배회하면 계단 앞을 떠나므로, 플레이어를 발견할 때까지 제자리에서 자게 한다
            boss.Init(data, dungeon.Map, currentPlayer, spot.Value, MonsterState.Sleeping);
            return boss;
        }

        private void OnSomethingKilled(DamageEvent e)
        {
            if (currentBoss == null || !ReferenceEquals(e.Victim, currentBoss)) return;

            MessageLog.Post(currentDepth >= maxDepth
                ? $"{currentBoss.Combatant.displayName} 처치! 계단으로 가서 던전을 탈출하자."
                : $"{currentBoss.Combatant.displayName} 처치! 계단이 열렸다.", MessageLog.Highlight);
        }

        private void OnDestroy()
        {
            // DamageEvents는 정적 이벤트라 씬 재시작에도 남으므로 반드시 해제
            if (bossKillHooked) DamageEvents.Killed -= OnSomethingKilled;
        }

        private void RestartGame()
        {
            // 현재(Game) 씬을 통째로 다시 로드 - 모든 상태가 깨끗하게 초기화됨
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void ReturnToMenu()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }

        [Header("카메라")]
        [SerializeField] private float cameraOrthoSize = 8f; // 값이 작을수록 확대됨. 0 이하면 카메라 현재 값을 그대로 유지.

        private void SetupCamera(Transform playerTransform)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("Main Camera를 찾을 수 없습니다. 카메라 태그가 MainCamera인지 확인하세요.");
                return;
            }

            // cameraOrthoSize가 0 이하면 인스펙터에서 직접 맞춘 카메라 값을 존중해서 건드리지 않음
            if (cam.orthographic && cameraOrthoSize > 0f)
                cam.orthographicSize = cameraOrthoSize;

            var follow = cam.GetComponent<CameraFollow>();
            if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();
            follow.target = playerTransform;

            // 층이 바뀔 때마다 바로 플레이어 위치로 스냅 (Lerp로 서서히 다가가지 않도록)
            cam.transform.position = new Vector3(playerTransform.position.x, playerTransform.position.y, -10f);
        }

        /// <summary>일반 방에는 구역 단위로 나눠 둔 이 층의 아이템을, 보물방·금고방에는 그 방의 풀에서 뽑은 아이템을 놓는다.</summary>
        private void SpawnItems(SpawnPlan plan, List<ItemData> floorItems, DungeonRandom rng)
        {
            if (itemPickupPrefab == null || itemTable == null) return;

            if (plan.Items.Count < floorItems.Count)
                Debug.LogWarning($"{currentDepth}층에 자리가 모자라 아이템 {floorItems.Count}개 중 {plan.Items.Count}개만 놓았습니다.");
            for (int i = 0; i < plan.Items.Count; i++)
                Instantiate(itemPickupPrefab).Init(ItemInstance.Create(floorItems[i], 1, CurrentTier), plan.Items[i]);

            foreach (var spots in plan.RewardItems.GroupBy(r => r.room, r => r.position))
            {
                var pool = itemTable.RewardPool(spots.Key);
                if (pool == null) continue;
                var positions = spots.ToList();
                var rewards = pool.Draw(positions.Count, rng);
                for (int i = 0; i < rewards.Count; i++)
                    Instantiate(itemPickupPrefab).Init(ItemInstance.Create(rewards[i], 1, CurrentTier), positions[i]);
            }
        }

        /// <summary>잠긴 문마다 열쇠 하나 (위치는 SpawnPlanner가 잠긴 문을 지나지 않고 닿는 곳으로 정함).</summary>
        private void SpawnKeys(SpawnPlan plan)
        {
            if (plan.Keys.Count == 0) return;
            if (itemPickupPrefab == null)
            {
                Debug.LogWarning("itemPickupPrefab이 없어 열쇠를 놓지 못함 - 잠긴 문을 열 수 없다.");
                return;
            }
            foreach (var pos in plan.Keys)
                Instantiate(itemPickupPrefab).Init(ItemInstance.Create(keyItem, 1), pos);
        }

        /// <summary>층마다 확정으로 놓는 음식 (굶어 죽지 않도록 최소 공급량 보장).</summary>
        private void SpawnFood(SpawnPlan plan, DungeonRandom rng)
        {
            if (itemPickupPrefab == null || foodPool.Count == 0) return;
            foreach (var pos in plan.Food)
            {
                var data = foodPool[rng.Range(0, foodPool.Count)];
                if (data == null) continue;
                Instantiate(itemPickupPrefab).Init(ItemInstance.Create(data, 1), pos);
            }
        }

        /// <summary>상점으로 쓸 방: 입구/출구/특수방/통로가 아닌 일반 방 중 가장 넓은 곳. 없으면 null.</summary>
        private Room PickShopRoom(GeneratedDungeon dungeon)
        {
            return dungeon.Rooms
                .Where(r => r is StandardRoom && r.Bounds.width >= 4 && r.Bounds.height >= 4)
                .OrderByDescending(r => r.Bounds.width * r.Bounds.height)
                .FirstOrDefault();
        }

        /// <summary>상점 방 바닥을 테마의 상점 바닥 그림이나 전용 색으로 바꿔 멀리서도 알아볼 수 있게 (문 칸은 제외).</summary>
        private void TintShopRoom(DungeonRenderer renderer, GeneratedDungeon dungeon, Room room)
        {
            var shopFloorSprite = currentTheme != null ? currentTheme.shopFloorSprite : null;

            for (int x = room.Bounds.xMin; x < room.Bounds.xMax; x++)
            for (int y = room.Bounds.yMin; y < room.Bounds.yMax; y++)
            {
                var pos = new Vector2Int(x, y);
                if (!dungeon.Map.IsFloor(pos)) continue; // ㄱ자·원형처럼 영역을 꽉 채우지 않는 방의 벽
                if (dungeon.Doors.Any(d => d.Position == pos)) continue;
                if (shopFloorSprite != null) renderer.SetFloor(pos, shopFloorSprite, Color.white);
                else renderer.SetFloor(pos, currentTheme != null ? currentTheme.FloorSpriteAt(pos) : null, shopFloorColor);
            }
        }

        /// <summary>
        /// 상점 상품 진열: 방 안쪽(가장자리 1칸 제외)에 격자로 배치. 음식 1개 확정,
        /// 나머지는 상점 풀에서 중복 없이 뽑는다(풀이 작으면 중복 허용).
        /// </summary>
        private void SpawnShopStock(DungeonMap map, DungeonRandom rng)
        {
            if (currentShopRoom == null || itemPickupPrefab == null) return;

            var b = currentShopRoom.Bounds;
            var slots = new List<Vector2Int>();
            // 한 칸 띄어 진열 → 상품 사이로 걸어다닐 수 있고, 지나가다 의도치 않게 밟는 일이 줄어든다
            for (int y = b.yMax - 2; y > b.yMin; y -= 2)
            for (int x = b.xMin + 1; x < b.xMax - 1; x += 2)
            {
                var p = new Vector2Int(x, y);
                if (map.IsWalkable(p)) slots.Add(p);
            }
            int count = Mathf.Min(shopStockCount, slots.Count);
            if (count <= 0) return;

            var stock = new List<ItemData>();
            var food = foodPool.Where(f => f != null).ToList();
            if (food.Count > 0) stock.Add(food[rng.Range(0, food.Count)]);

            if (itemTable != null && itemTable.ShopPool != null)
                stock.AddRange(itemTable.ShopPool.Draw(count - stock.Count, rng));

            for (int i = 0; i < stock.Count && i < count; i++)
            {
                var inst = ItemInstance.Create(stock[i], 1, CurrentTier, forSale: true);
                var pickup = Instantiate(itemPickupPrefab);
                pickup.Init(inst, slots[i]);
                pickup.SetPrice(ShopPricing.PriceFor(inst, currentDepth, shopPriceDepthScaling));
            }
        }

        /// <summary>골드 더미 배치 (위치는 SpawnPlanner). 금액은 층이 깊을수록 증가하고, 보물방 더미는 더 크다.</summary>
        private void SpawnGold(SpawnPlan plan, DungeonRandom rng)
        {
            foreach (var pos in plan.Gold)
                GoldPickup.Spawn(pos, RollGoldAmount(1f, rng));
            foreach (var pos in plan.TreasureGold)
                GoldPickup.Spawn(pos, RollGoldAmount(treasureRoomGoldMultiplier, rng));
        }

        private int RollGoldAmount(float multiplier, DungeonRandom rng)
        {
            int lo = Mathf.Max(1, Mathf.Min(goldPerPile.x, goldPerPile.y));
            int hi = Mathf.Max(lo, goldPerPile.y);
            float depthMul = 1f + Mathf.Max(0f, goldDepthScaling) * (currentDepth - 1);
            return Mathf.Max(1, Mathf.RoundToInt(rng.Range(lo, hi + 1) * depthMul * multiplier));
        }

        private void SpawnMonsters(SpawnPlan plan, DungeonMap map, DungeonRandom rng)
        {
            foreach (var pos in plan.Monsters)
            {
                var data = PickMonster(rng);
                if (data == null) break; // 풀이 비었거나 현재 층에 등장 가능한 몬스터가 없음
                Instantiate(monsterPrefab).Init(data, map, currentPlayer, pos);
            }
        }

        /// <summary>재출현 때가 되면 플레이어에게 안 보이는 먼 칸에 몬스터 한 마리를 놓는다. 때와 자리는 MonsterRespawner가 정한다.</summary>
        private void TickRespawn()
        {
            if (respawner == null || !currentPlayer.IsAlive) return;

            var spot = respawner.Tick(CountAliveMonsters(), currentPlayer.GridPosition,
                t => MonsterController.FindAt(t) != null || (currentFog != null && currentFog.CanSee(t)));
            if (spot == null) return;

            var data = PickMonster(spawnRng);
            if (data == null) return;
            // 자지 않고 돌아다니게 해서 언젠가 플레이어와 마주치게 한다
            Instantiate(monsterPrefab).Init(data, currentMap, currentPlayer, spot.Value, MonsterState.Wandering);
            Debug.Log($"몬스터 재출현: {data.monsterName} {spot.Value}");
        }

        private static int CountAliveMonsters() => MonsterController.All.Count(m => m != null && m.IsAlive);

        /// <summary>현재 층에 등장 가능한 몬스터(minDepth~maxDepth, 보스 제외) 중 하나. 후보가 없으면 null.</summary>
        private MonsterData PickMonster(DungeonRandom rng) =>
            PickByWeight(monsterPool.Where(e => e != null && e.CanSpawnAt(currentDepth)).Select(e => (e.data, e.weight, e.minDepth)), rng);

        /// <summary>콘솔 spawn용 - center 주변의 비어있는 바닥 타일에 몬스터를 스폰.</summary>
        private void SpawnMonstersNear(Vector2Int center, int n)
        {
            if (currentMap == null || currentPlayer == null) return;

            var candidates = currentMap.GetAllWalkableTiles()
                .Where(t => t != currentPlayer.GridPosition && MonsterController.FindAt(t) == null)
                .OrderBy(t => GridUtils.ManhattanDistance(t, center))
                .Take(Mathf.Max(n * 3, n))   // 가까운 후보 중에서
                .OrderBy(_ => consoleRng.Value())
                .Take(n)
                .ToList();

            foreach (var pos in candidates)
            {
                var data = PickMonster(consoleRng);
                if (data == null) break;
                var monster = Instantiate(monsterPrefab);
                monster.Init(data, currentMap, currentPlayer, pos, MonsterState.Hunting); // 콘솔 소환은 바로 전투 테스트용
            }
        }
    }
}
