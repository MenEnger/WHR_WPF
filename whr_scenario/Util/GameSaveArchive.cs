using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using whr_wpf.Model;

namespace whr_wpf.Util
{
    public sealed record LoadedGameSave(GameInfo Game, byte[] MapPng, bool ShowStationNames);

    public static class GameSaveArchive
    {
        public const string Extension = ".whrsave";

        private const int FormatVersion = 1;
        private const string StateEntryName = "state.json";
        private const string MapEntryName = "map.png";
        private const int MaxEntryBytes = 64 * 1024 * 1024;
        private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
        private static readonly uint[] ZipCrcTable = BuildZipCrcTable();
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectRequiredConstructorParameters = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver
            {
                Modifiers =
                {
                    type =>
                    {
                        // record structは既定コンストラクターで読まれるため、各項目を必須にする。
                        if (type.Type != typeof(GameRandomState)) return;
                        foreach (var property in type.Properties) property.IsRequired = true;
                    },
                },
            },
        };

        private sealed record SaveDocument(int FormatVersion, bool ShowStationNames, GameSaveSnapshot Snapshot);

        public static void Write(string path, GameInfo game, byte[] mapPng, bool showStationNames)
        {
            string destination = SavePath(path);
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(mapPng);
            ValidatePng(mapPng);
            byte[] state = JsonSerializer.SerializeToUtf8Bytes(
                new SaveDocument(FormatVersion, showStationNames, game.CaptureSaveSnapshot()), JsonOptions);
            ValidateEntryLength(state.Length);

            // 同じフォルダーでZIPを完成させてから、保存先を1回だけ置き換える。
            string temporary = Path.Combine(Path.GetDirectoryName(destination), $".whr-save-{Guid.NewGuid():N}.tmp");
            bool ownsTemporaryFile = false;
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    ownsTemporaryFile = true;
                    using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                    {
                        WriteEntry(archive, StateEntryName, state);
                        WriteEntry(archive, MapEntryName, mapPng);
                    }
                    file.Flush(flushToDisk: true);
                }
                File.Move(temporary, destination, overwrite: true);
                ownsTemporaryFile = false;
            }
            finally
            {
                if (ownsTemporaryFile) TryDeleteTemporaryFile(temporary);
            }
        }

        public static LoadedGameSave Read(string path)
        {
            using var file = File.OpenRead(SavePath(path));
            using var archive = new ZipArchive(file, ZipArchiveMode.Read);
            try
            {
                using var document = JsonDocument.Parse(ReadEntry(archive, StateEntryName));
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("formatVersion", out var version)
                    || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number))
                    throw new InvalidDataException("保存形式のバージョンがありません。");
                if (number != FormatVersion)
                    throw new NotSupportedException($"保存形式のバージョン {number} には対応していません。");

                if (archive.Entries.Count != 2)
                    throw new InvalidDataException("セーブ内のファイル構成が無効です。");
                var saved = root.Deserialize<SaveDocument>(JsonOptions);
                byte[] mapPng = ReadEntry(archive, MapEntryName);
                ValidatePng(mapPng);
                return new LoadedGameSave(GameInfo.RestoreSaveSnapshot(saved.Snapshot), mapPng, saved.ShowStationNames);
            }
            catch (JsonException error)
            {
                throw new InvalidDataException("ゲーム状態のJSONが壊れています。", error);
            }
            catch (ArgumentException error)
            {
                throw new InvalidDataException("保存された状態や参照が無効です。", error);
            }
        }

        private static string SavePath(string path)
        {
            string fullPath = Path.GetFullPath(path);
            if (!string.Equals(Path.GetExtension(fullPath), Extension, StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException($"セーブファイルの拡張子は {Extension} を指定してください。");
            return fullPath;
        }

        private static void WriteEntry(ZipArchive archive, string name, byte[] data)
        {
            using var stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open();
            stream.Write(data);
        }

        private static byte[] ReadEntry(ZipArchive archive, string name)
        {
            var matches = archive.Entries.Where(entry => entry.FullName == name).Take(2).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException($"セーブ内に {name} が1件必要です。");
            var entry = matches[0];
            ValidateEntryLength(entry.Length);
            byte[] bytes = new byte[(int)entry.Length];
            using var stream = entry.Open();
            try { stream.ReadExactly(bytes); }
            catch (EndOfStreamException error) { throw new InvalidDataException($"セーブ内の {name} が途中で途切れています。", error); }
            // ZipArchiveの読込は宣言長で止まるため、短く偽った長さもZIPのCRCで検出する。
            uint crc = uint.MaxValue;
            foreach (byte value in bytes) crc = ZipCrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
            if (~crc != entry.Crc32)
                throw new InvalidDataException($"セーブ内の {name} のチェックサムが一致しません。");
            return bytes;
        }

        private static uint[] BuildZipCrcTable()
        {
            const uint reflectedPolynomial = 0xEDB88320;
            var table = new uint[256];
            for (uint index = 0; index < table.Length; index++)
            {
                uint crc = index;
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : reflectedPolynomial);
                table[index] = crc;
            }
            return table;
        }

        private static void ValidateEntryLength(long length)
        {
            if (length <= 0 || length > MaxEntryBytes)
                throw new InvalidDataException("セーブ内のファイルのサイズが有効範囲外です。");
        }

        private static void ValidatePng(byte[] mapPng)
        {
            ValidateEntryLength(mapPng.Length);
            if (!mapPng.AsSpan().StartsWith(PngSignature))
                throw new InvalidDataException("セーブの地図がPNG形式ではありません。");
        }

        private static void TryDeleteTemporaryFile(string path)
        {
            // 一時ファイルの後片付けに失敗しても、元の保存エラーを呼出元へ伝える。
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
