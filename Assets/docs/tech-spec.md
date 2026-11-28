# BLOCK CLIMBER（仮）技術仕様書 — Unity版

2026-11-28 · 前野 佑太朗

ゲーム仕様は「BLOCK CLIMBER（仮）仕様書 — ジャックと豆の木」（docs/game-spec.md）を正とし、この文書はそれをUnityで実装・自動テストするための構成を定める。

## 前提

判定とルールはすべてUnityに依存しない純C#の「Core」に置き、テストは主にCoreを直接動かして行う。これでClaude Codeが実機も画面も使わずに、変更のたびに自動テストを回せる。

| 項目 | 内容 |
| --- | --- |
| 対象 | iPhone（iPhone Xを基準機にする。縦画面固定、60fps） |
| エンジン | Unity 6のLTS版。テンプレートは「2D（URP）」 |
| 言語 | C#（Unityが対応するC# 9までの文法） |
| 開発環境 | Unityエディタ＋Claude Code。iOSビルドにXcode（Macが必要） |
| ゲーム仕様 | 企画の仕様書を正とする。食い違いは仕様書を先に直す |

開発方針

- ゲームの進行は固定ステップ（1/240秒）で計算し、同じ入力なら必ず同じ結果になるようにする（リプレイでテストできる）
- 調整する数値はすべて設定データに出し、コードに直接書かない
- ステージ配置はJSONのデータで持ち、テストで「登れる配置か」を自動で検証する
- 機能を足すときは、先にその機能のテストを書く

## アーキテクチャ

ゲームの進行はCoreが全部決め、表示層はCoreの状態とイベントを受けて見せるだけにする。

```text
[入力アダプタ]  タップ → InputFrame ─┐
                                      ├─▶ [Core（純C#・Unity非依存）] ──イベント──▶ [表示層（Game）]
[レベル・設定]  Levels / Config（JSON）┘     ・Simulation（固定1/240秒）          ・描画・アニメ
                                             ・ジャック（ジャンプ・隙間）          ・カメラ
                                             ・葉・茂み（崩壊・穴あけ）            ・音・振動
                                             ・巨人・フェーズ（HP・手・勝敗）      ・UI・HUD
                                             出力：GameSnapshot と GameEvent
                                                    ▲                                  ▲
                                                    │ 直接呼ぶ                          │
                                   [EditModeテスト／.NETテスト]              [PlayModeテスト]
                                   単体・リプレイ・レベル検証                 結合テスト
```

入力は「このステップでタップされたか」だけにCoreへ渡す。テストは入力アダプタと同じ入口からCoreを動かすので、画面を使わずに遊びの振る舞いを確かめられる。

## ライブラリ・パッケージ構成

Unity公式パッケージだけで構成する。Asset Storeのアセットは、コマンドで導入できず自動化の妨げになるため使わない。バージョンは導入時の推奨版で固定し、Packages/manifest.json と packages-lock.json をリポジトリに含める。

| パッケージ | 用途 | 区分 |
| --- | --- | --- |
| com.unity.render-pipelines.universal | 2D描画（URP 2D Renderer） | 必須 |
| com.unity.inputsystem | タップ入力。テストでは入力を模擬できる | 必須 |
| com.unity.ugui | UIとTextMeshPro（Unity 6ではこのパッケージに含まれる） | 必須 |
| com.unity.test-framework | EditMode / PlayMode の自動テスト（NUnit） | 必須 |
| com.unity.nuget.newtonsoft-json | ステージ配置JSONの読み込み（Coreから使う） | 必須 |
| com.unity.2d.sprite | スプライトの切り出し | 必須 |
| com.unity.2d.animation | ジャックとオジギソウ風の葉のボーンアニメ | 検証次第 |
| com.unity.testtools.codecoverage | テストのカバレッジ計測 | 任意 |

フォントは日本語対応で再配布しやすいNoto Sans JP（SIL Open Font License）をTextMeshProのフォントアセットにして使う。

採用しないもの

| 候補 | 採用しない理由 |
| --- | --- |
| Unityの物理（Rigidbody2D） | 着地・穴あけ・隙間モードなど独自の振る舞いが多く、決定性も必要なため、当たり判定はCoreで自前実装する |
| Cinemachine | カメラの引きはルールが独特で、純粋な計算としてテストしたいため自前で書く |
| DOTweenなどAsset Store製 | コマンドラインで導入できず、自動化しにくい |

## プロジェクト構成

アセンブリ定義（asmdef）で層を分け、CoreからUnityを参照できないようにコンパイラで強制する。

```text
BlockClimber/
├─ Assets/
│  ├─ Scripts/
│  │  ├─ Core/            … ルールと判定（純C#、UnityEngine参照なし）
│  │  ├─ Game/            … 表示・カメラ・音・UI・入力（MonoBehaviour）
│  │  └─ Editor/          … ビルド用スクリプト、レベル確認ツール
│  ├─ Levels/              … phase1.json / phase2.json / boss.json
│  ├─ Config/              … game_config.json（調整する数値）
│  ├─ Art/ Audio/ Fonts/
│  └─ Tests/
│     ├─ EditMode/        … Coreの単体テスト、リプレイ、レベル検証
│     └─ PlayMode/        … シーン起動、入力、表示の結合テスト
├─ DotNetTests/            … CoreをUnityなしで回す .NET テスト（技術検証で採否を決める）
├─ scripts/
│  ├─ test.sh               … 全テスト実行（Mac）
│  └─ test.ps1              … 全テスト実行（Windows）
├─ CLAUDE.md               … Claude Codeへの作業ルール
└─ Packages/manifest.json
```

| アセンブリ | 参照してよいもの | 設定 |
| --- | --- | --- |
| BlockClimber.Core | Newtonsoft.Json のみ | No Engine References をオン |
| BlockClimber.Game | Core、URP、Input System、uGUI | ― |
| BlockClimber.Editor | Core、Game | Editor専用 |
| BlockClimber.Tests.EditMode | Core、NUnit | Editor専用テスト |
| BlockClimber.Tests.PlayMode | Core、Game、Input System、NUnit | テスト専用 |

## ゲームロジック仕様

Coreの入口は `Simulation` クラス一つにし、表示層もテストも同じAPIを使う。数値はすべて仮値で、Config/game_config.json で変えられるようにする。

```csharp
public sealed class Simulation
{
    public Simulation(GameConfig config, LevelSet levels, int phaseIndex);
    public void Step(InputFrame input);           // 1/240秒ぶん進める
    public GameSnapshot Snapshot { get; }          // ジャック・葉・茂み・巨人の現在の状態
    public IReadOnlyList<GameEvent> DrainEvents(); // このステップで起きたこと
    public ulong StateHash();                      // 決定性テスト用
}
public readonly struct InputFrame { public readonly bool Tapped; }
```

### パラメータ（仮値）

ワールド単位は画面幅＝10ユニット（モックの420px）。

| 項目 | モックでの値 | Unityでの値 |
| --- | --- | --- |
| 固定ステップ | ― | 1/240 秒 |
| 走る速度 | 210 px/s | 5.0 u/s |
| 重力 | 1520 px/s² | 36.2 u/s² |
| 1段目の初速 | 810 px/s | 19.3 u/s |
| 2段目の初速 | 640 px/s | 15.2 u/s |
| 最大落下速度 | 980 px/s | 23.3 u/s |
| 当たり判定の半径 | 10 px | 0.24 u |
| 足場を離れた後の猶予 | ― | 0.12 秒 |
| 先行入力 | ― | 0.14 秒 |
| 下から当たった後の跳ね返り | ― | 上向き速度 × 0.38 |
| 葉の秒数 | ― | 若葉3.0／黄色い葉1.8／しなびた葉1.0／虫食い葉1.2 秒 |
| 崩壊の予兆 | ― | 崩れる0.4秒前 |
| 葉の復活 | ― | 5 秒 |
| 穴があいたときの秒数減少 | ― | 残りの40% |
| 茂み | ― | 3段、区画は1回で壊れる、復活なし、上面は3秒安全 |
| 隙間モード | 高さ40 px以下 | 0.95 u以下、最大1.5秒 |
| 巨人 | ― | HP30、5秒ごとに隙間を2秒閉じる、4秒ごとに手で払う（予告1秒） |

### 状態

| 対象 | 状態の流れ |
| --- | --- |
| ジャック | 走行 → 1段目ジャンプ →（2段目ジャンプ）→ 落下 → 走行。隙間に入ると隙間モード |
| 葉 | 待機 → 着地でカウント開始 → 予兆 → 崩壊 → 復活中 → 待機（復活で穴も元に戻る） |
| 茂みの区画 | 残っている → 壊れた（戻らない） |
| ゲーム全体 | タイトル → フェーズ1 → フェーズ2 → ボス → クリア。最下層より下に落ちたらゲームオーバー |

### イベント

表示層はイベントを受けて演出・音・カメラを動かす。テストはイベントの順番と中身を確かめる。

Jumped(段数)、Landed(葉ID)、HoleOpened(葉ID, 区画)、LeafTrembled(葉ID)、LeafCollapsed(葉ID)、LeafRegrown(葉ID)、ThicketCellBroken(列, 段)、GapEntered、GapCombo(数)、GiantDamaged(量)、HandSwept、FellLayers(層数)、PhaseChanged(番号)、GameOver、Cleared

### レベルデータの形式

```json
{
  "phase": 1,
  "name": "若葉の段",
  "height": 40.0,
  "leaves": [
    { "id": "p1-01", "x": 2.0, "y": 3.3, "segments": 6, "type": "young" },
    { "id": "p1-02", "x": 6.5, "y": 6.6, "segments": 4, "type": "yellow" }
  ],
  "thickets": [
    { "y": 30.0, "rows": 1, "floorLeafIds": ["p1-09", "p1-10"] }
  ],
  "stalks": [ { "x": 5.0, "yFrom": 0.0, "yTo": 40.0 } ]
}
```

## 技術検証

本実装の前に、下の項目を小さな検証用プロジェクトで確かめる。上の3つは自動テストの仕組みそのものに関わるため最優先。

| 項目 | 確かめること | 合格基準 |
| --- | --- | --- |
| Unityのコマンドラインでテストが回るか | バッチモードでのEditMode / PlayMode実行、ライセンス認証、エディタ起動中のプロジェクトロックの扱い | scripts/test.sh が成功と失敗を終了コードで返し、結果XMLが出る。所要時間を記録する |
| Coreを.NETだけでテストできるか | DotNetTests/ から `dotnet test` でCoreのソースをそのままコンパイルして回せるか | Unityを起動せずに数秒で全Coreテストが通る。実現できればClaude Codeの普段の確認はこちらを使う |
| 決定性 | 同じ入力列で同じ結果になるか（浮動小数点の誤差、実行環境の差） | 同じリプレイをエディタ、.NETテスト、iPhone実機で流し、StateHashが一致する。不一致なら「同じ環境内で一致」までに基準を下げる |
| タップの反応速度 | Input Systemでタップからジャンプまでの遅延 | iPhone X実機で1フレーム以内にジャンプが始まる |
| 描画負荷 | カメラを大きく引いて葉・茂み・パーティクルが最大数映ったときのフレームレート | iPhone X実機で60fpsを維持（フレーム時間が16.7ミリ秒以内） |
| カメラの引きと絵の解像度 | 最大に引いたときのジャックの大きさ、寄ったときのスプライトの粗さ | 実機でジャックの動きが読める引きの上限を数値で決める |
| 葉の見た目と当たり判定 | 丸い葉の絵と矩形の判定のずれ | 判定表示を重ねて遊び、「乗れたはずなのに落ちた」を感じない内側への寄せ幅を決める |
| オジギソウ風の復活アニメ | ボーンアニメ（2D Animation）か、スプライトの切り替えか | 表現と負荷を比べてどちらかに決める |
| セーフエリアと画面下端 | ノッチとホームバーを避けたUI配置、画面下端のタップがシステムに取られないか | 実機で下端を連打してもゲームが中断されない |
| 音の遅延 | iOSでの効果音の遅れ（DSPバッファ設定） | 穴あけと音のズレが体感で気にならない |
| 振動（任意） | iPhoneの振動を穴あけや着地に合わせられるか。細かい振動にはネイティブプラグインが必要 | 入れるかどうかを決める |

## テスト戦略

テストは4種類。大半はCoreに対する速いテストで、画面を使うテストは最小限にする。テスト名は下のIDを頭に付け、仕様と対応づける。

| 種類 | 対象 | 実行場所 | 目安の時間 |
| --- | --- | --- | --- |
| 単体テスト | Coreのルール一つひとつ | EditMode（＋.NETテスト） | 数秒 |
| リプレイテスト | 記録した入力列での通しプレイ | EditMode（＋.NETテスト） | 数秒 |
| レベル検証 | Levels/*.json が遊べる配置か | EditMode（＋.NETテスト） | 数秒 |
| 結合テスト | シーン起動・入力・表示のつながり | PlayMode | 数十秒〜 |

### 単体テスト（Core）

| ID | 確かめること |
| --- | --- |
| J-01 | 地上でタップすると1段目ジャンプになり、最高点が理論値（初速²÷2÷重力）の±1%以内 |
| J-02 | 足場を離れて0.12秒以内のタップは1段目、それ以降は2段目になる |
| J-03 | 着地0.14秒前までのタップは、着地と同時に1段目として発動する |
| J-04 | 2段目は空中で1回だけ |
| J-05 | 制限1がオンのとき、落下中は2段目が出ない |
| J-06 | 制限2がオンのとき、ブロックに当たった後は2段目が出ない |
| J-07 | 葉の端・茎・壁で振り返り、葉の端から落ちない |
| L-01 | 葉の種類ごとに、着地から指定秒数で崩壊する（±1ステップ） |
| L-02 | 崩れる0.4秒前に予兆イベントが出る |
| L-03 | 同じ葉は何度乗っても同じ秒数 |
| L-04 | 崩壊の5秒後に復活し、穴も元に戻る |
| L-05 | 下から1段目で当たるとその区画に穴があき、残り秒数が40%減る |
| L-06 | 下から2段目で当たっても穴はあかず、跳ね返る |
| L-07 | 穴の上を通ると落ち、下からは通り抜けられる |
| T-01 | 茂みの同じ列を3回突くと貫通する |
| T-02 | 茂みの区画は復活しない（崩れた葉が復活しても穴は残る） |
| T-03 | 茂みの上面は抜けてから3秒崩れない |
| G-01 | 1段目の勢いで高さ0.95u以下の空間に入ると隙間モードになり、最大1.5秒で終わる |
| G-02 | 隙間モード中は当たった区画を壊し、コンボ数がイベントで出る |
| B-01 | 巨人の鎧を下から1段目で突くと1ダメージ、HP0でクリア |
| B-02 | 隙間が閉じている間は隙間モードに入れない |
| B-03 | 巨人の手は予告の1秒後に払い、当たると下に弾き飛ばされる |
| F-01 | 最下層より下に落ちるとGameOverが出る |
| F-02 | 一定以上落ちると失った層数がFellLayersで出る |
| C-01 | カメラの引きは状態（走行・上昇・下降・高度）ごとのルールどおりで、上限を超えない |

### リプレイテスト

| ID | 確かめること |
| --- | --- |
| R-01 | 同じ入力列を2回流すと、毎ステップのStateHashが一致する |
| R-02 | 保存した「模範プレイ」の入力列で、各フェーズをクリアできる（レベルや数値を変えてクリアできなくなったら気づける） |

### レベル検証

| ID | 確かめること |
| --- | --- |
| V-01 | JSONが読め、葉のIDが重複せず、葉どうしが重なっていない |
| V-02 | どの葉からも、次の高さの葉が1段目＋2段目で届く高さの範囲にある（登れない配置を弾く） |
| V-03 | 茂みの真下に足場の葉があり、そこから茂みに1段目が届く |
| V-04 | フェーズ1に薄い茂みが1つ、フェーズ2に厚い茂みが1つ以上ある |

### 結合テスト（PlayMode）

| ID | 確かめること |
| --- | --- |
| P-01 | メインシーンが起動し、300フレーム動かしてエラーログが出ない |
| P-02 | Input Systemで模擬したタップでジャックがジャンプする。ボタン上のタップではジャンプしない |
| P-03 | Coreのイベントで演出・音・UIが動く（穴あけで破片が出る、フェーズ名が表示されるなど） |
| P-04 | iPhone Xの画面サイズとセーフエリアを与えたとき、HUDがセーフエリアの内側に収まる |

## Claude Codeでの自動テスト

Claude Codeは scripts/test.sh を1本実行すれば、全テストの結果を終了コードと要約で受け取れるようにする。作業ルールは CLAUDE.md に書き、「テストが通るまで完了と言わない」を強制する。

### 事前準備

- この技術仕様書とゲーム仕様書をMarkdownで書き出し、リポジトリの docs/tech-spec.md と docs/game-spec.md に置く（Claude Codeが読めるように）
- 環境変数 UNITY_PATH にUnityエディタの実行ファイルのパスを入れる（Macなら /Applications/Unity/Hub/Editor/<バージョン>/Unity.app/Contents/MacOS/Unity）
- Unityのライセンスを一度Unity Hubで有効化しておく
- テストを回す間は、同じプロジェクトを開いたUnityエディタを閉じる（開いているとロックで実行できない）

### 実行コマンド

```bash
# 1. Core だけを .NET で素早く（技術検証で採用した場合）
dotnet test DotNetTests

# 2. EditMode（Coreの単体・リプレイ・レベル検証）
"$UNITY_PATH" -batchmode -nographics -projectPath "$PWD" \
  -runTests -testPlatform EditMode \
  -testResults "$PWD/Logs/editmode-results.xml" -logFile "$PWD/Logs/editmode.log"

# 3. PlayMode（結合テスト）
"$UNITY_PATH" -batchmode -projectPath "$PWD" \
  -runTests -testPlatform PlayMode \
  -testResults "$PWD/Logs/playmode-results.xml" -logFile "$PWD/Logs/playmode.log"
```

-runTests は実行後に自動で終了するので -quit は付けない。終了コードが0以外なら失敗として扱う。

### scripts/test.sh の仕様

1. Unityのロックファイル（Temp/UnityLockfile）があれば「エディタを閉じてください」と出して終了する
2. DotNetTests があれば `dotnet test` を先に実行し、失敗ならそこで止める
3. EditMode、PlayMode の順に実行する（`--fast` を付けたら PlayMode を飛ばす）
4. 結果XMLから「合計・成功・失敗」と、失敗したテスト名とメッセージを標準出力に短く出す
5. コンパイルエラーで結果XMLが出なかった場合は、ログから error CS を含む行を抽出して出す
6. 1つでも失敗があれば終了コード1、全部通れば0

### CLAUDE.md

```markdown
# BLOCK CLIMBER 開発ルール
- 仕様は docs/game-spec.md（ゲーム）と docs/tech-spec.md（技術）を正とする
- ルールと判定は Assets/Scripts/Core に書く。Core から UnityEngine を参照しない
- 調整する数値はコードに直接書かず Assets/Config/game_config.json に置く
- 機能を足す・変えるときは、先に技術仕様書のテストIDを頭に付けたテストを書く（例: L05_HoleReducesRemainingTime）
- 作業の区切りでは必ず scripts/test.sh を実行し、全テストが通ってから完了を報告する
- 失敗したテストを消したり期待値を書き換えたりして通さない。仕様と食い違うときは手を止めて報告する
- Unityエディタのロックで実行できないときは、エディタを閉じるように依頼する
- ProjectSettings/ と Packages/manifest.json を変えるときは、理由を書いてから変える
```

Claude Codeのフック機能で、作業を終えるたびに `scripts/test.sh --fast` を自動実行する設定もできる。設定の書き方と動きは、導入時にClaude Codeの公式ドキュメントで確かめる。

### 作業の順番と完了条件

| 段階 | 内容 | 完了条件 |
| --- | --- | --- |
| M0 | プロジェクト作成、asmdef、scripts/test.sh、空のテスト1本 | test.sh が成功と失敗を正しく返す |
| M1 | ジャンプと葉（J・L系）、レベル読み込みと検証（V系） | J・L・V系が全部通る |
| M2 | 茂み、隙間モード、落下とゲームオーバー（T・G・F系）、リプレイ（R-01） | ここまでの全テストが通る |
| M3 | ボス（B系）、カメラ計算（C-01）、模範プレイ（R-02） | ここまでの全テストが通る |
| M4 | 表示層（ジャック、葉、演出、UI、音）とPlayModeテスト（P系） | 全テストが通り、エディタで通して遊べる |
| M5 | iOSビルドと実機での技術検証 | 技術検証の合格基準を満たす |

## 未決事項

- [ ] 使うUnity 6のLTSの具体的なバージョン
- [ ] 開発をMacだけで行うか（Windowsも使うなら test.ps1 も作る）
- [ ] Coreの .NET テストを採用するか（技術検証の結果で決める）
- [ ] 決定性を「環境をまたいで一致」まで求めるか（技術検証の結果で決める）
- [ ] カメラの引きの上限の数値
- [ ] オジギソウ風のアニメをボーンで作るか、スプライトの切り替えで作るか
- [ ] 振動を入れるか
- [ ] ゲーム仕様書の未決事項（再開地点、フェーズの境目など）は、決まるまでこの文書の仮値で実装し、設定データで切り替えられるようにしておく
