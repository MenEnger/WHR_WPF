using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using whr_wpf.Model;

namespace whr_wpf.Util
{
    public sealed record LoadedGameSave(GameInfo Game, IReadOnlyList<byte[]> MapImages,
        int ActiveMapNumber, bool ShowStationNames);

    public static partial class GameSaveArchive
    {
        public const string Extension = ".whrsave";

        private const int FormatVersion = 2;
        private const string StateEntryName = "state.json";
        private const int MaxEntryBytes = 64 * 1024 * 1024;
        private const long MaxArchiveDataBytes = 2L * MaxEntryBytes;
        private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
        private static readonly uint[] ZipCrcTable = BuildZipCrcTable();
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectRequiredConstructorParameters = true,
            TypeInfoResolver = SaveJsonContext.Default.WithAddedModifier(SetRequiredMembers),
        };
        private static readonly JsonTypeInfo<SaveDocument> SaveType =
            (JsonTypeInfo<SaveDocument>)JsonOptions.GetTypeInfo(typeof(SaveDocument));

        private sealed record SaveDocument(int FormatVersion, bool ShowStationNames, GameSaveSnapshot Snapshot,
            int ActiveMapNumber);

        [JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
        [JsonSerializable(typeof(SaveDocument))]
        private sealed partial class SaveJsonContext : JsonSerializerContext;

        private static void SetRequiredMembers(JsonTypeInfo type)
        {
            // 既存形式では乱数状態の全項目と地図の所属・配置を必須とする。
            if (type.Type == typeof(GameRandomState))
            {
                foreach (var property in type.Properties) property.IsRequired = true;
            }
            string layoutProperty = type.Type == typeof(SaveStation) ? "mapNumber"
                : type.Type == typeof(SaveScenario) ? "mapInfoPositions" : null;
            if (layoutProperty != null)
                type.Properties.Single(property => property.Name == layoutProperty).IsRequired = true;
        }

        public static void Write(string path, GameInfo game, IReadOnlyList<byte[]> mapImages,
            int activeMapNumber, bool showStationNames)
        {
            string destination = SavePath(path);
            byte[] state = PrepareState(game, mapImages, activeMapNumber, showStationNames);
            WriteFileAtomically(destination, state, mapImages);
        }

        /// <summary>空の出力先にセーブを書き込み、呼び出し側のストリームは開いたままにする。</summary>
        public static void WriteToStream(Stream destination, GameInfo game, IReadOnlyList<byte[]> mapImages,
            int activeMapNumber, bool showStationNames)
        {
            ArgumentNullException.ThrowIfNull(destination);
            if (!destination.CanWrite) throw new ArgumentException("書き込み可能なストリームが必要です。", nameof(destination));
            if (destination.CanSeek && (destination.Position != 0 || destination.Length != 0))
                throw new ArgumentException("空の出力先を指定してください。", nameof(destination));
            byte[] state = PrepareState(game, mapImages, activeMapNumber, showStationNames);
            WriteArchive(destination, state, mapImages);
        }

        private static byte[] PrepareState(GameInfo game, IReadOnlyList<byte[]> mapImages,
            int activeMapNumber, bool showStationNames)
        {
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(mapImages);
            ValidateMapCount(game.Maps, activeMapNumber);
            if (mapImages.Count != game.Maps) throw new InvalidDataException("すべてのマップ画像が必要です。");
            foreach (var image in mapImages) ValidatePng(image);

            var snapshot = game.CaptureSaveSnapshot();
            if (snapshot.Scenario.MapInfoPositions.Length == 0)
                snapshot = snapshot with { Scenario = snapshot.Scenario with
                {
                    MapInfoPositions = Enumerable.Repeat(snapshot.Scenario.InfoPosition, game.Maps).ToArray(),
                } };
            ValidateMapLayout(snapshot);
            byte[] state = JsonSerializer.SerializeToUtf8Bytes(
                new SaveDocument(FormatVersion, showStationNames, snapshot, activeMapNumber), SaveType);
            ValidateEntryLength(state.Length);
            ValidateTotalLength(state.LongLength + mapImages.Sum(image => image.LongLength));
            return state;
        }

        private static void WriteFileAtomically(string destination, byte[] state, IReadOnlyList<byte[]> mapImages)
        {
            // 同じフォルダーでZIPを完成させてから、保存先を1回だけ置き換える。
            string temporary = Path.Combine(Path.GetDirectoryName(destination), $".whr-save-{Guid.NewGuid():N}.tmp");
            bool ownsTemporaryFile = false;
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    ownsTemporaryFile = true;
                    WriteArchive(file, state, mapImages);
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

        private static void WriteArchive(Stream destination, byte[] state, IReadOnlyList<byte[]> mapImages)
        {
            using var archive = new ZipArchive(destination, ZipArchiveMode.Create, leaveOpen: true);
            WriteEntry(archive, StateEntryName, state);
            for (int i = 0; i < mapImages.Count; i++)
                WriteEntry(archive, NumberedMapName(i + 1), mapImages[i]);
        }

        public static LoadedGameSave Read(string path)
        {
            using var file = File.OpenRead(SavePath(path));
            return ReadFromStream(file);
        }

        /// <summary>シーク可能なセーブを読み込み、呼び出し側のストリームは開いたままにする。</summary>
        public static LoadedGameSave ReadFromStream(Stream source)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (!source.CanRead || !source.CanSeek)
                throw new ArgumentException("読み込みとシークが可能なストリームが必要です。", nameof(source));
            using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true);
            try
            {
                using var document = JsonDocument.Parse(ReadEntry(archive, StateEntryName));
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("formatVersion", out var version)
                    || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number))
                    throw new InvalidDataException("保存形式のバージョンがありません。");
                if (number != FormatVersion)
                    throw new NotSupportedException($"保存形式のバージョン {number} には対応していません。");
                return ReadGame(archive, root);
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

        private static LoadedGameSave ReadGame(ZipArchive archive, JsonElement root)
        {
            var saved = root.Deserialize(SaveType);
            int count = saved.Snapshot?.Scenario?.Maps ?? 0;
            ValidateMapCount(count, saved.ActiveMapNumber);
            ValidateMapLayout(saved.Snapshot);
            if (archive.Entries.Count != count + 1)
                throw new InvalidDataException("セーブ内のファイル構成が無効です。");
            long totalLength = 0;
            foreach (var entry in archive.Entries)
            {
                ValidateEntryLength(entry.Length);
                totalLength += entry.Length;
            }
            ValidateTotalLength(totalLength);
            var maps = new byte[count][];
            for (int i = 0; i < count; i++)
            {
                maps[i] = ReadEntry(archive, NumberedMapName(i + 1));
                ValidatePng(maps[i]);
            }
            var game = GameInfo.RestoreSaveSnapshot(saved.Snapshot);
            return new LoadedGameSave(game, maps, saved.ActiveMapNumber, saved.ShowStationNames);
        }

        private static string NumberedMapName(int number) => $"map{number}.png";

        private static void ValidateMapCount(int count, int activeMap)
        {
            if (count < 1 || count > ScenerioLoadUtil.MaximumMapCount || activeMap < 1 || activeMap > count)
                throw new InvalidDataException("セーブのマップ数または表示番号が無効です。");
        }

        private static void ValidateMapLayout(GameSaveSnapshot snapshot)
        {
            int count = snapshot.Scenario.Maps;
            var positions = snapshot.Scenario.MapInfoPositions;
            if (positions == null || positions.Length != count || snapshot.Stations == null
                || snapshot.Stations.Any(station => station == null || station.MapNumber < 0 || station.MapNumber > count))
                throw new InvalidDataException("セーブの駅の所属または情報の表示位置が無効です。");
        }

        private static void ValidateTotalLength(long length)
        {
            if (length > MaxArchiveDataBytes) throw new InvalidDataException("セーブ全体の展開サイズが上限を超えています。");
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
            if (mapPng == null) throw new InvalidDataException("セーブに必要な地図画像がありません。");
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
