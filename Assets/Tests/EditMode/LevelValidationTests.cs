using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlockClimber.Core;
using NUnit.Framework;
using static BlockClimber.Tests.EditMode.TestWorld;

namespace BlockClimber.Tests.EditMode
{
    public class LevelValidationTests
    {
        static IEnumerable<string> LevelFileNames() => LevelFiles().Select(Path.GetFileName);

        static void AssertNoErrors(List<string> errors) =>
            Assert.IsEmpty(errors, string.Join("\n", errors));

        [Test]
        public void V00_LevelFilesExist()
        {
            CollectionAssert.IsSubsetOf(new[] { "phase1.json", "phase2.json" }, LevelFileNames().ToArray());
        }

        [TestCaseSource(nameof(LevelFileNames))]
        public void V01_LevelIsReadableAndConsistent(string fileName)
        {
            var level = LoadLevel(fileName);
            Assert.IsNotNull(level, "JSONが読めない");
            AssertNoErrors(LevelValidator.CheckIntegrity(level, LoadConfig()));
            Assert.DoesNotThrow(() => new Simulation(LoadConfig(), new LevelSet(new[] { level }), 0));
        }

        [Test]
        public void V01_DetectsDuplicateIdsAndOverlaps()
        {
            var level = Level(Leaf("a", 2f, 1f, 4, "young"), Leaf("a", 6f, 5f, 4, "young"), Leaf("b", 2.5f, 1.1f, 4, "young"));
            var errors = LevelValidator.CheckIntegrity(level, LoadConfig());
            Assert.That(errors.Any(e => e.Contains("重複")), string.Join("\n", errors));
            Assert.That(errors.Any(e => e.Contains("重なっている")), string.Join("\n", errors));
        }

        [TestCaseSource(nameof(LevelFileNames))]
        public void V02_EveryLeafCanReachTheNextHeight(string fileName)
        {
            AssertNoErrors(LevelValidator.CheckReachability(LoadLevel(fileName), LoadConfig()));
        }

        [Test]
        public void V02_DetectsUnreachableGap()
        {
            var config = LoadConfig();
            var tooFar = LevelGeometry.FirstJumpHeight(config) + LevelGeometry.SecondJumpHeight(config) + 0.5f;
            var level = Level(Leaf("a", 2f, 0f, 4, "young"), Leaf("b", 6f, tooFar, 4, "young"));
            Assert.IsNotEmpty(LevelValidator.CheckReachability(level, config));
        }

        [TestCaseSource(nameof(LevelFileNames))]
        public void V03_ThicketHasReachableFloorLeaves(string fileName)
        {
            AssertNoErrors(LevelValidator.CheckThickets(LoadLevel(fileName), LoadConfig()));
        }

        [Test]
        public void V03_DetectsThicketOutOfReach()
        {
            var config = LoadConfig();
            var level = Level(Leaf("a", 2f, 0f, 4, "young"));
            level.Thickets.Add(new ThicketData { Y = LevelGeometry.FirstJumpHeight(config) + 2f, Rows = 1, FloorLeafIds = { "a" } });
            Assert.IsNotEmpty(LevelValidator.CheckThickets(level, config));

            level.Thickets[0] = new ThicketData { Y = 3f, Rows = 1, FloorLeafIds = { "missing" } };
            Assert.IsNotEmpty(LevelValidator.CheckThickets(level, config));
        }

        [Test]
        public void V04_PhasesHaveRequiredThickets()
        {
            var phase1 = LoadLevel("phase1.json");
            Assert.AreEqual(1, phase1.Thickets.Count, "フェーズ1の茂みは1つ");
            Assert.AreEqual(1, phase1.Thickets[0].Rows, "フェーズ1の茂みは薄い（1段）");

            var phase2 = LoadLevel("phase2.json");
            Assert.That(phase2.Thickets.Any(t => t.Rows >= 2), "フェーズ2に厚い茂み（2段以上）がない");
        }
    }
}
