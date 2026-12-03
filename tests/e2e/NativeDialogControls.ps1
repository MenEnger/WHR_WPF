# UI Automation の操作パターンを公開しない Windows 標準ダイアログの部品に限定する。
if (-not ('NativeFileDialog' -as [type])) {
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
}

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

function Find-NativeAlert([string]$Message, [string]$Title) {
    $processCondition = [System.Windows.Automation.PropertyCondition]::new($ui::ProcessIdProperty, $app.Id)
    $nativeCondition = [System.Windows.Automation.AndCondition]::new($processCondition,
        [System.Windows.Automation.PropertyCondition]::new($ui::ClassNameProperty, '#32770'))
    foreach ($root in $desktop.FindAll('Children', $processCondition)) {
        $dialogs = if ($root.Current.ClassName -eq '#32770') { $root }
            else { $root.FindAll('Descendants', $nativeCondition) }
        foreach ($dialog in $dialogs) {
            if ((-not $Title -or $dialog.Current.Name -eq $Title) -and
                (-not $Message -or (Find-Element $dialog $ui::NameProperty $Message))) { return $dialog }
        }
    }
}
