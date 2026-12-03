using System;
using System.Windows;
using whr_wpf.Model;
using whr_wpf.View;

namespace whr_wpf.ViewModel
{
    internal static class ServiceSettingConfirmation
    {
        internal static void Execute(Window window, Func<ServiceSettingQuote> preview,
            Action<ServiceSettingQuote> apply, Func<string, bool> confirm, Action<string> report)
        {
            const string title = "運行の変更";
            confirm ??= message => MessageBox.Show(window, message, title, MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes;
            report ??= message => MessageBox.Show(window, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
            try
            {
                var quote = preview();
                if (quote.MissingUnits > 0 && !confirm(
                    $"不足する{quote.MissingUnits}編成の購入に{MoneyDisplayFormatter.FormatPurchaseCost(quote.Cost)}かかります。\n購入して運行を切り替えますか？"))
                    return;
                apply(quote);
            }
            catch (MoneyShortException e) { report(GameFailureFormatter.Format(e.Failure)); return; }
            catch (CompositionNotAppliedException e) { report(CompositionCompatibilityFormatter.Format(e.Failure)); return; }
            catch (ServiceSettingRejectedException e) { report(ServiceSettingFailureFormatter.Format(e.Failure)); return; }
            catch (StockShortageException e) { report(StockShortageFormatter.Format(e.Failure)); return; }
            catch (InvalidOperationException e) { report(e.Message); return; }
            window.Close();
        }
    }
}
