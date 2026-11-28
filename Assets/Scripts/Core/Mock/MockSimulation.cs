using System;
using System.Collections.Generic;

namespace BlockClimber.Core.Mock
{
    /// <summary>
    /// HTMLモック（docs/mock-html-spec.md）のブロック崩しのルール。
    /// モックとの違い：固定ステップ（1/stepsPerSecond 秒）で進め、y は上向き、経過時間はステップ数から出す。
    /// 見た目だけの状態（変形・光り・揺れ・粒など）は持たず、イベントで表示層に知らせる。
    /// </summary>
    public sealed class MockSimulation
    {
        readonly MockConfig _config;
        readonly MockStageData _stage;
        readonly int[] _hp;
        readonly List<MockEvent> _events = new List<MockEvent>();
        readonly float _dt;
        readonly int _coyoteSteps;
        readonly int _jumpBufferSteps;

        int _step;
        MockGameState _state = MockGameState.Playing;

        float _x;
        float _y;
        float _vx;
        float _vy;
        bool _grounded;
        bool _canDoubleJump;
        int _jumpStage;
        int _coyoteTimer;
        int _jumpBufferTimer;

        int _jumps;
        int _broken;
        float _maxHeight;

        public MockSimulation(MockConfig config, MockStageData stage)
        {
            _config = config;
            _stage = stage;
            _dt = config.StepSeconds;
            _coyoteSteps = config.ToSteps(config.Ball.CoyoteTime);
            _jumpBufferSteps = config.ToSteps(config.Ball.JumpBufferTime);

            _hp = new int[stage.Blocks.Count];
            for (var i = 0; i < _hp.Length; i++) _hp[i] = stage.Blocks[i].MaxHp;

            // 初期配置：横幅の1/4、最下層の上に乗って右へ転がる
            var radius = config.Ball.Radius;
            _x = config.WorldWidth / 4f;
            _y = radius;
            _vx = config.Ball.HorizontalSpeed;
            _vy = 0f;
            _grounded = true;
            _canDoubleJump = true;
            _jumpStage = 0;
            _coyoteTimer = _coyoteSteps;
            _maxHeight = 0f;
        }

        public int StepCount => _step;
        public MockGameState State => _state;
        public MockStageData Stage => _stage;
        public MockSnapshot Snapshot => BuildSnapshot();

        public IReadOnlyList<MockEvent> DrainEvents()
        {
            var drained = _events.ToArray();
            _events.Clear();
            return drained;
        }

        public void Step(InputFrame input)
        {
            if (_state != MockGameState.Playing) return;

            _step++;
            if (_coyoteTimer > 0) _coyoteTimer--;
            if (_jumpBufferTimer > 0) _jumpBufferTimer--;
            if (input.Tapped) OnTap();

            var ball = _config.Ball;
            var prevX = _x;
            var prevY = _y;

            _x += _vx * _dt;
            ApplyWalls();

            if (_grounded)
            {
                var support = FindSupport();
                if (support >= 0)
                {
                    _y = _stage.Blocks[support].Top + ball.Radius;
                    _vy = 0f;
                    _coyoteTimer = _coyoteSteps;
                    _canDoubleJump = true;
                    _jumpStage = 0;
                }
                else
                {
                    // 足場の端から落ちた直後も1段目を受け付ける
                    _grounded = false;
                    _coyoteTimer = _coyoteSteps;
                }
            }

            if (!_grounded)
            {
                _vy = Math.Max(_vy - ball.Gravity * _dt, -ball.MaxFallSpeed);
                if (_vy <= 0f && _jumpStage == 1) _jumpStage = 0;
                _y += _vy * _dt;
            }

            Collide(prevX, prevY);

            if (_y + ball.Radius < -_config.AbyssDepth)
            {
                _state = MockGameState.GameOver;
                _events.Add(MockEvent.GameOver(_step));
                return;
            }

            _maxHeight = Math.Max(_maxHeight, _y);
            if (_y + ball.Radius >= _stage.GoalY)
            {
                _state = MockGameState.Cleared;
                _events.Add(MockEvent.Cleared(_step));
            }
        }

        /// <summary>決定性テスト用。状態をまとめたハッシュ（FNV-1a）。</summary>
        public ulong StateHash()
        {
            var hash = 14695981039346656037UL;
            void Mix(int value)
            {
                unchecked
                {
                    for (var i = 0; i < 4; i++)
                    {
                        hash ^= (byte)(value >> (8 * i));
                        hash *= 1099511628211UL;
                    }
                }
            }
            void MixFloat(float value) => Mix(BitConverter.SingleToInt32Bits(value));

            Mix(_step);
            Mix((int)_state);
            MixFloat(_x);
            MixFloat(_y);
            MixFloat(_vx);
            MixFloat(_vy);
            Mix(_grounded ? 1 : 0);
            Mix(_canDoubleJump ? 1 : 0);
            Mix(_jumpStage);
            Mix(_coyoteTimer);
            Mix(_jumpBufferTimer);
            Mix(_jumps);
            Mix(_broken);
            foreach (var hp in _hp) Mix(hp);
            return hash;
        }

        /// <summary>テスト用：ボールを空中の指定位置・速度に置く。</summary>
        internal void PlaceBallForTest(float x, float y, float vx, float vy, int jumpStage = 0, bool canDoubleJump = true)
        {
            _x = x;
            _y = y;
            _vx = vx;
            _vy = vy;
            _grounded = false;
            _jumpStage = jumpStage;
            _canDoubleJump = canDoubleJump;
            _coyoteTimer = 0;
            _jumpBufferTimer = 0;
        }

        // ---- ジャンプ ----

        void OnTap()
        {
            if (_grounded || _coyoteTimer > 0) FirstJump();
            else if (_canDoubleJump) SecondJump();
            else _jumpBufferTimer = _jumpBufferSteps;
        }

        void FirstJump()
        {
            _vy = _config.Ball.FirstJumpSpeed;
            _grounded = false;
            _coyoteTimer = 0;
            _jumpBufferTimer = 0;
            _canDoubleJump = true;
            _jumpStage = 1;
            _jumps++;
            _events.Add(MockEvent.Jumped(_step, 1));
        }

        void SecondJump()
        {
            _vy = _config.Ball.SecondJumpSpeed;
            _grounded = false;
            _coyoteTimer = 0;
            _jumpBufferTimer = 0;
            _canDoubleJump = false;
            _jumpStage = 2;
            _jumps++;
            _events.Add(MockEvent.Jumped(_step, 2));
        }

        // ---- 移動と当たり判定 ----

        void ApplyWalls()
        {
            var radius = _config.Ball.Radius;
            if (_x - radius < 0f)
            {
                _x = radius;
                _vx = Math.Abs(_vx);
                _events.Add(MockEvent.WallBounced(_step, -1));
            }
            else if (_x + radius > _config.WorldWidth)
            {
                _x = _config.WorldWidth - radius;
                _vx = -Math.Abs(_vx);
                _events.Add(MockEvent.WallBounced(_step, 1));
            }
        }

        int FindSupport()
        {
            var ball = _config.Ball;
            var reach = ball.Radius * ball.GroundOverlapRatio;
            var feet = _y - ball.Radius;
            for (var i = 0; i < _hp.Length; i++)
            {
                if (_hp[i] <= 0) continue;
                var block = _stage.Blocks[i];
                if (_x + reach < block.X || _x - reach > block.Right) continue;
                if (Math.Abs(feet - block.Top) <= ball.GroundSnapDistance) return i;
            }
            return -1;
        }

        bool Overlaps(MockBlockData block)
        {
            var dx = _x - Math.Max(block.X, Math.Min(_x, block.Right));
            var dy = _y - Math.Max(block.Bottom, Math.Min(_y, block.Top));
            return dx * dx + dy * dy < _config.Ball.Radius * _config.Ball.Radius;
        }

        /// <summary>ブロックを配列の後ろから調べる。上下で当たったらそこで終わり、横は続ける。</summary>
        void Collide(float prevX, float prevY)
        {
            var ball = _config.Ball;
            var radius = ball.Radius;
            for (var i = _hp.Length - 1; i >= 0; i--)
            {
                if (_hp[i] <= 0) continue;
                var block = _stage.Blocks[i];
                if (!Overlaps(block)) continue;

                var wasAbove = prevY - radius >= block.Top - ball.ContactTolerance;
                var wasBelow = prevY + radius <= block.Bottom + ball.ContactTolerance;

                if (wasAbove && _vy <= 0f && !_grounded)
                {
                    _y = block.Top + radius;
                    _vy = 0f;
                    _grounded = true;
                    _canDoubleJump = true;
                    _jumpStage = 0;
                    _coyoteTimer = _coyoteSteps;
                    if (Damage(i, MockHitDirection.Top, _config.Damage.Top)) _grounded = false;
                    if (_grounded && _jumpBufferTimer > 0) FirstJump();
                    return;
                }

                if (wasBelow && _vy > 0f)
                {
                    _y = block.Bottom - radius;
                    var damage = _jumpStage == 1 ? _config.Damage.BottomAttack : 0;
                    _vy = -Math.Abs(_vy) * ball.BounceFactor;
                    _jumpStage = 0;
                    Damage(i, MockHitDirection.Bottom, damage);
                    return;
                }

                if (!_grounded)
                {
                    if (prevX < block.X)
                    {
                        _x = block.X - radius;
                        _vx = -Math.Abs(_vx);
                    }
                    else
                    {
                        _x = block.Right + radius;
                        _vx = Math.Abs(_vx);
                    }
                    Damage(i, MockHitDirection.Side, _config.Damage.Side);
                }
            }
        }

        /// <summary>ダメージを与える。壊れたら true。</summary>
        bool Damage(int index, MockHitDirection direction, int damage)
        {
            if (damage <= 0)
            {
                _events.Add(MockEvent.NoBreak(_step, index, _hp[index]));
                return false;
            }
            _hp[index] = Math.Max(0, _hp[index] - damage);
            if (_hp[index] == 0)
            {
                _broken++;
                _events.Add(MockEvent.BlockBroken(_step, index, direction, damage));
                return true;
            }
            _events.Add(MockEvent.BlockDamaged(_step, index, direction, damage, _hp[index]));
            return false;
        }

        MockSnapshot BuildSnapshot()
        {
            var blocks = new MockBlockSnapshot[_hp.Length];
            for (var i = 0; i < blocks.Length; i++)
            {
                blocks[i] = new MockBlockSnapshot { Data = _stage.Blocks[i], Hp = _hp[i] };
            }
            var progress = MockHud.Progress(_y, _stage.GoalY);
            return new MockSnapshot
            {
                Step = _step,
                State = _state,
                Ball = new MockBallSnapshot
                {
                    X = _x,
                    Y = _y,
                    VX = _vx,
                    VY = _vy,
                    Grounded = _grounded,
                    JumpStage = _jumpStage,
                    CanDoubleJump = _canDoubleJump,
                },
                Blocks = blocks,
                GoalY = _stage.GoalY,
                GoalMeters = _stage.GoalMeters,
                LayerCount = _stage.Config.Layers,
                Jumps = _jumps,
                BlocksBroken = _broken,
                MaxHeight = _maxHeight,
                ElapsedSeconds = _step * _dt,
                Progress = progress,
                Altitude = MockHud.Altitude(progress, _stage.GoalMeters),
                CurrentLayer = MockHud.Layer(_y, _stage.Config),
            };
        }
    }

    /// <summary>HUD と成績画面の数値（モック仕様「HUDと成績の計算」）。height はボール中心の高さ。</summary>
    public static class MockHud
    {
        public static float Progress(float height, float goalY) => Math.Min(1f, Math.Max(0f, height) / goalY);

        public static int Altitude(float progress, int goalMeters) => (int)Math.Floor(progress * goalMeters);

        public static int Layer(float height, MockStageConfig stage)
        {
            var layer = (int)Math.Floor(height / stage.LayerSpacing) + 1;
            return Math.Max(1, Math.Min(stage.Layers, layer));
        }

        /// <summary>クリアタイムの表示「mm:ss.s」。</summary>
        public static string FormatTime(float seconds)
        {
            var minutes = (int)(seconds / 60f);
            var rest = seconds - minutes * 60;
            return $"{minutes:00}:{rest.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).PadLeft(4, '0')}";
        }
    }
}
