# MockBasic シーン（モックのロジック確認用）

2026-11-29

HTMLモック（docs/mock-html-spec.md）のブロック崩しのルールを、Unity で確かめるためのシーン。見た目は Unity 標準の Square / Circle スプライトと uGUI の標準部品だけにして、ロジックの確認に絞っている。演出（粒・揺れ・残像など）と効果音はない。

- シーン：`Assets/Scenes/MockBasic.unity`
- ルール：`Assets/Scripts/Core/Mock/`（Unity に依存しない純C#）
- 表示：`Assets/Scripts/Game/MockBasic/`
- 数値：`Assets/Config/mock_config.json`

## 遊び方

1. `Assets/Scenes/MockBasic.unity` を開く
2. Game ビューの解像度を縦長（例：1080×1920）にする。横幅10ユニット（モックの420px）が画面幅に収まる
3. Play を押し、スタート画面で NORMAL / HARD を選んで「スタート」

| 操作 | 動作 |
| --- | --- |
| クリック／タップ（ボタン以外） | ジャンプ（地上なら1段目、空中なら2段目） |
| Space / ↑ / W | ジャンプ。スタート画面では開始 |
| R | リトライ（ステージを作り直して開始） |

画面の左上に状態（高度・層・2段目が使えるか・ジャンプの段・接地か・座標・ジャンプ数・破壊数・経過時間）、左下にイベントの記録（例：`[736] #15（2層 Normal）下から −4 → 破壊`、先頭の数字は Core のステップ番号）が出る。

## しくみ

```text
入力（クリック・キー）──▶ BasicGame ──InputFrame──▶ MockSimulation（Core、1/240秒の固定ステップ）
                             ▲                              │
                             └──── スナップショット・イベント ─┘
                             │
                             ├─▶ ボール・ブロック（BasicBlock）・カメラの位置と色
                             └─▶ BasicHud（状態・イベントの記録・パネルの切り替え）
```

- ルールと判定はすべて Core が決め、BasicGame は結果をシーンの GameObject に写すだけ
- 1フレームの経過時間ぶん（最大0.05秒）Core を1/240秒ずつ進める。タップはそのフレームの最初のステップに渡す
- 座標はモックと同じ px で y は上向き（最下層の上面が y=0）。表示では 42px＝1ユニットに直す
- ステージは開始・リトライ・ステージ選択のたびにランダムに作り直す。GameController の `Fixed Seed` を 0 以外にすると毎回同じステージになる

## シーンの構成

```text
MockBasic
├─ Main Camera
├─ World
│  ├─ Stage
│  │  └─ Block0 … BlockN（Block.prefab のインスタンス）
│  ├─ Ball
│  ├─ AbyssLine
│  └─ GoalLine
├─ Canvas
│  ├─ StatusPanel
│  │  └─ Status
│  ├─ EventLogPanel
│  │  └─ EventLog
│  ├─ RetryButton
│  ├─ StartPanel
│  │  ├─ Title / Help
│  │  ├─ NormalButton / HardButton
│  │  └─ StartButton
│  ├─ ClearPanel（非表示）
│  │  ├─ Title / Result
│  │  └─ NextButton / RetryButton
│  └─ GameOverPanel（非表示）
│     ├─ Title / Result
│     └─ RetryButton
├─ EventSystem
└─ GameController
```

### オブジェクトとコンポーネント

| オブジェクト | コンポーネント | 設定・役割 |
| --- | --- | --- |
| Main Camera | Camera、Universal Additional Camera Data | Orthographic（Size 9）、背景は Solid Color、ポストプロセスと影はオフ。位置は BasicGame がボールに合わせて動かす |
| World | Transform | ゲームの物をまとめる親 |
| Stage | Transform | ブロックの親。シーンには seed 1 の NORMAL ステージをプレビューとして並べてあり、Play すると BasicGame が消して作り直す |
| Block0 … | BasicBlock（Block.prefab） | 下の「プレハブ」を参照 |
| Ball | Sprite Renderer | Circle、Sorting Order 10。色はジャンプの段で変わる（地上・落下＝白、1段目＝水色、2段目＝灰色） |
| AbyssLine | Sprite Renderer | 赤い細長い Square。y＝−140px（ここより下に落ちたらゲームオーバー） |
| GoalLine | Sprite Renderer | 黄色い細長い Square。ゴールの高さ（ステージを作るたびに BasicGame が動かす） |
| Canvas | Canvas、Canvas Scaler、Graphic Raycaster、BasicHud | Screen Space - Overlay。基準解像度 480×860（Match 0.5） |
| StatusPanel / EventLogPanel | Image | 半透明の黒。クリックは通す（Raycast Target オフ） |
| Status / EventLog | Text | BasicHud が毎フレーム書き換える |
| RetryButton（右上） | Image、Button | OnClick → `BasicGame.Retry` |
| StartPanel | Image | 画面全体の半透明パネル。下のゲーム画面へのクリックを止める |
| NormalButton / HardButton | Image、Button | OnClick → `BasicGame.SelectNormal` / `SelectHard`。選択中は水色 |
| StartButton | Image、Button | OnClick → `BasicGame.StartGame` |
| ClearPanel | Image | NextButton → `BasicGame.NextStage`、RetryButton → `BasicGame.Retry`。Result にタイムとジャンプ数 |
| GameOverPanel | Image | RetryButton → `BasicGame.Retry`。Result に到達高度と破壊数 |
| EventSystem | Event System、Input System UI Input Module | Input System でボタンを押せるようにする |
| GameController | BasicGame | 下の「GameController の設定」を参照 |

ボタンの処理は Inspector の Button › On Click に登録してある（コードで AddListener していない）。

### GameController の設定（BasicGame）

| 項目 | 内容 |
| --- | --- |
| Config Json | `Assets/Config/mock_config.json` |
| Fixed Seed | 0＝毎回ランダム。0 以外＝そのステージに固定（不具合の再現に使う） |
| Stage Index | 0＝NORMAL、1＝HARD |
| Game Camera | Main Camera |
| Stage Root | World/Stage |
| Block Prefab | `Assets/Prefabs/MockBasic/Block.prefab` |
| Ball / Ball Renderer | World/Ball |
| Abyss Line / Goal Line | World/AbyssLine、World/GoalLine |
| Hud | Canvas（BasicHud） |
| Ground / First Jump / Second Jump Color | ボールの色 |

### プレハブ：Block（Assets/Prefabs/MockBasic/Block.prefab）

```text
Block（BasicBlock）
├─ Body（Sprite Renderer：Square、Sorting Order 0）
└─ HP（Text Mesh ＋ Mesh Renderer：残りHPの数字、Sorting Order 1）
```

- 原点はブロックの左上（モックの x と上面）。`BasicBlock.Setup` が位置と Body の大きさを決める
- 色：通常＝青、硬質＝オレンジ、最下層＝灰色、残りHP1＝赤（Inspector で変えられる）
- HP が0になったら GameObject を非表示にする

### アセット

| パス | 内容 |
| --- | --- |
| `Assets/Art/MockBasic/Square.png`、`Circle.png` | 2D Sprite パッケージの標準図形（GameObject › 2D Object › Sprites で使われるもの）の写し。Pixels Per Unit＝画像の幅（1ユニット四方） |
| マテリアル | スプライトはすべて URP の `Sprite-Unlit-Default`（照明を使わない） |
| フォント | Unity 標準の `LegacyRuntime.ttf` |

## スクリプト

### Core（`Assets/Scripts/Core/Mock/`、Unity 非依存）

| ファイル | クラス | 役割 |
| --- | --- | --- |
| MockConfig.cs | MockConfig ほか | `mock_config.json` の読み込み。重力・ジャンプ速度・ダメージ・HP・ステージの層数など |
| MockStage.cs | MockStageGenerator、MockStageData、MockBlockData、MockRandom | ステージのランダム生成（各層に通常ブロックを1つ以上、穴は1層に1つまで）。乱数は seed で再現できる |
| MockSimulation.cs | MockSimulation、MockHud | ルール本体。ジャンプ（1段目・2段目・コヨーテタイム・先行入力）、接地、壁反射、上・下・横の当たり判定とダメージ、奈落、ゴール。MockHud は高度・層・クリアタイムの計算 |
| MockEvent.cs | MockEvent、MockSnapshot ほか | 1ステップで起きたこと（ジャンプ・反射・ダメージ・破壊・ダメージ0・クリア・ゲームオーバー）と、現在の状態 |
| MockAssemblyInfo.cs | ― | テストから `MockSimulation.PlaceBallForTest` を呼べるようにする |

ダメージ：1段目の上昇中に下から当たる＝4、上から着地＝1、横から当たる＝1、それ以外の下から＝0。HP：通常4、硬質6、最下層5。

### 表示（`Assets/Scripts/Game/MockBasic/`）

| ファイル | 付ける場所 | 役割 |
| --- | --- | --- |
| BasicGame.cs | GameController | Core を進め、ボール・ブロック・カメラ・HUD に写す。入力の受け付け、画面（Start / Playing / Clear / GameOver）の切り替え、イベントの記録の文章化。ボタン用の公開メソッド：`StartGame`、`Retry`、`NextStage`、`SelectNormal`、`SelectHard`、`Jump` |
| BasicHud.cs | Canvas | シーンの Text とパネルへの参照を持ち、表示の更新とパネルの出し分けをする |
| BasicBlock.cs | Block.prefab | ブロック1つの位置・大きさ・色・残りHPの数字 |

### エディタ（`Assets/Scripts/Editor/MockBasicSceneBuilder.cs`）

メニュー **BlockClimber › Rebuild Mock Basic Scene** で、スプライトの取り込み、Block.prefab、MockBasic.unity をまとめて作り直す。シーンを手で直した場合は、作り直すと上書きされるので注意。

バッチモード：`Unity.exe -batchmode -quit -projectPath <プロジェクト> -executeMethod BlockClimber.EditorTools.MockBasicSceneBuilder.Build`

## テスト

`powershell -ExecutionPolicy Bypass -File scripts/test.ps1`（Mac は `scripts/test.sh`）

| テスト | 内容 |
| --- | --- |
| MB01〜MB13（EditMode・MockBlockTests） | 1段目で通常ブロックが一撃、硬質は2回、最下層は5回の着地で壊れる、2段目は「ダメージ0」、横から1ダメージ、壁で反射、コヨーテタイム、先行入力、2段目は1回だけ、奈落でゲームオーバー、ゴールでクリア、同じ seed と入力なら同じ結果、HUD の計算 |
| MS01〜MS04（EditMode・MockStageTests） | ブロックの大きさと位置、生成ルール（各層に通常ブロック・穴は1つまで・層1は穴なし）、穴と硬質が実際に出る、同じ seed なら同じステージ |
| MKB01〜MKB03（PlayMode・MockBasicSceneTests） | シーンが立ち上がりスタート画面が出る、スタートボタン→ジャンプ→ブロックの表示が Core と一致、ステージ選択とリトライで作り直す |

## モック仕様書との違い

| 項目 | このシーン |
| --- | --- |
| 見た目・UI | 標準の図形と uGUI だけ。演出・効果音・HUD のデザインは再現しない |
| 時間の進め方 | 固定ステップ（1/240秒）。モックは可変ステップ |
| 座標 | y は上向き（モックの Canvas は下向き） |
| 乱数 | seed 指定の自前の乱数（モックは Math.random） |
| 経過時間 | ステップ数から出す（裏で止まっていた時間は数えない） |
