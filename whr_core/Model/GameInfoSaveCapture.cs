using System;
using System.Collections.Generic;
using System.Linq;

namespace whr_wpf.Model
{
    public partial class GameInfo
    {
        /// <summary>プレイ中のゲームから、他のゲームに復元できる保存用の値を取り出す。</summary>
        public GameSaveSnapshot CaptureSaveSnapshot()
        {
            if (!HasStarted) throw new InvalidOperationException("開始済みのゲームを保存してください。");

            var randomState = CaptureRandomState();
            var stationIds = SaveIds(stations);
            var lineIds = SaveIds(lines);
            var diagramIds = SaveIds(diagrams);
            var compositionIds = SaveIds(compositions);
            var vehicleIds = SaveIds(vehicles);
            var warIds = SaveIds(warModeList);
            CheckSaveBacklinks(stationIds, lineIds);

            var scenario = new SaveScenario(ScenerioVersion, BasicYear, Season, SteamYear, Kamotu,
                FarePerKm, Rpm, LineMakeCost, TechCost, UpperPopulation, MaxPopulation, Maps, InfoPosi,
                HojoStartYear, HojoEndYear, HojoAmount) { MapInfoPositions = MapInfoPositions.ToArray() };
            var play = new SavePlay(Difficulty, Year, Month, Week, MYear, Ap, Money, income, outlay,
                OptionalSaveId(warIds, modss), OptionalSaveId(lineIds, lastSeenLine),
                OptionalSaveId(diagramIds, lastSeenKeito), randomState);
            var mode = new SaveMode(SelectedMode.Name, SelectedMode.Message, SelectedMode.Year, SelectedMode.Money,
                SelectedMode.MYear, SelectedMode.goalLineMake,
                SelectedMode.goalTechDevelop.Select(goal => new SaveEngineGoal(goal.Key, goal.Value)).ToArray(),
                SelectedMode.goalLineBestSpeed.Item1, SelectedMode.goalLineBestSpeed.Item2,
                SelectedMode.goalLineManage, SelectedMode.goalMoney);

            return new GameSaveSnapshot(
                scenario, play, CaptureSaveTechnology(), mode,
                warModeList.Select(war => new SaveWarPeriod(war.StartYear, war.EndYear, war.kamotsuIndex)).ToArray(),
                stations.Select(station => new SaveStation(station.Name, station.Size, station.X, station.Y,
                    station.Population, station.KamotsuKibo) { MapNumber = station.MapNumber }).ToArray(),
                vehicles.Select(car => new SaveCar(car.Name, car.bestSpeed, car.type, car.gauge, car.power,
                    car.seat, car.carTilt, car.money)).ToArray(),
                compositions.Select(composition => CaptureSaveComposition(composition, vehicleIds)).ToArray(),
                lines.Select(line => new SaveLine(
                    line.Name, stationIds[line.Start], stationIds[line.End], line.Distance, line.grade, line.propertyType,
                    line.IsExist, line.IsSuspended, line.Type, line.gauge, line.IsElectrified,
                    line.bestSpeed, line.bestSpeedUpKaisu, line.LaneNum, line.taihisen,
                    OptionalSaveId(compositionIds, line.useComposition), line.useCompositionNum, line.runningPerDay, line.diagram,
                    line.retentionRate, line.passengersLastWeek, line.kamotsuNumLastWeek, line.isOverCapacity,
                    line.incomeLastWeek, line.outlayLastWeek, line.totalBalance)).ToArray(),
                diagrams.Select(diagram => new SaveDiagram(
                    diagram.Name, stationIds[diagram.start], stationIds[diagram.end],
                    diagram.route.Select(line => lineIds[line]).ToArray(),
                    OptionalSaveId(compositionIds, diagram.useComposition), diagram.useCompositionNum, diagram.runningPerDay)).ToArray(),
                longwayList.Select(longway => new SaveLongway(stationIds[longway.start], stationIds[longway.end],
                    longway.route.Select(line => lineIds[line]).ToArray(), longway.isKamotuOperated)).ToArray());
        }

        private static Dictionary<T, int> SaveIds<T>(IEnumerable<T> values) where T : class
            => values.Select((value, index) => (value, index))
                .ToDictionary(item => item.value, item => item.index, (IEqualityComparer<T>)ReferenceEqualityComparer.Instance);

        private static int? OptionalSaveId<T>(Dictionary<T, int> ids, T value) where T : class
            => value == null ? null : ids[value];

        private void CheckSaveBacklinks(Dictionary<Station, int> stationIds, Dictionary<Line, int> lineIds)
        {
            var stationLinks = stations.Select(_ => new List<Line>()).ToArray();
            foreach (var line in lines)
            {
                stationLinks[stationIds[line.Start]].Add(line);
                stationLinks[stationIds[line.End]].Add(line);
            }
            var lineLinks = lines.Select(_ => new List<KeitoDiagram>()).ToArray();
            foreach (var diagram in diagrams)
            {
                foreach (var line in diagram.route) lineLinks[lineIds[line]].Add(diagram);
            }

            if (stations.Where((station, index) => !station.BelongingLines.SequenceEqual(stationLinks[index], ReferenceEqualityComparer.Instance)).Any()
                || lines.Where((line, index) => !line.belongingKeitoDiagrams.SequenceEqual(lineLinks[index], ReferenceEqualityComparer.Instance)).Any())
                throw new InvalidOperationException("駅・路線・系統の逆参照が登録順と一致しません。");
        }

        private static SaveComposition CaptureSaveComposition(IComposition composition, Dictionary<Car, int> vehicleIds)
        {
            SaveInitialComposition initial = null;
            SaveVehicleQuantity[] cars = null;
            if (composition.GetType() == typeof(DefautltComposition))
            {
                var definition = (DefautltComposition)composition;
                initial = new SaveInitialComposition(definition.CarCount, definition.Price, definition.seat);
            }
            else if (composition.GetType() == typeof(Composition))
            {
                cars = ((Composition)composition).Vehicles
                    .Select(entry => new SaveVehicleQuantity(vehicleIds[entry.Key], entry.Value)).ToArray();
            }
            else
            {
                throw new NotSupportedException("この種類の編成は保存できません。");
            }

            return new SaveComposition(composition.Name, composition.BestSpeed, composition.Type, composition.Gauge,
                composition.Power, composition.Tilt, composition.HeldUnits, initial, cars);
        }

        private SaveTechnology CaptureSaveTechnology()
        {
            (bool Developed, SpecialTechnology Technology)[] flags =
            [
                (isDevelopedBlockingSignal, SpecialTechnology.BlockingSignal),
                (isDevelopedConvertibleCross, SpecialTechnology.ConvertibleCross),
                (isDevelopedAutoGate, SpecialTechnology.AutoGate),
                (isDevelopedCarTiltPendulum, SpecialTechnology.CarTiltPendulum),
                (isDevelopedRichCross, SpecialTechnology.RichCross),
                (isDevelopedRetructableLong, SpecialTechnology.RetructableLong),
                (isDevelopedDualSeat, SpecialTechnology.DualSeat),
                (isDevelopedMachineTilt, SpecialTechnology.MachineTilt),
                (isDevelopedFreeGauge, SpecialTechnology.FreeGauge),
                (isDevelopedDynamicSignal, SpecialTechnology.DynamicSignal),
            ];

            return new SaveTechnology(genkaiJoki, genkaiDenki, genkaiKidosha, genkaiLinear, genkaikyoyo,
                flags.Where(flag => flag.Developed).Select(flag => flag.Technology).ToArray(),
                new SaveWeeklyInvestment(weeklyInvestment.steam, weeklyInvestment.electricMotor, weeklyInvestment.diesel,
                    weeklyInvestment.linearMotor, weeklyInvestment.newPlan),
                SaveInvestmentAmounts(AccumulatedInvest), SaveInvestmentAmounts(paidTechnologyInvestment));
        }

        private static SaveInvestmentTotal SaveInvestmentAmounts(InvestmentAmountAccumulated amount)
            => new(amount.steam, amount.electricMotor, amount.diesel, amount.linearMotor, amount.newPlan);
    }
}
