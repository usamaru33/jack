# 全テスト実行（Windows）。使い方: powershell -ExecutionPolicy Bypass -File scripts/test.ps1 [-Fast]
# 終了コード: 全部通れば 0、1つでも失敗（またはコンパイルエラー・実行エラー）なら 1
param([switch]$Fast)

$ErrorActionPreference = 'Stop'
$ProjectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$LogDir = Join-Path $ProjectPath 'Logs'

$UnityPath = $env:UNITY_PATH
if (-not $UnityPath) {
    $UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.0.38f1\Editor\Unity.exe'
}
if (-not (Test-Path $UnityPath)) {
    Write-Host "Unityが見つかりません: $UnityPath（環境変数 UNITY_PATH を設定してください）"
    exit 1
}

# 1. エディタが開いているとプロジェクトがロックされて実行できない
#    ただしコンパイルエラーで終わったバッチ実行はロックファイルを残すので、誰も掴んでいなければ消して続ける
$LockFile = Join-Path $ProjectPath 'Temp\UnityLockfile'
if (Test-Path $LockFile) {
    try {
        Remove-Item $LockFile -ErrorAction Stop
    } catch {
        Write-Host 'Unityエディタがこのプロジェクトを開いています。エディタを閉じてから再実行してください。'
        exit 1
    }
}

New-Item -ItemType Directory -Force $LogDir | Out-Null

# 2. Core の .NET テスト（DotNetTests がある場合）
$DotNetTests = Join-Path $ProjectPath 'DotNetTests'
if (Test-Path $DotNetTests) {
    Write-Host '== .NET (Core) =='
    & dotnet test $DotNetTests
    if ($LASTEXITCODE -ne 0) {
        Write-Host '結果: .NET テストが失敗しました'
        exit 1
    }
}

function Invoke-UnityTests([string]$Platform) {
    $results = Join-Path $LogDir ("{0}-results.xml" -f $Platform.ToLower())
    $log = Join-Path $LogDir ("{0}.log" -f $Platform.ToLower())
    Remove-Item $results, $log -ErrorAction SilentlyContinue

    Write-Host "== $Platform =="
    $unityArgs = @('-batchmode', '-projectPath', "`"$ProjectPath`"", '-runTests', '-testPlatform', $Platform,
        '-testResults', "`"$results`"", '-logFile', "`"$log`"")
    if ($Platform -eq 'EditMode') { $unityArgs = @('-nographics') + $unityArgs }
    # Start-Process -Wait は子プロセス（Unityが残すC#コンパイルサーバー）の終了まで待ってしまうので、Unity本体だけを待つ
    $proc = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -PassThru -NoNewWindow
    $null = $proc.Handle # 終了コードを後で読むためにハンドルを保持する
    $proc.WaitForExit()
    $exitCode = $proc.ExitCode

    # 5. コンパイルエラーなどで結果XMLが出なかった
    if (-not (Test-Path $results)) {
        Write-Host "結果XMLが出ませんでした（終了コード $exitCode）。ログ: $log"
        if (Test-Path $log) {
            $errors = Select-String -Path $log -Pattern 'error CS' | Select-Object -ExpandProperty Line -Unique
            if ($errors) { $errors | ForEach-Object { Write-Host "  $_" } }
        }
        return $false
    }

    # 4. 合計・成功・失敗と、失敗したテストの名前とメッセージ
    [xml]$xml = Get-Content -Path $results -Encoding UTF8
    $run = $xml.'test-run'
    Write-Host ("合計 {0} / 成功 {1} / 失敗 {2} / スキップ {3}" -f $run.total, $run.passed, $run.failed, $run.skipped)
    foreach ($case in $xml.SelectNodes("//test-case[@result='Failed']")) {
        $message = $case.SelectSingleNode('failure/message')
        $text = if ($message) { $message.InnerText.Trim() } else { '' }
        Write-Host "  FAIL $($case.fullname): $text"
    }
    return ($exitCode -eq 0 -and [int]$run.failed -eq 0)
}

# 3. EditMode → PlayMode（-Fast なら PlayMode を飛ばす）
$ok = Invoke-UnityTests 'EditMode'
if ($ok -and -not $Fast) {
    $ok = Invoke-UnityTests 'PlayMode'
}

# 6.
if ($ok) {
    Write-Host '結果: すべて成功'
    exit 0
}
Write-Host '結果: 失敗あり'
exit 1
