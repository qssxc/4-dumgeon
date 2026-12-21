using System.Collections.Generic;
using UnityEngine;

namespace DungeonCore
{
    /// <summary>DungeonGenerator.Generate()의 결과물. 맵/방 목록/입구·출구/문 위치를 한 번에 담는다.</summary>
    public class GeneratedDungeon
    {
        public DungeonMap Map;
        public List<Room> Rooms;
        public EntranceRoom Entrance;
        public ExitRoom Exit;
        public List<Door> Doors = new();
        public int Seed;  // 이 층을 만든 seed - 같은 값으로 다시 생성하면 같은 던전이 나온다
        public int Depth; // 몇 층인지 (1부터)
    }
}
