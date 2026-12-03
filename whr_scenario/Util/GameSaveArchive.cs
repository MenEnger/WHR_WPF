using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using whr_wpf.Model;

namespace whr_wpf.Util
{
    public sealed record LoadedGameSave(GameInfo Game, byte[] MapPng, bool ShowStationNames)
    {
        public IReadOnlyList<byte[]> AdditionalMapPng { get; init; } = [];
        public int ActiveMapNumber { get; init; } = 1;
    }

    public static class GameSaveArchive
    {
        public const string Extension = ".whrsave";

        private const int FormatVersion = 1;
        private const int MultipleMapsFormatVersion = 2;
        private const string StateEntryName = "state.json";
        private const string MapEntryName = "map.png";
        private const int MaxEntryBytes = 64 * 1024 * 1024;
        private const long MaxArchiveDataBytes = 2L * MaxEntryBytes;
        private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
        private static readonly uint[] ZipCrcTable = BuildZipCrcTable();
        private static readonly JsonSerializerOptions SingleMapJson = CreateJsonOptions(includeMapLayout: false);
        private static readonly JsonSerializerOptions MultiMapJson = CreateJsonOptions(includeMapLayout: true);

        private static JsonSerializerOptions CreateJsonOptions(bool includeMapLayout) => new()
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
                        if (type.Type == typeof(GameRandomState))
                        {
                            foreach (var property in type.Properties) property.IsRequired = true;
                        }
                        string layoutProperty = type.Type == typeof(SaveStation) ? "mapNumber"
                            : type.Type == typeof(SaveScenario) ? "mapInfoPositions" : null;
                        if (layoutProperty != null)
                        {
                            // 単図形式の内容は従来どおり。複数図形式では0の所属も必ず記録する。
                            var property = type.Properties.Single(item => item.Name == layoutProperty);
                            if (includeMapLayout) property.IsRequired = true;
                            else type.Properties.Remove(property);
                        }
                    },
                },
            },
        };

        private sealed record SaveDocument(int FormatVersion, bool ShowStationNames, GameSaveSnapshot Snapshot);
        private sealed record MultiMapDocument(int FormatVersion, bool ShowStationNames, GameSaveSnapshot Snapshot,
            int ActiveMapNumber);

        public static void Write(string path, GameInfo game, byte[] mapPng, bool showStationNames)
        {
            string destination = SavePath(path);
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(mapPng);
            if (game.Maps > 1) throw new InvalidDataException("複数マップすべての画像が必要です。");
            ValidatePng(mapPng);
            byte[] state = JsonSerializer.SerializeToUtf8Bytes(
                new SaveDocument(FormatVersion, showStationNames, game.CaptureSaveSnapshot()), SingleMapJson);
            ValidateEntryLength(state.Length);
            WriteArchive(destination, state, [mapPng]);
        }

        public static void WriteMultipleMaps(string path, GameInfo game, IReadOnlyList<byte[]> mapPng,
            int activeMapNumber, bool showStationNames)
        {
            string destination = SavePath(path);
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(mapPng);
            ValidateMapCount(game.Maps, activeMapNumber);
            if (mapPng.Count != game.Maps) throw new InvalidDataException("複数マップすべての画像が必要です。");
            foreach (var image in mapPng) ValidatePng(image);

            var snapshot = game.CaptureSaveSnapshot();
            ValidateMapLayout(snapshot);
            byte[] state = JsonSerializer.SerializeToUtf8Bytes(
                new MultiMapDocument(MultipleMapsFormatVersion, showStationNames, snapshot, activeMapNumber), MultiMapJson);
            ValidateEntryLength(state.Length);
            ValidateTotalLength(state.LongLength + mapPng.Sum(image => image.LongLength));
            WriteArchive(destination, state, mapPng);
        }

        private static void WriteArchive(string destination, byte[] state, IReadOnlyList<byte[]> mapPng)
        {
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
                        for (int i = 0; i < mapPng.Count; i++)
                            WriteEntry(archive, mapPng.Count == 1 ? MapEntryName : NumberedMapName(i + 1), mapPng[i]);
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
                return number switch
                {
                    FormatVersion => ReadSingleMap(archive, root),
                    MultipleMapsFormatVersion => ReadMultipleMaps(archive, root),
                    _ => throw new NotSupportedException($"保存形式のバージョン {number} には対応していません。"),
                };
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

        private static LoadedGameSave ReadSingleMap(ZipArchive archive, JsonElement root)
        {
            if (archive.Entries.Count != 2)
                throw new InvalidDataException("セーブ内のファイル構成が無効です。");
            var saved = root.Deserialize<SaveDocument>(SingleMapJson);
            byte[] mapPng = ReadEntry(archive, MapEntryName);
            ValidatePng(mapPng);
            var game = GameInfo.RestoreSaveSnapshot(saved.Snapshot);
            game.Maps = 1;
            return new LoadedGameSave(game, mapPng, saved.ShowStationNames);
        }

        private static LoadedGameSave ReadMultipleMaps(ZipArchive archive, JsonElement root)
        {
            var saved = root.Deserialize<MultiMapDocument>(MultiMapJson);
            int count = saved.Snapshot?.Scenario?.Maps ?? 0;
            ValidateMapCount(count, saved.ActiveMapNumber);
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
            return new LoadedGameSave(game, maps[0], saved.ShowStationNames)
            {
                AdditionalMapPng = maps[1..],
                ActiveMapNumber = saved.ActiveMapNumber,
            };
        }

        private static string NumberedMapName(int number) => $"map{number}.png";

        private static void ValidateMapCount(int count, int activeMap)
        {
            if (count < 2 || count > ScenerioLoadUtil.MaximumMapCount || activeMap < 1 || activeMap > count)
                throw new InvalidDataException("セーブのマップ数または表示番号が無効です。");
        }

        private static void ValidateMapLayout(GameSaveSnapshot snapshot)
        {
            int count = snapshot.Scenario.Maps;
            var positions = snapshot.Scenario.MapInfoPositions;
            if ((positions.Length != 0 && positions.Length != count)
                || snapshot.Stations.Any(station => station.MapNumber < 0 || station.MapNumber > count))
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
