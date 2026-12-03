function Write-RouteScenario([string]$Directory) {
    Write-Scenario $Directory
    $index = Join-Path $Directory 'index.mod'
    (Get-Content -LiteralPath $index) -replace '^#end$', "ltn:1,1`nlbs:60,60`nlas:1,1`n#end" |
        Set-Content -LiteralPath $index -Encoding UTF8
    Add-Content -LiteralPath (Join-Path $Directory 'town.csv') -Value '神戸,0,1,50,60,1000,10' -Encoding UTF8
    '同名線,0,1,1,50,0', '同名線,1,2,1,50,0' |
        Set-Content -LiteralPath (Join-Path $Directory 'line.csv') -Encoding UTF8
}

function Find-RouteWindow([string]$Title) {
    $window = Find-Window $ui::NameProperty $Title
    if ($window) { return $window }
    $main = Find-Window $ui::NameProperty '世界鉄道網'
    if ($main) {
        $condition = [System.Windows.Automation.AndCondition]::new(
            [System.Windows.Automation.PropertyCondition]::new($ui::NameProperty, $Title),
            [System.Windows.Automation.PropertyCondition]::new($ui::ProcessIdProperty, $app.Id),
            [System.Windows.Automation.PropertyCondition]::new($ui::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window))
        $main.FindFirst('Descendants', $condition)
    }
}

function Test-RouteDetails {
    Invoke-Button NewStart
    Start-TestMode
    $summary = Wait-For '収支情報のボタン' {
        $main = Find-Window $ui::NameProperty '世界鉄道網'
        if ($main) {
            $button = Find-Element $main $ui::NameProperty '収支情報'
            if ($button -and $button.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button) { $button }
        }
    }
    $summary.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()

    $route = Wait-For '同名の2路線が並ぶこと' {
        $window = Find-RouteWindow '路線別収支'
        if ($window) {
            $grid = Find-Element $window $ui::AutomationIdProperty 'Routes'
            if ($grid -and (Find-Element $grid $ui::NameProperty '同名線 京都～大阪')) {
                $button = Find-Element $grid $ui::NameProperty '同名線 大阪～神戸'
                if ($button -and $button.Current.AutomationId -eq 'LineDetailsButton') { $button }
            }
        }
    }
    $route.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()

    $details = Wait-For '選んだ大阪～神戸の詳細画面' {
        $window = Find-RouteWindow 'ツールウィンドウ'
        if ($window -and (Find-Element $window $ui::NameProperty '区間　大阪～神戸')) { $window }
    }
    $details.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Wait-For '路線詳細が閉じること' { -not (Find-RouteWindow 'ツールウィンドウ') } | Out-Null

    $overview = Wait-For '路線別収支の一覧に戻ること' { Find-RouteWindow '路線別収支' }
    $overview.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Wait-For '一覧が閉じること' { -not (Find-RouteWindow '路線別収支') } | Out-Null
}
