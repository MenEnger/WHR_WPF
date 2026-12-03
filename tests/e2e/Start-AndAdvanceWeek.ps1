param(
    [Parameter(Mandatory = $true)]
    [string]$AppPath,
    [ValidateSet('Week', 'FileDialogs', 'Deadline', 'RouteDetails', 'Tutorial', 'All')]
    [string]$Journey = 'Week'
)

$ErrorActionPreference = 'Stop'
if (-not [Environment]::UserInteractive -or (Get-Process -Id $PID).SessionId -eq 0) {
    throw 'ロックを解除した Windows の対話セッションから実行してください。'
}

if ($Journey -eq 'All') {
    $failures = @()
    foreach ($testCase in @('Week', 'FileDialogs', 'Deadline', 'RouteDetails', 'Tutorial')) {
        Write-Output "実行  $testCase"
        try {
            & $PSCommandPath -AppPath $AppPath -Journey $testCase
        } catch {
            $failures += $testCase
            Write-Warning $_
        }
    }
    if ($failures.Count -gt 0) { throw "失敗した導線  $($failures -join '、')" }
    return
}

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing

function Find-Element($Parent, $Property, [object]$Value) {
    $condition = [System.Windows.Automation.PropertyCondition]::new($Property, $Value)
    $Parent.FindFirst('Descendants', $condition)
}

function Find-Window($Property, [object]$Value) {
    $condition = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $app.Id),
        [System.Windows.Automation.PropertyCondition]::new($Property, $Value))
    $desktop.FindFirst('Children', $condition)
}

function Find-ProcessWindow([string]$Title) {
    $window = Find-Window $ui::NameProperty $Title
    if ($window) { return $window }
    $condition = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($ui::NameProperty, $Title),
        [System.Windows.Automation.PropertyCondition]::new($ui::ProcessIdProperty, $app.Id),
        [System.Windows.Automation.PropertyCondition]::new($ui::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window))
    $processCondition = [System.Windows.Automation.PropertyCondition]::new($ui::ProcessIdProperty, $app.Id)
    foreach ($root in $desktop.FindAll('Children', $processCondition)) {
        $window = $root.FindFirst('Descendants', $condition)
        if ($window) { return $window }
    }
}

function Find-NativeDialog([string]$Title) {
    $dialog = Find-Window $ui::NameProperty $Title
    if (-not $dialog) {
        $main = Find-Window $ui::NameProperty '世界鉄道網'
        if ($main) { $dialog = Find-Element $main $ui::NameProperty $Title }
    }
    if ($dialog -and $dialog.Current.ProcessId -eq $app.Id -and
        $dialog.Current.ClassName -eq '#32770') { $dialog }
}

function Wait-For([string]$Step, [scriptblock]$Find) {
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    do {
        if ($app.HasExited) {
            throw "${Step}の途中でゲームが終了しました。終了コード $($app.ExitCode)"
        }
        try {
            $result = & $Find
            if ($result) { return $result }
        } catch [System.Windows.Automation.ElementNotAvailableException] {
            # 画面遷移で破棄された要素は次の検索で取り直す。
        }
        Start-Sleep -Milliseconds 100
    } while ($elapsed.Elapsed.TotalSeconds -lt 15)

    throw "${Step}を15秒以内に確認できませんでした。"
}

function Find-GameControl([string]$Id) {
    $window = Find-Window $ui::NameProperty '世界鉄道網'
    if ($window) { Find-Element $window $ui::AutomationIdProperty $Id }
}

function Invoke-Button([string]$Id, [string]$Title = '世界鉄道網') {
    $button = Wait-For "ボタン $Id" {
        $window = Find-ProcessWindow $Title
        if ($window) {
            $element = Find-Element $window $ui::AutomationIdProperty $Id
            if ($element -and $element.Current.IsEnabled) { $element }
        }
    }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Start-TestMode {
    Invoke-Button Medium
    Invoke-Button mode0
    $intro = Wait-For '検証モードの開始案内' {
        $dialog = Find-Window $ui::ClassNameProperty '#32770'
        if ($dialog -and (Find-Element $dialog $ui::NameProperty '検証モードを開始します。')) {
            $dialog
        }
    }
    $intro.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Wait-For '開始案内が閉じること' { -not (Find-Window $ui::ClassNameProperty '#32770') } | Out-Null
}

function Confirm-GameDisplay([string]$Date, [string]$Money) {
    Wait-For "ゲーム画面の $Date と $Money" {
        $window = Find-Window $ui::NameProperty '世界鉄道網'
        if (-not $window) { return }
        $dateText = Find-Element $window $ui::AutomationIdProperty 'GameDateText'
        $moneyText = Find-Element $window $ui::AutomationIdProperty 'GameMoneyText'
        if ($dateText -and $moneyText -and
            -not $dateText.Current.IsOffscreen -and -not $moneyText.Current.IsOffscreen -and
            $dateText.Current.Name -ceq $Date -and
            ($moneyText.Current.Name -replace '\s', '') -ceq "所持金$Money") { $true }
    } | Out-Null
}

function Write-Scenario([string]$Directory, [int]$DeadlineYear = 1920) {
    New-Item -ItemType Directory -Path $Directory | Out-Null
    # 初週に運行収支や目標達成が発生しないよう、路線は未建設、所持金の目標は十分高くする。
    @"
version:3
basicyear:1880
season:0
steamyear:1970
kamotu:1
km:10
rpm:100
linemc:100
tecc:100
infoh:1
hojo:1880,1900,10
#mode:検証モード
year:1880
money:5000
message:検証モードを開始します。
mmoney:10000000
myear:$DeadlineYear
#end
"@ | Set-Content -LiteralPath (Join-Path $Directory 'index.mod') -Encoding UTF8
    '京都,0,1,10,20,1000,10', '大阪,0,1,30,40,2000,20' |
        Set-Content -LiteralPath (Join-Path $Directory 'town.csv') -Encoding UTF8
    '幹線,0,1,1,50,0' | Set-Content -LiteralPath (Join-Path $Directory 'line.csv') -Encoding UTF8
    '0,1,1,-1' | Set-Content -LiteralPath (Join-Path $Directory 'longway.csv') -Encoding UTF8
    '運転系統,0,1,1,-1' | Set-Content -LiteralPath (Join-Path $Directory 'diagram.csv') -Encoding UTF8
    $bitmap = [System.Drawing.Bitmap]::new(1, 1)
    try {
        $bitmap.Save((Join-Path $Directory 'map.bmp'), [System.Drawing.Imaging.ImageFormat]::Bmp)
    } finally {
        $bitmap.Dispose()
    }
}

$source = Get-Item -LiteralPath $AppPath
if ($source.PSIsContainer -or $source.Name -cne '世界鉄道網.exe') {
    throw 'AppPath にはビルド済みの世界鉄道網.exeを指定してください。'
}
$runDirectory = Join-Path $PSScriptRoot "../../artifacts/e2e/run-$([guid]::NewGuid())"
$runDirectory = (New-Item -ItemType Directory -Path $runDirectory -Force).FullName
Get-ChildItem -LiteralPath $source.DirectoryName -File | Copy-Item -Destination $runDirectory
if ($Journey -eq 'FileDialogs') {
    . (Join-Path $PSScriptRoot 'FileDialogs.ps1')
    Write-DialogScenario (Join-Path $runDirectory 'selected-scenario')
} elseif ($Journey -eq 'Deadline') {
    . (Join-Path $PSScriptRoot 'WeeklyDeadline.ps1')
    Write-Scenario (Join-Path $runDirectory 'jnr') 1880
} elseif ($Journey -eq 'RouteDetails') {
    . (Join-Path $PSScriptRoot 'RouteDetails.ps1')
    Write-RouteScenario (Join-Path $runDirectory 'jnr')
} elseif ($Journey -eq 'Tutorial') {
    . (Join-Path $PSScriptRoot 'Tutorial.ps1')
    Write-TutorialScenario (Join-Path $runDirectory 'jnr')
} else {
    Write-Scenario (Join-Path $runDirectory 'jnr')
}

$ui = [System.Windows.Automation.AutomationElement]
$desktop = $ui::RootElement
$timer = [Diagnostics.Stopwatch]::StartNew()
$app = Start-Process -FilePath (Join-Path $runDirectory $source.Name) -WorkingDirectory $runDirectory -PassThru
try {
    if ($Journey -eq 'FileDialogs') {
        Test-FileDialogs
    } elseif ($Journey -eq 'Deadline') {
        Test-WeeklyDeadline
    } elseif ($Journey -eq 'RouteDetails') {
        Test-RouteDetails
    } elseif ($Journey -eq 'Tutorial') {
        Test-TutorialLifecycle
    } else {
        Invoke-Button NewStart
        Start-TestMode
        Confirm-GameDisplay '1880年1月1週目' '5億円'
        Invoke-Button NextWeekButton
        Confirm-GameDisplay '1880年1月2週目' '5億100万円'
    }
    if ($Journey -ne 'Deadline') {
        if (Find-Window $ui::ClassNameProperty '#32770') {
            throw '予期しないダイアログが残っています。'
        }
        if (-not $app.CloseMainWindow() -or -not $app.WaitForExit(5000) -or $app.ExitCode -ne 0) {
            throw 'ゲームが正常に終了しませんでした。'
        }
    }
    Write-Output "成功  $($timer.Elapsed.TotalSeconds.ToString('F2')) 秒"
} catch {
    Write-Warning "ゲーム PID $($app.Id)、作業ディレクトリ $runDirectory"
    if (-not $app.HasExited) {
        $dialog = Find-Window $ui::ClassNameProperty '#32770'
        if ($dialog) {
            $text = $dialog.FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition) |
                ForEach-Object { $_.Current.Name }
            Write-Warning "ダイアログ  $($text -join ' / ')"
        }
        $window = Find-Window $ui::NameProperty '世界鉄道網'
        if ($window) {
            foreach ($id in @('GameDateText', 'GameMoneyText')) {
                $element = Find-Element $window $ui::AutomationIdProperty $id
                if ($element) { Write-Warning "$id  $($element.Current.Name)" }
            }
        }
    }
    throw
} finally {
    if (-not $app.HasExited) {
        $app.Kill()
        $app.WaitForExit(5000) | Out-Null
    }
    $app.Dispose()
}
