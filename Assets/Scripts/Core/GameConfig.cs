using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace BlockClimber.Core
{
    /// <summary>調整する数値。Assets/Config/game_config.json から読み、コードには既定値を持たない。</summary>
    public sealed class GameConfig
    {
        [JsonProperty(Required = Required.Always)] public int StepsPerSecond { get; set; }
        /// <summary>ステージの横幅（ワールド単位）。左右の壁は x=0 と x=StageWidth。</summary>
        [JsonProperty(Required = Required.Always)] public float StageWidth { get; set; }
        [JsonProperty(Required = Required.Always)] public JackConfig Jack { get; set; }
        [JsonProperty(Required = Required.Always)] public LeafConfig Leaf { get; set; }
        [JsonProperty(Required = Required.Always)] public StalkConfig Stalk { get; set; }
        [JsonProperty(Required = Required.Always)] public ThicketConfig Thicket { get; set; }
        [JsonProperty(Required = Required.Always)] public ValidationConfig Validation { get; set; }

        public float StepSeconds => 1f / StepsPerSecond;

        /// <summary>秒をステップ数に直す（四捨五入）。タイマーは整数のステップで数え、決定性を保つ。</summary>
        public int ToSteps(float seconds) => (int)Math.Round(seconds * StepsPerSecond, MidpointRounding.AwayFromZero);

        public static GameConfig FromJson(string json) => JsonConvert.DeserializeObject<GameConfig>(json);
    }

    public sealed class JackConfig
    {
        [JsonProperty(Required = Required.Always)] public float RunSpeed { get; set; }
        [JsonProperty(Required = Required.Always)] public float Gravity { get; set; }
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
        /// <summary>制限1：2段目は上昇中だけ使える。</summary>
        [JsonProperty(Required = Required.Always)] public bool SecondJumpOnlyWhileRising { get; set; }
        /// <summary>制限2：ブロックに当たった跳躍中は2段目を使えない。</summary>
        [JsonProperty(Required = Required.Always)] public bool NoSecondJumpAfterBlockHit { get; set; }
    }

    public sealed class LeafConfig
    {
        [JsonProperty(Required = Required.Always)] public float SegmentWidth { get; set; }
        [JsonProperty(Required = Required.Always)] public float Thickness { get; set; }
        /// <summary>葉の種類ごとの、着地から崩壊までの秒数。null は崩れない（地面）。</summary>
        [JsonProperty(Required = Required.Always)] public Dictionary<string, float?> Durations { get; set; }
        [JsonProperty(Required = Required.Always)] public float TrembleLeadTime { get; set; }
        [JsonProperty(Required = Required.Always)] public float RegrowTime { get; set; }
        /// <summary>穴があいたとき、残り秒数をこの割合だけ減らす。</summary>
        [JsonProperty(Required = Required.Always)] public float HoleTimeReduction { get; set; }
    }

    public sealed class StalkConfig
    {
        [JsonProperty(Required = Required.Always)] public float Width { get; set; }
    }

    public sealed class ThicketConfig
    {
        [JsonProperty(Required = Required.Always)] public float RowHeight { get; set; }
        [JsonProperty(Required = Required.Always)] public float SafeTopTime { get; set; }
    }

    public sealed class ValidationConfig
    {
        /// <summary>V-02・V-03 の届く高さから差し引く余裕。</summary>
        [JsonProperty(Required = Required.Always)] public float ReachMargin { get; set; }
    }
}
