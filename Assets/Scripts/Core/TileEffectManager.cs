using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>타일에 얹히는 환경 효과(장판)의 종류.</summary>
    public enum TileEffectType
    {
        Fire,   // 위에 있으면 매 턴 화염 피해. 얼음을 녹인다.
        Frost,  // 위에 있으면 매 턴 둔화 +1스택 (3스택이면 빙결). 밖에선 매 턴 -1스택.
        Poison, // 위에 있을 때만 매 턴 독 피해 (몸에 남지 않음 - 남는 쪽은 맹독)
        Paralytic, // 위에 있으면 마비 (가스 위에 있는 동안 계속 갱신, 벗어나도 잠깐 남음)
    }

    /// <summary>
    /// 타일에 얹히는 환경 효과(화염/냉기/독 장판)를 관리. 매 턴:
    /// 1) 장판 위 액터에게 효과(피해/둔화)  2) 냉기 밖 액터의 둔화 감소
    /// 3) 지속시간 감소 + 사라진 장판 정리.
    ///
    /// 확산(불이 번지는 것)은 지금 없다 - 나중에 "불이 붙는 오브젝트"를 배치하는 방식으로
    /// 대체할 예정. 지금은 물약/함정 지점에서 원형 범위로 깔렸다가 시간이 지나면 사라진다.
    /// 상극 관계: 화염과 냉기는 같은 칸에 공존하지 않는다 (나중에 깔린 쪽이 이전 것을 지움).
    ///
    /// TurnManager.OnTurnCompleted에 구독해서 매 턴 자동으로 진행된다.
    /// </summary>
    public class TileEffectManager : MonoBehaviour
    {
        public static TileEffectManager Instance { get; private set; }

        [Header("화염")]
        [SerializeField] private int fireDamagePerTurn = 3;
        [SerializeField] private Color fireColor = new Color(1f, 0.45f, 0.1f, 0.75f);

        [Header("냉기")]
        [Tooltip("둔화가 3스택 쌓여 빙결됐을 때 얼어 있는 턴 수")]
        [SerializeField] private int freezeTurns = 2;
        [SerializeField] private Color frostColor = new Color(0.6f, 0.85f, 1f, 0.55f);

        [Header("독")]
        [Tooltip("독 장판의 기본 턴당 피해 (깔 때 따로 지정하지 않았을 때)")]
        [SerializeField] private int poisonDamagePerTurn = 2;
        [SerializeField] private Color poisonColor = new Color(0.45f, 0.85f, 0.3f, 0.55f);

        [Header("마비 가스")]
        [Tooltip("마비 가스 위에 있을 때 걸리는(갱신되는) 마비 턴 수")]
        [SerializeField] private int paralysisTurns = 2;
        [SerializeField] private Color paralyticColor = new Color(1f, 0.9f, 0.35f, 0.5f);

        private DungeonMap map;
        private PlayerController player;

        /// <summary>한 종류의 장판 상태. 타일별 남은 턴/촉발자/세기/시각 오브젝트.</summary>
        private class Layer
        {
            public readonly Dictionary<Vector2Int, int> turns = new();
            // 이 장판을 촉발한 행위자 (처치 보상 귀속용). null이면 자연 발생.
            public readonly Dictionary<Vector2Int, ITurnActor> instigators = new();
            // 타일별 세기 (독: 턴당 피해). 쓰지 않는 장판은 0.
            public readonly Dictionary<Vector2Int, int> power = new();
            public readonly Dictionary<Vector2Int, GameObject> visuals = new();
        }

        private readonly Dictionary<TileEffectType, Layer> layers = new()
        {
            { TileEffectType.Fire, new Layer() },
            { TileEffectType.Frost, new Layer() },
            { TileEffectType.Poison, new Layer() },
            { TileEffectType.Paralytic, new Layer() },
        };

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (TurnManager.Instance != null)
                TurnManager.Instance.OnTurnCompleted += Tick;
        }

        private void OnDisable()
        {
            if (TurnManager.Instance != null)
                TurnManager.Instance.OnTurnCompleted -= Tick;
        }

        /// <summary>레벨 시작 시 현재 맵/플레이어를 연결. 층 전환 때마다 호출.</summary>
        public void Bind(DungeonMap dungeonMap, PlayerController playerRef)
        {
            map = dungeonMap;
            player = playerRef;
            ClearAll();
        }

        // ── 장판 깔기 (외부 진입점) ───────────────────────────────

        /// <summary>
        /// 중심 타일에서 반경 radius 이내(원형)의 걸을 수 있는 타일에 화염을 붙임.
        /// instigator: 이 불을 촉발한 행위자. 이 불로 인한 피해와 처치는 instigator에게 귀속된다.
        /// </summary>
        public void IgniteArea(Vector2Int center, int radius, int duration, ITurnActor instigator)
            => PlaceArea(TileEffectType.Fire, center, radius, duration, instigator, 0);

        /// <summary>냉기 장판. 위에 있는 액터는 매 턴 둔화가 쌓이고, 3스택이면 빙결.</summary>
        public void FrostArea(Vector2Int center, int radius, int duration, ITurnActor instigator)
            => PlaceArea(TileEffectType.Frost, center, radius, duration, instigator, 0);

        /// <summary>독 장판. 위에 있는 동안만 매 턴 damagePerTurn(0 이하면 기본값) 피해.</summary>
        public void PoisonArea(Vector2Int center, int radius, int duration, int damagePerTurn, ITurnActor instigator)
            => PlaceArea(TileEffectType.Poison, center, radius, duration, instigator,
                         damagePerTurn > 0 ? damagePerTurn : poisonDamagePerTurn);

        /// <summary>마비 가스 장판. 위에 있는 액터는 마비된다 (가스 면역이면 무시).</summary>
        public void ParalyticArea(Vector2Int center, int radius, int duration, ITurnActor instigator)
            => PlaceArea(TileEffectType.Paralytic, center, radius, duration, instigator, 0);

        /// <summary>반경 안의 모든 장판을 제거 (정화 포션). 반환값: 제거한 장판 칸 수.</summary>
        public int ClearArea(Vector2Int center, int radius)
        {
            int removed = 0;
            foreach (var pos in AreaTiles(center, Mathf.Max(0, radius)))
            {
                foreach (var kv in layers)
                {
                    if (!kv.Value.turns.ContainsKey(pos)) continue;
                    Remove(kv.Key, pos);
                    removed++;
                }
            }
            return removed;
        }

        /// <summary>
        /// 반경 안(원형, 벽 제외)에 서 있는 살아있는 액터들의 Combatant. 장판을 남기지 않는
        /// 즉발 범위 효과(맹독 포션 투척 등)에서 사용.
        /// </summary>
        public List<Combatant> CombatantsInArea(Vector2Int center, int radius)
        {
            var area = new HashSet<Vector2Int>(AreaTiles(center, Mathf.Max(0, radius)));
            var result = new List<Combatant>();
            foreach (var a in LivingActors())
                if (area.Contains(a.Position)) result.Add(a.Combatant);
            return result;
        }

        /// <summary>해당 타일에 그 종류의 장판이 깔려 있는지.</summary>
        public bool Has(TileEffectType type, Vector2Int pos) => layers[type].turns.ContainsKey(pos);

        private void PlaceArea(TileEffectType type, Vector2Int center, int radius, int duration,
                               ITurnActor instigator, int power)
        {
            if (duration <= 0) return;
            foreach (var pos in AreaTiles(center, Mathf.Max(0, radius)))
                PlaceTile(type, pos, duration, instigator, power);
        }

        private void PlaceTile(TileEffectType type, Vector2Int pos, int duration, ITurnActor instigator, int power)
        {
            // 상극: 화염과 냉기는 공존하지 않는다 - 나중에 깔린 쪽이 이긴다
            if (type == TileEffectType.Fire) Remove(TileEffectType.Frost, pos);
            if (type == TileEffectType.Frost) Remove(TileEffectType.Fire, pos);

            var layer = layers[type];

            // 이미 깔려 있어도 가장 최근에 깐 행위자에게 귀속
            layer.instigators[pos] = instigator;

            // 지속시간/세기는 더 큰 쪽으로 갱신
            layer.turns[pos] = layer.turns.TryGetValue(pos, out var existing) ? Mathf.Max(existing, duration) : duration;
            layer.power[pos] = layer.power.TryGetValue(pos, out var p) ? Mathf.Max(p, power) : power;

            if (!layer.visuals.ContainsKey(pos))
                layer.visuals[pos] = CreateVisual(type, pos);
        }

        /// <summary>원형 범위 안의 걸을 수 있는 타일 (벽 제외).</summary>
        private IEnumerable<Vector2Int> AreaTiles(Vector2Int center, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    // 원형 판정: 중심으로부터의 실제 거리가 radius 이내인 타일만
                    if (dx * dx + dy * dy > radius * radius) continue;
                    var pos = new Vector2Int(center.x + dx, center.y + dy);
                    if (map != null && !map.IsWalkable(pos)) continue; // 벽에는 안 깔림
                    yield return pos;
                }
            }
        }

        // ── 턴 진행 ──────────────────────────────────────────────

        private void Tick()
        {
            // 1) 장판 위 액터에게 효과 + 냉기 밖 액터는 둔화 감소
            foreach (var actor in LivingActors())
                ApplyTileEffects(actor);

            // 2) 지속시간 감소 + 사라진 장판 정리
            foreach (var kv in layers)
            {
                var type = kv.Key;
                var layer = kv.Value;
                if (layer.turns.Count == 0) continue;

                foreach (var pos in layer.turns.Keys.ToList())
                {
                    layer.turns[pos]--;
                    if (layer.turns[pos] <= 0) Remove(type, pos);
                }
            }
        }

        /// <summary>한 액터가 서 있는 칸의 장판 효과를 적용.</summary>
        private void ApplyTileEffects(ActorRef actor)
        {
            var pos = actor.Position;
            var status = actor.Combatant.Status;

            // 화염: 얼음을 녹이고 피해
            if (layers[TileEffectType.Fire].turns.ContainsKey(pos))
            {
                status.Thaw();
                layers[TileEffectType.Fire].instigators.TryGetValue(pos, out var by);
                actor.TakeDamage(fireDamagePerTurn, DamageSource.Fire(by));
                if (!actor.IsAlive) return;
            }

            // 냉기: 위에 있으면 둔화 +1 (3스택이면 빙결), 밖이면 -1
            if (layers[TileEffectType.Frost].turns.ContainsKey(pos))
            {
                bool wasFrozen = status.IsFrozen;
                bool froze = status.AddSlowStack(freezeTurns);
                if (actor.IsPlayer && !wasFrozen)
                {
                    if (froze) MessageLog.Post("몸이 꽁꽁 얼어붙었다!", MessageLog.Bad);
                    else MessageLog.Post($"냉기에 몸이 굳어간다... (둔화 {status.SlowStacks}/{StatusEffects.MaxSlowStacks})", MessageLog.Bad);
                }
            }
            else
            {
                status.DecaySlowStack();
            }

            // 이하 가스류 - 정화 포션의 가스 면역이면 무시
            if (status.IsGasImmune) return;

            // 마비 가스: 위에 있는 동안 마비가 계속 갱신된다
            if (layers[TileEffectType.Paralytic].turns.ContainsKey(pos))
            {
                bool was = status.IsParalyzed;
                status.ApplyParalysis(paralysisTurns);
                if (actor.IsPlayer && !was) MessageLog.Post("마비 가스를 들이마셨다! 몸이 굳는다.", MessageLog.Bad);
            }

            // 독: 위에 있는 동안만 피해 (몸에 남지 않음)
            var poison = layers[TileEffectType.Poison];
            if (poison.turns.ContainsKey(pos))
            {
                poison.instigators.TryGetValue(pos, out var by);
                int dmg = poison.power.TryGetValue(pos, out var p) && p > 0 ? p : poisonDamagePerTurn;
                actor.TakeDamage(dmg, DamageSource.Poison(by));
            }
        }

        /// <summary>플레이어/몬스터를 같은 방식으로 다루기 위한 얇은 래퍼.</summary>
        private readonly struct ActorRef
        {
            private readonly PlayerController p;
            private readonly MonsterController m;

            public ActorRef(PlayerController player) { p = player; m = null; }
            public ActorRef(MonsterController monster) { p = null; m = monster; }

            public bool IsPlayer => p != null;
            public bool IsAlive => p != null ? p.IsAlive : m != null && m.IsAlive;
            public Vector2Int Position => p != null ? p.GridPosition : m.GridPosition;
            public Combatant Combatant => p != null ? p.Combatant : m.Combatant;

            public void TakeDamage(int amount, DamageSource source)
            {
                if (p != null) p.TakeDamage(amount, source);
                else m.TakeDamage(amount, source);
            }
        }

        /// <summary>현재 살아있는 모든 액터 (순회 중 사망으로 목록이 바뀌어도 안전하도록 복사본).</summary>
        private List<ActorRef> LivingActors()
        {
            var list = new List<ActorRef>();
            if (player != null && player.IsAlive) list.Add(new ActorRef(player));
            foreach (var m in MonsterController.All.ToList())
                if (m != null && m.IsAlive) list.Add(new ActorRef(m));
            return list;
        }

        // ── 정리 / 시각 표시 ─────────────────────────────────────

        private void Remove(TileEffectType type, Vector2Int pos)
        {
            var layer = layers[type];
            layer.turns.Remove(pos);
            layer.instigators.Remove(pos);
            layer.power.Remove(pos);
            if (layer.visuals.TryGetValue(pos, out var go))
            {
                if (go != null) Destroy(go);
                layer.visuals.Remove(pos);
            }
        }

        private GameObject CreateVisual(TileEffectType type, Vector2Int pos)
        {
            var go = new GameObject(type.ToString());
            go.transform.SetParent(transform);
            go.transform.position = GridUtils.GridToWorld(pos);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteUtils.GetSharedWhiteSquare();
            sr.color = type switch
            {
                TileEffectType.Frost => frostColor,
                TileEffectType.Poison => poisonColor,
                TileEffectType.Paralytic => paralyticColor,
                _ => fireColor,
            };
            // 바닥/문보다 위, 안개(0)보다 아래 - 지형처럼 안 보이는 칸에서는 어두워지거나 가려진다.
            // 가스류(독/마비)는 화염/냉기 위에 겹쳐 보이도록 한 칸 위.
            sr.sortingOrder = type == TileEffectType.Poison || type == TileEffectType.Paralytic ? -1 : -2;
            return go;
        }

        private void ClearAll()
        {
            foreach (var layer in layers.Values)
            {
                foreach (var go in layer.visuals.Values)
                    if (go != null) Destroy(go);
                layer.turns.Clear();
                layer.instigators.Clear();
                layer.power.Clear();
                layer.visuals.Clear();
            }
        }
    }
}
