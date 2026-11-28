using BlockClimber.Core;
using NUnit.Framework;

namespace BlockClimber.Tests.EditMode
{
    public class M0_SmokeTests
    {
        [Test]
        public void M0_EditModeRunnerReachesCore()
        {
            Assert.IsTrue(new InputFrame(true).Tapped);
            Assert.IsFalse(default(InputFrame).Tapped);
        }
    }
}
