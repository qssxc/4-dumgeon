using System.Collections.Generic;

namespace DungeonCore
{
    /// <summary>
    /// 던전 한 층을 생성한다. 실제 작업은 단계별 클래스(Stages/)가 나눠 맡고,
    /// 이 클래스는 순서대로 호출만 한다:
    ///   LayoutStage(방 배치) → RoleStage(입구/출구/특수방) → LoopStage(루프 연결)
    ///   → NormalizeStage(좌표 정규화) → ShapeStage(일반 방 모양) → PassageStage(통로 종류)
    ///   → BuildStage(Room 생성·문·그리기)
    ///
    /// 역할을 루프보다 먼저 정하므로, 특수방은 트리 상태(루프 전)의 문 개수를 보고 배치되고
    /// AllowLoops=false인 특수방은 루프가 붙지 않아 배치 당시 문 개수가 그대로 유지된다.
    ///
    /// 같은 seed와 settings면 항상 같은 던전이 나온다. 전역 UnityEngine.Random은 쓰지 않는다.
    /// 단계 순서를 바꾸면 난수 소비 순서가 바뀌어 같은 seed에서도 다른 던전이 나온다.
    /// </summary>
    public class DungeonGenerator
    {
        private const int MapMargin = 2;

        private readonly IReadOnlyList<SpecialRoomType> specialRooms;

        /// <param name="specialRooms">쓸 특수방 목록. null이면 SpecialRoomCatalog.CreateDefault(settings).</param>
        public DungeonGenerator(IReadOnlyList<SpecialRoomType> specialRooms = null)
        {
            this.specialRooms = specialRooms;
        }

        /// <param name="depth">층 번호 (1부터). 특수방의 등장 층 조건 등에 쓰인다.</param>
        public GeneratedDungeon Generate(GenerationSettings settings, int seed, int depth)
        {
            var rng = new DungeonRandom(seed);

            var layout = LayoutStage.Build(settings, rng);
            var roles = RoleStage.Assign(layout, specialRooms ?? SpecialRoomCatalog.CreateDefault(settings), depth, rng);
            LoopStage.Apply(layout, settings.extraLoopChance, rng, roles.RoomsWithoutLoops());
            var mapSize = NormalizeStage.Apply(layout, MapMargin);

            var shapes = ShapeStage.Assign(layout, roles, RoomShapeCatalog.Create(settings.shapeWeights), rng);

            var passages = PassageStage.Assign(layout, settings.passageWeights, depth, rng);

            var dungeon = BuildStage.Build(layout, roles, mapSize, shapes, passages);
            dungeon.Seed = seed;
            dungeon.Depth = depth;
            return dungeon;
        }

        /// <summary>
        /// 게임 한 판의 seed와 층 번호로 그 층의 seed를 만든다. 같은 판 seed면 층마다 항상 같은 던전이
        /// 나오고, 층끼리는 서로 다른 던전이 나온다. (HashCode.Combine은 프로세스마다 달라서 쓰지 않음)
        /// </summary>
        public static int FloorSeed(int runSeed, int depth)
        {
            unchecked
            {
                uint h = (uint)runSeed ^ ((uint)depth * 0x9E3779B9u);
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (int)h;
            }
        }
    }
}
