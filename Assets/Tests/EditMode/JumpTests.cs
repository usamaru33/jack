using System.Linq;
using BlockClimber.Core;
using NUnit.Framework;
using static BlockClimber.Tests.EditMode.TestWorld;

namespace BlockClimber.Tests.EditMode
{
    public class JumpTests
    {
        static LevelData GroundOnly()
        {
            var level = Level(Leaf("g", 5f, 0f, 16, "ground"));
            level.StartX = 2.5f;
            return level;
        }

        [Test]
        public void J01_FirstJumpApexMatchesTheory()
        {
            var config = LoadConfig();
            var sim = Start(config, GroundOnly());
            var startY = sim.Snapshot.Jack.Y;

            var events = Step(sim, tap: true);
            Assert.That(events.Any(e => e.Kind == GameEventKind.Jumped && e.Stage == 1));

            var maxY = startY;
            while (sim.Snapshot.Jack.VY > 0f || sim.Snapshot.Jack.Y > maxY)
            {
                maxY = System.Math.Max(maxY, sim.Snapshot.Jack.Y);
                Step(sim);
            }

            var theory = LevelGeometry.FirstJumpHeight(config);
            Assert.That(maxY - startY, Is.EqualTo(theory).Within(theory * 0.01f));
        }

        static int JumpStageAfterLeaving(GameConfig config, float secondsAfterLeaving)
        {
            // 崩れる葉の上で待ち、崩れて足場を離れてから指定秒数後にタップする
            var sim = Start(config, Level(Leaf("a", 5f, 0f, 4, "withered")));
            StepUntil(sim, e => e.Kind == GameEventKind.LeafCollapsed);
            Assert.IsFalse(sim.Snapshot.Jack.Grounded, "崩れた葉から落ち始めていない");

            var wait = config.ToSteps(secondsAfterLeaving);
            for (var i = 1; i < wait; i++) Step(sim);
            var jumped = Step(sim, tap: true).Where(e => e.Kind == GameEventKind.Jumped).ToList();
            Assert.AreEqual(1, jumped.Count, "タップでジャンプが出なかった");
            return jumped[0].Stage;
        }

        [Test]
        public void J02_CoyoteTimeDecidesFirstOrSecondJump()
        {
            // 落下中の2段目を許して、どちらの段になるかだけを見る
            var config = LoadConfigWithoutRisingLimit();
            var coyote = config.Jack.CoyoteTime;

            Assert.AreEqual(1, JumpStageAfterLeaving(config, coyote - 0.02f));
            Assert.AreEqual(2, JumpStageAfterLeaving(config, coyote + 0.02f));
        }

        static GameConfig LoadConfigWithoutRisingLimit()
        {
            var config = LoadConfig();
            config.Jack.SecondJumpOnlyWhileRising = false;
            return config;
        }

        static (bool jumpedOnLanding, int landingStep) TapBeforeLanding(float secondsBeforeLanding)
        {
            var config = LoadConfig();

            // 1回目：タップせずに落として着地のステップを調べる
            var dry = Start(config, GroundOnly());
            dry.PlaceJackForTest(2.5f, 5f, 0f, 0f, canDoubleJump: false);
            var landing = StepUntil(dry, e => e.Kind == GameEventKind.Landed).Step;

            // 2回目：着地の指定秒数前にタップする
            var sim = Start(config, GroundOnly());
            sim.PlaceJackForTest(2.5f, 5f, 0f, 0f, canDoubleJump: false);
            var tapStep = landing - config.ToSteps(secondsBeforeLanding);
            var events = Run(sim, landing, (step, _) => step == tapStep);
            Assert.That(events.Any(e => e.Kind == GameEventKind.Landed && e.Step == landing), "着地のステップが変わった");
            return (events.Any(e => e.Kind == GameEventKind.Jumped && e.Stage == 1 && e.Step == landing), landing);
        }

        [Test]
        public void J03_TapShortlyBeforeLandingJumpsOnLanding()
        {
            var buffer = LoadConfig().Jack.JumpBufferTime;
            Assert.IsTrue(TapBeforeLanding(buffer - 0.02f).jumpedOnLanding, "先行入力が着地で発動しなかった");
            Assert.IsFalse(TapBeforeLanding(buffer + 0.03f).jumpedOnLanding, "先行入力の時間外なのに発動した");
        }

        [Test]
        public void J04_SecondJumpOnlyOncePerAirtime()
        {
            var config = LoadConfig();
            var sim = Start(config, GroundOnly());
            var events = Run(sim, 40, (step, _) => step == 1 || step == 10 || step == 20 || step == 30);
            var stages = events.Where(e => e.Kind == GameEventKind.Jumped).Select(e => e.Stage).ToArray();
            CollectionAssert.AreEqual(new[] { 1, 2 }, stages);
        }

        static bool SecondJumpWhileFalling(GameConfig config)
        {
            var sim = Start(config, GroundOnly());
            Step(sim, tap: true);
            StepUntilState(sim, s => s.Jack.VY < 0f);
            return Step(sim, tap: true).Any(e => e.Kind == GameEventKind.Jumped && e.Stage == 2);
        }

        [Test]
        public void J05_RisingLimitBlocksSecondJumpWhileFalling()
        {
            var limited = LoadConfig();
            limited.Jack.SecondJumpOnlyWhileRising = true;
            Assert.IsFalse(SecondJumpWhileFalling(limited), "制限1がオンなのに落下中に2段目が出た");

            Assert.IsTrue(SecondJumpWhileFalling(LoadConfigWithoutRisingLimit()), "制限1がオフなら落下中も2段目が出るはず");
        }

        static bool SecondJumpAfterHittingLeaf(bool blockHitLimit)
        {
            var config = LoadConfigWithoutRisingLimit();
            config.Jack.NoSecondJumpAfterBlockHit = blockHitLimit;
            var level = Level(Leaf("g", 5f, 0f, 16, "ground"), Leaf("c", 5f, 3f, 16, "young"));
            level.StartX = 2.5f;
            var sim = Start(config, level);

            Step(sim, tap: true);
            StepUntilState(sim, s => s.Jack.VY < 0f);
            Assert.That(sim.Snapshot.Jack.Y, Is.LessThan(3f - config.Leaf.Thickness), "葉に下から当たっていない");
            return Step(sim, tap: true).Any(e => e.Kind == GameEventKind.Jumped && e.Stage == 2);
        }

        [Test]
        public void J06_BlockHitLimitBlocksSecondJumpAfterHit()
        {
            Assert.IsFalse(SecondJumpAfterHittingLeaf(blockHitLimit: true), "制限2がオンなのに当たった後に2段目が出た");
            Assert.IsTrue(SecondJumpAfterHittingLeaf(blockHitLimit: false), "制限2がオフなら当たった後も2段目が出るはず");
        }

        static void AssertRunsWithin(Simulation sim, float minX, float maxX, int steps)
        {
            var reversals = 0;
            var lastVx = sim.Snapshot.Jack.VX;
            for (var i = 0; i < steps; i++)
            {
                Step(sim);
                var jack = sim.Snapshot.Jack;
                Assert.IsTrue(jack.Grounded, $"ステップ {sim.StepCount} で足場から落ちた (x={jack.X})");
                Assert.That(jack.X, Is.InRange(minX - 1e-4f, maxX + 1e-4f));
                if (System.Math.Sign(jack.VX) != System.Math.Sign(lastVx)) reversals++;
                lastVx = jack.VX;
            }
            Assert.That(reversals, Is.GreaterThanOrEqualTo(2), "振り返っていない");
        }

        [Test]
        public void J07_TurnsAtLeafEdge()
        {
            var config = LoadConfig();
            var sim = Start(config, Level(Leaf("a", 5f, 5f, 4, "ground")));
            var half = 4 * config.Leaf.SegmentWidth / 2f;
            AssertRunsWithin(sim, 5f - half, 5f + half, config.StepsPerSecond * 5);
        }

        [Test]
        public void J07_TurnsAtWall()
        {
            var config = LoadConfig();
            // 葉はステージより広く、壁で振り返ることを確かめる
            var sim = Start(config, Level(Leaf("a", 5f, 0f, 20, "ground")));
            var r = config.Jack.Radius;
            AssertRunsWithin(sim, r, config.StageWidth - r, config.StepsPerSecond * 5);
        }

        [Test]
        public void J07_TurnsAtStalk()
        {
            var config = LoadConfig();
            var level = Level(Leaf("a", 5f, 0f, 16, "ground"));
            level.StartX = 2.5f;
            level.Stalks.Add(new StalkData { X = 5f, YFrom = 0f, YTo = 10f });
            var sim = Start(config, level);
            var stalkLeft = 5f - config.Stalk.Width / 2f - config.Jack.Radius;
            AssertRunsWithin(sim, config.Jack.Radius, stalkLeft, config.StepsPerSecond * 5);
        }
    }
}
