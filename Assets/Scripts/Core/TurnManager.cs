using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DungeonCore
{
    public enum TurnState
    {
        WaitingForPlayerInput,  // 플레이어 입력 대기 중 (루프는 여기서 멈춤)
        Processing,             // 액터들이 순서대로 행동 처리 중
    }

    /// <summary>
    /// 게임의 심장부. 모든 ITurnActor를 등록받아 에너지 기반으로 행동 순서를 관리한다.
    /// 씬에 하나만 존재하는 싱글턴으로 두되, 나중에 필요하면 DI로 바꿔도 됨.
    ///
    /// 한 번의 처리(RequestProcessTurn)는 "입력 액터(플레이어)가 한 번 행동하고,
    /// 다음에 다시 행동할 수 있을 때까지 흐른 시간" 동안 다른 액터들을 행동시킨다.
    /// 에너지가 ActionCost 이상 남아 있는 동안은 계속 행동하므로 속도가 실제로 의미를 가진다.
    ///   - 속도 200 몬스터: 플레이어(100) 1행동마다 2번 행동
    ///   - 속도 50 몬스터: 플레이어 2행동마다 1번 행동
    ///   - 신속 상태 플레이어(150): 몬스터(100) 2행동마다 3번 행동
    /// 또한 행동마다 걸리는 시간이 다를 수 있다(ITurnActor.LastActionTime).
    ///   - 이동 0.5(이동 2배속 몬스터): 플레이어 1행동마다 2칸 이동, 공격은 1번
    ///   - 공격 1.5(느린 공격): 플레이어 3행동마다 2번 공격
    /// </summary>
    public class TurnManager : MonoBehaviour
    {
        public static TurnManager Instance { get; private set; }

        /// <summary>한 턴 처리(플레이어 행동 1회 + 그 사이 다른 액터들의 행동)가 끝날 때마다 발생. 화염/독 등 시간 기반 시스템이 구독.</summary>
        public event System.Action OnTurnCompleted;

        private const float ActionCost = 100f;
        private const int MaxRoundsPerProcess = 1000; // 속도 0 등 잘못된 데이터로 무한 루프에 빠지는 것 방지

        private readonly List<ITurnActor> actors = new();
        public TurnState State { get; private set; } = TurnState.WaitingForPlayerInput;

        /// <summary>게임 시작 후 경과한 턴 수. 플레이어(입력 액터)가 행동할 때마다 1씩 증가.</summary>
        public int TurnCount { get; private set; }

        /// <summary>
        /// 지금 처리 중인 턴의 번호. 빠른 몬스터는 플레이어보다 먼저 행동하는데, 그때 TurnCount는 아직 지난 턴 값이다.
        /// "다음 턴에" 일어날 일을 예약할 때는 이 값을 기준으로 센다.
        /// </summary>
        public int CurrentTurn { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        public void Register(ITurnActor actor)
        {
            if (!actors.Contains(actor))
                actors.Add(actor);
        }

        public void Unregister(ITurnActor actor)
        {
            actors.Remove(actor);
        }

        /// <summary>
        /// 플레이어가 입력(이동/공격 등)을 했을 때 외부(PlayerController)에서 호출.
        /// 이 호출을 기점으로 "한 턴"이 처리된다.
        /// </summary>
        public void RequestProcessTurn()
        {
            if (State != TurnState.WaitingForPlayerInput) return;
            StartCoroutine(ProcessTurnRoutine());
        }

        private IEnumerator ProcessTurnRoutine()
        {
            State = TurnState.Processing;
            CurrentTurn = TurnCount + 1;

            bool inputActorActed = false;

            for (int round = 0; round < MaxRoundsPerProcess; round++)
            {
                var living = actors.Where(a => a.IsAlive).ToList();
                bool hasInputActor = living.Any(a => a.WaitsForInput);

                // 입력 액터가 이미 행동했고 더 남은 입력 액터가 없으면(사망 등) 종료
                if (inputActorActed && !hasInputActor) break;

                // 행동 가능한 액터가 아무도 없을 때만 시간이 흐른다(속도만큼 에너지 충전)
                if (!living.Any(a => a.Energy >= ActionCost))
                {
                    foreach (var actor in living)
                        actor.Energy += Mathf.Max(0, actor.Speed);
                }

                // 에너지가 충분한 순서대로 행동 (에너지 높은 순 = 빠른 놈부터)
                var readyActors = living
                    .Where(a => a.Energy >= ActionCost)
                    .OrderByDescending(a => a.Energy)
                    .ToList();

                if (readyActors.Count == 0) continue; // 아직 아무도 준비 안 됨 - 다시 충전

                bool stop = false;
                foreach (var actor in readyActors)
                {
                    if (!actor.IsAlive) continue; // 이전 행동으로 죽었을 수 있음
                    if (actor.Energy < ActionCost) continue;

                    if (actor.WaitsForInput)
                    {
                        // 플레이어가 두 번째로 행동할 차례가 오면 새 입력을 받아야 하므로 멈춘다.
                        // (남은 에너지는 그대로 보존 → 다음 처리에서 이어서 진행)
                        if (inputActorActed) { stop = true; break; }
                        inputActorActed = true;
                        TurnCount++;
                    }

                    actor.Energy -= ActionCost;
                    yield return StartCoroutine(actor.TakeTurn(this));
                    // 표준(1)과 다른 시간이 든 행동이면 차액만큼 에너지를 더 빼거나 돌려준다.
                    actor.Energy -= ActionCost * (Mathf.Max(0.1f, actor.LastActionTime) - 1f);
                }

                if (stop) break;

                // 입력 액터가 처음부터 없으면(테스트 씬 등) 기존처럼 한 라운드만 처리
                if (!hasInputActor) break;
            }

            State = TurnState.WaitingForPlayerInput;
            OnTurnCompleted?.Invoke();
        }
    }
}
