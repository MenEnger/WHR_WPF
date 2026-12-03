using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ScenarioModeInputTests
    {
        [TestMethod]
        public void GamesOwnTheirModeSettingsWhileSharingTheAssignedTrainWithinEachGame()
        {
            var first = UnstartedGame();
            var second = UnstartedGame();
            var train = new DefautltComposition
            {
                Name = "同名", BestSpeed = 60, CarCount = 8, Price = 100,
                Power = PowerEnum.Steam, Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi,
            };
            train.Release(5);
            var otherTrain = new DefautltComposition { Name = train.Name };
            var input = new Mode
            {
                Year = 1880, Money = 1_000_000, MYear = 1920, genkaiJoki = 60,
                goalTechDevelop = new() { [PowerEnum.Steam] = 40 },
                DefautltCompositions = [train, otherTrain],
                LineSettings = [new() { IsExist = true, LaneNum = 2, bestSpeed = 60,
                    Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, useComposition = train, runningPerDay = 10 }],
                KeitoDefaultSettings = [new() { useComposition = train, runningPerDay = 10 }],
            };
            foreach (var game in new[] { first, second })
            {
                var line = Line(game);
                var through = Through(game, line);
                game.InitializeScenarioModes([input]);
                Assert.ThrowsException<ArgumentException>(() => game.StartMode(input));
                game.StartMode(game.Modes.Single());
                var registered = game.compositions[0];
                Assert.AreSame(registered, game.SelectedMode.LineSettings.Single().useComposition);
                Assert.AreSame(registered, game.SelectedMode.KeitoDefaultSettings.Single().useComposition);
                Assert.AreSame(registered, line.useComposition);
                Assert.AreSame(registered, through.useComposition);
                Assert.AreNotSame(registered, game.compositions[1]);
                Assert.AreEqual((train.Name, 5), (registered.Name, registered.HeldUnits));
            }

            first.compositions[0].Purchase(first, 1);
            first.SelectedMode.LineSettings[0].runningPerDay = 20;
            first.SelectedMode.goalTechDevelop[PowerEnum.Steam] = 45;
            Assert.AreEqual((5, 10, 40), (second.compositions[0].HeldUnits,
                second.SelectedMode.LineSettings[0].runningPerDay, second.SelectedMode.goalTechDevelop[PowerEnum.Steam]));
            Assert.AreEqual((5, 10, 40), (train.HeldUnits, input.LineSettings[0].runningPerDay, input.goalTechDevelop[PowerEnum.Steam]));
            Assert.IsTrue(first.NextWeek().OfType<GoalsAchievedEvent>().Any());
            Assert.AreEqual(0, first.SelectedMode.goalTechDevelop.Count);
            Assert.AreEqual(1, second.SelectedMode.goalTechDevelop.Count);
            Assert.AreEqual(1, input.goalTechDevelop.Count);
        }

        [TestMethod]
        public void InvalidLastModeKeepsTheOriginalListAndAllowsEmptyRegistrationOnce()
        {
            var game = UnstartedGame();
            var original = game.Modes;
            Assert.ThrowsException<ArgumentException>(() => game.InitializeScenarioModes([original.Single(), null!]));
            Assert.AreSame(original, game.Modes);
            game.InitializeScenarioModes([]);
            Assert.AreEqual(0, game.Modes.Count);
            Assert.ThrowsException<InvalidOperationException>(() => game.InitializeScenarioModes([new Mode()]));
        }

        [TestMethod]
        public void RejectsUnregisteredAssignmentsAndDuplicateStockBeforeReplacingModes()
        {
            var game = UnstartedGame();
            var original = game.Modes;
            var stock = new DefautltComposition { Name = "試験編成" };
            var foreign = new DefautltComposition { Name = stock.Name };
            var mode = new Mode
            {
                DefautltCompositions = [stock], LineSettings = [new() { useComposition = foreign }],
                KeitoDefaultSettings = [],
            };
            Assert.ThrowsException<ArgumentException>(() => game.InitializeScenarioModes([original.Single(), mode]));
            Assert.AreSame(original, game.Modes);

            mode.LineSettings[0].useComposition = stock;
            mode.DefautltCompositions.Add(stock);
            Assert.ThrowsException<ArgumentException>(() => game.InitializeScenarioModes([mode]));
            Assert.AreSame(original, game.Modes);

            mode.DefautltCompositions.RemoveAt(1);
            mode.KeitoDefaultSettings.Add(null!);
            Assert.ThrowsException<ArgumentException>(() => game.InitializeScenarioModes([mode]));
            Assert.AreSame(original, game.Modes);

            mode.KeitoDefaultSettings.Clear();
            game.InitializeScenarioModes([mode]);
            Assert.AreSame(game.Modes.Single().DefautltCompositions.Single(), game.Modes.Single().LineSettings.Single().useComposition);
        }
    }
}
