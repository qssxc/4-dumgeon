namespace DungeonCore
{
    /// <summary>
    /// 던전 한 층을 생성한다. 실제 작업은 단계별 클래스(Stages/)가 나눠 맡고,
    /// 이 클래스는 순서대로 호출만 한다:
    ///   LayoutStage(방 배치) → LoopStage(루프 연결) → RoleStage(입구/출구/보물방)
    ///   → NormalizeStage(좌표 정규화) → BuildStage(Room 생성·문·그리기)
    ///
    /// 단계 순서를 바꾸면 난수 소비 순서가 바뀌어 같은 seed에서도 다른 던전이 나온다.
    /// </summary>
    public class DungeonGenerator
    {
        private const int MapMargin = 2;

        public GeneratedDungeon Generate(GenerationSettings settings)
        {
            var layout = LayoutStage.Build(settings);
            LoopStage.Apply(layout, settings.extraLoopChance);
            var roles = RoleStage.Assign(layout, settings.treasureRoomChance);
            var mapSize = NormalizeStage.Apply(layout, MapMargin);
            return BuildStage.Build(layout, roles, mapSize);
        }
    }
}
