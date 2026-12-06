namespace QpcrPrimerStudio.Core;

internal static class IdentificationAdvisories
{
    public static List<string> For(PrimerCandidate pair, DesignParameters settings, PcrDesignGoal goal)
    {
        var warnings = new List<string>();
        void Limit(string label, double value, double min, double max, string unit)
        {
            if (value < min || value > max)
                warnings.Add($"{label} {value:g4} {unit}，设定 {min:g4}–{max:g4} {unit}");
        }
        void Maximum(string label, double value, double max, string unit)
        {
            if (value > max) warnings.Add($"{label} {value:g4} {unit}，设定 ≤{max:g4} {unit}");
        }
        foreach (var (primer, name, start, length) in new[]
        {
            (pair.Forward, "F", settings.ForwardRegionStart, settings.ForwardRegionLength),
            (pair.Reverse, "R", settings.ReverseRegionStart, settings.ReverseRegionLength)
        })
        {
            Limit($"{name} 长度", primer.Sequence.Length, settings.MinLength, settings.MaxLength, "nt");
            Limit($"{name} Tm", primer.Tm, settings.MinTm, settings.MaxTm, "°C");
            Limit($"{name} GC", primer.Gc, settings.MinGc, settings.MaxGc, "%");
            Maximum($"{name} 发卡 Tm", primer.HairpinTm, settings.MaxHairpinTm, "°C");
            Maximum($"{name} 自二聚体 ANY", primer.SelfAnyTm, settings.MaxSelfAnyTm, "°C");
            Maximum($"{name} 自二聚体 END", primer.SelfEndTm, settings.MaxSelfEndTm, "°C");
            var longest = 0; var repeats = 0; var previous = '\0';
            foreach (var nucleotide in primer.Sequence)
            {
                repeats = nucleotide == previous ? repeats + 1 : 1;
                longest = Math.Max(longest, repeats);
                previous = nucleotide;
            }
            Maximum($"{name} 连续相同碱基", longest, settings.MaxHomopolymer, "nt");
            if (primer.Sequence.TakeLast(settings.GcClamp).Count(b => b is 'G' or 'C') != settings.GcClamp)
                warnings.Add($"{name} 不满足 3′ 端 GC clamp");
            if (length > 0 && (primer.Start < start || primer.End >= (long)start + length))
                warnings.Add($"{name} 超出设定的搜索区域");
            if (settings.ExcludedRegions.Any(r => primer.Start < (long)r.Start + r.Length && primer.End >= r.Start))
                warnings.Add($"{name} 结合位点与排除区域重叠");
        }
        Maximum("F/R Tm 差", Math.Abs(pair.Forward.Tm - pair.Reverse.Tm), settings.MaxTmDifference, "°C");
        Maximum("异二聚体 ANY", pair.PairAnyTm, settings.MaxPairAnyTm, "°C");
        Maximum("异二聚体 END", pair.PairEndTm, settings.MaxPairEndTm, "°C");
        if (goal.MarkerMinProduct > 0 && pair.ProductLength < goal.MarkerMinProduct)
            warnings.Add($"产物 {pair.ProductLength} bp，小于设定的 {goal.MarkerMinProduct} bp");
        if (goal.MarkerMaxProduct > 0 && pair.ProductLength > goal.MarkerMaxProduct)
            warnings.Add($"产物 {pair.ProductLength} bp，大于设定的 {goal.MarkerMaxProduct} bp");
        if (settings.IncludedLength > 0 && (pair.Forward.Start < settings.IncludedStart ||
            pair.Reverse.End >= (long)settings.IncludedStart + settings.IncludedLength))
            warnings.Add("产物超出设定的包含区域");
        return warnings;
    }
}
