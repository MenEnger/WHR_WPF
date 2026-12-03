. (Join-Path $PSScriptRoot 'NativeDialogControls.ps1')

function Write-RouteScenario([string]$Directory) {
    Write-Scenario $Directory
    $index = Join-Path $Directory 'index.mod'
    (Get-Content -LiteralPath $index) -replace '^#end$', "ltn:1,1`nlbs:60,60`nlas:1,1`n#end" |
        ForEach-Object { $_ -replace '^money:5000$', 'money:1' -replace '^hojo:1880,1900,10$', 'hojo:1880,1900,1000000' } |
        Set-Content -LiteralPath $index -Encoding UTF8
    Add-Content -LiteralPath (Join-Path $Directory 'town.csv') -Value '神戸,0,1,50,60,1000,10' -Encoding UTF8
    '同名線,0,1,1,50,0', '同名線,1,2,1,50,0' |
        Set-Content -LiteralPath (Join-Path $Directory 'line.csv') -Encoding UTF8
}

function Find-RouteWindow([string]$Title) {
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

function Open-RouteDetails {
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

    Wait-For '選んだ大阪～神戸の詳細画面' {
        $window = Find-RouteWindow 'ツールウィンドウ'
        if ($window -and (Find-Element $window $ui::NameProperty '区間　大阪～神戸')) { $window }
    }
}

function Close-RouteDetails($Details) {
    $Details.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Wait-For '路線詳細が閉じること' { -not (Find-RouteWindow 'ツールウィンドウ') } | Out-Null

    $overview = Wait-For '路線別収支の一覧に戻ること' { Find-RouteWindow '路線別収支' }
    $overview.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Wait-For '一覧が閉じること' { -not (Find-RouteWindow '路線別収支') } | Out-Null
}

function Invoke-RouteButton([string]$Id, [string]$Title) {
    $button = Wait-For "「$Title」のボタン $Id" {
        $window = Find-RouteWindow $Title
        if ($window) {
            $element = Find-Element $window $ui::AutomationIdProperty $Id
            if ($element -and $element.Current.IsEnabled) { $element }
        }
    }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Find-RouteAlert([string]$Message) {
    $processCondition = [System.Windows.Automation.PropertyCondition]::new($ui::ProcessIdProperty, $app.Id)
    $nativeCondition = [System.Windows.Automation.AndCondition]::new($processCondition,
        [System.Windows.Automation.PropertyCondition]::new($ui::ClassNameProperty, '#32770'))
    foreach ($root in $desktop.FindAll('Children', $processCondition)) {
        $dialogs = if ($root.Current.ClassName -eq '#32770') { $root }
            else { $root.FindAll('Descendants', $nativeCondition) }
        foreach ($dialog in $dialogs) {
            if (Find-Element $dialog $ui::NameProperty $Message) { return $dialog }
        }
    }
}

function Confirm-RouteStatus($Details, [string]$Status) {
    Wait-For "大阪～神戸が「$Status」と表示されること" {
        (Find-Element $Details $ui::NameProperty '区間　大阪～神戸') -and
            (Find-Element $Details $ui::NameProperty $Status)
    } | Out-Null
}

function Start-RouteReconstruction {
    Invoke-RouteButton ConstructBtn 'ツールウィンドウ'
    $speed = Wait-For '保持されていた最高速度の入力欄' {
        $window = Find-RouteWindow '休止路線の再建'
        if ($window) { Find-Element $window $ui::AutomationIdProperty 'BestSpeedTextBox' }
    }
    $pattern = $speed.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    if ($pattern.Current.Value -cne '60') { throw '休止前の最高速度が再建の初期値に残っていません。' }
    Invoke-RouteButton EnterBtn '休止路線の再建'
    $confirmation = Wait-For '建造費の確認' {
        $window = Find-RouteWindow '路線建造'
        if ($window -and $window.Current.ClassName -eq '#32770') { $window }
    }
    Click-DialogButton $confirmation '6'
}

function Wait-ForReconstructionClose {
    Wait-For '再建画面が閉じること' { -not (Find-RouteWindow '休止路線の再建') } | Out-Null
}

function Test-RouteDetails {
    Invoke-Button NewStart
    Start-TestMode
    Confirm-GameDisplay '1880年1月1週目' '10万円'
    $details = Open-RouteDetails
    Confirm-RouteStatus $details '営業中'
    Invoke-RouteButton ReformBtn 'ツールウィンドウ'
    Invoke-RouteButton RemoveButton '路線改造'
    $confirm = Wait-For '単線の休止確認' {
        Find-RouteAlert '設備を保持してこの路線を休止します。運行編成は返却され、再建には建設費がかかります。よろしいですか？'
    }
    Click-DialogButton $confirm '6'
    Wait-For '路線改造画面が閉じること' { -not (Find-RouteWindow '路線改造') } | Out-Null
    Confirm-RouteStatus $details '休止中（設備保持）'

    Start-RouteReconstruction
    $errorDialog = Wait-For '再建時の資金不足の案内' { Find-RouteAlert 'お金が足りません' }
    $errorDialog.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Wait-ForReconstructionClose
    Confirm-RouteStatus $details '休止中（設備保持）'
    Close-RouteDetails $details

    Invoke-Button NextWeekButton
    Wait-For '資金を得るために次の週へ進むこと' {
        $date = Find-GameControl GameDateText
        $date -and $date.Current.Name -eq '1880年1月2週目'
    } | Out-Null
    $details = Open-RouteDetails
    Confirm-RouteStatus $details '休止中（設備保持）'
    Start-RouteReconstruction
    Wait-ForReconstructionClose
    Confirm-RouteStatus $details '営業中'
    Close-RouteDetails $details
}
