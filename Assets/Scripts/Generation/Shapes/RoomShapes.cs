namespace DungeonCore
{
    /// <summary>꽉 찬 사각형. 어떤 크기에도 맞아서 다른 모양이 안 맞을 때의 기본값이기도 하다.</summary>
    public sealed class RectangleShape : RoomShape
    {
        public override int MinSize => 1;
        protected override bool IsFloor(int x, int y, int w, int h) => true;
    }

    /// <summary>원형 (가로세로가 다르면 타원).</summary>
    public sealed class CircleShape : RoomShape
    {
        public override int MinSize => 5;

        protected override bool IsFloor(int x, int y, int w, int h)
        {
            // 칸 중심이 영역에 내접하는 타원 안인지. 오차가 없도록 정수로 비교
            int dx = 2 * x + 1 - w, dy = 2 * y + 1 - h;
            return dx * dx * h * h + dy * dy * w * w <= w * w * h * h;
        }
    }

    /// <summary>ㄱ자형: 한쪽 구석 1/4이 벽.</summary>
    public sealed class LShape : RoomShape
    {
        public override int MinSize => 5;
        protected override bool IsFloor(int x, int y, int w, int h) => x >= w / 2 || y >= h / 2;
    }

    /// <summary>ㅜ자형: 위쪽 절반은 가로 막대, 아래쪽은 가운데 기둥만.</summary>
    public sealed class TShape : RoomShape
    {
        public override int MinSize => 6;
        protected override bool IsFloor(int x, int y, int w, int h) => y >= h / 2 || (x >= w / 3 && x < w - w / 3);
    }

    /// <summary>십자형: 네 구석이 벽.</summary>
    public sealed class CrossShape : RoomShape
    {
        public override int MinSize => 6;

        protected override bool IsFloor(int x, int y, int w, int h) =>
            (x >= w / 3 && x < w - w / 3) || (y >= h / 3 && y < h - h / 3);
    }

    /// <summary>ㄷ자형: 한 변의 가운데가 안쪽으로 파임.</summary>
    public sealed class UShape : RoomShape
    {
        public override int MinSize => 6;
        protected override bool IsFloor(int x, int y, int w, int h) => y < h / 2 || x < w / 3 || x >= w - w / 3;
    }

    /// <summary>ㅁ자형: 가운데가 벽으로 막혀 빙 돌아가는 방.</summary>
    public sealed class RingShape : RoomShape
    {
        public override int MinSize => 7;

        protected override bool IsFloor(int x, int y, int w, int h) =>
            x < w / 3 || x >= w - w / 3 || y < h / 3 || y >= h - h / 3;
    }
}
