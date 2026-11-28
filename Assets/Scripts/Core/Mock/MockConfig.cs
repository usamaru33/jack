using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace BlockClimber.Core.Mock
{
    /// <summary>
    /// HTMLモック（docs/mock-html-spec.md）の再現用の数値。Assets/Config/mock_config.json から読む。
    /// 単位はモックと同じ px（横幅420）。ただし y は上向き（最下層の上面が y=0、登るほど + ）。
    /// </summary>
    public sealed class MockConfig
    {
        [JsonProperty(Required = Required.Always)] public int StepsPerSecond { get; set; }
        [JsonProperty(Required = Required.Always)] public float WorldWidth { get; set; }
        [JsonProperty(Required = Required.Always)] public MockBallConfig Ball { get; set; }
        [JsonProperty(Required = Required.Always)] public MockDamageConfig Damage { get; set; }
        /// <summary>ボールの上端が y = −abyssDepth より下に出たらゲームオーバー。</summary>
        [JsonProperty(Required = Required.Always)] public float AbyssDepth { get; set; }
        [JsonProperty(Required = Required.Always)] public MockBlockConfig Blocks { get; set; }
        [JsonProperty(Required = Required.Always)] public MockGenerationConfig Generation { get; set; }
        [JsonProperty(Required = Required.Always)] public List<MockStageConfig> Stages { get; set; }

        public float StepSeconds => 1f / StepsPerSecond;

        public int ToSteps(float seconds) => (int)Math.Round(seconds * StepsPerSecond, MidpointRounding.AwayFromZero);

        public static MockConfig FromJson(string json) => JsonConvert.DeserializeObject<MockConfig>(json);
    }

    public sealed class MockBallConfig
    {
        [JsonProperty(Required = Required.Always)] public float Gravity { get; set; }
        [JsonProperty(Required = Required.Always)] public float HorizontalSpeed { get; set; }
        [JsonProperty(Required = Required.Always)] public float FirstJumpSpeed { get; set; }
        [JsonProperty(Required = Required.Always)] public float SecondJumpSpeed { get; set; }
        [JsonProperty(Required = Required.Always)] public float MaxFallSpeed { get; set; }
        [JsonProperty(Required = Required.Always)] public float Radius { get; set; }
        [JsonProperty(Required = Required.Always)] public float CoyoteTime { get; set; }
        [JsonProperty(Required = Required.Always)] public float JumpBufferTime { get; set; }
        /// <summary>下から当たったとき、上向き速度にこの倍率をかけて下向きに跳ね返す。</summary>
        [JsonProperty(Required = Required.Always)] public float BounceFactor { get; set; }
        /// <summary>移動前の位置で「上から来た／下から来た」を判断するときの許容幅。</summary>
        [JsonProperty(Required = Required.Always)] public float ContactTolerance { get; set; }
        /// <summary>接地中、ボールの下端とブロック上面の差がこれ以内なら足場とみなす。</summary>
        [JsonProperty(Required = Required.Always)] public float GroundSnapDistance { get; set; }
        /// <summary>接地中、ボール中心 ± 半径×この割合 がブロックの横幅にかかれば足場とみなす。</summary>
        [JsonProperty(Required = Required.Always)] public float GroundOverlapRatio { get; set; }
    }

    public sealed class MockDamageConfig
    {
        [JsonProperty(Required = Required.Always)] public int Top { get; set; }
        /// <summary>1段目の上昇中に下から当たったときのダメージ。それ以外の下からは0。</summary>
        [JsonProperty(Required = Required.Always)] public int BottomAttack { get; set; }
        [JsonProperty(Required = Required.Always)] public int Side { get; set; }
    }

    public sealed class MockBlockConfig
    {
        [JsonProperty(Required = Required.Always)] public float SideMargin { get; set; }
        [JsonProperty(Required = Required.Always)] public float Gap { get; set; }
        [JsonProperty(Required = Required.Always)] public float Height { get; set; }
        [JsonProperty(Required = Required.Always)] public int BaseHp { get; set; }
        [JsonProperty(Required = Required.Always)] public int NormalHp { get; set; }
        [JsonProperty(Required = Required.Always)] public int HardHp { get; set; }
    }

    public sealed class MockGenerationConfig
    {
        /// <summary>layer &gt; 1 で穴候補の列を作る確率。</summary>
        [JsonProperty(Required = Required.Always)] public float HoleCandidateChance { get; set; }
        /// <summary>穴候補の列が実際に穴になる確率 ＝ ステージの穴の確率 × この倍率。</summary>
        [JsonProperty(Required = Required.Always)] public float HoleChanceMultiplier { get; set; }
        /// <summary>ゴールライン ＝ (層数+1)×層の間隔 − この値。</summary>
        [JsonProperty(Required = Required.Always)] public float GoalOffset { get; set; }
        [JsonProperty(Required = Required.Always)] public int MetersPerLayer { get; set; }
    }

    public sealed class MockStageConfig
    {
        [JsonProperty(Required = Required.Always)] public string Name { get; set; }
        [JsonProperty(Required = Required.Always)] public int Layers { get; set; }
        [JsonProperty(Required = Required.Always)] public float LayerSpacing { get; set; }
        [JsonProperty(Required = Required.Always)] public int Columns { get; set; }
        [JsonProperty(Required = Required.Always)] public float HardRate { get; set; }
        [JsonProperty(Required = Required.Always)] public float HoleChance { get; set; }
    }
}
