# UI Automation の操作パターンを公開しない Windows 標準ダイアログの部品に限定する。
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class NativeFileDialog
{
    private const uint SetTextMessage = 0x000C;
    private const uint ClickButtonMessage = 0x00F5;
    private const uint AbortIfHung = 0x0002;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, UIntPtr wParam,
        string text, uint flags, uint timeout, out UIntPtr result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    public static bool SetPath(IntPtr edit, string path)
    {
        UIntPtr result;
        return SendMessageTimeout(edit, SetTextMessage, UIntPtr.Zero, path,
            AbortIfHung, 2000, out result) != IntPtr.Zero && result != UIntPtr.Zero;
    }

    public static bool Click(IntPtr button)
    {
        return PostMessage(button, ClickButtonMessage, UIntPtr.Zero, IntPtr.Zero);
    }
}
'@

function Find-NativeControl($Dialog, [string]$Id, [string]$Class) {
    $condition = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($ui::AutomationIdProperty, $Id),
        [System.Windows.Automation.PropertyCondition]::new($ui::ClassNameProperty, $Class),
        [System.Windows.Automation.PropertyCondition]::new($ui::ProcessIdProperty, $app.Id))
    $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
    foreach ($element in $Dialog.FindAll('Descendants', $condition)) {
        if ($element.Current.NativeWindowHandle -eq 0 -or -not $element.Current.IsEnabled -or
            $element.Current.IsOffscreen) { continue }
        if ($Class -eq 'Edit') { return $element }
        $owner = $walker.GetParent($element)
        while ($owner -and $owner.Current.ClassName -ne '#32770') {
            $owner = $walker.GetParent($owner)
        }
        if ($owner -and $owner.Current.NativeWindowHandle -eq $Dialog.Current.NativeWindowHandle) {
            return $element
        }
    }
}

function Click-DialogButton($Dialog, [string]$Id) {
    $button = Wait-For "ダイアログのボタン $Id" { Find-NativeControl $Dialog $Id 'Button' }
    if (-not [NativeFileDialog]::Click([IntPtr]$button.Current.NativeWindowHandle)) {
        throw "ダイアログのボタン $Id を押せませんでした。"
    }
}

function Set-PickerPath($Dialog, [string]$EditId, [string]$Path) {
    $edit = Wait-For "「$($Dialog.Current.Name)」のパス入力欄" { Find-NativeControl $Dialog $EditId 'Edit' }
    if (-not [NativeFileDialog]::SetPath([IntPtr]$edit.Current.NativeWindowHandle, $Path)) {
        throw 'ダイアログにパスを入力できませんでした。'
    }
}

function Open-Picker([string]$Button, [string]$Title) {
    Invoke-Button $Button
    Wait-For "「$Title」が開くこと" { Find-NativeDialog $Title }
}

function Wait-ForDialogClose([string]$Title) {
    Wait-For "「$Title」が閉じること" { -not (Find-NativeDialog $Title) } | Out-Null
}

function Close-ReadError([string]$Title) {
    $dialog = Wait-For "「$Title」が開くこと" { Find-NativeDialog $Title }
    $dialog.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Wait-ForDialogClose $Title
}

function Write-DialogScenario([string]$Directory) {
    Write-Scenario $Directory
    Add-Content -LiteralPath (Join-Path $Directory 'index.mod') -Value 'map:2' -Encoding UTF8
    '京都,1,20,300,260,1000,10', '大阪,1,20,500,260,2000,20',
        '博多,2,20,300,260,1000,10', '熊本,2,20,500,260,2000,20' |
        Set-Content -LiteralPath (Join-Path $Directory 'town.csv') -Encoding UTF8
    Copy-Item -LiteralPath (Join-Path $Directory 'map.bmp') -Destination (Join-Path $Directory 'map2.bmp')
}

function Confirm-SelectedMap([int]$Number, [string]$Station, [string]$Absent) {
    Wait-For "マップ $Number と駅名「$Station」の表示" {
        $window = Find-Window $ui::NameProperty '世界鉄道網'
        if ($window) {
            $numberLabel = Find-Element $window $ui::AutomationIdProperty 'MapNumberLabel'
            $shown = Find-Element $window $ui::NameProperty $Station
            $hidden = Find-Element $window $ui::NameProperty $Absent
            $numberLabel -and $numberLabel.Current.Name -eq "全2枚中のマップ$Number" -and
                $shown -and -not $shown.Current.IsOffscreen -and
                (-not $hidden -or $hidden.Current.IsOffscreen)
        }
    } | Out-Null
}

function Test-FileDialogs {
    $folderTitle = 'index.mod があるシナリオフォルダーを選択'
    $picker = Open-Picker Scenario $folderTitle
    Click-DialogButton $picker '2'
    Wait-ForDialogClose $folderTitle
    Wait-For 'シナリオ選択のキャンセル案内' {
        $status = Find-GameControl ScenarioStatus
        $status -and $status.Current.Name -like '*キャンセル*'
    } | Out-Null

    $emptyFolder = (New-Item -ItemType Directory -Path (Join-Path $runDirectory 'empty-scenario')).FullName
    $picker = Open-Picker Scenario $folderTitle
    Set-PickerPath $picker '1152' $emptyFolder
    Click-DialogButton $picker '1'
    Close-ReadError 'シナリオ読み込みエラー'

    $scenario = Join-Path $runDirectory 'selected-scenario'
    $picker = Open-Picker Scenario $folderTitle
    Set-PickerPath $picker '1152' $scenario
    Click-DialogButton $picker '1'
    Start-TestMode
    Confirm-GameDisplay '1880年1月1週目' '5億円'
    Invoke-Button NextWeekButton
    Confirm-GameDisplay '1880年1月2週目' '5億100万円'
    Confirm-SelectedMap 1 '京都' '博多'
    Invoke-Button NextMap
    Confirm-SelectedMap 2 '博多' '京都'

    $saveTitle = 'ゲームを保存'
    $saveDirectory = (New-Item -ItemType Directory -Path (Join-Path $runDirectory 'saves')).FullName
    $basePath = Join-Path $saveDirectory '検証'
    $savePath = "$basePath.whrsave"
    $picker = Open-Picker SaveGameButton $saveTitle
    Set-PickerPath $picker '1001' $basePath
    Click-DialogButton $picker '2'
    Wait-ForDialogClose $saveTitle
    if (Get-ChildItem -LiteralPath $saveDirectory -Force) { throw '保存の取消後にファイルが残っています。' }

    $picker = Open-Picker SaveGameButton $saveTitle
    Set-PickerPath $picker '1001' $basePath
    Click-DialogButton $picker '1'
    Wait-ForDialogClose $saveTitle
    Wait-For '拡張子を補完したセーブが作成されること' {
        Test-Path -LiteralPath $savePath -PathType Leaf
    } | Out-Null
    $savedHash = (Get-FileHash -LiteralPath $savePath).Hash

    Invoke-Button NextWeekButton
    Confirm-GameDisplay '1880年1月3週目' '5億200万円'
    $picker = Open-Picker SaveGameButton $saveTitle
    Set-PickerPath $picker '1001' $savePath
    Click-DialogButton $picker '1'
    $overwrite = Wait-For '上書き確認' { Find-Element $picker $ui::ClassNameProperty '#32770' }
    Click-DialogButton $overwrite '7'
    Click-DialogButton $picker '2'
    Wait-ForDialogClose $saveTitle
    if ((Get-FileHash -LiteralPath $savePath).Hash -cne $savedHash) {
        throw '上書きを拒否した後にセーブが変更されました。'
    }

    Invoke-Button ExitGameButton
    $exitDialog = Wait-For 'ゲームの終了確認' { Find-NativeDialog '終了確認' }
    Click-DialogButton $exitDialog '7'
    Wait-ForDialogClose '終了確認'
    Confirm-GameDisplay '1880年1月3週目' '5億200万円'
    Invoke-Button ExitGameButton
    $exitDialog = Wait-For 'ゲームの終了確認' { Find-NativeDialog '終了確認' }
    Click-DialogButton $exitDialog '6'
    if (-not $app.WaitForExit(5000) -or $app.ExitCode -ne 0) { throw '終了確認後にゲームが終了しませんでした。' }
    # 実行専用の元画像を外してから再開し、保存された画像だけで両マップを使えることを確認する。
    Move-Item -LiteralPath (Join-Path $scenario 'map.bmp') -Destination (Join-Path $runDirectory 'original-map.bmp')
    Move-Item -LiteralPath (Join-Path $scenario 'map2.bmp') -Destination (Join-Path $runDirectory 'original-map2.bmp')
    $nextApp = Start-Process -FilePath (Join-Path $runDirectory $source.Name) -WorkingDirectory $runDirectory -PassThru
    $app.Dispose()
    $script:app = $nextApp

    $loadTitle = '続きから開く'
    $corruptPath = Join-Path $saveDirectory '破損.whrsave'
    Set-Content -LiteralPath $corruptPath -Value '破損したセーブ'
    $picker = Open-Picker ContinueStart $loadTitle
    Click-DialogButton $picker '2'
    Wait-ForDialogClose $loadTitle
    $picker = Open-Picker ContinueStart $loadTitle
    Set-PickerPath $picker '1148' $corruptPath
    Click-DialogButton $picker '1'
    Close-ReadError 'ロードエラー'
    $picker = Open-Picker ContinueStart $loadTitle
    Set-PickerPath $picker '1148' $savePath
    Click-DialogButton $picker '1'
    Confirm-GameDisplay '1880年1月2週目' '5億100万円'
    Confirm-SelectedMap 2 '博多' '京都'
    Invoke-Button PreviousMap
    Confirm-SelectedMap 1 '京都' '博多'
    Invoke-Button NextMap
    Confirm-SelectedMap 2 '博多' '京都'
}
