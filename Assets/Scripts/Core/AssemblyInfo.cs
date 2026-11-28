using System.Runtime.CompilerServices;

// テストから Jack の位置を直接置けるようにする（Simulation.PlaceJackForTest）
[assembly: InternalsVisibleTo("BlockClimber.Tests.EditMode")]
