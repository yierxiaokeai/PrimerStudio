using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using QpcrPrimerStudio.Core;

namespace QpcrPrimerStudio.Desktop;

public sealed partial class CloningLimitField(string key, string label, Func<CloningSearchLimits, double?> getValue) : ObservableObject
{
    public string Key { get; } = key;
    public string Label { get; } = label;
    internal Func<CloningSearchLimits, double?> GetValue { get; } = getValue;
    [ObservableProperty] private string text = "";
}

public sealed class CloningLimitEditor
{
    public IReadOnlyList<CloningLimitField> Basic { get; } =
    [
        new(nameof(CloningSearchLimits.MinLength), "最短引物（nt）", p => p.MinLength),
        new(nameof(CloningSearchLimits.MaxLength), "最长引物（nt）", p => p.MaxLength),
        new(nameof(CloningSearchLimits.MinTm), "最低 Tm（°C）", p => p.MinTm),
        new(nameof(CloningSearchLimits.MaxTm), "最高 Tm（°C）", p => p.MaxTm),
        new(nameof(CloningSearchLimits.MinGc), "最低 GC（%）", p => p.MinGc),
        new(nameof(CloningSearchLimits.MaxGc), "最高 GC（%）", p => p.MaxGc),
        new(nameof(CloningSearchLimits.MaxTmDifference), "最大配对 Tm 差（°C）", p => p.MaxTmDifference)
    ];
    public IReadOnlyList<CloningLimitField> Structure { get; } =
    [
        new(nameof(CloningSearchLimits.MaxHairpinTm), "发卡 Tm 上限（°C）", p => p.MaxHairpinTm),
        new(nameof(CloningSearchLimits.MaxSelfAnyTm), "自二聚体 ANY 上限（°C）", p => p.MaxSelfAnyTm),
        new(nameof(CloningSearchLimits.MaxSelfEndTm), "自二聚体 END 上限（°C）", p => p.MaxSelfEndTm),
        new(nameof(CloningSearchLimits.MaxPairAnyTm), "异二聚体 ANY 上限（°C）", p => p.MaxPairAnyTm),
        new(nameof(CloningSearchLimits.MaxPairEndTm), "异二聚体 END 上限（°C）", p => p.MaxPairEndTm),
        new(nameof(CloningSearchLimits.MaxHomopolymer), "连续相同碱基上限（nt）", p => p.MaxHomopolymer),
        new(nameof(CloningSearchLimits.GcClamp), "3′ 端连续 GC 基数（nt）", p => p.GcClamp)
    ];
    private readonly Dictionary<string, CloningLimitField> fields;
    private bool loading;
    public event Action? Edited;

    public CloningLimitEditor()
    {
        fields = Basic.Concat(Structure).ToDictionary(f => f.Key);
        foreach (var field in fields.Values)
            field.PropertyChanged += (_, _) => { if (!loading) Edited?.Invoke(); };
    }

    internal Dictionary<string, string>? Snapshot()
    {
        var entered = fields.Values.Where(f => !string.IsNullOrWhiteSpace(f.Text)).ToDictionary(f => f.Key, f => f.Text);
        return entered.Count == 0 ? null : entered;
    }

    internal static string Describe(CloningSearchLimits limits)
    {
        var editor = new CloningLimitEditor();
        return string.Join("；", editor.fields.Values.Select(f => (f.Label, Value: f.GetValue(limits)))
            .Where(f => f.Value.HasValue).Select(f => $"{f.Label} {f.Value:g}"));
    }

    internal void Load(IReadOnlyDictionary<string, string>? entered, CloningSearchLimits? limits = null)
    {
        loading = true;
        try
        {
            foreach (var field in fields.Values)
                field.Text = entered is not null ? entered.GetValueOrDefault(field.Key) ?? "" :
                    limits is null ? "" : field.GetValue(limits)?.ToString("G", CultureInfo.InvariantCulture) ?? "";
        }
        finally { loading = false; }
        Edited?.Invoke();
    }

    internal CloningSearchLimits? Read()
    {
        if (fields.Values.All(f => string.IsNullOrWhiteSpace(f.Text))) return null;
        double? Number(string key)
        {
            var field = fields[key];
            if (string.IsNullOrWhiteSpace(field.Text)) return null;
            if (double.TryParse(field.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n)) return n;
            throw new ArgumentException($"{field.Label}请填有效数字，或留空。");
        }
        int? Integer(string key)
        {
            var field = fields[key];
            if (string.IsNullOrWhiteSpace(field.Text)) return null;
            if (int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) return n;
            throw new ArgumentException($"{field.Label}请填整数，或留空。");
        }
        var limits = new CloningSearchLimits(
            Integer(nameof(CloningSearchLimits.MinLength)), Integer(nameof(CloningSearchLimits.MaxLength)),
            Number(nameof(CloningSearchLimits.MinTm)), Number(nameof(CloningSearchLimits.MaxTm)),
            Number(nameof(CloningSearchLimits.MinGc)), Number(nameof(CloningSearchLimits.MaxGc)), Number(nameof(CloningSearchLimits.MaxTmDifference)),
            Number(nameof(CloningSearchLimits.MaxHairpinTm)), Number(nameof(CloningSearchLimits.MaxSelfAnyTm)), Number(nameof(CloningSearchLimits.MaxSelfEndTm)),
            Number(nameof(CloningSearchLimits.MaxPairAnyTm)), Number(nameof(CloningSearchLimits.MaxPairEndTm)),
            Integer(nameof(CloningSearchLimits.MaxHomopolymer)), Integer(nameof(CloningSearchLimits.GcClamp)));
        limits.Validate();
        return limits;
    }
}
