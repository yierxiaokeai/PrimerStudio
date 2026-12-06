namespace QpcrPrimerStudio.Core;

public sealed record CloningSearchLimits(int? MinLength = null, int? MaxLength = null, double? MinTm = null, double? MaxTm = null,
    double? MinGc = null, double? MaxGc = null, double? MaxTmDifference = null, double? MaxHairpinTm = null,
    double? MaxSelfAnyTm = null, double? MaxSelfEndTm = null, double? MaxPairAnyTm = null, double? MaxPairEndTm = null,
    int? MaxHomopolymer = null, int? GcClamp = null)
{
    public void Validate()
    {
        static bool In(double? value, double min, double max) => value is null || value >= min && value <= max;
        if (!In(MinLength, 15, 35) || !In(MaxLength, 15, 35) || MinLength > MaxLength)
            throw new ArgumentException("克隆的引物长度须在 15–35 nt 内，最短不能大于最长。");
        if (!In(MinTm, 20, 90) || !In(MaxTm, 20, 90) || MinTm > MaxTm || !In(MaxTmDifference, 0, 100))
            throw new ArgumentException("克隆的 Tm 范围须在 20–90 °C 内，配对 Tm 差须在 0–100 °C 内。");
        if (!In(MinGc, 0, 100) || !In(MaxGc, 0, 100) || MinGc > MaxGc)
            throw new ArgumentException("克隆的 GC 范围须在 0–100% 内，最低不能大于最高。");
        if (new[] { MaxHairpinTm, MaxSelfAnyTm, MaxSelfEndTm, MaxPairAnyTm, MaxPairEndTm }.Any(v => !In(v, 0, 100)))
            throw new ArgumentException("发卡与二聚体的 Tm 上限须在 0–100 °C 内。");
        if (!In(MaxHomopolymer, 1, 35) || !In(GcClamp, 0, MinLength ?? 15))
            throw new ArgumentException("连续相同碱基上限须在 1–35 nt 内；GC clamp 不能超过引物长度下限。");
    }

    public DesignParameters Apply(DesignParameters p)
    {
        Validate();
        var minLength = MinLength ?? PurposeDefaults.UnrestrictedMinLength;
        var maxLength = MaxLength ?? PurposeDefaults.UnrestrictedMaxLength;
        var minTm = MinTm ?? Math.Min(57, MaxTm ?? p.OptTm);
        var maxTm = MaxTm ?? Math.Max(63, MinTm ?? p.OptTm);
        return p with
        {
            MinLength = minLength, MaxLength = maxLength, OptLength = Math.Clamp(p.OptLength, minLength, maxLength),
            MinTm = minTm, MaxTm = maxTm, OptTm = Math.Clamp(p.OptTm, minTm, maxTm),
            MinGc = MinGc ?? 0, MaxGc = MaxGc ?? 100,
            MaxTmDifference = MaxTmDifference ?? PurposeDefaults.UnrestrictedTmDifference,
            MaxHairpinTm = MaxHairpinTm ?? p.MaxHairpinTm, MaxSelfAnyTm = MaxSelfAnyTm ?? p.MaxSelfAnyTm,
            MaxSelfEndTm = MaxSelfEndTm ?? p.MaxSelfEndTm, MaxPairAnyTm = MaxPairAnyTm ?? p.MaxPairAnyTm,
            MaxPairEndTm = MaxPairEndTm ?? p.MaxPairEndTm, MaxHomopolymer = MaxHomopolymer ?? p.MaxHomopolymer,
            GcClamp = GcClamp ?? 0
        };
    }
}
