using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using whr_wpf.Util;

namespace whr_wpf.Model
{
	/// <summary>
	/// 運転系統ダイアグラム
	/// シナリオver2以上
	/// </summary>
	[Serializable()]
	public class KeitoDiagram
	{
		/// <summary>
		/// 系統名
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// 開始駅
		/// </summary>
		public Station start;

		/// <summary>
		/// 終了駅
		/// </summary>
		public Station end;

		/// <summary>
		/// 投入編成
		/// </summary>
		public IComposition useComposition;

		/// <summary>
		/// 投入編成数
		/// </summary>
		public int useCompositionNum;

		/// <summary>
		/// 日間運行本数
		/// </summary>
		public int runningPerDay;

		/// <summary>
		/// 経由ルート
		/// </summary>
		public List<Line> route;

		/// <summary>
		/// 日間乗車可能数
		/// </summary>
		public int PassengerCapacityPerDay => LogicUtil.CalcMaximumCapacity(useComposition, runningPerDay);

		/// <summary>
		/// 指定された編成を受け入れ可能か検証
		/// </summary>
		/// <param name="composition">設定したい編成</param>
		/// <param name="gameInfo">ゲーム情報</param>
		public void ValidateCompositionAcceptable(IComposition composition, GameInfo gameInfo)
		{
			if (composition is null)
			{
				throw new ArgumentNullException(nameof(composition));
			}

			if (gameInfo is null)
			{
				throw new ArgumentNullException(nameof(gameInfo));
			}

			route.ForEach(line => line.ValidateCompositionAcceptable(composition, gameInfo));
		}

		/// <summary>
		/// 属する路線は建造済みか
		/// </summary>
		public bool IsExist => route.Where(line => line.IsExist == false).Count() == 0;

		/// <summary>
		/// ダイアリセット
		/// </summary>
		public void DiagramReset()
		{
			if (useComposition != null) { useComposition.Release(useCompositionNum); }
			useComposition = null;
			useCompositionNum = 0;
			runningPerDay = 0;
		}

		/// <summary>
		/// 未敷設区間を含むか
		/// </summary>
		/// <returns></returns>
		public bool DoesIncludeUnlaidSections() => route.Where(line => line.IsExist == false).Count() > 0;

		/// <summary>
		/// リニアが混在
		/// </summary>
		public bool IsMixedLinear()
		{
			return (route.Where(line => line.Type == RailTypeEnum.LinearMotor).Count() > 0)
				&& (route.Where(line => line.Type == RailTypeEnum.Iron).Count() > 0);
		}

		/// <summary>
		/// 全てリニアで統一されているか
		/// </summary>
		/// <returns></returns>
		public bool IsAllLinear()
		{
			return (route.Where(line => line.Type == RailTypeEnum.LinearMotor).Count() > 0)
				&& (route.Where(line => line.Type == RailTypeEnum.Iron).Count() == 0);
		}

		/// <summary>
		/// 全て電化されているか
		/// </summary>
		/// <returns></returns>
		public bool IsAllElectrified()
		{
			return (route.Where(line => line.Type == RailTypeEnum.Iron && !(bool)line.IsElectrified).Count() == 0)
				&& (route.Where(line => line.Type == RailTypeEnum.Iron && (bool)line.IsElectrified).Count() > 0);
		}

		/// <summary>
		/// 系統の軌間が何で統一されているか
		/// </summary>
		/// <returns>混在、全区間が鉄軌道じゃない,未建造ならnull</returns>
		public RailGaugeEnum? JudgeDiagramGauge()
		{
			bool isExistNarrow = route.Where(line => line.Type == RailTypeEnum.Iron && line.gauge == RailGaugeEnum.Narrow).Count() > 0;
			bool isExistRegular = route.Where(line => line.Type == RailTypeEnum.Iron && line.gauge == RailGaugeEnum.Regular).Count() > 0;
			if (isExistNarrow && !isExistRegular) { return RailGaugeEnum.Narrow; }
			if (!isExistNarrow && isExistRegular) { return RailGaugeEnum.Regular; }
			return isExistNarrow && isExistRegular ? null : (RailGaugeEnum?)null;
		}

		/// <summary>
		/// この系統を除いた最大運行可能本数を計算
		/// </summary>
		/// <param name="genkaiKyoyo">限界許容本数</param>
		/// <returns>運行可能本数 ネックとなっている路線</returns>
		public (int maximumRunningPerDay, Line bottleNeck) CalcMaximumRunningPerDay(int genkaiKyoyo)
		{
			Line bottleNeckLine = route.OrderBy(line => line.CalcExcessCapacityWithoutSpecifiedKeito(this, false, genkaiKyoyo)).FirstOrDefault();
			return (bottleNeckLine.CalcExcessCapacityWithoutSpecifiedKeito(this, false, genkaiKyoyo), bottleNeckLine);
		}

		private bool CanEstimateEquipment => route != null && route.Count > 0
			&& route.All(line => line != null && line.IsExist && line.LaneNum > 0);

		private int OccupiedTrips(Line line) => line.runningPerDay
			+ line.belongingKeitoDiagrams.Where(other => !ReferenceEquals(other, this)).Sum(other => other.runningPerDay);

		public int GetEquipmentServiceLimit(GameInfo gameInfo) => CanEstimateEquipment
			? Math.Max(0, route.Min(line => line.RemainingEquipmentSlots(gameInfo.genkaikyoyo, OccupiedTrips(line))))
			: 0;

		public KeitoCapacityUpgrade PreviewCapacityUpgrade(GameInfo gameInfo)
		{
			if (!CanEstimateEquipment) return null;
			var limits = route.Select(line =>
			{
				int occupied = OccupiedTrips(line);
				return (Line: line, Occupied: occupied, Limit: line.RemainingEquipmentSlots(gameInfo.genkaikyoyo, occupied));
			}).OrderBy(segment => segment.Limit).ToArray();
			var bottleneck = limits[0];
			var work = bottleneck.Line.PreviewCapacityUpgrade(gameInfo, bottleneck.Occupied);
			if (work == null) return null;
			int after = limits.Length == 1 ? work.After : Math.Min(work.After, Math.Max(0, limits[1].Limit));
			return new KeitoCapacityUpgrade(bottleneck.Line, work, work.Before, after);
		}

		public void IncreaseCapacity(GameInfo gameInfo, KeitoCapacityUpgrade expected)
		{
			if (expected == null || expected != PreviewCapacityUpgrade(gameInfo))
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.CapacityUpgradeUnavailable, Name, CanEstimateEquipment));
			expected.Line.ApplyCapacityUpgrade(gameInfo, expected.Work);
		}

		public KeitoSpeedUpgrade PreviewSpeedUpgrade(GameInfo gameInfo)
		{
			if (route == null || route.Count == 0) return null;
			var sections = route.Distinct().Select(line => line?.PreviewKeitoSpeedUpgrade(gameInfo))
				.Where(section => section != null).ToImmutableArray();
			return sections.IsEmpty ? null : new KeitoSpeedUpgrade(sections, sections.Sum(section => section.Cost));
		}

		public void IncreaseSpeed(GameInfo gameInfo, KeitoSpeedUpgrade expected)
		{
			var current = PreviewSpeedUpgrade(gameInfo);
			if (expected == null || current == null || expected.Sections.IsDefault
				|| current.Cost != expected.Cost || !current.Sections.SequenceEqual(expected.Sections))
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.KeitoSpeedUpgradeUnavailable, Name, CanEstimateEquipment));

			// 全区間の見積を照合した後に一度だけ支払う。資金不足ならどの区間にも着工しない。
			gameInfo.SpendMoney(current.Cost);
			foreach (var section in current.Sections) section.Line.ApplyPaidSpeedUpgrade(section.After, section.Cost);
		}

		/// <summary>
		/// 系統の所要時間計算
		/// </summary>
		/// <param name="composition">計算に使用する編成</param>
		/// <returns>所要分数</returns>
		public int CalcRequieredMinutes(IComposition composition) => route.Select(line => line.CalcRequiredMinutes(composition)).Sum();

		/// <summary>
		/// 編成と運行本数を指定して乗車率予想
		/// </summary>
		/// <param name="composition"></param>
		/// <param name="runningPerDay"></param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.Synchronized)]
		public Dictionary<Line, int> PredicateJosharitsu(IComposition composition, int runningPerDay)
		{
			//予測前にこの系統の設定を一時的に書き換えて予測して戻す
			var currentComp = this.useComposition;
			var currentRunningPerday = this.runningPerDay;

			useComposition = composition;
			this.runningPerDay = runningPerDay;
			Dictionary<Line, int> joshaDict = route.ToDictionary(line => line, line => line.Josharitsu);
			this.useComposition = currentComp;
			this.runningPerDay = currentRunningPerday;

			return joshaDict;
		}

		/// <summary>
		/// 運行したい本数に合わせて各路線の候補ダイヤを計算する。
		/// </summary>
		/// <param name="runningPerDay">運行させたい本数</param>
		/// <param name="gameInfo">ゲーム情報</param>
		/// <returns>true：ダイア変更して/しなくても走れる  false:変更しても運行本数が限界</returns>
		public (bool isAcceptableFreq, ImmutableDictionary<Line, DiagramType> lineDiagramPairs) JudgeDiagramForRunningPerDay(int runningPerDay, GameInfo gameInfo)
		{
			if (route.Count == 0) return (false, null);
			var candidates = route.ToImmutableDictionary(line => line, line => line.diagram).ToBuilder();

			// 同じ余剰本数の区間は経路順で優先する。
			while (true)
			{
				var (line, capacity) = route.Select(line => (Line: line, Capacity:
					line.CalcExcessCapacityWithoutSpecifiedKeito(this, false, gameInfo.genkaikyoyo, candidates[line])))
					.OrderBy(section => section.Capacity).First();
				if (capacity >= runningPerDay) return (true, candidates.ToImmutable());
				var next = candidates[line] switch
				{
					DiagramType.LimittedExpressPrior => DiagramType.Regular,
					DiagramType.Regular => DiagramType.OverCrowded,
					DiagramType.OverCrowded => DiagramType.Parallel,
					_ => DiagramType.None,
				};
				if (next == DiagramType.None) return (false, null);
				candidates[line] = next;
			}
		}

		/// <summary>
		/// 系統ダイヤの編成の設定と、傘下の路線のダイヤ変更
		/// </summary>
		/// <param name="newComposition"></param>
		/// <param name="runningPerDay"></param>
		/// <param name="gameInfo"></param>
		/// 
		public void SettingComposition(IComposition newComposition, int runningPerDay, GameInfo gameInfo)
		{
			var (diagrams, required, stock) = CalculateServiceSetting(newComposition, runningPerDay, gameInfo);
			if (stock.Missing > 0)
			{
				throw new ServiceSettingRejectedException(new(ServiceSettingTarget.Through,
					ServiceSettingRejectionReason.StockUnavailable, Name, runningPerDay)
				{
					RequiredUnits = required,
					AvailableUnits = stock.Available,
					CalculatedMissingUnits = stock.Missing,
				});
			}
			ValidateServiceStockReturn(newComposition);
			ApplyServiceSetting(newComposition, runningPerDay, diagrams, required);
		}

		public ServiceSettingQuote PreviewServiceSetting(IComposition composition, int runningPerDay, GameInfo gameInfo)
			=> CreateServiceSettingQuote(composition, runningPerDay, gameInfo, out _);

		public void ApplyServiceSetting(ServiceSettingQuote quote, GameInfo gameInfo)
		{
			ArgumentNullException.ThrowIfNull(quote);
			quote.ValidateTarget(this, gameInfo);
			var current = CreateServiceSettingQuote(quote.Composition, quote.RunningPerDay, gameInfo, out var diagrams);
			quote.ValidateTerms(current);
			if (current.MissingUnits > 0)
				current.Composition.Purchase(gameInfo, current.MissingUnits);
			ApplyServiceSetting(current.Composition, current.RunningPerDay, diagrams, current.RequiredUnits);
		}

		private ServiceSettingQuote CreateServiceSettingQuote(IComposition composition, int runningPerDay,
			GameInfo gameInfo, out ImmutableDictionary<Line, DiagramType> diagrams)
		{
			var (candidates, required, stock) = CalculateServiceSetting(composition, runningPerDay, gameInfo);
			ValidateServiceStockReturn(composition);
			diagrams = candidates;
			return new(this, gameInfo, composition, runningPerDay, required, stock.Missing,
				sections: route.Select(line => (line, candidates[line])).ToImmutableArray());
		}

		private (ImmutableDictionary<Line, DiagramType> Diagrams, int Required, ServiceStockAvailability Stock)
			CalculateServiceSetting(IComposition newComposition, int runningPerDay, GameInfo gameInfo)
		{
			if (runningPerDay < 0) { throw new ArgumentOutOfRangeException(nameof(runningPerDay), "運行本数は0以上で指定してください"); }
			if (gameInfo is null)
			{
				throw new ArgumentNullException(nameof(gameInfo));
			}

			if (newComposition is null)
			{
				throw new ArgumentNullException(nameof(newComposition));
			}
			if (!IsExist)
			{
				throw new ServiceSettingRejectedException(new(ServiceSettingTarget.Through,
					ServiceSettingRejectionReason.Unavailable, Name, runningPerDay));
			}

			//先に編成が設定できるかチェック　そうしないと編成確保時に不整合が起きる
			(bool isAcceptableFreq, ImmutableDictionary<Line, DiagramType> lineDiagramPairs) = JudgeDiagramForRunningPerDay(runningPerDay, gameInfo);
			if (!isAcceptableFreq)
			{
				throw new ServiceSettingRejectedException(new(ServiceSettingTarget.Through,
					ServiceSettingRejectionReason.FrequencyExceeded, Name, runningPerDay));
			}

			ValidateCompositionAcceptable(newComposition, gameInfo);

			int required = CalcUseCompositionNum(newComposition, runningPerDay, lineDiagramPairs);
			return (lineDiagramPairs, required, ServiceStockAvailability.For(required, newComposition, useComposition, useCompositionNum));
		}

		private void ValidateServiceStockReturn(IComposition newComposition)
		{
			if (useComposition != null && !ReferenceEquals(useComposition, newComposition))
				ServiceStockAvailability.AfterReturn(useComposition, useCompositionNum);
		}

		private void ApplyServiceSetting(IComposition newComposition, int runningPerDay,
			ImmutableDictionary<Line, DiagramType> lineDiagramPairs, int required)
		{
			ReleaseComposition();
			newComposition.Use(required);
			useComposition = newComposition;
			useCompositionNum = required;
			this.runningPerDay = runningPerDay;
			route.ForEach(line => line.diagram = lineDiagramPairs[line]);
		}

		/// <summary>
		/// 不足している編成数を計算
		/// </summary>
		/// <param name="newComposition">設定したい編成</param>
		/// <param name="runningPerDay">運行本数</param>
		/// <param name="lineDiagramPairs">路線と適したダイアの組</param>
		/// <returns></returns>
		public int CalcMissingCompositions(IComposition newComposition, int runningPerDay, ImmutableDictionary<Line, DiagramType> lineDiagramPairs)
		{
			int required = CalcUseCompositionNum(newComposition, runningPerDay, lineDiagramPairs);
			return ServiceStockAvailability.For(required, newComposition, useComposition, useCompositionNum).Missing;
		}

		/// <summary>
		/// 運行本数から必要な編成数を割り出す
		/// </summary>
		/// <param name="newComposition"></param>
		/// <param name="runningPerDay"></param>
		/// <param name="lineDiagramPairs">路線と適したダイアの組</param>
		/// <returns></returns>
		public int CalcUseCompositionNum(IComposition newComposition, int runningPerDay, ImmutableDictionary<Line, DiagramType> lineDiagramPairs)
		{
			if (newComposition is null) { return 0; }

			//投入編成数を徐々に増やしていき、その投入編成数で引数の運行本数が最初に超えた投入編成数を必要な編成数とする
			for (int tempCompositionNum = 0; tempCompositionNum < int.MaxValue; tempCompositionNum++)
			{
				int tempRunningPerDay = CalcRunningPerDay(newComposition, tempCompositionNum, lineDiagramPairs);
				if (tempRunningPerDay >= runningPerDay) { return tempCompositionNum; }
			}
			return 0;
		}

		/// <summary>
		/// 系統運行本数算出
		/// </summary>
		/// <param name="newComposition">編成</param>
		/// <param name="useCompositionNum">投入編成数</param>
		/// <param name="lineDiagramPairs">路線と適したダイアの組</param>
		/// <returns></returns>
		private int CalcRunningPerDay(IComposition newComposition, int useCompositionNum, ImmutableDictionary<Line, DiagramType> lineDiagramPairs)
		{
			int requireMinutes = route.Select(line => line.CalcRequiredMinutes(newComposition, lineDiagramPairs[line])).Sum();
			if (requireMinutes == 0) { return 0; }
			return 540 * useCompositionNum / requireMinutes;
		}

		/// <summary>
		/// 投入していた編成の解放
		/// </summary>
		private void ReleaseComposition()
		{
			if (useComposition == null)
			{
				return;
			}
			useComposition.Release(useCompositionNum);
			useComposition = null;
			useCompositionNum = 0;
			runningPerDay = 0;
		}
	}
}
