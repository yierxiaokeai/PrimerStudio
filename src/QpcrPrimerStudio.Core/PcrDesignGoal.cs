namespace QpcrPrimerStudio.Core;

public enum PcrPurpose { Identification, Cloning }

// Coordinates throughout the UI and saved project are 1-based and inclusive.
public sealed record PcrDesignGoal(PcrPurpose Purpose, int? Start = null, int? End = null,
    int MarkerMinProduct = 0, int MarkerMaxProduct = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EndpointOnly { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CloningSearchLimits? CloningLimits { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SearchesByEndpoint => Purpose == PcrPurpose.Cloning && EndpointOnly;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool UsesCloningLimits => SearchesByEndpoint && CloningLimits is not null;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool AdvisoryLimits { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SkipDesignFilters => SearchesByEndpoint || Purpose == PcrPurpose.Identification && AdvisoryLimits;
    public string Label => Purpose == PcrPurpose.Identification ? "基因鉴定 PCR" : "基因克隆 PCR";

    public (int Start, int End) Bounds(int length)
    {
        if (!Enum.IsDefined(Purpose)) throw new ArgumentException("未知 PCR 用途。");
        var marker = Purpose == PcrPurpose.Identification;
        var start = Start ?? (marker ? End ?? 1 + (length - 1) / 2 : 1);
        var end = End ?? (marker ? start : length);
        if (start < 1 || end < start || end > length)
            throw new ArgumentException($"{Label}范围 {start}–{end} 超出当前模板或顺序有误；模板范围为 1–{length}。");
        return (start, end);
    }

    public DesignParameters Effective(DesignParameters p, int length)
    {
        if (SkipDesignFilters)
        {
            p = PurposeDefaults.Cloning.ApplyTo(p) with
            {
                MinTm = Math.Min(57, p.OptTm), OptTm = p.OptTm, MaxTm = Math.Max(63, p.OptTm),
                OptLength = Math.Clamp(p.OptLength, PurposeDefaults.UnrestrictedMinLength, PurposeDefaults.UnrestrictedMaxLength),
                GcClamp = 0, IncludedStart = 1, IncludedLength = 0, ExcludedRegions = [],
                ForwardRegionStart = 1, ForwardRegionLength = 0, ReverseRegionStart = 1, ReverseRegionLength = 0
            };
        }
        if (UsesCloningLimits) p = CloningLimits!.Apply(p);
        var (start, end) = Bounds(length);
        var marker = Purpose == PcrPurpose.Identification;
        if (marker && !HasValidMarkerRange)
            throw new ArgumentException("鉴定产物范围需满足 40 bp ≤ 最小值 ≤ 最大值。");
        var min = marker ? (AdvisoryLimits ? 40 : Math.Max(40, MarkerMinProduct)) : end - start + 1;
        var max = marker ? (AdvisoryLimits || MarkerMaxProduct == 0 ? length : Math.Min(length, MarkerMaxProduct)) : min;
        if (min < Math.Max(40, p.MinLength * 2) && !marker)
            throw new ArgumentException("指定克隆片段太短，无法容纳两端引物。");
        if (marker && (min > max || start - 1 < p.MinLength || length - end < p.MinLength ||
            (long)end - start + 1 + 2 * p.MinLength > max))
            throw new ArgumentException("标记两侧可用序列不足，或产物范围无法覆盖标记和两侧引物。请核对模板侧翼、标记位置及产物范围。");
        return p with { MinProduct = min, MaxProduct = max, RequireJunction = false };
    }

    internal bool HasValidMarkerRange => (MarkerMinProduct == 0 || MarkerMinProduct >= 40) &&
        (MarkerMaxProduct == 0 || MarkerMaxProduct >= Math.Max(40, MarkerMinProduct));

    public TargetRegionSettings Regions(TargetRegionSettings settings) => settings with
    {
        Mode = TargetRegionMode.EntireTranscript, Expression = ExpressionMode.TemplateOnly,
        AvoidFivePrime = 0, AvoidThreePrime = 0, RequiredTranscripts = [],
        RejectTerminalVariants = !SearchesByEndpoint && settings.RejectTerminalVariants
    };

    public bool Matches(PrimerCandidate c, int length)
    {
        var (start, end) = Bounds(length);
        return Purpose == PcrPurpose.Cloning ? c.Forward.Start == start && c.Reverse.End == end :
            c.Forward.End < start && c.Reverse.Start > end;
    }

    public string PositionLabel(int length)
    {
        var (start, end) = Bounds(length);
        return Purpose == PcrPurpose.Cloning ? $"克隆片段 {start}–{end}（包含两端）" : $"鉴定标记 {start}–{end}（引物位于两侧）";
    }
}
