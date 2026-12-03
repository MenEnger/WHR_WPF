. (Join-Path $PSScriptRoot 'NativeDialogControls.ps1')

function Write-TutorialScenario([string]$Directory) {
    Write-Scenario $Directory
    $index = Join-Path $Directory 'index.mod'
    (Get-Content -LiteralPath $index) |
        Where-Object { $_ -notmatch '^mmoney:' } |
        ForEach-Object { $_ -replace '^money:5000$', "money:1000000`ncar:練習用機関車,60,5,8,10,3000,5" -replace '^rpm:100$', 'rpm:160' } |
        Set-Content -LiteralPath $index -Encoding UTF8
}

function Confirm-TutorialStart {
    Wait-For '練習の初期段階とセーブ無効' {
        $step = Find-GameControl PracticeStep
        $save = Find-GameControl SaveGameButton
        $step -and -not $step.Current.IsOffscreen -and $step.Current.Name -eq '練習 1 / 4' -and
            $save -and -not $save.Current.IsEnabled
    } | Out-Null
}

function Close-Tutorial([bool]$Accept) {
    Invoke-Button ExitGameButton
    $exitDialog = Wait-For '練習の終了確認' { Find-NativeDialog '練習の終了' }
    if ($Accept) { Click-DialogButton $exitDialog '6' } else { Click-DialogButton $exitDialog '7' }
    Wait-For '練習の終了確認が閉じること' { -not (Find-NativeDialog '練習の終了') } | Out-Null
    if ($Accept) {
        Wait-For 'タイトルに戻ること' {
            $menu = Find-GameControl Tutorial
            $menu -and $menu.Current.IsEnabled
        } | Out-Null
    }
}

function Invoke-TutorialNamedButton([string]$Name, [string]$Title = '世界鉄道網') {
    $button = Wait-For "「$Title」の「$Name」ボタン" {
        $window = Find-ProcessWindow $Title
        if ($window) {
            $condition = [System.Windows.Automation.AndCondition]::new(
                [System.Windows.Automation.PropertyCondition]::new($ui::NameProperty, $Name),
                [System.Windows.Automation.PropertyCondition]::new($ui::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))
            $element = $window.FindFirst('Descendants', $condition)
            if ($element -and $element.Current.IsEnabled) { $element }
        }
    }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Select-TutorialItem([string]$Title, [string]$Id, [string]$Name) {
    $combo = Wait-For "「$Title」の選択欄 $Id" {
        $window = Find-ProcessWindow $Title
        if ($window) { Find-Element $window $ui::AutomationIdProperty $Id }
    }
    $expanded = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expanded.Expand()
    $selection = Wait-For "選択肢「$Name」" {
        $item = Find-Element $combo $ui::NameProperty $Name
        $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
        while ($item -and $item.Current.ControlType -ne [System.Windows.Automation.ControlType]::ComboBox) {
            $provider = $null
            if ($item.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$provider)) {
                return $provider
            }
            $item = $walker.GetParent($item)
        }
    }
    $selection.Select()
    $expanded.Collapse()
}

function Advance-Tutorial([string]$Expected) {
    Invoke-Button PracticeConfirm
    Wait-For "ガイドに「$Expected」が表示されること" {
        $step = Find-GameControl PracticeStep
        $step -and $step.Current.Name -eq $Expected
    } | Out-Null
}

function Complete-Tutorial {
    Invoke-TutorialNamedButton '路線コマンド'
    Invoke-Button ConstructBtn 'ツールウィンドウ'
    Select-TutorialItem '路線建造' LaneSu '単線'
    Select-TutorialItem '路線建造' RailType '非電化狭軌'
    Invoke-Button EnterBtn '路線建造'
    $estimate = Wait-For '練習の建造費の確認' { Find-NativeAlert -Title '路線建造' }
    Click-DialogButton $estimate '6'
    Wait-For '建造が完了すること' { -not (Find-ProcessWindow '路線建造') } | Out-Null
    Invoke-Button CloseBtn 'ツールウィンドウ'
    Advance-Tutorial '練習 2 / 4'

    Invoke-TutorialNamedButton '車両'
    Invoke-TutorialNamedButton '編成情報/売買' '車両メニュー'
    Select-TutorialItem '編成情報/売買' CompositionList '練習用機関車'
    Invoke-TutorialNamedButton '▲' '編成情報/売買'
    Invoke-TutorialNamedButton '買う' '編成情報/売買'
    $purchase = Wait-For '練習用機関車1編成の購入確認' {
        Find-NativeAlert '編成を購入するには3億円かかります。よろしいですか？'
    }
    Click-DialogButton $purchase '6'
    Wait-For '車両メニューに戻ること' { -not (Find-ProcessWindow '編成情報/売買') } | Out-Null
    $vehicleMenu = Wait-For '車両メニュー' { Find-ProcessWindow '車両メニュー' }
    $vehicleMenu.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Advance-Tutorial '練習 3 / 4'

    Invoke-TutorialNamedButton '路線コマンド'
    Invoke-Button DiagramBtn 'ツールウィンドウ'
    Select-TutorialItem '路線運行設定' CompositionList '練習用機関車'
    $frequency = Wait-For '練習で設定する運行本数' {
        $window = Find-ProcessWindow '路線運行設定'
        if ($window) { Find-Element $window $ui::AutomationIdProperty 'RunningPerDayTextBox' }
    }
    $frequency.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('1')
    Invoke-Button KetteiBtn '路線運行設定'
    Wait-For '運行設定が完了すること' { -not (Find-ProcessWindow '路線運行設定') } | Out-Null
    Invoke-Button CloseBtn 'ツールウィンドウ'
    Advance-Tutorial '練習 4 / 4'

    Invoke-Button NextWeekButton
    Advance-Tutorial '練習完了'
}

function Test-TutorialLifecycle {
    Invoke-Button Tutorial
    Confirm-TutorialStart
    $guide = Find-GameControl PracticeGuide
    $pattern = $guide.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $pattern.Collapse()
    Wait-For 'ガイドが閉じること' {
        $step = Find-GameControl PracticeStep
        $pattern.Current.ExpandCollapseState -eq [System.Windows.Automation.ExpandCollapseState]::Collapsed -and
            (-not $step -or $step.Current.IsOffscreen)
    } | Out-Null
    $pattern.Expand()
    Confirm-TutorialStart

    Invoke-Button PracticeConfirm
    $message = '操作結果を確認できませんでした。上の手順を確認してください。'
    Wait-For '練習を進める前の操作案内' {
        $status = Find-GameControl PracticeStatus
        $status -and $status.Current.Name -eq $message
    } | Out-Null
    Close-Tutorial $false
    Confirm-TutorialStart
    $status = Find-GameControl PracticeStatus
    if (-not $status -or $status.Current.Name -ne $message) { throw '終了取消後に練習の状態が失われました。' }
    Close-Tutorial $true

    Invoke-Button Tutorial
    Confirm-TutorialStart
    $status = Find-GameControl PracticeStatus
    if ($status -and $status.Current.Name) { throw '前の練習の案内が再開始後に残っています。' }
    Complete-Tutorial
    Close-Tutorial $true

    Invoke-Button NewStart
    Start-TestMode
    Confirm-GameDisplay '1880年1月1週目' '1000億円'
    Wait-For '通常モードのセーブが有効でガイドが非表示になること' {
        $save = Find-GameControl SaveGameButton
        $guide = Find-GameControl PracticeGuide
        $save -and $save.Current.IsEnabled -and (-not $guide -or $guide.Current.IsOffscreen)
    } | Out-Null
}
