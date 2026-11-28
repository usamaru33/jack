#!/usr/bin/env bash
# 全テスト実行（Mac）。使い方: scripts/test.sh [--fast]
# 終了コード: 全部通れば 0、1つでも失敗（またはコンパイルエラー・実行エラー）なら 1
set -u

PROJECT_PATH="$(cd "$(dirname "$0")/.." && pwd)"
LOG_DIR="$PROJECT_PATH/Logs"
FAST=0
[ "${1:-}" = "--fast" ] && FAST=1

UNITY_PATH="${UNITY_PATH:-/Applications/Unity/Hub/Editor/6000.0.38f1/Unity.app/Contents/MacOS/Unity}"
if [ ! -x "$UNITY_PATH" ]; then
  echo "Unityが見つかりません: $UNITY_PATH（環境変数 UNITY_PATH を設定してください）"
  exit 1
fi

# 1. エディタが開いているとプロジェクトがロックされて実行できない
#    ただしコンパイルエラーで終わったバッチ実行はロックファイルを残すので、誰も開いていなければ消して続ける
LOCK_FILE="$PROJECT_PATH/Temp/UnityLockfile"
if [ -e "$LOCK_FILE" ]; then
  if lsof "$LOCK_FILE" >/dev/null 2>&1; then
    echo "Unityエディタがこのプロジェクトを開いています。エディタを閉じてから再実行してください。"
    exit 1
  fi
  rm -f "$LOCK_FILE"
fi

mkdir -p "$LOG_DIR"

# 2. Core の .NET テスト（DotNetTests がある場合）
if [ -d "$PROJECT_PATH/DotNetTests" ]; then
  echo "== .NET (Core) =="
  if ! dotnet test "$PROJECT_PATH/DotNetTests"; then
    echo "結果: .NET テストが失敗しました"
    exit 1
  fi
fi

attr() { # XMLのルート要素 test-run から属性を取り出す
  grep -o "<test-run [^>]*" "$1" | head -1 | grep -o " $2=\"[^\"]*\"" | sed 's/.*="\(.*\)"/\1/'
}

run_unity_tests() {
  local platform="$1"
  local lower
  lower="$(echo "$platform" | tr '[:upper:]' '[:lower:]')"
  local results="$LOG_DIR/$lower-results.xml"
  local log="$LOG_DIR/$lower.log"
  rm -f "$results" "$log"

  echo "== $platform =="
  local extra=()
  [ "$platform" = "EditMode" ] && extra=(-nographics)
  "$UNITY_PATH" -batchmode "${extra[@]}" -projectPath "$PROJECT_PATH" \
    -runTests -testPlatform "$platform" \
    -testResults "$results" -logFile "$log"
  local exit_code=$?

  # 5. コンパイルエラーなどで結果XMLが出なかった
  if [ ! -f "$results" ]; then
    echo "結果XMLが出ませんでした（終了コード $exit_code）。ログ: $log"
    [ -f "$log" ] && grep "error CS" "$log" | sort -u | sed 's/^/  /'
    return 1
  fi

  # 4. 合計・成功・失敗と、失敗したテストの名前とメッセージ
  local failed
  failed="$(attr "$results" failed)"
  echo "合計 $(attr "$results" total) / 成功 $(attr "$results" passed) / 失敗 $failed / スキップ $(attr "$results" skipped)"
  if [ "${failed:-0}" != "0" ]; then
    # test-case の fullname と、続く failure/message の CDATA を拾う
    awk '
      /<test-case / && /result="Failed"/ { match($0, /fullname="[^"]*"/); name = substr($0, RSTART + 10, RLENGTH - 11); want = 1 }
      want && /<message>/ { msg = $0; sub(/.*<!\[CDATA\[/, "", msg); sub(/\]\]>.*/, "", msg); print "  FAIL " name ": " msg; want = 0 }
    ' "$results"
  fi
  [ "$exit_code" -eq 0 ] && [ "${failed:-0}" = "0" ]
}

# 3. EditMode → PlayMode（--fast なら PlayMode を飛ばす）
ok=0
run_unity_tests EditMode || ok=1
if [ "$ok" -eq 0 ] && [ "$FAST" -eq 0 ]; then
  run_unity_tests PlayMode || ok=1
fi

# 6.
if [ "$ok" -eq 0 ]; then
  echo "結果: すべて成功"
  exit 0
fi
echo "結果: 失敗あり"
exit 1
