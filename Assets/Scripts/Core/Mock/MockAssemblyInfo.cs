using System.Runtime.CompilerServices;

// テストからボールの位置を直接置けるようにする（MockSimulation.PlaceBallForTest）
[assembly: InternalsVisibleTo("BlockClimber.Tests.EditMode")]
