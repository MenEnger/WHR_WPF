using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using whr_wpf.Util;

namespace whr_wpf.View
{
    internal static class GameSavePresentation
    {
        private const string Filter = "世界鉄道網のセーブ (*" + GameSaveArchive.Extension + ")|*" + GameSaveArchive.Extension;

        internal static string ChooseSavePath(Window owner)
        {
            var dialog = new SaveFileDialog
            {
                Title = "ゲームを保存",
                Filter = Filter,
                DefaultExt = GameSaveArchive.Extension,
                AddExtension = true,
                OverwritePrompt = true,
                FileName = "世界鉄道網" + GameSaveArchive.Extension,
            };
            return (owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) == true ? dialog.FileName : null;
        }

        internal static string ChooseLoadPath(Window owner)
        {
            var dialog = new OpenFileDialog
            {
                Title = "続きから開く",
                Filter = Filter,
                DefaultExt = GameSaveArchive.Extension,
                CheckFileExists = true,
            };
            return (owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) == true ? dialog.FileName : null;
        }

        internal static void Write(string path, ScenarioPresentation presentation, int mapNumber, bool showStationNames)
        {
            if (presentation.MapImage == null) throw new InvalidOperationException("ゲームの地図がありません。");
            if (presentation.MapImages.Count == 1)
                GameSaveArchive.Write(path, presentation.GameInfo, EncodeMap(presentation.MapImage), showStationNames);
            else
                GameSaveArchive.WriteMultipleMaps(path, presentation.GameInfo,
                    presentation.MapImages.Select(EncodeMap).ToArray(), mapNumber, showStationNames);
        }

        private static byte[] EncodeMap(BitmapImage image)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var png = new MemoryStream();
            encoder.Save(png);
            return png.ToArray();
        }

        internal static bool IsFileOperationFailure(Exception error) => error is
            IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException
            or ArgumentException or InvalidOperationException or KeyNotFoundException;

        internal static void ShowError(Window owner, string title, Exception error)
        {
            string message = error switch
            {
                InvalidDataException or NotSupportedException => error.Message,
                FileNotFoundException or DirectoryNotFoundException => "指定したファイルまたはフォルダーが見つかりません。",
                UnauthorizedAccessException => "ファイルへアクセスできません。使用中か、書き込み権限を確認してください。",
                IOException => "ファイルの読み書きに失敗しました。",
                _ => "現在のデータを処理できません。",
            };
            if (owner == null) MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
            else MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
