function Test-WeeklyDeadline {
    Invoke-Button NewStart
    Start-TestMode
    Confirm-GameDisplay '1880年1月1週目' '5億円'

    $title = '週送り'
    Invoke-Button MultiWeekButton
    $weekLimit = Wait-For '指定週数の入力欄' {
        $dialog = Find-Window $ui::NameProperty $title
        if ($dialog) { Find-Element $dialog $ui::AutomationIdProperty 'WeekLimitBox' }
    }
    # 年末までに完了する47週と、期限切れで完了数に含まれない年初への1週を区別する。
    $weekLimit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('48')
    Invoke-Button StartButton $title
    Wait-For '期限で停止した週送りの結果' {
        $dialog = Find-Window $ui::NameProperty $title
        if ($dialog) {
            $status = Find-Element $dialog $ui::AutomationIdProperty 'StatusText'
            $close = Find-Element $dialog $ui::AutomationIdProperty 'CancelButton'
            $status -and $close -and $close.Current.Name -eq '閉じる' -and
                $status.Current.Name -eq '47週完了。ゲームの終了条件に達しました。'
        }
    } | Out-Null

    if (Find-NativeDialog 'ゲームオーバー') {
        throw '週送りの結果を閉じる前にゲームオーバーが表示されました。'
    }
    Invoke-Button CancelButton $title
    $gameOver = Wait-For 'ゲームオーバーの案内' {
        $dialog = Find-NativeDialog 'ゲームオーバー'
        if ($dialog -and (Find-Element $dialog $ui::NameProperty '目標の達成に失敗しました。ゲームオーバーです。')) {
            $dialog
        }
    }
    $gameOver.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    if (-not $app.WaitForExit(5000) -or $app.ExitCode -ne 0) {
        throw 'ゲームオーバーの案内を閉じた後にゲームが正常終了しませんでした。'
    }
}
