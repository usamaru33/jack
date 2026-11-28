# BLOCK CLIMBER 開発ルール
- 仕様は Assets/docs/game-spec.md（ゲーム）と Assets/docs/tech-spec.md（技術）を正とする
- ルールと判定は Assets/Scripts/Core に書く。Core から UnityEngine を参照しない
- 調整する数値はコードに直接書かず Assets/Config/game_config.json に置く
- 機能を足す・変えるときは、先に技術仕様書のテストIDを頭に付けたテストを書く（例: L05_HoleReducesRemainingTime）
- 作業の区切りでは必ずテストを実行し、全テストが通ってから完了を報告する
  - Windows: `powershell -ExecutionPolicy Bypass -File scripts/test.ps1`（`-Fast` で PlayMode を飛ばす）
  - Mac: `scripts/test.sh`（`--fast` で PlayMode を飛ばす）
- 失敗したテストを消したり期待値を書き換えたりして通さない。仕様と食い違うときは手を止めて報告する
- Unityエディタのロックで実行できないときは、エディタを閉じるように依頼する
- ProjectSettings/ と Packages/manifest.json を変えるときは、理由を書いて了承を得てから変える

## このプロジェクトの前提（tech-spec.md より優先）
Unity 6（6000.0.38f1）の 3D テンプレート（URP・Universal Renderer）の中で2Dゲームを作る。tech-spec.md の「2D（URP）テンプレート」「URP 2D Renderer 必須」は当てはまらない。

- レンダーパイプラインの変更、URP・2D関連パッケージの追加、Input System の設定変更、Project Settings の変更は、理由を書いて了承を得てから行う
- カメラは Orthographic、背景は Solid Color（Skybox・Directional Light・Volume は使わない）
- ゲームは XY 平面上に作り、すべての z は 0（カメラだけ z=-10）。前後関係は Sorting Layer / Order in Layer で決める
- スプライトは照明の影響を受けないマテリアルを明示的に使う：Sprite-Unlit-Default（`BlockClimber.Game.UnlitSprite`）
- Unity の物理（Rigidbody / Collider、2D・3Dとも）は使わない。当たり判定は Core で自前実装する
- 画像をインポートしたら Texture Type が Sprite (2D and UI) になっていることを確かめる（Default Behavior Mode は 2D に設定済み）
- メインシーンは Assets/Scenes/Main.unity。メニュー BlockClimber/Rebuild Main Scene（`BlockClimber.EditorTools.MainSceneBuilder.Build`）で作り直せる
