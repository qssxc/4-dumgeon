using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 특수방 확장 구조 테스트. 테스트 전용 특수방을 만들어 "Room 서브클래스 + SpecialRoomType만으로
    /// 생성·스폰·분류까지 동작하는지"와 RoleStage의 배정 조건(층, 확률, Fits, 중복 금지)을 검사한다.
    /// </summary>
    public class SpecialRoomTests
    {
        // ───────────── 테스트 전용 특수방 ─────────────

        /// <summary>몬스터·함정 금지, 아이템 확정인 특수방 (예: 상점·제단 같은 방).</summary>
        private class ShrineRoom : Room
        {
            private readonly bool guaranteesItem;
            public ShrineRoom(RectInt bounds, bool guaranteesItem) : base(bounds) { this.guaranteesItem = guaranteesItem; }
            public override RoomCategory Category => RoomCategory.Special;
            public override bool AllowsMonsters => false;
            public override bool AllowsTraps => false;
            public override bool GuaranteesItem => guaranteesItem;
            public override void Paint(DungeonCanvas canvas) => canvas.CarveRect(Bounds);
        }

        private class ShrineRoomType : SpecialRoomType
        {
            private readonly int minDepth;
            private readonly System.Func<RoomCandidate, bool> fits;
            public readonly List<RoomCandidate> Seen = new();

            private readonly bool allowLoops;
            private readonly bool locked;
            private readonly bool guaranteesItem;

            public ShrineRoomType(float chance = 1f, int minDepth = 1, System.Func<RoomCandidate, bool> fits = null,
                                  bool allowLoops = true, bool locked = false, bool guaranteesItem = true)
                : base(chance)
            {
                this.minDepth = minDepth;
                this.fits = fits;
                this.allowLoops = allowLoops;
                this.locked = locked;
                this.guaranteesItem = guaranteesItem;
            }

            public override int MinDepth => minDepth;
            public override bool AllowLoops => allowLoops;
            public override bool Locked => locked;

            public override bool Fits(RoomCandidate c)
            {
                Seen.Add(c);
                return fits == null || fits(c);
            }

            public override Room Create(RectInt bounds) => new ShrineRoom(bounds, guaranteesItem);
        }

        // ───────────── RoleStage 배정 조건 ─────────────

        /// <summary>
        /// 0-1-2-3 일렬 + 1에 가지로 붙은 4.
        /// 문 개수: 0:1, 1:3, 2:2, 3:1, 4:1 / 입구(0)에서 거리: 1:1, 2:2, 3:3, 4:2 → 출구는 3.
        /// </summary>
        private static RoomLayout MakeBranchLayout()
        {
            var layout = new RoomLayout();
            foreach (var b in new[]
                     {
                         new RectInt(0, 0, 5, 5), new RectInt(6, 0, 5, 5), new RectInt(12, 0, 5, 5),
                         new RectInt(18, 0, 5, 5), new RectInt(6, 6, 5, 5),
                     })
                layout.Contents.Add(layout.AddRoom(b));
            layout.Edges.Add(new RoomEdge(0, 1));
            layout.Edges.Add(new RoomEdge(1, 2));
            layout.Edges.Add(new RoomEdge(2, 3));
            layout.Edges.Add(new RoomEdge(1, 4));
            return layout;
        }

        [Test]
        public void Fits_ReceivesDoorCountAndDistance_ForEachCandidate()
        {
            var type = new ShrineRoomType();
            RoleStage.Assign(MakeBranchLayout(), new[] { type }, 1, new DungeonRandom(0));

            // 입구(0)·출구(3)는 후보가 아니다
            var seen = type.Seen.Select(c => (c.Bounds.x, c.Bounds.y, c.DoorCount, c.DistanceFromEntrance)).ToList();
            CollectionAssert.AreEquivalent(new[] { (6, 0, 3, 1), (12, 0, 2, 2), (6, 6, 1, 2) }, seen);
        }

        [Test]
        public void Special_IsPlacedOnlyWhereItFits()
        {
            // 막다른 방(문 1개)만 허용 → 후보는 4번 방뿐
            for (int seed = 0; seed < 20; seed++)
            {
                var type = new ShrineRoomType(fits: c => c.DoorCount == 1);
                var roles = RoleStage.Assign(MakeBranchLayout(), new[] { type }, 1, new DungeonRandom(seed));
                CollectionAssert.AreEquivalent(new[] { 4 }, roles.Special.Keys, $"seed {seed}");
            }

            // 맞는 방이 없으면 배정되지 않는다
            var none = RoleStage.Assign(MakeBranchLayout(), new[] { new ShrineRoomType(fits: c => c.DoorCount > 5) }, 1, new DungeonRandom(0));
            Assert.IsEmpty(none.Special);
        }

        [Test]
        public void Special_RespectsMinDepth()
        {
            var types = new[] { new ShrineRoomType(minDepth: 3) };
            Assert.IsEmpty(RoleStage.Assign(MakeBranchLayout(), types, 2, new DungeonRandom(0)).Special);
            Assert.AreEqual(1, RoleStage.Assign(MakeBranchLayout(), types, 3, new DungeonRandom(0)).Special.Count);
        }

        [Test]
        public void SeveralSpecials_NeverShareARoom()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var types = new SpecialRoomType[] { new ShrineRoomType(), new TreasureRoomType(1f), new ShrineRoomType() };
                var roles = RoleStage.Assign(MakeBranchLayout(), types, 1, new DungeonRandom(seed));

                // 후보는 1, 2, 4 세 개 → 세 종류가 겹치지 않고 하나씩
                CollectionAssert.AreEquivalent(new[] { 1, 2, 4 }, roles.Special.Keys, $"seed {seed}");
                CollectionAssert.AreEquivalent(types, roles.Special.Values, $"seed {seed}");
            }
        }

        [Test]
        public void LockedSpecial_IsPlacedOnlyInDeadEnds_AndNeverGetsLoops()
        {
            // Fits는 아무 데나 허용해도, 잠긴 방이면 막다른 방(4번)만 후보
            for (int seed = 0; seed < 20; seed++)
            {
                var type = new ShrineRoomType(locked: true);
                var roles = RoleStage.Assign(MakeBranchLayout(), new[] { type }, 1, new DungeonRandom(seed));
                CollectionAssert.AreEquivalent(new[] { 4 }, roles.Special.Keys, $"seed {seed}");
                CollectionAssert.AreEquivalent(new[] { 4 }, roles.RoomsWithoutLoops(), "잠긴 방은 AllowLoops와 무관하게 루프 제외");
                Assert.IsTrue(type.Seen.All(c => c.DoorCount == 1), "Fits에는 막다른 방만 넘어와야 함");
            }
        }

        // ───────────── 전체 파이프라인 ─────────────

        [Test]
        public void Keys_OnePerLockedDoor_ReachableWithoutPassingAnyLockedDoor()
        {
            var settings = new GenerationSettings { extraLoopChance = 1f };
            // 잠긴 방 두 종류 → 한 층에 잠긴 문이 2개까지
            var generator = new DungeonGenerator(new SpecialRoomType[]
            {
                new ShrineRoomType(locked: true), new ShrineRoomType(locked: true),
            });
            var rules = new SpawnRules
            {
                MonsterCount = 20, TrapCount = 10, FoodCount = 2, ItemCount = 4, EntranceSafeRadius = 4,
            };

            int withTwo = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var d = generator.Generate(settings, seed, depth: 1);
                var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(seed));
                if (d.LockedDoors.Count == 2) withTwo++;

                Assert.AreEqual(d.LockedDoors.Count, plan.Keys.Count, $"seed {seed}: 열쇠 개수");
                Assert.AreEqual(plan.Keys.Count, plan.Keys.Distinct().Count(), $"seed {seed}: 열쇠 겹침");

                // 함정까지 피해서, 잠긴 문을 하나도 열지 않고 모든 열쇠에 닿는다
                var reached = MapAnalysis.Reachable(d.Map, d.Entrance.Center, new HashSet<Vector2Int>(plan.Traps));
                var others = new HashSet<Vector2Int>(plan.Items.Concat(plan.RewardItems.Select(r => r.position))
                    .Concat(plan.Food).Concat(plan.Traps));
                foreach (var key in plan.Keys)
                {
                    Assert.IsTrue(reached.Contains(key), $"seed {seed}: 열쇠 {key}에 못 감");
                    Assert.IsFalse(d.LockedDoors.Any(l => l.Guards.Bounds.Contains(key)), $"seed {seed}: 잠긴 방 안의 열쇠");
                    Assert.AreNotEqual(d.Entrance.Center, key, $"seed {seed}");
                    Assert.AreNotEqual(d.Exit.StairsPosition, key, $"seed {seed}");
                    Assert.IsFalse(others.Contains(key), $"seed {seed}: 열쇠가 다른 스폰과 겹침 {key}");
                    Assert.IsFalse(d.Doors.Any(x => x.Position == key), $"seed {seed}: 문 위의 열쇠");
                }
            }
            Assert.Greater(withTwo, 10, $"잠긴 문 2개인 층이 너무 적음: {withTwo}");
        }

        [Test]
        public void Keys_DoNotChangeOtherSpawns_WhenNothingIsLocked()
        {
            // 잠긴 문이 없으면 열쇠 단계는 난수를 쓰지 않는다 → 같은 seed면 다른 스폰도 그대로
            var d = new DungeonGenerator().Generate(new GenerationSettings(), 7, depth: 1);
            Assert.IsEmpty(d.LockedDoors);
            var rules = new SpawnRules { MonsterCount = 10, TrapCount = 5, FoodCount = 1, ItemCount = 4, EntranceSafeRadius = 4 };
            var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(1));
            Assert.IsEmpty(plan.Keys);
        }

        [Test]
        public void Items_StayOutOfLockedRooms_EvenWithoutGuaranteedItem()
        {
            // 일반 방 몫에는 필수 아이템이 들어 있어서, 확정 아이템이 없는 잠긴 방이 새로 생겨도 그 안에 놓이면 안 된다
            var settings = new GenerationSettings();
            var generator = new DungeonGenerator(new SpecialRoomType[] { new ShrineRoomType(locked: true, guaranteesItem: false) });
            var rules = new SpawnRules { ItemCount = 12, EntranceSafeRadius = 4 };

            int lockedRooms = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var d = generator.Generate(settings, seed, depth: 1);
                var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(seed));
                lockedRooms += d.LockedDoors.Count;
                Assert.AreEqual(12, plan.Items.Count, $"seed {seed}");
                Assert.IsFalse(plan.Items.Any(p => d.LockedDoors.Any(l => l.Guards.Bounds.Contains(p))), $"seed {seed}: 잠긴 방 안의 아이템");
            }
            Assert.Greater(lockedRooms, 40, $"잠긴 방이 너무 드묾: 50층 중 {lockedRooms}개");
        }

        [Test]
        public void LockedSpecial_GetsOneLockedDoor_AndOnlyItIsCutOff()
        {
            var settings = new GenerationSettings { extraLoopChance = 1f }; // 붙일 수 있는 루프는 전부 붙임
            var generator = new DungeonGenerator(new SpecialRoomType[] { new ShrineRoomType(locked: true) });

            int placed = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var d = generator.Generate(settings, seed, depth: 1);
                var vault = d.Rooms.OfType<ShrineRoom>().SingleOrDefault();
                if (vault == null)
                {
                    Assert.IsEmpty(d.LockedDoors, $"seed {seed}");
                    continue;
                }
                placed++;

                // 잠긴 문 1개, 그 방의 하나뿐인 문 칸에, 맵에서는 막힌 바닥
                Assert.AreEqual(1, d.LockedDoors.Count, $"seed {seed}");
                var locked = d.LockedDoors[0];
                Assert.AreSame(vault, locked.Guards, $"seed {seed}");
                var vaultDoors = d.Doors.Where(x => x.Connects(vault)).ToList();
                Assert.AreEqual(1, vaultDoors.Count, $"seed {seed}: 잠긴 방 문 개수");
                Assert.AreEqual(vaultDoors[0].Position, locked.Position, $"seed {seed}");
                Assert.IsTrue(d.Map.IsFloor(locked.Position), $"seed {seed}");
                Assert.IsTrue(d.Map.IsBlocked(locked.Position), $"seed {seed}");
                Assert.IsFalse(d.Map.IsWalkable(locked.Position), $"seed {seed}");

                // 입구에서: 잠긴 방 안쪽만 빼고 전부 닿는다 (출구 계단 포함)
                var reached = MapAnalysis.Reachable(d.Map, d.Entrance.Center);
                Assert.IsTrue(reached.Contains(d.Exit.StairsPosition), $"seed {seed}: 계단에 못 감");
                foreach (var t in d.Map.GetAllWalkableTiles())
                    Assert.AreEqual(!vault.Bounds.Contains(t), reached.Contains(t), $"seed {seed}: {t}");

                // 문을 열면 전부 닿는다
                d.Map.ClearBlocked(locked.Position);
                Assert.AreEqual(d.Map.GetAllWalkableTiles().Count, MapAnalysis.Reachable(d.Map, d.Entrance.Center).Count,
                    $"seed {seed}: 문을 열어도 못 가는 칸");
            }
            Assert.Greater(placed, 40, $"잠긴 방이 너무 드묾: 50층 중 {placed}층");
        }

        [Test]
        public void CustomSpecialRoom_WorksThroughGenerationAndSpawning()
        {
            var settings = new GenerationSettings();
            var generator = new DungeonGenerator(new SpecialRoomType[] { new ShrineRoomType() });
            var rules = new SpawnRules
            {
                MonsterCount = 40, TrapCount = 10, FoodCount = 1, ItemCount = 12, EntranceSafeRadius = 4,
            };

            for (int seed = 0; seed < 50; seed++)
            {
                var d = generator.Generate(settings, seed, depth: 1);
                var shrines = d.Rooms.OfType<ShrineRoom>().ToList();
                Assert.AreEqual(1, shrines.Count, $"seed {seed}: 확률 1이면 항상 하나");
                Assert.AreEqual(0, d.Rooms.Count(r => r is TreasureRoom), $"seed {seed}: 목록을 넘기면 기본 목록은 안 씀");

                var shrine = shrines[0];
                Assert.AreNotSame(d.Entrance, shrine);
                Assert.AreNotSame(d.Exit, shrine);
                Assert.IsTrue(d.Doors.Any(door => door.Connects(shrine)), $"seed {seed}: 특수방에 문이 없음");

                var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(seed));
                Assert.IsFalse(plan.Monsters.Any(shrine.Bounds.Contains), $"seed {seed}: 특수방 안에 몬스터");
                Assert.IsFalse(plan.Traps.Any(shrine.Bounds.Contains), $"seed {seed}: 특수방 안에 함정");
                Assert.IsTrue(plan.RewardItems.Any(r => r.room == shrine && shrine.Bounds.Contains(r.position)), $"seed {seed}: 특수방에 확정 아이템 없음");
                Assert.IsFalse(plan.Items.Any(shrine.Bounds.Contains), $"seed {seed}: 일반 방 몫이 특수방에 놓임");
            }
        }

        [Test]
        public void DeadEndSpecialRoom_KeepsSingleDoor_WhenLoopsDisallowed()
        {
            // 금고방처럼 "막다른 방에만, 루프 금지"인 특수방은 최종 던전에서도 문이 정확히 1개
            var settings = new GenerationSettings { extraLoopChance = 1f }; // 붙일 수 있는 루프는 전부 붙임
            var generator = new DungeonGenerator(new SpecialRoomType[]
            {
                new ShrineRoomType(fits: c => c.DoorCount == 1, allowLoops: false),
            });

            int placed = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var d = generator.Generate(settings, seed, depth: 1);
                var vault = d.Rooms.OfType<ShrineRoom>().SingleOrDefault();
                if (vault == null) continue; // 이번 층엔 막다른 후보가 없었음
                placed++;
                Assert.AreEqual(1, d.Doors.Count(door => door.Connects(vault)), $"seed {seed}: 금고방 문 개수");
            }
            Assert.Greater(placed, 40, $"막다른 방이 너무 드묾: 50층 중 {placed}층에만 배치");
        }

        [Test]
        public void DeadEndSpecialRoom_CanGainDoors_WhenLoopsAllowed()
        {
            // 대조군: 루프를 허용하면 문이 늘어나는 경우가 생긴다 (AllowLoops가 실제로 효과가 있음)
            var settings = new GenerationSettings { extraLoopChance = 1f };
            var generator = new DungeonGenerator(new SpecialRoomType[]
            {
                new ShrineRoomType(fits: c => c.DoorCount == 1, allowLoops: true),
            });

            bool gained = Enumerable.Range(0, 50)
                .Select(seed => generator.Generate(settings, seed, depth: 1))
                .Any(d => d.Rooms.OfType<ShrineRoom>().Any(v => d.Doors.Count(door => door.Connects(v)) > 1));
            Assert.IsTrue(gained);
        }

        [Test]
        public void DefaultCatalog_HasVaultAsLockedRoomFromDepthTwo()
        {
            var catalog = SpecialRoomCatalog.CreateDefault(new GenerationSettings { vaultRoomChance = 0.42f });
            var vault = catalog.OfType<VaultRoomType>().Single();
            Assert.AreEqual(0.42f, vault.Chance);
            Assert.AreEqual(2, vault.MinDepth);
            Assert.IsTrue(vault.Locked);
            Assert.IsFalse(vault.Fits(new RoomCandidate(new RectInt(0, 0, 3, 3), 1, 2)), "안쪽이 1칸뿐인 방은 제외");
            Assert.IsTrue(vault.Fits(new RoomCandidate(new RectInt(0, 0, 5, 5), 1, 2)));
            Assert.IsInstanceOf<TreasureRoomType>(catalog[0], "기존 항목 뒤에 추가돼야 기존 seed의 던전이 유지됨");
        }

        [Test]
        public void Vault_NeverAppearsOnFirstFloor()
        {
            var settings = new GenerationSettings { vaultRoomChance = 1f };
            for (int seed = 0; seed < 50; seed++)
            {
                var d = new DungeonGenerator().Generate(settings, seed, depth: 1);
                Assert.IsFalse(d.Rooms.OfType<VaultRoom>().Any(), $"seed {seed}");
                Assert.IsEmpty(d.LockedDoors, $"seed {seed}");
            }
        }

        [Test]
        public void Vault_IsLockedAndHoldsTwoToThreeItems_WithNoMonstersTrapsOrFood()
        {
            var settings = new GenerationSettings { vaultRoomChance = 1f };
            var rules = new SpawnRules
            {
                MonsterCount = 40, TrapCount = 10, FoodCount = 3, ItemCount = 4, EntranceSafeRadius = 4,
            };

            int vaults = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                var d = new DungeonGenerator().Generate(settings, seed, depth: 3);
                var vault = d.Rooms.OfType<VaultRoom>().SingleOrDefault();
                if (vault == null) continue; // 막다른 후보가 없었음
                vaults++;

                Assert.AreEqual(1, d.LockedDoors.Count, $"seed {seed}");
                Assert.AreSame(vault, d.LockedDoors[0].Guards, $"seed {seed}");

                var plan = SpawnPlanner.Plan(d, rules, new DungeonRandom(seed));
                bool In(Vector2Int t) => vault.Bounds.Contains(t);
                int items = plan.RewardItems.Count(r => r.room == vault && In(r.position));
                Assert.That(items, Is.InRange(2, 3), $"seed {seed}: 금고방 아이템");
                Assert.IsFalse(plan.Items.Any(In), $"seed {seed}: 일반 방 몫이 금고방 안에");
                Assert.IsFalse(plan.Monsters.Any(In), $"seed {seed}: 금고방 몬스터");
                Assert.IsFalse(plan.Traps.Any(In), $"seed {seed}: 금고방 함정");
                Assert.IsFalse(plan.Food.Any(In), $"seed {seed}: 금고방 음식");
                Assert.AreEqual(1, plan.Keys.Count, $"seed {seed}: 열쇠");
                Assert.IsFalse(In(plan.Keys[0]), $"seed {seed}: 금고방 안의 열쇠");
            }
            Assert.Greater(vaults, 80, $"금고방이 너무 드묾: 100층 중 {vaults}층");
        }

        [Test]
        public void DefaultCatalog_ContainsTreasureRoomWithSettingsChance()
        {
            var catalog = SpecialRoomCatalog.CreateDefault(new GenerationSettings { treasureRoomChance = 0.25f });
            Assert.AreEqual(2, catalog.Count); // 보물방, 금고방
            Assert.IsInstanceOf<TreasureRoomType>(catalog[0]);
            Assert.AreEqual(0.25f, catalog[0].Chance);
        }
    }
}
