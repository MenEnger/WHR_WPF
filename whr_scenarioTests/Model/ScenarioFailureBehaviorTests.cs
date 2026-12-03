using System.IO;
using whr_wpf.Util;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ScenarioFailureBehaviorTests
    {
        [DataTestMethod]
        [DataRow("town.csv")]
        [DataRow("line.csv")]
        [DataRow("longway.csv")]
        [DataRow("diagram.csv")]
        public void CsvNumericFailureStopsAtTheFirstInvalidFile(string file)
        {
            using var files = new ScenarioFiles();
            var path = Path.Combine(files.DirectoryPath, file);
            var content = File.ReadAllText(path);
            var row = content.Split('\n')[0].Split(',');
            var column = file switch { "town.csv" => 5, "line.csv" => 4, "longway.csv" => 0, _ => 1 };
            row[column] = "invalid";
            File.WriteAllText(path, string.Join(',', row) + "\n");
            var error = Assert.ThrowsException<ScenarioReadException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath));
            Assert.AreEqual(ScenarioReadError.InvalidNumber, error.Error);
            Assert.AreEqual(path, error.FilePath);
            Assert.IsInstanceOfType<FormatException>(error.InnerException);
        }

        [TestMethod]
        public void CsvFailurePrecedesModeFailure()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("money:5000", "money:invalid");
            File.Delete(Path.Combine(files.DirectoryPath, "town.csv"));
            var error = Assert.ThrowsException<ScenarioReadException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath));
            Assert.AreEqual(ScenarioReadError.FileNotFound, error.Error);
            Assert.AreEqual(ScenarioReadStage.Stations, error.Stage);
            Assert.IsInstanceOfType<FileNotFoundException>(error.InnerException);
        }

        [TestMethod]
        public void ModeFailureOccursAfterMapPreparation()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("money:5000", "money:invalid");
            var preparations = 0;
            var error = Assert.ThrowsException<ScenarioReadException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath, _ => preparations++));
            Assert.AreEqual(ScenarioReadError.InvalidNumber, error.Error);
            Assert.AreEqual(ScenarioReadStage.Modes, error.Stage);
            Assert.IsInstanceOfType<FormatException>(error.InnerException);
            Assert.AreEqual(1, preparations);
        }

        [TestMethod]
        public void MapCallbackFailureIsPassedThroughAndStopsCsvParsing()
        {
            using var files = new ScenarioFiles();
            File.Delete(Path.Combine(files.DirectoryPath, "town.csv"));
            var failure = new IOException("呼び出し側の画像読込エラー");
            var error = Assert.ThrowsException<IOException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath, _ => throw failure));
            Assert.AreSame(failure, error);
        }

        [TestMethod]
        public void InjectedRandomIsInitializedBeforeMissingSettingsOrMapFailure()
        {
            using var files = new ScenarioFiles();
            var randomForCallback = new CountingRandom();
            var mapFailure = new IOException("地図を確保できません");
            var caught = Assert.ThrowsException<IOException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath, _ =>
            {
                Assert.AreEqual(4, randomForCallback.EconomyCalls);
                throw mapFailure;
            }, randomForCallback));
            Assert.AreSame(mapFailure, caught);
            Assert.AreEqual(4, randomForCallback.EconomyCalls);

            File.Delete(Path.Combine(files.DirectoryPath, "index.mod"));
            var randomForMissingFile = new CountingRandom();
            var missing = Assert.ThrowsException<ScenarioReadException>(() =>
                ScenerioLoadUtil.LoadFile(files.DirectoryPath, null!, randomForMissingFile));
            Assert.AreEqual(ScenarioReadStage.Settings, missing.Stage);
            Assert.AreEqual(4, randomForMissingFile.EconomyCalls);
        }

        [TestMethod]
        public void WarSettingReadFailurePrecedesVersionValidation()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("version:3", "version:0\nwarmode:aaa,1918,125");
            var error = Assert.ThrowsException<ScenarioReadException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath));
            Assert.AreEqual(ScenarioReadStage.Settings, error.Stage);
            Assert.AreEqual("warmode", error.PropertyName);
        }

        [TestMethod]
        public void InvalidStationReferencePrecedesLaterMalformedFieldsOnTheSameLine()
        {
            using var files = new ScenarioFiles();
            string path = Path.Combine(files.DirectoryPath, "line.csv");
            File.WriteAllText(path, "不正線,2,not-a-number,1,50,0\n");
            var error = Assert.ThrowsException<ScenarioReadException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath));
            Assert.AreEqual(ScenarioReadStage.Lines, error.Stage);
            Assert.AreEqual(ScenarioReadError.InvalidReference, error.Error);
            Assert.AreEqual(path, error.FilePath);
            Assert.IsInstanceOfType<ArgumentOutOfRangeException>(error.InnerException);
        }

        [DataTestMethod]
        [DataRow("town.csv", "不正駅,0,1,-1,invalid,100,5", "駅のx座標は0~980")]
        [DataRow("town.csv", "不正駅,0,1,20,685,invalid,5", "駅のy座標は0~684")]
        [DataRow("town.csv", "不正駅,0,1,20,20,-1,invalid", "駅周辺人口は0以上")]
        [DataRow("town.csv", "不正駅,0,1,20,20,100,256", "駅貨物の規模は0~255")]
        [DataRow("line.csv", "不正線,0,1,1,0,invalid", "距離は1~65535km")]
        public void ModelRangeFailuresKeepTheirCsvPositionAndException(string file, string invalidRow, string message)
        {
            using var files = new ScenarioFiles();
            File.WriteAllText(Path.Combine(files.DirectoryPath, file), invalidRow + "\n");
            File.Delete(Path.Combine(files.DirectoryPath, "longway.csv"));
            var error = Assert.ThrowsException<ArgumentException>(() => ScenerioLoadUtil.LoadFile(files.DirectoryPath));
            Assert.AreEqual(message, error.Message);
        }

        private sealed class CountingRandom : Random
        {
            public int EconomyCalls { get; private set; }

            public override int Next(int minValue, int maxValue)
            {
                if ((minValue, maxValue) == (0, 360)) EconomyCalls++;
                return minValue;
            }
        }
    }
}
