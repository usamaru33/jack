using System.Collections.Generic;
using BlockClimber.Core;
using BlockClimber.Core.Mock;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using static BlockClimber.Game.Mock.MockShapes;

namespace BlockClimber.Game.Mock
{
    /// <summary>見た目の版。Polished＝HTMLモックの再現、Sketch＝ノートに鉛筆で描いたような最低限の見た目。</summary>
    public enum MockStyle
    {
        Polished,
        Sketch,
    }

    public enum MockScreen
    {
        Start,
        Playing,
        Clear,
        GameOver,
    }

    /// <summary>
    /// モック版の入口。Core（MockSimulation）を固定ステップで進め、表示（MockView）と UI（MockUI）に渡す。
    /// シーン Assets/Scenes/Mock.unity（Polished）と MockSketch.unity（手描き）に置く。
    /// メニュー BlockClimber/Rebuild Mock Scenes で作り直せる。
    /// </summary>
    public sealed class MockGame : MonoBehaviour
    {
        /// <summary>モックのコンテナの最大サイズ（480×860）の縦横比。これより横長の画面では左右を空ける。</summary>
        const float MaxAspect = MockUI.ReferenceWidth / MockUI.ReferenceHeight;
        /// <summary>1フレームで進める時間の上限（止まった後に一気に進めない）。</summary>
        const float MaxFrameTime = 0.05f;

        [SerializeField] TextAsset configJson;
        [SerializeField] Material spriteMaterial;
        [SerializeField] Camera gameCamera;
        [SerializeField] MockStyle style = MockStyle.Polished;

        MockConfig _config;
        IMockView _view;
        IMockUI _ui;
        MockSound _sound;
        Camera _backdrop;
        MockSimulation _simulation;
        float _accumulator;
        bool _tapPending;
        bool _hintHidden;
        int _stageIndex;
        Vector2Int _screenSize;

        public MockScreen Screen { get; private set; } = MockScreen.Start;
        public MockSimulation Simulation => _simulation;
        public int StageIndex => _stageIndex;
        public IMockUI UI => _ui;
        public MockStyle Style => style;
        public bool IsInitialized => _config != null;

        void Awake()
        {
            if (configJson != null) Initialize(configJson.text);
        }

        /// <summary>設定を読み、画面を組み立ててスタート画面を出す。テストからも呼ぶ。</summary>
        public void Initialize(string json)
        {
            if (IsInitialized) return;
            _config = MockConfig.FromJson(json);
            Application.targetFrameRate = 60;

            if (spriteMaterial == null) spriteMaterial = new Material(Shader.Find(UnlitSprite.ShaderName));
            if (gameCamera == null) gameCamera = Camera.main;
            if (gameCamera == null)
            {
                gameCamera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            }
            gameCamera.orthographic = true;
            gameCamera.clearFlags = CameraClearFlags.SolidColor;
            gameCamera.backgroundColor = Hex("#0f172a");
            gameCamera.depth = 0;

            // ゲーム画面の外側（横長の画面の左右）を塗るカメラ
            _backdrop = new GameObject("Backdrop Camera").AddComponent<Camera>();
            _backdrop.transform.SetParent(transform, false);
            _backdrop.clearFlags = CameraClearFlags.SolidColor;
            _backdrop.backgroundColor = style == MockStyle.Sketch ? Hex("#cfc6b4") : Hex("#090d16");
            _backdrop.cullingMask = 0;
            _backdrop.depth = -10;

            EnsureEventSystem();

            _sound = gameObject.AddComponent<MockSound>();
            var sketch = style == MockStyle.Sketch;
            _view = sketch ? AddChild<SketchView>("View") : (IMockView)AddChild<MockView>("View");
            _view.Initialize(_config, spriteMaterial, gameCamera);

            _ui = sketch ? AddChild<SketchUI>("UI") : (IMockUI)AddChild<MockUI>("UI");
            _ui.Build(_config);
            _ui.TapArea.Tapped += OnPointerTap;
            _ui.StartPressed += StartGame;
            _ui.RetryPressed += Retry;
            _ui.NextPressed += NextStage;
            _ui.SoundPressed += ToggleSound;
            _ui.StagePressed += SelectStage;
            _ui.SetSelectedStage(_stageIndex);
            _ui.SetSound(_sound.Enabled);

            UpdateLayout(true);
            NewStage();
            ShowOnly(MockScreen.Start);
        }

        T AddChild<T>(string name) where T : Component
        {
            var child = new GameObject(name).AddComponent<T>();
            child.transform.SetParent(transform, false);
            return child;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        // ---- 操作 ----

        /// <summary>ゲーム画面のタップ（ボタン以外）。</summary>
        public void OnPointerTap()
        {
            if (Screen == MockScreen.Playing) _tapPending = true;
        }

        public void StartGame()
        {
            _hintHidden = false;
            NewStage();
            ShowOnly(MockScreen.Playing);
        }

        /// <summary>リトライ。スタート画面中は開始と同じ（モックの「裏で始まる」は直す）。ヒントは戻さない。</summary>
        public void Retry()
        {
            if (Screen == MockScreen.Start)
            {
                StartGame();
                return;
            }
            NewStage();
            ShowOnly(MockScreen.Playing);
        }

        public void NextStage()
        {
            _stageIndex = (_stageIndex + 1) % _config.Stages.Count;
            _ui.SetSelectedStage(_stageIndex);
            Retry();
        }

        public void SelectStage(int index)
        {
            _stageIndex = index;
            _ui.SetSelectedStage(index);
            NewStage();
        }

        void ToggleSound()
        {
            _sound.Enabled = !_sound.Enabled;
            _ui.SetSound(_sound.Enabled);
        }

        void NewStage()
        {
            var seed = (uint)System.Environment.TickCount ^ (uint)Random.Range(int.MinValue, int.MaxValue);
            var stage = MockStageGenerator.Generate(_config, _stageIndex, seed);
            _simulation = new MockSimulation(_config, stage);
            _accumulator = 0f;
            _tapPending = false;
            _view.BuildStage(stage);
            _view.ResetCamera(_simulation.Snapshot);
        }

        void ShowOnly(MockScreen screen)
        {
            Screen = screen;
            _ui.StartScreen.SetActive(screen == MockScreen.Start);
            _ui.ClearScreen.SetActive(screen == MockScreen.Clear);
            _ui.GameOverScreen.SetActive(screen == MockScreen.GameOver);
        }

        // ---- 毎フレーム ----

        void Update()
        {
            if (!IsInitialized) return;
            UpdateLayout(false);
            ReadKeyboard();

            var dt = Mathf.Min(Time.unscaledDeltaTime, MaxFrameTime);
            var simulating = false;
            if (Screen == MockScreen.Playing && _simulation.State == MockGameState.Playing)
            {
                simulating = true;
                _accumulator += dt;
                var events = new List<MockEvent>();
                while (_accumulator >= _config.StepSeconds && _simulation.State == MockGameState.Playing)
                {
                    _accumulator -= _config.StepSeconds;
                    _simulation.Step(new InputFrame(_tapPending));
                    _tapPending = false;
                    events.AddRange(_simulation.DrainEvents());
                }
                var snapshot = _simulation.Snapshot;
                _view.OnEvents(events, snapshot, _sound, ref _hintHidden);
                if (snapshot.State == MockGameState.Cleared)
                {
                    ShowOnly(MockScreen.Clear);
                    _ui.ShowClear(snapshot);
                }
                else if (snapshot.State == MockGameState.GameOver)
                {
                    ShowOnly(MockScreen.GameOver);
                    _ui.ShowGameOver(snapshot, _config.Stages[_stageIndex]);
                }
            }

            var current = _simulation.Snapshot;
            _view.Render(current, dt, simulating);
            _ui.UpdateHud(current, _hintHidden);

            if (Screen == MockScreen.Start) _ui.AnimateStart(Time.unscaledTime);
        }

        void ReadKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            var jump = keyboard.spaceKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame;
            if (jump)
            {
                if (Screen == MockScreen.Playing) _tapPending = true;
                else if (Screen == MockScreen.Start) StartGame();
            }
            if (keyboard.rKey.wasPressedThisFrame && Screen != MockScreen.Start) Retry();
        }

        /// <summary>縦長の画面はそのまま、横長の画面は 480:860 のゲーム画面を中央に置く。</summary>
        void UpdateLayout(bool force)
        {
            var size = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            if (!force && size == _screenSize) return;
            _screenSize = size;

            var aspect = size.y > 0 ? (float)size.x / size.y : MaxAspect;
            var viewport = new UnityEngine.Rect(0f, 0f, 1f, 1f);
            var pillarbox = aspect > MaxAspect;
            if (pillarbox)
            {
                var width = MaxAspect / aspect;
                viewport = new UnityEngine.Rect((1f - width) / 2f, 0f, width, 1f);
            }
            gameCamera.rect = viewport;
            // 横幅＝モックの420px（10ユニット）
            var viewAspect = aspect * viewport.width / viewport.height;
            gameCamera.orthographicSize = Px(_config.WorldWidth) / viewAspect / 2f;
            _ui.Layout(viewport, pillarbox);
        }
    }
}
