using System.Linq;
using BlockClimber.Core.Mock;
using NUnit.Framework;
using static BlockClimber.Tests.EditMode.MockTestWorld;

namespace BlockClimber.Tests.EditMode
{
    /// <summary>モック再現：ジャンプ・ブロックのダメージ・落下とクリア（docs/mock-html-spec.md）。</summary>
    public class MockBlockTests
    {
        static (MockConfig config, MockStageData stage) BaseAndRow(MockBlockType rowType)
        {
            var config = LoadConfig();
            var stage = BaseOnly(config);
            AddRow(config, stage, 1, rowType);
            return (config, stage);
        }

        /// <summary>ブロックの真下から、指定の段のジャンプで突き上げる位置に置く。</summary>
        static void PlaceBelow(MockConfig config, MockSimulation sim, MockBlockData block, int jumpStage)
        {
            var speed = jumpStage == 1 ? config.Ball.FirstJumpSpeed : config.Ball.SecondJumpSpeed;
            sim.PlaceBallForTest(CenterX(block), block.Bottom - config.Ball.Radius - 10f, 0f, speed, jumpStage, jumpStage == 1);
        }

        [Test]
        public void MB01_FirstJumpFromGroundBreaksNormalBlockInOneHit()
        {
            var (config, stage) = BaseAndRow(MockBlockType.Normal);
            var sim = new MockSimulation(config, stage);

            Assert.That(Step(sim, tap: true).Any(e => e.Kind == MockEventKind.Jumped && e.Stage == 1));
            var hit = StepUntil(sim, e => e.BlockId >= 0 && e.Direction == MockHitDirection.Bottom);

            Assert.That(hit.Kind, Is.EqualTo(MockEventKind.BlockBroken), hit.ToString());
            Assert.That(hit.Damage, Is.EqualTo(config.Damage.BottomAttack));
            Assert.That(stage.Blocks[hit.BlockId].Layer, Is.EqualTo(1));
            Assert.That(sim.Snapshot.Block(hit.BlockId).Broken);
            Assert.That(sim.Snapshot.BlocksBroken, Is.EqualTo(1));
            Assert.That(sim.Snapshot.Ball.VY, Is.LessThan(0f), "下から当たったら下向きに跳ね返る");
        }

        [Test]
        public void MB02_HardBlockNeedsTwoFirstJumpHits()
        {
            var (config, stage) = BaseAndRow(MockBlockType.Hard);
            var sim = new MockSimulation(config, stage);
            var target = stage.Blocks.First(b => b.Layer == 1 && b.Column == 3);

            PlaceBelow(config, sim, target, 1);
            var first = StepUntil(sim, e => e.BlockId == target.Id);
            Assert.That(first.Kind, Is.EqualTo(MockEventKind.BlockDamaged), "1回目はヒビ（CRACK）");
            Assert.That(first.RemainingHp, Is.EqualTo(config.Blocks.HardHp - config.Damage.BottomAttack));

            PlaceBelow(config, sim, target, 1);
            var second = StepUntil(sim, e => e.BlockId == target.Id);
            Assert.That(second.Kind, Is.EqualTo(MockEventKind.BlockBroken));
            Assert.That(second.Direction, Is.EqualTo(MockHitDirection.Bottom));
        }

        [Test]
        public void MB03_BaseBlockBreaksAfterFiveLandings()
        {
            var config = LoadConfig();
            var stage = BaseOnly(config);
            var sim = new MockSimulation(config, stage);
            var target = stage.Blocks[3];

            for (var i = 1; i <= config.Blocks.BaseHp; i++)
            {
                sim.PlaceBallForTest(CenterX(target), 60f, 0f, 0f);
                var hit = StepUntil(sim, e => e.BlockId == target.Id);
                Assert.That(hit.Direction, Is.EqualTo(MockHitDirection.Top));
                Assert.That(hit.Damage, Is.EqualTo(config.Damage.Top));
                if (i < config.Blocks.BaseHp)
                {
                    Assert.That(hit.Kind, Is.EqualTo(MockEventKind.BlockDamaged), $"{i}回目");
                    Assert.That(hit.RemainingHp, Is.EqualTo(config.Blocks.BaseHp - i));
                    Assert.That(sim.Snapshot.Ball.Grounded);
                }
                else
                {
                    Assert.That(hit.Kind, Is.EqualTo(MockEventKind.BlockBroken), $"{i}回目で壊れる");
                    Assert.That(sim.Snapshot.Ball.Grounded, Is.False, "足場が壊れたら落ちる");
                }
            }
        }

        [Test]
        public void MB04_SecondJumpHitFromBelowIsNoBreak()
        {
            var (config, stage) = BaseAndRow(MockBlockType.Normal);
            var sim = new MockSimulation(config, stage);
            var target = stage.Blocks.First(b => b.Layer == 1 && b.Column == 3);

            PlaceBelow(config, sim, target, 2);
            var hit = StepUntil(sim, e => e.BlockId == target.Id);

            Assert.That(hit.Kind, Is.EqualTo(MockEventKind.NoBreak));
            Assert.That(sim.Snapshot.Block(target.Id).Hp, Is.EqualTo(config.Blocks.NormalHp));
            Assert.That(sim.Snapshot.Ball.VY, Is.LessThan(0f));
            Assert.That(sim.Snapshot.Ball.JumpStage, Is.EqualTo(0));
        }

        [Test]
        public void MB04_FallingSecondJumpAfterFirstJumpStillDoesNotBreak()
        {
            // 1段目でも、下降に転じて jumpStage が0に戻った後は壊せない（2段目で再上昇しても0ダメージ）
            var (config, stage) = BaseAndRow(MockBlockType.Normal);
            var sim = new MockSimulation(config, stage);
            var target = stage.Blocks.First(b => b.Layer == 1 && b.Column == 3);
            sim.PlaceBallForTest(CenterX(target), target.Bottom - config.Ball.Radius - 10f, 0f, 100f, jumpStage: 1);

            StepUntilState(sim, s => s.Ball.VY < 0f);
            Assert.That(sim.Snapshot.Ball.JumpStage, Is.EqualTo(0));
            Step(sim, tap: true); // 2段目
            var hit = StepUntil(sim, e => e.BlockId == target.Id);
            Assert.That(hit.Kind, Is.EqualTo(MockEventKind.NoBreak));
        }

        [Test]
        public void MB05_SideHitDealsOneDamageAndTurnsBack()
        {
            var config = LoadConfig();
            var stage = BaseOnly(config);
            var target = MockStageGenerator.AddBlock(config, stage, 1, 3, MockBlockType.Normal);
            var sim = new MockSimulation(config, stage);

            var y = (target.Top + target.Bottom) / 2f;
            sim.PlaceBallForTest(target.X - config.Ball.Radius - 0.5f, y, config.Ball.HorizontalSpeed, 0f);
            var hit = StepUntil(sim, e => e.BlockId == target.Id, maxSteps: 5);

            Assert.That(hit.Kind, Is.EqualTo(MockEventKind.BlockDamaged));
            Assert.That(hit.Direction, Is.EqualTo(MockHitDirection.Side));
            Assert.That(hit.RemainingHp, Is.EqualTo(config.Blocks.NormalHp - config.Damage.Side));
            Assert.That(sim.Snapshot.Ball.VX, Is.LessThan(0f));
            Assert.That(sim.Snapshot.Ball.X, Is.EqualTo(target.X - config.Ball.Radius).Within(1e-3f));
        }

        [Test]
        public void MB06_BouncesAtScreenEdges()
        {
            var config = LoadConfig();
            var sim = new MockSimulation(config, BaseOnly(config));

            var right = StepUntil(sim, e => e.Kind == MockEventKind.WallBounced);
            Assert.That(right.Side, Is.EqualTo(1));
            Assert.That(sim.Snapshot.Ball.VX, Is.EqualTo(-config.Ball.HorizontalSpeed));
            Assert.That(sim.Snapshot.Ball.X, Is.EqualTo(config.WorldWidth - config.Ball.Radius).Within(1e-3f));

            var left = StepUntil(sim, e => e.Kind == MockEventKind.WallBounced);
            Assert.That(left.Side, Is.EqualTo(-1));
            Assert.That(sim.Snapshot.Ball.VX, Is.EqualTo(config.Ball.HorizontalSpeed));
            Assert.That(sim.Snapshot.Ball.Grounded, "最下層の上を転がり続ける");
        }

        [Test]
        public void MB07_RollsOffEdgeAndCoyoteAllowsFirstJump()
        {
            var config = LoadConfig();
            // 開始位置（1列目）の右隣を空ける
            var sim = new MockSimulation(config, BaseOnly(config, 2));
            StepUntilState(sim, s => !s.Ball.Grounded);

            for (var i = 0; i < 5; i++) Step(sim);
            Assert.That(Step(sim, tap: true).Single(e => e.Kind == MockEventKind.Jumped).Stage, Is.EqualTo(1));
        }

        [Test]
        public void MB07_AfterCoyoteTimeTapIsSecondJump()
        {
            var config = LoadConfig();
            var sim = new MockSimulation(config, BaseOnly(config, 2));
            StepUntilState(sim, s => !s.Ball.Grounded);

            for (var i = 0; i < config.ToSteps(config.Ball.CoyoteTime) + 1; i++) Step(sim);
            Assert.That(Step(sim, tap: true).Single(e => e.Kind == MockEventKind.Jumped).Stage, Is.EqualTo(2));
        }

        [Test]
        public void MB08_TapShortlyBeforeLandingJumpsOnLanding()
        {
            var config = LoadConfig();
            var stage = BaseOnly(config);
            var sim = new MockSimulation(config, stage);
            sim.PlaceBallForTest(CenterX(stage.Blocks[3]), config.Ball.Radius + 15f, 0f, -200f, canDoubleJump: false);

            Assert.That(Step(sim, tap: true).Any(e => e.Kind == MockEventKind.Jumped), Is.False);
            var events = Enumerable.Range(0, 30).SelectMany(_ => Step(sim)).ToList();
            var landing = events.First(e => e.Direction == MockHitDirection.Top);
            var jump = events.First(e => e.Kind == MockEventKind.Jumped);
            Assert.That(jump.Stage, Is.EqualTo(1));
            Assert.That(jump.Step, Is.EqualTo(landing.Step), "着地したステップでそのまま1段目");
        }

        [Test]
        public void MB09_SecondJumpOnlyOncePerAirtime()
        {
            var config = LoadConfig();
            var sim = new MockSimulation(config, BaseOnly(config));
            Step(sim, tap: true);
            Assert.That(Step(sim, tap: true).Single(e => e.Kind == MockEventKind.Jumped).Stage, Is.EqualTo(2));
            Assert.That(Step(sim, tap: true).Any(e => e.Kind == MockEventKind.Jumped), Is.False);
            Assert.That(sim.Snapshot.Jumps, Is.EqualTo(2));
        }

        [Test]
        public void MB10_FallingIntoAbyssIsGameOver()
        {
            var config = LoadConfig();
            var sim = new MockSimulation(config, EmptyStage(config));

            StepUntil(sim, e => e.Kind == MockEventKind.GameOver);
            var snapshot = sim.Snapshot;
            Assert.That(snapshot.State, Is.EqualTo(MockGameState.GameOver));
            Assert.That(snapshot.Ball.Y + config.Ball.Radius, Is.LessThan(-config.AbyssDepth));

            var step = snapshot.Step;
            Step(sim, tap: true);
            Assert.That(sim.StepCount, Is.EqualTo(step), "ゲームオーバー後は進まない");
        }

        [Test]
        public void MB11_ReachingGoalLineClears()
        {
            var config = LoadConfig();
            var stage = BaseOnly(config);
            var sim = new MockSimulation(config, stage);
            sim.PlaceBallForTest(100f, stage.GoalY - 60f, 0f, config.Ball.FirstJumpSpeed);

            StepUntil(sim, e => e.Kind == MockEventKind.Cleared);
            var snapshot = sim.Snapshot;
            Assert.That(snapshot.State, Is.EqualTo(MockGameState.Cleared));
            Assert.That(snapshot.Ball.Y + config.Ball.Radius, Is.GreaterThanOrEqualTo(stage.GoalY));
            Assert.That(snapshot.CurrentLayer, Is.EqualTo(stage.Config.Layers));
        }

        [Test]
        public void MB12_SameSeedAndInputsGiveSameResult()
        {
            var config = LoadConfig();
            ulong Run()
            {
                var sim = new MockSimulation(config, MockStageGenerator.Generate(config, 0, 42));
                for (var i = 1; i <= 4000 && sim.State == MockGameState.Playing; i++)
                {
                    sim.Step(new BlockClimber.Core.InputFrame(i % 50 == 0 || i % 50 == 12));
                }
                return sim.StateHash();
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void MB13_HudValues()
        {
            var config = LoadConfig();
            var stage = config.Stages[0];
            var goalY = (stage.Layers + 1) * stage.LayerSpacing - config.Generation.GoalOffset;

            Assert.That(MockHud.Progress(-50f, goalY), Is.EqualTo(0f));
            Assert.That(MockHud.Progress(goalY / 2f, goalY), Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(MockHud.Altitude(0.5f, 100), Is.EqualTo(50));
            Assert.That(MockHud.Layer(10f, stage), Is.EqualTo(1));
            Assert.That(MockHud.Layer(stage.LayerSpacing * 3f + 1f, stage), Is.EqualTo(4));
            Assert.That(MockHud.Layer(99999f, stage), Is.EqualTo(stage.Layers));
            Assert.That(MockHud.FormatTime(3f), Is.EqualTo("00:03.0"));
            Assert.That(MockHud.FormatTime(65.4f), Is.EqualTo("01:05.4"));
        }
    }
}
