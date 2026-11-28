using System.Collections.Generic;
using System.Text;
using BlockClimber.Core;
using BlockClimber.Core.Mock;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BlockClimber.Game.MockBasic
{
    public enum BasicScreen
    {
        Start,
        Playing,
        Clear,
        GameOver,
    }

    /// <summary>
    /// モックのロジック確認用（Assets/Scenes/MockBasic.unity の GameController）。
    /// 見た目は Square / Circle に色を付けただけ。Core（MockSimulation）を固定ステップで進め、
    /// シーンに置いたボール・ブロック・UI に結果を写す。
    /// 操作：クリック／タップ／Space／↑／W でジャンプ、R でリトライ。
    /// </summary>
    public sealed class BasicGame : MonoBehaviour
    {
        /// <summary>モックの px → Unity のユニット（横幅420px＝10ユニット）。</summary>
        public const float PixelsPerUnit = 42f;
        const float MaxFrameTime = 0.05f;
        const int EventLogLines = 10;

        [Header("設定")]
        [SerializeField] TextAsset configJson;
        [Tooltip("0 なら毎回ランダム。0 以外なら同じステージになる")]
        [SerializeField] uint fixedSeed;
        [SerializeField] int stageIndex;

        [Header("シーンの参照")]
        [SerializeField] Camera gameCamera;
        [SerializeField] Transform stageRoot;
        [SerializeField] BasicBlock blockPrefab;
        [SerializeField] Transform ball;
        [SerializeField] SpriteRenderer ballRenderer;
        [SerializeField] Transform abyssLine;
        [SerializeField] Transform goalLine;
        [SerializeField] BasicHud hud;

        [Header("ボールの色（ジャンプの段）")]
        [SerializeField] Color groundColor = Color.white;
        [SerializeField] Color firstJumpColor = new Color(0.3f, 0.85f, 1f);
        [SerializeField] Color secondJumpColor = new Color(0.6f, 0.6f, 0.6f);

        MockConfig _config;
        MockSimulation _simulation;
        readonly List<BasicBlock> _blocks = new List<BasicBlock>();
        readonly Queue<string> _log = new Queue<string>();
        uint _seed;
        float _accumulator;
        bool _tapPending;
        float _cameraY;

        public BasicScreen Screen { get; private set; } = BasicScreen.Start;
        public MockSimulation Simulation => _simulation;
        public int StageIndex => stageIndex;
        public BasicHud Hud => hud;
        public IReadOnlyList<BasicBlock> Blocks => _blocks;

        void Awake()
        {
            _config = MockConfig.FromJson(configJson.text);
            var width = _config.WorldWidth / PixelsPerUnit;
            abyssLine.localPosition = new Vector3(width / 2f, -_config.AbyssDepth / PixelsPerUnit, 0f);
            BuildStage();
            ShowScreen(BasicScreen.Start);
        }

        void OnEnable() => Font.textureRebuilt += OnFontRebuilt;

        void OnDisable() => Font.textureRebuilt -= OnFontRebuilt;

        void OnFontRebuilt(Font font)
        {
            foreach (var block in _blocks) block.RefreshLabel();
        }

        // ---- ボタン（Inspector の OnClick から呼ぶ） ----

        public void StartGame()
        {
            BuildStage();
            ShowScreen(BasicScreen.Playing);
        }

        public void Retry() => StartGame();

        public void NextStage()
        {
            SelectStage((stageIndex + 1) % _config.Stages.Count);
            StartGame();
        }

        public void SelectStage(int index)
        {
            stageIndex = index;
            BuildStage();
        }

        public void SelectNormal() => SelectStage(0);

        public void SelectHard() => SelectStage(1);

        /// <summary>ジャンプ入力（タップ）。プレイ中だけ受け付ける。</summary>
        public void Jump()
        {
            if (Screen == BasicScreen.Playing) _tapPending = true;
        }

        // ---- ステージ ----

        void BuildStage()
        {
            _seed = fixedSeed != 0 ? fixedSeed : (uint)Random.Range(1, int.MaxValue);
            var stage = MockStageGenerator.Generate(_config, stageIndex, _seed);
            _simulation = new MockSimulation(_config, stage);
            _accumulator = 0f;
            _tapPending = false;
            _log.Clear();

            // シーンに置いてあるブロック（プレビュー）を消して、生成したステージを並べる
            for (var i = stageRoot.childCount - 1; i >= 0; i--) Destroy(stageRoot.GetChild(i).gameObject);
            _blocks.Clear();
            foreach (var data in stage.Blocks)
            {
                var block = Instantiate(blockPrefab, stageRoot);
                block.Setup(data, PixelsPerUnit);
                _blocks.Add(block);
            }
            goalLine.localPosition = new Vector3(_config.WorldWidth / PixelsPerUnit / 2f, stage.GoalY / PixelsPerUnit, 0f);
            hud.SetSelectedStage(stageIndex);

            var snapshot = _simulation.Snapshot;
            _cameraY = CameraTarget(snapshot.Ball);
            AddLog($"ステージ {stage.Config.Name}（seed {_seed}）");
            Render(snapshot);
        }

        void ShowScreen(BasicScreen screen)
        {
            Screen = screen;
            hud.ShowPanels(screen == BasicScreen.Start, screen == BasicScreen.Clear, screen == BasicScreen.GameOver);
        }

        // ---- 毎フレーム ----

        void Update()
        {
            ReadInput();

            if (Screen == BasicScreen.Playing)
            {
                _accumulator += Mathf.Min(Time.unscaledDeltaTime, MaxFrameTime);
                while (_accumulator >= _config.StepSeconds && _simulation.State == MockGameState.Playing)
                {
                    _accumulator -= _config.StepSeconds;
                    _simulation.Step(new InputFrame(_tapPending));
                    _tapPending = false;
                    foreach (var e in _simulation.DrainEvents()) AddLog(Describe(e));
                }

                var state = _simulation.State;
                if (state == MockGameState.Cleared)
                {
                    var s = _simulation.Snapshot;
                    hud.SetClearResult($"タイム {MockHud.FormatTime(s.ElapsedSeconds)}\nジャンプ {s.Jumps}回");
                    ShowScreen(BasicScreen.Clear);
                }
                else if (state == MockGameState.GameOver)
                {
                    var s = _simulation.Snapshot;
                    var progress = MockHud.Progress(s.MaxHeight, s.GoalY);
                    var stage = _config.Stages[stageIndex];
                    hud.SetGameOverResult($"到達 {MockHud.Altitude(progress, s.GoalMeters)}m（{MockHud.Layer(s.MaxHeight, stage)}層）\n破壊 {s.BlocksBroken}個");
                    ShowScreen(BasicScreen.GameOver);
                }
            }

            Render(_simulation.Snapshot);
        }

        void ReadInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                {
                    if (Screen == BasicScreen.Start) StartGame();
                    else Jump();
                }
                if (keyboard.rKey.wasPressedThisFrame) Retry();
            }

            // ボタンの上でなければ、画面のクリック／タップはジャンプ
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
            {
                var overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi) Jump();
            }
        }

        void Render(MockSnapshot snapshot)
        {
            var b = snapshot.Ball;
            ball.localPosition = new Vector3(b.X / PixelsPerUnit, b.Y / PixelsPerUnit, 0f);
            ballRenderer.color = b.JumpStage == 1 ? firstJumpColor : b.JumpStage == 2 ? secondJumpColor : groundColor;

            for (var i = 0; i < _blocks.Count; i++) _blocks[i].SetHp(snapshot.Blocks[i].Hp);

            // カメラ：ボールの少し上を見る（奈落より下は映しすぎない）
            _cameraY = Mathf.Lerp(_cameraY, CameraTarget(b), Mathf.Min(1f, Time.unscaledDeltaTime * 6f));
            gameCamera.transform.position = new Vector3(_config.WorldWidth / PixelsPerUnit / 2f, _cameraY, -10f);

            hud.SetStatus(
                $"{snapshot.Altitude}m / {snapshot.GoalMeters}m　層 {snapshot.CurrentLayer}/{snapshot.LayerCount}\n" +
                $"2段目 {(b.CanDoubleJump ? "OK" : "使用済み")}　段 {b.JumpStage}　{(b.Grounded ? "接地" : "空中")}\n" +
                $"x {b.X:0} y {b.Y:0} vy {b.VY:0}\n" +
                $"ジャンプ {snapshot.Jumps}　破壊 {snapshot.BlocksBroken}　{MockHud.FormatTime(snapshot.ElapsedSeconds)}");
        }

        float CameraTarget(MockBallSnapshot b)
        {
            var half = gameCamera.orthographicSize;
            var target = b.Y / PixelsPerUnit + half * 0.3f;
            var lowest = -(_config.AbyssDepth + 45f) / PixelsPerUnit + half;
            return Mathf.Max(target, lowest);
        }

        // ---- イベントの記録（ロジック確認用） ----

        void AddLog(string line)
        {
            _log.Enqueue(line);
            while (_log.Count > EventLogLines) _log.Dequeue();
            var builder = new StringBuilder();
            foreach (var l in _log) builder.AppendLine(l);
            hud.SetEventLog(builder.ToString());
        }

        string Describe(MockEvent e)
        {
            string Block()
            {
                var data = _simulation.Stage.Blocks[e.BlockId];
                return $"#{e.BlockId}（{data.Layer}層 {data.Type}）";
            }

            var head = $"[{e.Step}] ";
            switch (e.Kind)
            {
                case MockEventKind.Jumped: return head + $"{e.Stage}段目ジャンプ";
                case MockEventKind.WallBounced: return head + (e.Side < 0 ? "左の壁で反射" : "右の壁で反射");
                case MockEventKind.NoBreak: return head + $"{Block()} 下から当たったがダメージ0（残り{e.RemainingHp}）";
                case MockEventKind.BlockDamaged: return head + $"{Block()} {Direction(e.Direction)} −{e.Damage} → 残り{e.RemainingHp}";
                case MockEventKind.BlockBroken: return head + $"{Block()} {Direction(e.Direction)} −{e.Damage} → 破壊";
                case MockEventKind.Cleared: return head + "クリア";
                case MockEventKind.GameOver: return head + "ゲームオーバー";
                default: return head + e;
            }
        }

        static string Direction(MockHitDirection direction)
        {
            switch (direction)
            {
                case MockHitDirection.Top: return "上から";
                case MockHitDirection.Bottom: return "下から";
                case MockHitDirection.Side: return "横から";
                default: return "";
            }
        }
    }
}
