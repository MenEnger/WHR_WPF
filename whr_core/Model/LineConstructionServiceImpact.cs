using System.Collections.Immutable;

namespace whr_wpf.Model
{
    /// <summary>工事後に設備との不一致で運休した直接運行と系統。</summary>
    public sealed record LineConstructionServiceImpact(bool DirectSuspended, ImmutableArray<string> SuspendedThroughNames);
}
