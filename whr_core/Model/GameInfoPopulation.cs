using System;
using System.Collections.Generic;
using System.Linq;

namespace whr_wpf.Model
{
	public partial class GameInfo
	{
		// オリジナル1.52: include.as の phr、start.as の *s__。
		// Apは技術開発の人口比率を適用する前の総人口。都市人口の合計とは別に保持する。
		private int CalculatePopulationRatio()
		{
			bool[] technologies =
			{
				isDevelopedDynamicSignal, isDevelopedFreeGauge, isDevelopedMachineTilt,
				isDevelopedDualSeat, isDevelopedRetructableLong, isDevelopedRichCross,
				isDevelopedCarTiltPendulum, isDevelopedAutoGate,
				isDevelopedConvertibleCross, isDevelopedBlockingSignal
			};
			int ratio = 50 + technologies.Count(developed => developed) * 2;
			if (genkaiDenki > 0) { ratio += 2; }
			if (genkaiKidosha > 0) { ratio += 2; }
			if (genkaiLinear > 0) { ratio += 3; }
			if (genkaiDenki > 200 || genkaiKidosha > 200) { ratio += 3; }
			if (genkaiLinear >= 990) { ratio += 10; }
			return ratio;
		}

		private void InitializePopulation()
		{
			var cities = GroupStations(stations);
			Ap = checked((int)(cities.Sum(city => (long)city[0].Population) * 100 / CalculatePopulationRatio()));
		}

		private IEnumerable<Station[]> GroupStations(IEnumerable<Station> source) => Maps > 1
			? source.GroupBy(station => station.Name, StringComparer.Ordinal).Select(city => city.ToArray())
			: source.Select(station => new[] { station });

		private void UpdatePopulation()
		{
			// main.as 550-555の成長率の切り替えは、モード期限myearから100年後を基準とする。
			if (Difficulty == DifficultyLevelEnum.VeryEasy || Year < (long)MYear + 100)
			{
				if (Difficulty.HasValue) { Ap = checked((int)((long)Ap * 253 / 250)); }
			}
			else if (Difficulty == DifficultyLevelEnum.Easy)
			{
				Ap = checked((int)((long)Ap * 201 / 200));
			}

			var distribution = CalculateStationPopulationDistribution(stations, longwayList, Ap);
			foreach (var station in stations) { station.Population = distribution[station]; }
			// 都市ごとの端数切り捨てや人口比率の変化をApに戻さない。
		}

		/// <summary>
		/// オリジナル1.52の年次人口配分（main.as 581-667）。
		/// allPopulationは技術開発による人口比率を適用する前の総人口。
		/// </summary>
		public Dictionary<Station, int> CalculateStationPopulationDistribution(
			IEnumerable<Station> stations, IEnumerable<Longway> longwayList, int allPopulation)
		{
			if (allPopulation < 0) { throw new ArgumentOutOfRangeException(nameof(allPopulation)); }
			var cities = GroupStations(stations).ToArray();
			var longways = longwayList.ToList();
			var representatives = cities.SelectMany(city => city.Select(station => (station, representative: city[0])))
				.ToDictionary(pair => pair.station, pair => pair.representative);
			var shares = new Dictionary<Station, long>();
			foreach (var city in cities)
			{
				var representative = city[0];
				long share = (long)representative.Population * 100;
				// 同じ都市の別マップ側から同一経路を数え直さない。
				var seenLines = city.Length > 1 ? new HashSet<Line>() : null;
				var seenLongways = city.Length > 1 ? new HashSet<Longway>() : null;
				foreach (var station in city)
				{
					share += CalculateStationConnectionShare(station, representative, longways,
						representatives, seenLines, seenLongways);
				}
				if (city.Any(station => station.Size == StationSize.Capital || (int)station.Size == 17))
					share = share / 10 * 101 / 10;
				shares.Add(representative, share);
			}

			long totalShare = shares.Values.Sum();
			// 合計が100000以上なら、合計と各都市のシェアをそれぞれ整数で半減する。
			while (totalShare >= 100000)
			{
				totalShare /= 2;
				foreach (var city in cities) { shares[city[0]] /= 2; }
			}
			int ratio = CalculatePopulationRatio();
			var population = new Dictionary<Station, int>();
			foreach (var city in cities)
			{
				int value = totalShare == 0 ? 1
					: Math.Max(checked((int)((long)allPopulation * ratio * shares[city[0]] / 100 / totalShare)), 1);
				foreach (var station in city) population.Add(station, value);
			}
			return population;
		}

		private long CalculateStationConnectionShare(Station station, Station representative,
			List<Longway> longways, Dictionary<Station, Station> representatives, HashSet<Line> seenLines, HashSet<Longway> seenLongways)
		{
			long share = 0;
			bool sharedPopulation = Maps > 1;
			long ConnectedShare(long minutes, Station other)
			{
				if (!sharedPopulation) return CalculateConnectedPopulationShare(minutes, other.Population);
				var city = representatives.GetValueOrDefault(other, other);
				return ReferenceEquals(city, representative) ? 0 : CalculateConnectedPopulationShare(minutes, city.Population);
			}
			// 直接接続の加算は、路線運行に編成を投入している場合だけ（lct > 0）。
			foreach (var line in station.BelongingLines)
			{
				if (seenLines != null && !seenLines.Add(line)) { continue; }
				if (!line.IsExist || line.useCompositionNum <= 0) { continue; }
				int minutes = line.CalcAverageRequireMinutes();
				if (minutes <= 0) { continue; }
				var otherStation = line.Start == station ? line.End : line.Start;
				share += ConnectedShare(minutes, otherStation);
			}
			foreach (var longway in longways.Where(path => path.start == station || path.end == station))
			{
				if (seenLongways != null && !seenLongways.Add(longway)) { continue; }
				long minutes = 0;
				bool operated = longway.route.Count > 0;
				foreach (var line in longway.route)
				{
					// 原作のhocは、投入編成のある系統だけを運行本数に加える。
					long trips = line.runningPerDay + line.belongingKeitoDiagrams
						.Where(diagram => diagram.useCompositionNum > 0)
						.Sum(diagram => (long)diagram.runningPerDay);
					if (!line.IsExist || trips <= 0) { operated = false; break; }
					int segmentMinutes = line.CalcAverageRequireMinutes();
					if (segmentMinutes <= 0) { operated = false; break; }
					minutes += segmentMinutes;
				}
				if (!operated) { continue; }
				var otherStation = longway.start == station ? longway.end : longway.start;
				share += ConnectedShare(minutes, otherStation);
			}
			return share;
		}

		private static long CalculateConnectedPopulationShare(long minutes, int population)
		{
			// HSP2の整数計算の順序を維持する。乗除算の並べ替えで端数が変わる。
			return (600 / minutes + 10) / 10 * population / 10;
		}
	}
}
