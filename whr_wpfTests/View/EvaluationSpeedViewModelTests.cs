using System.Windows;
using whr_wpf.ViewModel;
using whr_wpf.ViewModel.Info;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    // 路線情報の評価速度・速度目標と、情報画面の未達区間数（#184）。
    [TestClass]
    public class EvaluationSpeedViewModelTests
    {
        [TestMethod]
        public void LineInfoShowsEvaluationSpeedAndShortGoalStatus()
        {
            var game = Game();
            var line = Line(game, exists: false);
            line.grade = LineGrade.MostImportant;
            var vm = new LineInfoViewModel(line, null!, game);
            Assert.AreEqual(("", Visibility.Collapsed), (vm.SpeedGoal, vm.SpeedGoalVisibility), "目標がなければ出さない");

            game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 54);
            Assert.AreEqual(("目標54km/h：未営業", Visibility.Visible), (vm.SpeedGoal, vm.SpeedGoalVisibility));
            line.IsExist = true;
            Assert.AreEqual(("評価速度　運行なし", "目標54km/h：運行なし"), (vm.HyokaSpeed, vm.SpeedGoal));
            line.useComposition = Stock(game);
            line.useCompositionNum = 1;
            line.runningPerDay = 1;
            Assert.AreEqual(("評価速度　54km/h", "目標54km/h：到達"), (vm.HyokaSpeed, vm.SpeedGoal));
            line.diagram = DiagramType.None;
            Assert.AreEqual(("評価速度　0km/h", "目標54km/h：あと54km/h"), (vm.HyokaSpeed, vm.SpeedGoal));
            line.diagram = DiagramType.LimittedExpressPrior;
            game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 81);
            Assert.AreEqual("目標81km/h：あと27km/h", vm.SpeedGoal);

            line.grade = LineGrade.Main;
            Assert.AreEqual(("", Visibility.Collapsed), (vm.SpeedGoal, vm.SpeedGoalVisibility), "対象外の区間には出さない");
        }

        [TestMethod]
        public void InfoAddsTheUnmetSectionCountUnderTheSpeedGoal()
        {
            var game = Game();
            Line(game, exists: false).grade = LineGrade.MostImportant;
            Line(game, exists: false).grade = LineGrade.MostImportant;
            var vm = new InfoViewModel(game, null!);
            Assert.IsFalse(vm.InfoStr.Contains("未達"));

            game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 54);
            StringAssert.Contains(vm.InfoStr, "最重要幹線を54km/h以上に\n　未達2区間\n");

            foreach (var line in game.lines)
            {
                line.IsExist = true;
                line.useComposition = Stock(game);
                line.useCompositionNum = 1;
                line.runningPerDay = 1;
            }
            StringAssert.Contains(vm.InfoStr, "最重要幹線を54km/h以上に\n");
            Assert.IsFalse(vm.InfoStr.Contains("未達"));
        }
    }
}
