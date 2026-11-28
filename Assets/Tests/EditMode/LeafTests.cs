using System.Linq;
using BlockClimber.Core;
using NUnit.Framework;
using static BlockClimber.Tests.EditMode.TestWorld;

namespace BlockClimber.Tests.EditMode
{
    public class LeafTests
    {
        static readonly string[] CollapsingTypes = { "young", "yellow", "withered", "wormeaten" };

        // 葉 a：x 3.2〜6.8、上面 3.0、区画 0.6 × 6。下に地面 g
        const float LeafY = 3f;
        const float LeafX = 5f;
        const int LeafSegments = 6;

        static LevelData LeafOverGround(string type = "young") =>
            Level(Leaf("g", 5f, 0f, 16, "ground"), Leaf("a", LeafX, LeafY, LeafSegments, type));

        static float SegmentCenter(GameConfig config, int segment) =>
            LeafX - LeafSegments * config.Leaf.SegmentWidth / 2f + (segment + 0.5f) * config.Leaf.SegmentWidth;

        /// <summary>1段目で上昇中のジャックを葉の真下に置き、指定区画に穴をあける。</summary>
        static GameEvent OpenHole(Simulation sim, GameConfig config, int segment)
        {
            sim.PlaceJackForTest(SegmentCenter(config, segment), 2f, 0f, 10f, jumpStage: 1);
            return StepUntil(sim, e => e.Kind == GameEventKind.HoleOpened, 240);
        }

        [TestCaseSource(nameof(CollapsingTypes))]
        public void L01_LeafCollapsesAfterTypeDuration(string type)
        {
            var config = LoadConfig();
            var sim = Start(config, Level(Leaf("a", 5f, 0f, 4, type)));
            var collapsed = StepUntil(sim, e => e.Kind == GameEventKind.LeafCollapsed);
            var expected = config.Leaf.Durations[type].Value * config.StepsPerSecond;
            Assert.That(collapsed.Step, Is.EqualTo(expected).Within(1f));
        }

        [TestCaseSource(nameof(CollapsingTypes))]
        public void L02_TrembleComesBeforeCollapse(string type)
        {
            var config = LoadConfig();
            var sim = Start(config, Level(Leaf("a", 5f, 0f, 4, type)));
            var trembled = StepUntil(sim, e => e.Kind == GameEventKind.LeafTrembled);
            var collapsed = StepUntil(sim, e => e.Kind == GameEventKind.LeafCollapsed);
            var expected = config.Leaf.TrembleLeadTime * config.StepsPerSecond;
            Assert.That(collapsed.Step - trembled.Step, Is.EqualTo(expected).Within(1f));
        }

        [Test]
        public void L03_SameLeafAlwaysTakesSameTime()
        {
            var config = LoadConfig();
            var durationSteps = config.Leaf.Durations["young"].Value * config.StepsPerSecond;

            // 乗ったまま何度ジャンプして着地し直しても、最初の着地からの秒数で崩れる
            var sim = Start(config, Level(Leaf("a", 5f, 0f, 16, "young")));
            var events = Run(sim, (int)durationSteps + 10, (step, s) => s.Jack.Grounded && step > 1);
            Assert.That(events.Count(e => e.Kind == GameEventKind.Landed && e.LeafId == "a"), Is.GreaterThanOrEqualTo(2), "着地し直していない");
            var collapsed = events.First(e => e.Kind == GameEventKind.LeafCollapsed);
            Assert.That(collapsed.Step, Is.EqualTo(durationSteps).Within(1f));

            // 復活したら秒数は元どおりで、もう一度乗っても同じ秒数で崩れる
            StepUntil(sim, e => e.Kind == GameEventKind.LeafRegrown);
            Assert.That(sim.Snapshot.Leaf("a").RemainingTime, Is.EqualTo(config.Leaf.Durations["young"].Value).Within(1e-4f));
            sim.PlaceJackForTest(5f, 2f, 0f, 0f);
            var landed = StepUntil(sim, e => e.Kind == GameEventKind.Landed && e.LeafId == "a");
            var collapsedAgain = StepUntil(sim, e => e.Kind == GameEventKind.LeafCollapsed);
            Assert.That(collapsedAgain.Step - landed.Step, Is.EqualTo(durationSteps).Within(1f));
        }

        [Test]
        public void L04_LeafRegrowsWithHolesRestored()
        {
            var config = LoadConfig();
            var sim = Start(config, LeafOverGround());
            OpenHole(sim, config, 3);

            sim.PlaceJackForTest(SegmentCenter(config, 1), 4f, 0f, 0f);
            StepUntil(sim, e => e.Kind == GameEventKind.Landed && e.LeafId == "a", 240);
            var collapsed = StepUntil(sim, e => e.Kind == GameEventKind.LeafCollapsed && e.LeafId == "a");
            Assert.IsTrue(sim.Snapshot.Leaf("a").Holes[3], "崩れる前に穴が消えた");

            var regrown = StepUntil(sim, e => e.Kind == GameEventKind.LeafRegrown && e.LeafId == "a");
            Assert.That(regrown.Step - collapsed.Step, Is.EqualTo(config.Leaf.RegrowTime * config.StepsPerSecond).Within(1f));
            var leaf = sim.Snapshot.Leaf("a");
            Assert.AreEqual(LeafState.Idle, leaf.State);
            Assert.IsFalse(leaf.Holes.Any(h => h), "復活しても穴が残っている");
        }

        [Test]
        public void L05_FirstJumpFromBelowOpensHoleAndShortensTime()
        {
            var config = LoadConfig();
            var sim = Start(config, LeafOverGround());
            var before = sim.Snapshot.Leaf("a").RemainingTime.Value;

            var hole = OpenHole(sim, config, 3);
            Assert.AreEqual("a", hole.LeafId);
            Assert.AreEqual(3, hole.Segment);

            var leaf = sim.Snapshot.Leaf("a");
            CollectionAssert.AreEqual(new[] { false, false, false, true, false, false }, leaf.Holes.ToArray());
            Assert.That(leaf.RemainingTime.Value, Is.EqualTo(before * (1f - config.Leaf.HoleTimeReduction)).Within(config.StepSeconds));
            Assert.That(sim.Snapshot.Jack.VY, Is.LessThan(0f), "穴をあけた後に跳ね返っていない");
        }

        [Test]
        public void L06_SecondJumpFromBelowBouncesWithoutHole()
        {
            var config = LoadConfig();
            var sim = Start(config, LeafOverGround());
            sim.PlaceJackForTest(SegmentCenter(config, 3), 2f, 0f, 10f, jumpStage: 2, canDoubleJump: false);

            var vyBefore = sim.Snapshot.Jack.VY;
            for (var i = 0; i < 240 && sim.Snapshot.Jack.VY > 0f; i++)
            {
                vyBefore = sim.Snapshot.Jack.VY;
                Assert.IsFalse(Step(sim).Any(e => e.Kind == GameEventKind.HoleOpened), "2段目で穴があいた");
            }

            var impactSpeed = vyBefore - config.Jack.Gravity * config.StepSeconds;
            Assert.That(sim.Snapshot.Jack.VY, Is.EqualTo(-impactSpeed * config.Jack.BounceFactor).Within(1e-4f));
            Assert.IsFalse(sim.Snapshot.Leaf("a").Holes.Any(h => h));
        }

        [Test]
        public void L07_HoleLetsJackThroughFromAboveAndBelow()
        {
            var config = LoadConfig();
            var r = config.Jack.Radius;

            // 上から：穴の真上から落ちると素通りして地面に着く
            var sim = Start(config, LeafOverGround());
            OpenHole(sim, config, 3);
            sim.PlaceJackForTest(SegmentCenter(config, 3), 4f, 0f, 0f);
            var landed = StepUntil(sim, e => e.Kind == GameEventKind.Landed, 480);
            Assert.AreEqual("g", landed.LeafId, "穴の上から落ちたのに葉に着地した");

            // 下から：穴の真下からは当たらずに抜けて上に出る
            sim.PlaceJackForTest(SegmentCenter(config, 3), 2f, 0f, 10f, jumpStage: 1);
            var maxY = float.MinValue;
            for (var i = 0; i < 120; i++)
            {
                Assert.IsFalse(Step(sim).Any(e => e.Kind == GameEventKind.HoleOpened), "穴なのに当たった");
                maxY = System.Math.Max(maxY, sim.Snapshot.Jack.Y);
            }
            Assert.That(maxY, Is.GreaterThan(LeafY + r), "穴を抜けて上に出ていない");
        }

        [Test]
        public void L07_RunningOverHoleFallsThrough()
        {
            var config = LoadConfig();
            var sim = Start(config, LeafOverGround());
            OpenHole(sim, config, 3);

            // 区画1に着地して右へ走ると、穴の区画で落ちる
            sim.PlaceJackForTest(SegmentCenter(config, 1), LeafY + config.Jack.Radius + 0.05f, config.Jack.RunSpeed, 0f);
            StepUntil(sim, e => e.Kind == GameEventKind.Landed && e.LeafId == "a", 60);
            var landed = StepUntil(sim, e => e.Kind == GameEventKind.Landed, 480);
            Assert.AreEqual("g", landed.LeafId, "穴の上を走っても落ちなかった");
        }
    }
}
