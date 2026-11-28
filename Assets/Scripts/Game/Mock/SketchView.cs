using System.Collections.Generic;
using BlockClimber.Core.Mock;
using UnityEngine;
using static BlockClimber.Game.Mock.MockShapes;
using static BlockClimber.Game.Mock.SketchShapes;

namespace BlockClimber.Game.Mock
{
    /// <summary>
    /// 手描き版の画面。ノートの紙に鉛筆で描いたブロックとボールだけの、最低限の見た目。
    /// ルールは Polished 版と同じ Core（MockSimulation）。
    /// </summary>
    public sealed class SketchView : MonoBehaviour, IMockView
    {
        const int OrderRule = -50;
        const int OrderMark = -40;
        const int OrderBlock = 0;
        const int OrderBall = 30;
        const int OrderScrap = 40;
        const int OrderPopup = 50;
        const float RuleSpacing = 28f;

        sealed class BlockView
        {
            public MockBlockData Data;
            public Transform Root;
            public SpriteRenderer Body;
            public SpriteRenderer Crack;
            public TextMesh Hp;
            public string Kind;
            public int ShownHp = -1;
            public float OffsetY;
            public float Tilt;
        }

        sealed class Scrap
        {
            public SpriteRenderer Renderer;
            public float X, Y, VX, VY, Spin, Angle, Life;
        }

        sealed class Popup
        {
            public TextMesh Text;
            public float X, Y, Life;
        }

        MockConfig _config;
        Material _material;
        Camera _camera;
        Transform _stageRoot;
        readonly List<BlockView> _blocks = new List<BlockView>();
        readonly List<Scrap> _scraps = new List<Scrap>();
        readonly List<Popup> _popups = new List<Popup>();

        Transform _ball;
        SpriteRenderer _ballRenderer;
        Sprite _ballIdle, _ballFirst, _ballSecond;
        float _squashX = 1f, _squashY = 1f;
        float _rollAngle;
        float _viewTop;
        float _shakeTime, _shakeIntensity;

        public void Initialize(MockConfig config, Material material, Camera targetCamera)
        {
            _config = config;
            _material = material;
            _camera = targetCamera;
            _camera.backgroundColor = Paper;
            gameObject.AddComponent<TextMeshRefresher>();

            var diameter = config.Ball.Radius * 2f;
            _ballIdle = Ball("idle", diameter, Color.white, Pencil);
            _ballFirst = Ball("first", diameter, new Color(0.7f, 0.84f, 0.97f), BluePencil);
            _ballSecond = Ball("second", diameter, new Color(0.86f, 0.86f, 0.86f), Pencil);
            _ball = new GameObject("Ball").transform;
            _ball.SetParent(transform, false);
            _ballRenderer = NewSprite("Body", _ball, _ballIdle, OrderBall);
        }

        SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = order;
            return renderer;
        }

        TextMesh NewText(string name, Transform parent, float sizePx, Color color, int order, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMesh>();
            text.font = SketchShapes.Font;
            text.fontSize = 64;
            text.characterSize = Px(sizePx) / (64 * 0.1f) * 1.25f;
            text.anchor = anchor;
            text.alignment = TextAlignment.Center;
            text.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = SketchShapes.Font.material;
            renderer.sortingOrder = order;
            return text;
        }

        // ---- ステージ ----

        public void BuildStage(MockStageData stage)
        {
            if (_stageRoot != null) Destroy(_stageRoot.gameObject);
            _stageRoot = new GameObject("Stage").transform;
            _stageRoot.SetParent(transform, false);
            _blocks.Clear();
            foreach (var s in _scraps) Destroy(s.Renderer.gameObject);
            _scraps.Clear();
            foreach (var p in _popups) Destroy(p.Text.gameObject);
            _popups.Clear();
            _squashX = _squashY = 1f;
            _rollAngle = 0f;
            _shakeTime = _shakeIntensity = 0f;

            var width = _config.WorldWidth;

            // ノートの罫線
            for (var y = -_config.AbyssDepth - 120f; y < stage.GoalY + 400f; y += RuleSpacing)
            {
                var rule = NewSprite("Rule", _stageRoot, Square, OrderRule);
                rule.color = RuleBlue;
                rule.transform.localPosition = new Vector3(Px(width / 2f), Px(y), 0f);
                rule.transform.localScale = new Vector3(Px(width + 200f), Px(0.8f), 1f);
            }

            // 段の番号（左はしに小さく）
            for (var layer = 1; layer <= stage.Config.Layers; layer++)
            {
                var label = NewText("LayerLabel", _stageRoot, 10f, new Color(Pencil.r, Pencil.g, Pencil.b, 0.45f), OrderMark, TextAnchor.LowerLeft);
                label.text = $"{layer}だんめ";
                label.transform.localPosition = new Vector3(Px(16f), Px(layer * stage.Config.LayerSpacing + 4f), 0f);
            }

            // 奈落：赤鉛筆の波線
            var abyss = NewSprite("Abyss", _stageRoot, Line("abyss", width, RedPencil, true, false), OrderMark);
            abyss.transform.localPosition = new Vector3(0f, Px(-_config.AbyssDepth), 0f);
            var abyssLabel = NewText("AbyssLabel", _stageRoot, 13f, RedPencil, OrderMark);
            abyssLabel.text = "ここより下に落ちたらアウト！";
            abyssLabel.transform.localPosition = new Vector3(Px(width / 2f), Px(-_config.AbyssDepth - 20f), 0f);

            // ゴール：破線と文字
            var goal = NewSprite("Goal", _stageRoot, Line("goal", width, Pencil, false, true), OrderMark);
            goal.transform.localPosition = new Vector3(0f, Px(stage.GoalY), 0f);
            var goalLabel = NewText("GoalLabel", _stageRoot, 16f, Pencil, OrderMark);
            goalLabel.text = "★ ゴール ★";
            goalLabel.transform.localPosition = new Vector3(Px(width / 2f), Px(stage.GoalY + 20f), 0f);

            foreach (var data in stage.Blocks) _blocks.Add(BuildBlock(data));
        }

        static string KindOf(MockBlockType type) =>
            type == MockBlockType.Hard ? "hard" : type == MockBlockType.Base ? "base" : "normal";

        BlockView BuildBlock(MockBlockData data)
        {
            var root = new GameObject($"Block{data.Id}").transform;
            root.SetParent(_stageRoot, false);
            var view = new BlockView { Data = data, Root = root, Kind = KindOf(data.Type) };
            view.Body = NewSprite("Body", root, null, OrderBlock);
            view.Crack = NewSprite("Crack", root, null, OrderBlock + 1);
            view.Hp = NewText("Hp", root, 12f, Pencil, OrderBlock + 2);
            view.Hp.transform.localPosition = new Vector3(Px(data.Width / 2f), Px(-data.Height / 2f), 0f);
            return view;
        }

        // ---- イベント ----

        public void OnEvents(IReadOnlyList<MockEvent> events, MockSnapshot snapshot, MockSound sound, ref bool hintHidden)
        {
            var ball = snapshot.Ball;
            foreach (var e in events)
            {
                switch (e.Kind)
                {
                    case MockEventKind.Jumped when e.Stage == 1:
                        _squashX = 0.8f;
                        _squashY = 1.2f;
                        sound.Jump1();
                        if (snapshot.Jumps >= 3) hintHidden = true;
                        break;
                    case MockEventKind.Jumped:
                        _squashX = 0.85f;
                        _squashY = 1.15f;
                        sound.Jump2();
                        AddPopup(ball.X, ball.Y - 14f, "ぴょん", Pencil, 10f);
                        break;
                    case MockEventKind.NoBreak:
                        sound.Dull();
                        Nudge(e.BlockId, 3f);
                        AddPopup(ball.X, _blocks[e.BlockId].Data.Bottom - 14f, "コツン", Pencil, 12f);
                        break;
                    case MockEventKind.BlockDamaged:
                        OnDamaged(e, ball, sound);
                        break;
                    case MockEventKind.BlockBroken:
                        OnBroken(e, ball, sound);
                        break;
                    case MockEventKind.Cleared:
                        sound.Clear();
                        AddPopup(ball.X, ball.Y + 24f, "やった！", RedPencil, 18f);
                        break;
                    case MockEventKind.GameOver:
                        sound.GameOver();
                        Shake(6f, 0.25f);
                        AddPopup(ball.X, -_config.AbyssDepth + 20f, "あーあ…", RedPencil, 18f);
                        break;
                }
            }
        }

        void Nudge(int blockId, float offset)
        {
            var view = _blocks[blockId];
            view.OffsetY = offset;
            view.Tilt = Random.Range(-4f, 4f);
        }

        void OnDamaged(MockEvent e, MockBallSnapshot ball, MockSound sound)
        {
            var data = _blocks[e.BlockId].Data;
            switch (e.Direction)
            {
                case MockHitDirection.Bottom:
                    _squashX = 1.2f;
                    _squashY = 0.8f;
                    sound.Armor();
                    Nudge(e.BlockId, 4f);
                    Shake(3f, 0.1f);
                    AddPopup(ball.X, data.Bottom - 14f, $"ピシッ（あと{e.RemainingHp}）", Pencil, 12f);
                    break;
                case MockHitDirection.Top:
                    _squashX = 1.2f;
                    _squashY = 0.8f;
                    sound.Land(data.Layer);
                    Nudge(e.BlockId, -2f);
                    if (e.RemainingHp == 1) AddPopup(ball.X, data.Top + 12f, "あと1回でこわれる！", RedPencil, 11f);
                    break;
                default:
                    Nudge(e.BlockId, 0f);
                    break;
            }
        }

        void OnBroken(MockEvent e, MockBallSnapshot ball, MockSound sound)
        {
            var data = _blocks[e.BlockId].Data;
            sound.Break(data.Layer);
            Shake(e.Direction == MockHitDirection.Bottom ? 4.5f : 2.5f, 0.14f);
            for (var i = 0; i < 6; i++)
            {
                var renderer = NewSprite("Scrap", transform, SketchShapes.Scrap(i % 3), OrderScrap);
                _scraps.Add(new Scrap
                {
                    Renderer = renderer,
                    X = data.X + Random.value * data.Width,
                    Y = data.Top - Random.value * data.Height,
                    VX = Random.Range(-120f, 120f),
                    VY = Random.Range(80f, 260f),
                    Spin = Random.Range(-540f, 540f),
                    Life = 1f,
                });
            }
            AddPopup(ball.X, e.Direction == MockHitDirection.Top ? data.Top + 12f : data.Top, "バキッ！", Pencil, 16f);
        }

        void AddPopup(float x, float y, string text, Color color, float size)
        {
            var mesh = NewText("Popup", transform, size, color, OrderPopup);
            mesh.text = text;
            mesh.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-8f, 8f));
            _popups.Add(new Popup { Text = mesh, X = x, Y = y, Life = 1f });
        }

        void Shake(float intensity, float time)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeTime = Mathf.Max(_shakeTime, time);
        }

        // ---- 描画 ----

        public void ResetCamera(MockSnapshot snapshot)
        {
            _viewTop = snapshot.Ball.Y + ViewHeight * 0.68f;
        }

        float ViewHeight => _camera.orthographicSize * 2f * PixelsPerUnit;

        public void Render(MockSnapshot snapshot, float dt, bool simulating)
        {
            var ball = snapshot.Ball;
            var k = Mathf.Min(1f, dt * 14f);
            _squashX += (1f - _squashX) * k;
            _squashY += (1f - _squashY) * k;
            if (simulating) _rollAngle += ball.VX * dt / _config.Ball.Radius;

            UpdateCamera(ball, dt);
            UpdateBlocks(snapshot, dt);

            _ball.localPosition = new Vector3(Px(ball.X), Px(ball.Y), 0f);
            _ball.localScale = new Vector3(_squashX, _squashY, 1f);
            _ballRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, -_rollAngle * Mathf.Rad2Deg);
            _ballRenderer.sprite = ball.JumpStage == 1 ? _ballFirst : ball.JumpStage == 2 ? _ballSecond : _ballIdle;

            UpdateEffects(dt);
        }

        void UpdateCamera(MockBallSnapshot ball, float dt)
        {
            var vh = ViewHeight;
            var target = ball.Y + (ball.VY > 0f ? vh * 0.56f : vh * 0.48f);
            target = Mathf.Max(target, -(_config.AbyssDepth + 45f) + vh);
            _viewTop += (target - _viewTop) * Mathf.Min(1f, dt * 7.5f);

            _shakeTime = Mathf.Max(0f, _shakeTime - dt);
            if (_shakeTime <= 0f) _shakeIntensity = 0f;
            var shake = _shakeTime > 0f ? Random.insideUnitCircle * _shakeIntensity : Vector2.zero;
            _camera.transform.position = new Vector3(Px(_config.WorldWidth / 2f + shake.x), Px(_viewTop - vh / 2f + shake.y), -10f);
        }

        void UpdateBlocks(MockSnapshot snapshot, float dt)
        {
            var decay = Mathf.Pow(0.03f, dt);
            for (var i = 0; i < _blocks.Count; i++)
            {
                var view = _blocks[i];
                var state = snapshot.Blocks[i];
                if (state.Broken)
                {
                    if (view.Root.gameObject.activeSelf) view.Root.gameObject.SetActive(false);
                    continue;
                }
                if (!view.Root.gameObject.activeSelf) view.Root.gameObject.SetActive(true);

                view.OffsetY *= decay;
                view.Tilt *= decay;
                var data = view.Data;
                view.Root.localPosition = new Vector3(Px(data.X), Px(data.Top + view.OffsetY), 0f);
                view.Root.localRotation = Quaternion.Euler(0f, 0f, view.Tilt);

                if (view.ShownHp == state.Hp) continue;
                view.ShownHp = state.Hp;
                var danger = state.Hp == 1;
                view.Body.sprite = Block(view.Kind, danger, data.Id % 3, data.Width, data.Height);
                var damage = state.Hp < data.MaxHp ? (state.Hp <= data.MaxHp / 2f ? 2 : 1) : 0;
                view.Crack.sprite = damage > 0 ? Crack(damage, data.Width, data.Height) : null;
                view.Hp.text = state.Hp.ToString();
                view.Hp.color = danger ? RedPencil : Pencil;
            }
        }

        void UpdateEffects(float dt)
        {
            for (var i = _scraps.Count - 1; i >= 0; i--)
            {
                var s = _scraps[i];
                s.X += s.VX * dt;
                s.Y += s.VY * dt;
                s.VY -= 700f * dt;
                s.Angle += s.Spin * dt;
                s.Life -= dt * 1.4f;
                if (s.Life <= 0f)
                {
                    Destroy(s.Renderer.gameObject);
                    _scraps.RemoveAt(i);
                    continue;
                }
                s.Renderer.transform.localPosition = new Vector3(Px(s.X), Px(s.Y), 0f);
                s.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, s.Angle);
                s.Renderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(s.Life * 2f));
            }

            for (var i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Y += 30f * dt;
                p.Life -= dt * 1.2f;
                if (p.Life <= 0f)
                {
                    Destroy(p.Text.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }
                p.Text.transform.localPosition = new Vector3(Px(p.X), Px(p.Y), 0f);
                var c = p.Text.color;
                c.a = Mathf.Clamp01(p.Life * 2f);
                p.Text.color = c;
            }
        }
    }
}
