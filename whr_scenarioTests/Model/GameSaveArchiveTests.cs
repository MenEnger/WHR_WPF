using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using whr_wpf.Util;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class GameSaveArchiveTests
    {
        private static readonly byte[] MapPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAAD0lEQVR4AQEEAPv/AP8AAAMBAQCNHeWCAAAAAElFTkSuQmCC");

        [TestMethod]
        public void PathAndStreamSavesShareTheSameFormatAndKeepCallerStreamsOpen()
        {
            using var files = new ScenarioFiles();
            var game = Start(files);
            game.NextWeek();
            game.Maps = 2;
            game.stations[0].MapNumber = 2;
            string path = SavePath(files);
            GameSaveArchive.Write(path, game, [MapPng, MapPng], 2, false);
            var expectedJson = ReadStateJson(path);

            LoadedGameSave pathResult;
            using (var fromFile = File.OpenRead(path))
            {
                pathResult = GameSaveArchive.ReadFromStream(fromFile);
                Assert.IsTrue(fromFile.CanRead);
            }
            using var toMemory = new MemoryStream();
            GameSaveArchive.WriteToStream(toMemory, game, [MapPng, MapPng], 2, false);
            Assert.IsTrue(toMemory.CanWrite);
            File.WriteAllBytes(path, toMemory.ToArray());
            Assert.IsTrue(JsonNode.DeepEquals(expectedJson, ReadStateJson(path)));

            var memoryResult = GameSaveArchive.Read(path);
            foreach (var result in new[] { pathResult, memoryResult })
            {
                Assert.AreEqual(2, result.ActiveMapNumber);
                Assert.IsFalse(result.ShowStationNames);
                Assert.AreEqual(2, result.Game.stations[0].MapNumber);
                Assert.AreEqual(game.CaptureRandomState(), result.Game.CaptureRandomState());
                Assert.AreEqual((game.Week, game.Money), (result.Game.Week, result.Game.Money));
                CollectionAssert.AreEqual(MapPng, result.MapImages[1]);
            }
        }

        [TestMethod]
        public void StreamFailuresKeepCallerStreamsOpenAndInvalidStateIsNotWritten()
        {
            using var files = new ScenarioFiles();
            var game = Start(files);
            using var toMemory = new MemoryStream();
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.WriteToStream(toMemory, game, [], 1, true));
            Assert.AreEqual(0L, toMemory.Length);
            Assert.IsTrue(toMemory.CanWrite);

            GameSaveArchive.WriteToStream(toMemory, game, [MapPng], 1, true);
            var original = toMemory.ToArray();
            toMemory.Position = 0;
            Assert.ThrowsException<ArgumentException>(() => GameSaveArchive.WriteToStream(toMemory, game, [MapPng], 1, true));
            CollectionAssert.AreEqual(original, toMemory.ToArray());

            using var invalid = new MemoryStream([1, 2, 3]);
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.ReadFromStream(invalid));
            Assert.IsTrue(invalid.CanRead);
        }

        [TestMethod]
        public void ArchiveRoundTripsAndReplacesThePreviousSaveWithoutScenarioFiles()
        {
            using var source = new ScenarioFiles();
            using var target = new ScenarioFiles();
            var game = Start(source);
            string path = SavePath(target);
            GameSaveArchive.Write(path, game, [MapPng], 1, showStationNames: true);
            game.NextWeek();
            GameSaveArchive.Write(path, game, [MapPng], 1, showStationNames: false);
            var state = ReadStateJson(path);
            Assert.AreEqual(2, state["formatVersion"]!.GetValue<int>());
            Assert.AreEqual(1, state["snapshot"]!["scenario"]!["mapInfoPositions"]!.AsArray().Count);
            using (var archive = ZipFile.OpenRead(path))
                CollectionAssert.AreEqual(new[] { "state.json", "map1.png" }, archive.Entries.Select(entry => entry.FullName).ToArray());
            File.Delete(Path.Combine(source.DirectoryPath, "index.mod"));
            File.Delete(Path.Combine(source.DirectoryPath, "map.bmp"));

            var loaded = GameSaveArchive.Read(path);

            Assert.IsTrue(loaded.Game.HasStarted);
            Assert.IsFalse(loaded.ShowStationNames);
            Assert.AreEqual((game.Week, game.Money), (loaded.Game.Week, loaded.Game.Money));
            Assert.AreEqual(game.CaptureRandomState(), loaded.Game.CaptureRandomState());
            Assert.AreEqual(1, loaded.ActiveMapNumber);
            CollectionAssert.AreEqual(MapPng, loaded.MapImages.Single());
            Assert.AreSame(loaded.Game.stations[0], loaded.Game.lines.Single().Start);
            Assert.AreEqual(0, Directory.GetFiles(target.DirectoryPath, ".whr-save-*.tmp").Length);
        }

        [DataTestMethod]
        [DataRow(1)]
        [DataRow(3)]
        public void RefusesOtherVersionsBeforeReadingCurrentFields(int version)
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes($"{{\"formatVersion\":{version}}}")));
            byte[] original = File.ReadAllBytes(path);

            var error = Assert.ThrowsException<NotSupportedException>(() => GameSaveArchive.Read(path));
            StringAssert.Contains(error.Message, version.ToString());
            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
        }

        [TestMethod]
        public void VersionTwoRestoresAllMapsAndStationNumbersAndProtectsAgainstASingleMapWrite()
        {
            using var files = new ScenarioFiles();
            var game = Start(files);
            game.Maps = 2;
            game.stations[0].MapNumber = 2;
            byte[] second = (byte[])MapPng.Clone();
            string path = SavePath(files);
            GameSaveArchive.Write(path, game, [MapPng, second], 2, showStationNames: false);
            byte[] original = File.ReadAllBytes(path);

            var saved = GameSaveArchive.Read(path);
            Assert.AreEqual(2, saved.ActiveMapNumber);
            Assert.AreEqual(2, saved.Game.Maps);
            Assert.IsFalse(saved.ShowStationNames);
            CollectionAssert.AreEqual(new[] { 2, 0 }, saved.Game.stations.Select(station => station.MapNumber).ToArray());
            CollectionAssert.AreEqual(second, saved.MapImages[1]);
            Assert.AreSame(saved.Game.stations[0], saved.Game.lines.Single().Start);
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Write(path, game, [MapPng], 1, true));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Write(path, game, [MapPng, [1]], 2, true));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
        }

        [TestMethod]
        public void VersionTwoRejectsInvalidMapsAndMissingNumberedImages()
        {
            using var files = new ScenarioFiles();
            var game = Start(files);
            game.Maps = 2;
            string path = SavePath(files);
            GameSaveArchive.Write(path, game, [MapPng, MapPng], 2, showStationNames: true);
            var state = ReadStateJson(path);
            state["activeMapNumber"] = 3;
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(state.ToJsonString())),
                ("map1.png", MapPng), ("map2.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));

            state["activeMapNumber"] = 2;
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(state.ToJsonString())),
                ("map1.png", MapPng), ("map1.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));

            Assert.IsTrue(state["snapshot"]!["stations"]![0]!.AsObject().Remove("mapNumber"));
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(state.ToJsonString())),
                ("map1.png", MapPng), ("map2.png", MapPng));
            var failure = Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
            StringAssert.Contains(failure.Message, "JSON");

            state["snapshot"]!["stations"]![0]!["mapNumber"] = 0;
            var scenario = state["snapshot"]!["scenario"]!;
            scenario["mapInfoPositions"] = new JsonArray();
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(state.ToJsonString())),
                ("map1.png", MapPng), ("map2.png", MapPng));
            StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path)).Message, "表示位置");

            scenario["maps"] = 17;
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(state.ToJsonString())));
            StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path)).Message, "マップ数");
        }

        [TestMethod]
        public void DeclaredCombinedLengthIsCheckedBeforeOpeningIndividualImages()
        {
            using var files = new ScenarioFiles();
            var game = Start(files);
            game.Maps = 2;
            string path = SavePath(files);
            GameSaveArchive.Write(path, game, [MapPng, MapPng], 2, showStationNames: true);
            var bytes = File.ReadAllBytes(path);
            SetDeclaredEntryLength(bytes, "map1.png", 64 * 1024 * 1024);
            SetDeclaredEntryLength(bytes, "map2.png", 64 * 1024 * 1024);
            File.WriteAllBytes(path, bytes);

            var error = Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
            StringAssert.Contains(error.Message, "全体の展開サイズ");
        }

        [TestMethod]
        public void SharedCityCountsOnceAtStartAndBothMapsAdvanceTheSameAfterResume()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("version:3", "version:3\nmap:2");
            files.ReplaceProperty("infoh:0", "infoh:1,4");
            File.WriteAllText(Path.Combine(files.DirectoryPath, "town.csv"),
                "同名,1,1,10,20,50,10\n同名,2,1,30,40,900,20\n別の都市,2,1,50,60,100,20\n");
            var game = Start(files);
            Assert.AreEqual(600, game.Ap);
            CollectionAssert.AreEqual(new[] { 100, 1800, 200 }, game.stations.Select(station => station.Population).ToArray());
            var snapshotCopy = GameInfo.RestoreSaveSnapshot(game.CaptureSaveSnapshot());
            CollectionAssert.AreEqual(new[] { 1, 2, 2 }, snapshotCopy.stations.Select(station => station.MapNumber).ToArray());
            CollectionAssert.AreEqual(new[] { InfoPosiEnum.TopLeft, InfoPosiEnum.BottomRight }, snapshotCopy.MapInfoPositions);
            game.Month = 12;
            game.Week = 4;
            string path = SavePath(files);
            GameSaveArchive.Write(path, game, [MapPng, MapPng], 2, showStationNames: true);
            var resumed = GameSaveArchive.Read(path).Game;
            CollectionAssert.AreEqual(new[] { InfoPosiEnum.TopLeft, InfoPosiEnum.BottomRight }, resumed.MapInfoPositions);

            game.NextWeek();
            resumed.NextWeek();
            Assert.AreEqual(game.Ap, resumed.Ap);
            CollectionAssert.AreEqual(game.stations.Select(station => station.Population).ToArray(),
                resumed.stations.Select(station => station.Population).ToArray());
            Assert.AreEqual(game.stations[0].Population, game.stations[1].Population);
            Assert.AreEqual(game.CaptureRandomState(), resumed.CaptureRandomState());
        }

        [TestMethod]
        public void RejectsMissingFieldsAndInvalidModelReferencesInOtherwiseReadableArchives()
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            GameSaveArchive.Write(path, Start(files), [MapPng], 1, showStationNames: true);
            var json = ReadStateJson(path);

            var play = json["snapshot"]!["play"]!.AsObject();
            Assert.IsTrue(play.Remove("outlay"));
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map1.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));

            play["outlay"] = 0;
            json["snapshot"]!["lines"]![0]!["start"] = 900;
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map1.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
        }

        [DataTestMethod]
        [DataRow("assignedUnits", -1, true)]
        [DataRow("dailyTrips", -1, true)]
        [DataRow("dailyTrips", 3, false)]
        [DataRow("dailyTrips", 3, true)]
        public void RejectsInvalidServiceAllocationInOtherwiseReadableArchive(string field, int value, bool exists)
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            GameSaveArchive.Write(path, Start(files), [MapPng], 1, showStationNames: true);
            Assert.IsTrue(GameSaveArchive.Read(path).Game.HasStarted);
            var json = ReadStateJson(path);
            var line = json["snapshot"]!["lines"]![0]!;
            line["isExist"] = exists;
            line["isSuspended"] = !exists;
            line["composition"] = null;
            line["assignedUnits"] = 0;
            line["dailyTrips"] = 0;
            line[field] = value;
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map1.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void RejectsPositiveAssignmentToClosedTrackEvenWithRegisteredComposition(bool through)
        {
            using var files = new ScenarioFiles();
            var (game, train) = StartWithOperationalStock(files);
            var line = game.lines.Single();
            var service = game.diagrams.Single();
            if (through) service.SettingComposition(train, 3, game);
            else line.ApplyServiceSetting(line.PreviewServiceSetting(train, 3, game), game);
            var snapshot = game.CaptureSaveSnapshot();
            snapshot.Lines[0] = snapshot.Lines[0] with { IsExist = false, IsSuspended = true };
            Assert.ThrowsException<ArgumentException>(() => GameInfo.RestoreSaveSnapshot(snapshot));
        }

        [TestMethod]
        public void ZeroTripsWithAssignedStockCanStillBeRestored()
        {
            using var files = new ScenarioFiles();
            var (game, train) = StartWithOperationalStock(files);
            var line = game.lines.Single();
            line.ApplyServiceSetting(line.PreviewServiceSetting(train, 3, game), game);
            var snapshot = game.CaptureSaveSnapshot();
            // 貨物を優先する戦時の減便では、編成を保持して本数だけが0になることがある。
            snapshot.Lines[0] = snapshot.Lines[0] with { DailyTrips = 0 };
            var restored = GameInfo.RestoreSaveSnapshot(snapshot).lines.Single();
            Assert.IsNotNull(restored.useComposition);
            Assert.AreEqual((0, line.useCompositionNum), (restored.runningPerDay, restored.useCompositionNum));
        }

        [DataTestMethod]
        [DataRow("generatorState")]
        [DataRow("twentyYearPhase")]
        public void RejectsMissingRandomStateProperties(string property)
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            GameSaveArchive.Write(path, Start(files), [MapPng], 1, showStationNames: true);
            var json = ReadStateJson(path);
            Assert.IsTrue(json["snapshot"]!["play"]!["random"]!.AsObject().Remove(property));
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map1.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
        }

        [TestMethod]
        public void RejectsNonArchivesAndDuplicateEntries()
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            File.WriteAllText(path, "壊れたセーブ");
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
            byte[] state = Encoding.UTF8.GetBytes("""{"formatVersion":2}""");
            WriteZip(path, ("state.json", state), ("state.json", state), ("map1.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
        }

        [DataTestMethod]
        [DataRow(1, "チェックサムが一致しません")]
        [DataRow(64 * 1024 * 1024, "途中で途切れています")]
        [DataRow(64 * 1024 * 1024 + 1, "サイズが有効範囲外")]
        public void DeclaredZipLengthMustMatchDecodedDataAndStayWithinLimit(int declaredLength, string diagnostic)
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes("""{"formatVersion":2}""")), ("map1.png", MapPng));
            var bytes = File.ReadAllBytes(path);
            SetDeclaredEntryLength(bytes, "state.json", declaredLength);
            File.WriteAllBytes(path, bytes);

            var failure = Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
            StringAssert.Contains(failure.Message, diagnostic);
        }

        [TestMethod]
        public void FailedSaveLeavesExistingFileAndLegacyDataUntouched()
        {
            using var files = new ScenarioFiles();
            var game = Start(files);
            string path = SavePath(files);
            string legacy = Path.Combine(files.DirectoryPath, "SAVE.DAT");
            byte[] original = [1, 2, 3, 4];
            File.WriteAllBytes(path, original);
            File.WriteAllBytes(legacy, original);

            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Write(path, game, [[1]], 1, showStationNames: true));
            Assert.ThrowsException<NotSupportedException>(() => GameSaveArchive.Read(legacy));
            Assert.ThrowsException<NotSupportedException>(() => GameSaveArchive.Write(legacy, game, [MapPng], 1, showStationNames: true));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(legacy));
            Assert.AreEqual(0, Directory.GetFiles(files.DirectoryPath, ".whr-save-*.tmp").Length);
        }

        [TestMethod]
        public void WindowsReplaceFailurePreservesThePreviousSaveAndRemovesTheTemporaryFile()
        {
            if (!OperatingSystem.IsWindows()) Assert.Inconclusive("共有拒否による置換失敗のWindows回帰試験。");
            using var files = new ScenarioFiles();
            var game = Start(files);
            string path = SavePath(files);
            GameSaveArchive.Write(path, game, [MapPng], 1, showStationNames: true);
            byte[] original = File.ReadAllBytes(path);
            game.NextWeek();

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Exception? failure = null;
                try { GameSaveArchive.Write(path, game, [MapPng], 1, showStationNames: false); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { failure = error; }
                Assert.IsNotNull(failure);
            }

            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
            Assert.AreEqual(0, Directory.GetFiles(files.DirectoryPath, ".whr-save-*.tmp").Length);
        }

        private static string SavePath(ScenarioFiles files) => Path.Combine(files.DirectoryPath, "記録" + GameSaveArchive.Extension);

        [TestMethod]
        public void SaveRestoreAcceptsTheFleetLimitAndRejectsOneUnitAboveIt()
        {
            using var files = new ScenarioFiles();
            var (game, train) = StartWithOperationalStock(files);
            var line = game.lines.Single();
            line.ApplyServiceSetting(line.PreviewServiceSetting(train, 1, game), game);
            var snapshot = game.CaptureSaveSnapshot();
            int index = game.compositions.FindIndex(item => ReferenceEquals(item, train));
            int limit = int.MaxValue - line.useCompositionNum;
            snapshot.Compositions[index] = snapshot.Compositions[index] with { HeldUnits = limit };
            var restored = GameInfo.RestoreSaveSnapshot(snapshot);
            Assert.AreEqual(limit, restored.compositions[index].HeldUnits);
            restored.lines.Single().ReduceOrRemoveLane(restored);
            Assert.AreEqual(int.MaxValue, restored.compositions[index].HeldUnits);

            string path = SavePath(files);
            GameSaveArchive.Write(path, game, [MapPng], 1, showStationNames: true);
            var json = ReadStateJson(path);
            json["snapshot"]!["compositions"]![index]!["heldUnits"] = limit + 1;
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map1.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
        }

        private static void SetDeclaredEntryLength(byte[] bytes, string entryName, int declaredLength)
        {
            // テスト用のコメントなしZIPから、中央ディレクトリ内の該当項目の宣言長を書き換える。
            int offset = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(bytes.Length - 6));
            while (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset)) == 0x02014b50)
            {
                int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 28));
                int extraLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 30));
                int commentLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 32));
                if (Encoding.UTF8.GetString(bytes, offset + 46, nameLength) == entryName)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset + 24), declaredLength);
                    return;
                }
                offset += 46 + nameLength + extraLength + commentLength;
            }
            Assert.Fail($"セーブのZIP項目がありません: {entryName}");
        }

        private static JsonNode ReadStateJson(string path)
        {
            using var archive = ZipFile.OpenRead(path);
            using var entry = archive.GetEntry("state.json")!.Open();
            return JsonNode.Parse(entry)!;
        }

        private static GameInfo Start(ScenarioFiles files)
        {
            var game = ScenerioLoadUtil.LoadFile(files.DirectoryPath);
            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single());
            return game;
        }

        private static (GameInfo Game, IComposition Train) StartWithOperationalStock(ScenarioFiles files)
        {
            var game = Start(files);
            game.Money += 1_000_000;
            game.lines.Single().Construct(60, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            var train = CurrentBehaviorFixture.Stock(game);
            train.Power = PowerEnum.Diesel;
            return (game, train);
        }

        private static void WriteZip(string path, params (string Name, byte[] Data)[] entries)
        {
            using var file = File.Create(path);
            using var archive = new ZipArchive(file, ZipArchiveMode.Create);
            foreach (var entry in entries)
            {
                using var stream = archive.CreateEntry(entry.Name).Open();
                stream.Write(entry.Data);
            }
        }
    }
}
