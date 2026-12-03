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
        public void ArchiveRoundTripsAndReplacesThePreviousSaveWithoutScenarioFiles()
        {
            using var source = new ScenarioFiles();
            using var target = new ScenarioFiles();
            var game = Start(source);
            string path = SavePath(target);
            GameSaveArchive.Write(path, game, MapPng, showStationNames: true);
            game.NextWeek();
            GameSaveArchive.Write(path, game, MapPng, showStationNames: false);
            File.Delete(Path.Combine(source.DirectoryPath, "index.mod"));
            File.Delete(Path.Combine(source.DirectoryPath, "map.bmp"));

            var loaded = GameSaveArchive.Read(path);

            Assert.IsTrue(loaded.Game.HasStarted);
            Assert.IsFalse(loaded.ShowStationNames);
            Assert.AreEqual((game.Week, game.Money), (loaded.Game.Week, loaded.Game.Money));
            Assert.AreEqual(game.CaptureRandomState(), loaded.Game.CaptureRandomState());
            CollectionAssert.AreEqual(MapPng, loaded.MapPng);
            Assert.AreSame(loaded.Game.stations[0], loaded.Game.lines.Single().Start);
            Assert.AreEqual(0, Directory.GetFiles(target.DirectoryPath, ".whr-save-*.tmp").Length);
        }

        [TestMethod]
        public void RefusesOtherVersionsBeforeReadingTheirMissingVersionOneFields()
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes("""{"formatVersion":2}""")));

            var error = Assert.ThrowsException<NotSupportedException>(() => GameSaveArchive.Read(path));
            StringAssert.Contains(error.Message, "2");
        }

        [TestMethod]
        public void RejectsMissingFieldsAndInvalidModelReferencesInOtherwiseReadableArchives()
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            GameSaveArchive.Write(path, Start(files), MapPng, showStationNames: true);
            var json = ReadStateJson(path);

            var play = json["snapshot"]!["play"]!.AsObject();
            Assert.IsTrue(play.Remove("outlay"));
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));

            play["outlay"] = 0;
            json["snapshot"]!["lines"]![0]!["start"] = 900;
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
        }

        [DataTestMethod]
        [DataRow("generatorState")]
        [DataRow("twentyYearPhase")]
        public void RejectsMissingRandomStateProperties(string property)
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            GameSaveArchive.Write(path, Start(files), MapPng, showStationNames: true);
            var json = ReadStateJson(path);
            Assert.IsTrue(json["snapshot"]!["play"]!["random"]!.AsObject().Remove(property));
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes(json.ToJsonString())), ("map.png", MapPng));
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
        }

        [TestMethod]
        public void RejectsNonArchivesAndDuplicateEntries()
        {
            using var files = new ScenarioFiles();
            string path = SavePath(files);
            File.WriteAllText(path, "壊れたセーブ");
            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Read(path));
            byte[] state = Encoding.UTF8.GetBytes("""{"formatVersion":1}""");
            WriteZip(path, ("state.json", state), ("state.json", state), ("map.png", MapPng));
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
            WriteZip(path, ("state.json", Encoding.UTF8.GetBytes("""{"formatVersion":1}""")), ("map.png", MapPng));
            var bytes = File.ReadAllBytes(path);
            // テストで作ったコメントなしZIPの中央ディレクトリ先頭の宣言サイズだけを書き換える。
            int directoryOffset = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(bytes.Length - 6));
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(directoryOffset + 24), declaredLength);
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

            Assert.ThrowsException<InvalidDataException>(() => GameSaveArchive.Write(path, game, [1], showStationNames: true));
            Assert.ThrowsException<NotSupportedException>(() => GameSaveArchive.Read(legacy));
            Assert.ThrowsException<NotSupportedException>(() => GameSaveArchive.Write(legacy, game, MapPng, showStationNames: true));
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
            GameSaveArchive.Write(path, game, MapPng, showStationNames: true);
            byte[] original = File.ReadAllBytes(path);
            game.NextWeek();

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Exception? failure = null;
                try { GameSaveArchive.Write(path, game, MapPng, showStationNames: false); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { failure = error; }
                Assert.IsNotNull(failure);
            }

            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
            Assert.AreEqual(0, Directory.GetFiles(files.DirectoryPath, ".whr-save-*.tmp").Length);
        }

        private static string SavePath(ScenarioFiles files) => Path.Combine(files.DirectoryPath, "記録" + GameSaveArchive.Extension);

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
