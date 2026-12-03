using System;
using System.Collections.Immutable;

namespace whr_wpf.Model
{
	public enum LineEquipmentRejectionReason
	{
		SpeedUpUnavailable,
		UnElectrifyUnavailable,
		ElectrifyUnavailable,
		NarrowGaugeUnavailable,
		ExpanseGaugeUnavailable,
		AddLaneUnavailable,
		ReduceUnavailable,
		TaihiUnavailable,
        CapacityUpgradeUnavailable,
        KeitoSpeedUpgradeUnavailable,
	}

    public enum LineCapacityUpgradeKind { PassingLoops, AdditionalTracks }

    /// <summary>設備の変更内容と直接運行の上限の見積もり。</summary>
    public sealed record LineCapacityUpgrade(LineCapacityUpgradeKind Kind, int TrackCount,
        TaihisenEnum PassingLoops, long Cost, int Before, int After);

    /// <summary>系統の設備上限と、今回工事する一区間。</summary>
    public sealed record KeitoCapacityUpgrade(Line Line, LineCapacityUpgrade Work, int Before, int After);
    public sealed record LineSpeedUpgrade(Line Line, int Before, int After, int PreviousImprovementCount, long Cost);
    public sealed record KeitoSpeedUpgrade(ImmutableArray<LineSpeedUpgrade> Sections, long Cost);

	/// <summary>設備操作の拒否理由と判定時点の路線状態。</summary>
	public sealed record LineEquipmentFailure(LineEquipmentRejectionReason Reason, string LineName, bool IsExist)
	{
		public int? BestSpeed { get; init; }
		public int? ImprovementCount { get; init; }
		public int? LaneCount { get; init; }
		public RailTypeEnum? Type { get; init; }
		public RailGaugeEnum? Gauge { get; init; }
		public bool? IsElectrified { get; init; }
	}

	/// <summary>設備操作の想定内の拒否。表示文はUI側で生成する。</summary>
	public sealed class LineEquipmentRejectedException : InvalidOperationException
	{
		public LineEquipmentRejectedException(LineEquipmentFailure failure)
			: base("Line equipment operation was rejected.")
		{
			Failure = failure;
		}

		public LineEquipmentFailure Failure { get; }
	}
}
