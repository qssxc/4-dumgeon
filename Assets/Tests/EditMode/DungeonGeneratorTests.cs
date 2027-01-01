using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// DungeonGenerator 전체 동작을 고정하는 테스트 (리팩터링 안전망).
    /// 여러 seed로 생성한 던전이 항상 지켜야 하는 불변 조건과,
    /// 특정 seed의 결과 지문(fingerprint)을 검사한다.
    /// </summary>
    public class DungeonGeneratorTests
    {
        private const int SeedCount = 300;

        private static readonly Vector2Int[] Dirs4 =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
        };

        private List<(int seed, GeneratedDungeon dungeon)> samples;
        private GenerationSettings settings;

        [OneTimeSetUp]
        public void GenerateSamples()
        {
            settings = new GenerationSettings();
            samples = new List<(int, GeneratedDungeon)>();
            for (int seed = 0; seed < SeedCount; seed++)
                samples.Add((seed, Generate(seed)));
        }

        private GeneratedDungeon Generate(int seed) => new DungeonGenerator().Generate(settings, seed, depth: 1);

        /// <summary>모든 샘플에 check를 돌려, 실패한 seed와 사유를 모아 한 번에 보고한다.</summary>
        private void ForEachSample(System.Func<GeneratedDungeon, string> check)
        {
            var failures = new List<string>();
            foreach (var (seed, dungeon) in samples)
            {
                string error = check(dungeon);
                if (error != null) failures.Add($"seed {seed}: {error}");
            }
            Assert.IsEmpty(failures, $"{failures.Count}/{SeedCount}개 seed 실패:\n" +
                                     string.Join("\n", failures.Take(10)));
        }

        // ───────────── 결정성 ─────────────

        [Test]
        public void SameSeed_ProducesIdenticalDungeon()
        {
            foreach (int seed in new[] { 0, 7, 123 })
                Assert.AreEqual(Fingerprint(Generate(seed)), Fingerprint(Generate(seed)), $"seed {seed}");
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentDungeons()
        {
            var distinct = samples.Select(s => Fingerprint(s.dungeon)).Distinct().Count();
            Assert.AreEqual(SeedCount, distinct);
        }

        [Test]
        public void Generate_RecordsSeed_AndLeavesGlobalRandomUntouched()
        {
            var before = Random.state;
            var d = Generate(77);
            Assert.AreEqual(77, d.Seed);
            Assert.AreEqual(before, Random.state, "생성기가 전역 UnityEngine.Random을 소비함");
        }

        [Test]
        public void FloorSeed_IsStablePerFloor_AndDiffersAcrossFloorsAndRuns()
        {
            Assert.AreEqual(DungeonGenerator.FloorSeed(1234, 3), DungeonGenerator.FloorSeed(1234, 3));

            var floors = Enumerable.Range(1, 50).Select(depth => DungeonGenerator.FloorSeed(1234, depth));
            Assert.AreEqual(50, floors.Distinct().Count(), "같은 판의 층끼리 seed가 겹침");

            var runs = Enumerable.Range(1, 50).Select(run => DungeonGenerator.FloorSeed(run, 1));
            Assert.AreEqual(50, runs.Distinct().Count(), "다른 판의 1층끼리 seed가 겹침");
        }

        // 방 모양은 사각형, 통로는 갈림길 없는 짧은 기본 통로만 쓰는 가장 단순한 설정.
        // 크기도 직접 적어 두므로 기본 크기를 바꿔도 값이 그대로여야 한다.
        [TestCase(1, ExpectedResult = "f58eb675c9dbcf62")]
        [TestCase(42, ExpectedResult = "be8c9df19aa39e3d")]
        [TestCase(2024, ExpectedResult = "445243e28c6a6b73")]
        public string Seed_ProducesKnownLayout_WithPlainRoomsAndTunnels(int seed)
        {
            var plain = new GenerationSettings
            {
                roomCount = 11,
                contentMaxSize = 11,
                shapeWeights = new RoomShapeWeights { circle = 0, lShape = 0, tShape = 0, cross = 0 },
                passageWeights = new[] { new PassageWeights { tunnel = 1 } },
                tunnelMaxSize = 5,
                passageBranchChance = 0f,
            };
            return Hash(Fingerprint(new DungeonGenerator().Generate(plain, seed, depth: 1)));
        }

        [TestCase(1, ExpectedResult = "29357ebfd6b180af")]
        [TestCase(42, ExpectedResult = "9012ed6c98427710")]
        [TestCase(2024, ExpectedResult = "fa301e4d6d2ad3bf")]
        public string Seed_ProducesKnownLayout(int seed)
        {
            // 생성 결과가 바뀌면 실패한다. RNG 소비 순서나 기본 설정값을 의도적으로 바꾼 경우에만 값을 갱신할 것.
            return Hash(Fingerprint(Generate(seed)));
        }

        // ───────────── 연결성 ─────────────

        [Test]
        public void AllFloorTiles_AreReachableFromEntrance()
        {
            // 잠긴 방 안쪽은 문을 열기 전엔 못 가므로 제외 (기본 카탈로그에 잠긴 방이 없으면 전부)
            ForEachSample(d =>
            {
                var floor = d.Map.GetAllWalkableTiles()
                    .Where(t => !d.LockedDoors.Any(l => l.Guards.Bounds.Contains(t)))
                    .ToList();
                var reached = FloodFill(d.Map, d.Entrance.Center);
                return reached.Count == floor.Count ? null : $"도달 {reached.Count}/{floor.Count}칸";
            });
        }

        [Test]
        public void EntranceCenterAndStairs_AreWalkable()
        {
            ForEachSample(d =>
                !d.Map.IsWalkable(d.Entrance.Center) ? "입구 중앙이 벽" :
                !d.Map.IsWalkable(d.Exit.StairsPosition) ? "계단이 벽" :
                null);
        }

        // ───────────── 방 역할 ─────────────

        [Test]
        public void RoomRoles_AreAssignedOnce()
        {
            ForEachSample(d =>
            {
                int entrances = d.Rooms.Count(r => r is EntranceRoom);
                int exits = d.Rooms.Count(r => r is ExitRoom);
                int treasures = d.Rooms.Count(r => r is TreasureRoom);
                if (entrances != 1) return $"입구 {entrances}개";
                if (exits != 1) return $"출구 {exits}개";
                if (treasures > 1) return $"보물방 {treasures}개";
                if (ReferenceEquals(d.Entrance, d.Exit)) return "입구와 출구가 같은 방";
                if (!d.Rooms.Contains(d.Entrance) || !d.Rooms.Contains(d.Exit)) return "입구/출구가 Rooms에 없음";
                return null;
            });
        }

        [Test]
        public void NonTunnelRoomCount_IsAtLeastRoomCount()
        {
            // 통로 체인이 실패하면 그 칸이 일반 방으로 편입되므로 roomCount보다 많을 수 있다 (현재 동작).
            ForEachSample(d =>
            {
                int content = d.Rooms.Count(r => !(r is PassageRoom));
                return content >= settings.roomCount ? null : $"일반 방 {content}개 < {settings.roomCount}";
            });
        }

        // ───────────── 기하 ─────────────

        [Test]
        public void Rooms_KeepAtLeastOneWallTileApart()
        {
            ForEachSample(d =>
            {
                for (int i = 0; i < d.Rooms.Count; i++)
                {
                    var b = d.Rooms[i].Bounds;
                    var inflated = new RectInt(b.x - 1, b.y - 1, b.width + 2, b.height + 2);
                    for (int j = i + 1; j < d.Rooms.Count; j++)
                        if (inflated.Overlaps(d.Rooms[j].Bounds))
                            return $"방 {i}({b})와 방 {j}({d.Rooms[j].Bounds})가 붙거나 겹침";
                }
                return null;
            });
        }

        [Test]
        public void Doors_PassStraightThroughAWall_SoTheirSpriteDirectionIsClear()
        {
            int front = 0, side = 0;
            ForEachSample(d =>
            {
                foreach (var door in d.Doors)
                {
                    var pos = door.Position;
                    bool isSide = DoorSprites.IsSide(d.Map, pos);
                    if (isSide) side++; else front++;

                    var through = isSide ? Vector2Int.right : Vector2Int.up;
                    var along = isSide ? Vector2Int.up : Vector2Int.right;
                    if (!d.Map.IsFloor(pos + through) || !d.Map.IsFloor(pos - through)) return $"문 {pos}의 앞뒤가 막힘";
                    if (d.Map.IsFloor(pos + along) || d.Map.IsFloor(pos - along)) return $"문 {pos}의 옆이 벽이 아님";
                }
                return null;
            });
            Assert.Greater(front, 0, "정면 문이 없음");
            Assert.Greater(side, 0, "측면 문이 없음");
        }

        [Test]
        public void FloorTiles_StayInsideMapInterior()
        {
            ForEachSample(d =>
            {
                foreach (var t in d.Map.GetAllFloorTiles())
                    if (t.x < 1 || t.y < 1 || t.x > d.Map.width - 2 || t.y > d.Map.height - 2)
                        return $"바닥 {t}가 맵({d.Map.width}x{d.Map.height}) 최외곽 밖";
                return null;
            });
        }

        [Test]
        public void Doors_AreWalkableAndJoinExactlyTwoRooms()
        {
            ForEachSample(d =>
            {
                foreach (var x in d.Doors)
                {
                    var door = x.Position;
                    if (!d.Map.IsWalkable(door)) return $"문 {door}가 벽";
                    if (d.Rooms.Any(r => r.Bounds.Contains(door))) return $"문 {door}가 방 안에 있음";

                    var touching = d.Rooms.Where(r => Dirs4.Any(dir => r.Bounds.Contains(door + dir))).ToList();
                    if (touching.Count != 2) return $"문 {door}에 맞닿은 방 {touching.Count}개";
                    if (!touching.Contains(x.A) || !touching.Contains(x.B)) return $"문 {door}의 A/B가 실제로 맞닿은 방과 다름";
                }
                return null;
            });
        }

        [Test]
        public void Doors_BlockSight_UnlessBetweenPassages()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var d = Generate(seed);
                foreach (var door in d.Doors)
                {
                    Assert.IsTrue(d.Map.IsWalkable(door.Position), $"seed {seed}: 문 {door.Position}");
                    bool betweenPassages = door.A is PassageRoom && door.B is PassageRoom;
                    Assert.AreEqual(!betweenPassages, d.Map.BlocksSight(door.Position), $"seed {seed}: 문 {door.Position}");
                }
                int blockers = d.Map.GetAllWalkableTiles().Count(d.Map.BlocksSight);
                Assert.AreEqual(d.Doors.Where(x => !x.IsOpen).Select(x => x.Position).Distinct().Count(), blockers,
                    $"seed {seed}: 문이 아닌 바닥이 시야를 가림");
            }
        }

        [Test]
        public void TunnelRooms_HaveAtLeastTwoDoors()
        {
            ForEachSample(d =>
            {
                foreach (var tunnel in d.Rooms.OfType<PassageRoom>())
                {
                    int doors = d.Doors.Count(door => door.Connects(tunnel));
                    if (doors < 2) return $"통로 {tunnel.Bounds}의 문 {doors}개 (막다른 통로)";
                }
                return null;
            });
        }

        // ───────────── 도우미 ─────────────

        private static HashSet<Vector2Int> FloodFill(DungeonMap map, Vector2Int start)
        {
            var visited = new HashSet<Vector2Int>();
            if (!map.IsWalkable(start)) return visited;

            var queue = new Queue<Vector2Int>();
            visited.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var dir in Dirs4)
                {
                    var next = cur + dir;
                    if (map.IsWalkable(next) && visited.Add(next)) queue.Enqueue(next);
                }
            }
            return visited;
        }

        /// <summary>맵 크기 + 방(타입/영역) + 문 + 정렬된 바닥 칸을 문자열로 직렬화.</summary>
        private static string Fingerprint(GeneratedDungeon d)
        {
            var sb = new StringBuilder();
            sb.Append($"map {d.Map.width}x{d.Map.height}\n");
            foreach (var r in d.Rooms)
                sb.Append($"{r.GetType().Name} {r.Bounds.x},{r.Bounds.y},{r.Bounds.width},{r.Bounds.height}\n");
            foreach (var door in d.Doors)
                sb.Append($"door {door.Position.x},{door.Position.y}\n");
            foreach (var t in d.Map.GetAllFloorTiles().OrderBy(t => t.x).ThenBy(t => t.y))
                sb.Append($"{t.x},{t.y};");
            return sb.ToString();
        }

        /// <summary>FNV-1a 64비트 - 플랫폼/런타임과 무관하게 안정적인 해시.</summary>
        private static string Hash(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in s)
            {
                h ^= c;
                h *= 1099511628211UL;
            }
            return h.ToString("x16");
        }
    }
}
