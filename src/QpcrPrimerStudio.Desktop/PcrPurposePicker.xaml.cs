using System.ComponentModel;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QpcrPrimerStudio.Core;

namespace QpcrPrimerStudio.Desktop;

public partial class PcrPurposePicker : UserControl
{
    public PcrPurposePicker() => InitializeComponent();
}

public sealed partial class PcrPurposeInput : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(UsesCoordinates), nameof(IsIdentification), nameof(IsCloning), nameof(RegionLabel), nameof(Hint))]
    private int purposeIndex;
    [ObservableProperty] private string startText = "";
    [ObservableProperty] private string endText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowDefaultsAction))] private string minText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowDefaultsAction))] private string maxText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowDefaultsAction))] private bool followPurposeDefaults = true;
    public bool ShowDefaultsAction => !IsCloning && (UsesCoordinates || !FollowPurposeDefaults);
    public bool UsesCoordinates => PurposeIndex > 0;
    public bool IsIdentification => PurposeIndex == 1;
    public bool IsCloning => PurposeIndex == 2;
    public string RegionLabel => IsIdentification ? "标记区间" : "克隆片段";
    public string Hint => IsIdentification ? "坐标从 1 开始，含末位。两端留空取模板中点。产物长度仅用于标记超出范围的候选。"
        : "坐标从 1 开始，含末位。起点留空从第 1 位开始，末位留空至模板末端。";
    public string Problem { get; private set; } = "";
    public CloningLimitEditor CloningLimits { get; } = new();
    public PcrDesignGoal? LastValidGoal { get; private set; }
    public event Action? Edited;
    internal event Action? ApplyDefaultFields;
    private bool replacing;

    public PcrPurposeInput() => CloningLimits.Edited += () =>
    {
        if (!replacing && IsCloning) ValidateEdit();
    };

    partial void OnPurposeIndexChanged(int value)
    {
        if (!replacing && FollowPurposeDefaults) ApplyDefaultFields?.Invoke();
        OnPropertyChanged(nameof(ShowDefaultsAction));
    }

    [RelayCommand]
    private void ClearCloningLimits() => CloningLimits.Load(null);

    [RelayCommand]
    private void UsePurposeDefaults()
    {
        if (IsIdentification)
        {
            MinText = "";
            MaxText = "";
        }
        FollowPurposeDefaults = true;
        ApplyDefaultFields?.Invoke();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!replacing && e.PropertyName is (nameof(PurposeIndex) or nameof(StartText) or nameof(EndText) or nameof(MinText) or nameof(MaxText)))
        {
            ValidateEdit();
        }
    }

    private void ValidateEdit()
    {
        try { LastValidGoal = ReadGoal(); Problem = ""; }
        catch (ArgumentException ex) { Problem = ex.Message; }
        OnPropertyChanged(nameof(Problem)); Edited?.Invoke();
    }

    public PcrPurposeDraft? PendingDraft() => Problem.Length == 0 ? null :
        new(IsIdentification ? PcrPurpose.Identification : PcrPurpose.Cloning, StartText, EndText, MinText, MaxText);

    public PcrDesignGoal? ReadGoal()
    {
        if (!UsesCoordinates) return null;
        static int? Coordinate(string value) => string.IsNullOrWhiteSpace(value) ? null :
            int.TryParse(value, out var n) && n > 0 ? n : throw new ArgumentException("坐标请填写从 1 开始的整数，或留空。");
        var first = Coordinate(StartText); var last = Coordinate(EndText);
        if (last < first) throw new ArgumentException("末位不能小于起点。");
        if (!IsIdentification) return new PcrDesignGoal(PcrPurpose.Cloning, first, last) { EndpointOnly = true, CloningLimits = CloningLimits.Read() };
        static int ProductBound(string text) => string.IsNullOrWhiteSpace(text) ? 0 :
            int.TryParse(text, out var bound) && bound >= 40 ? bound : throw new ArgumentException("鉴定产物长度请填写 ≥40 bp 的整数，或留空。");
        var min = ProductBound(MinText); var max = ProductBound(MaxText);
        if (max > 0 && min > max) throw new ArgumentException("最大产物长度不能小于最小产物长度。");
        return new PcrDesignGoal(PcrPurpose.Identification, first, last, min, max) { AdvisoryLimits = true };
    }

    public void Load(PcrDesignGoal? goal, PcrPurposeDraft? draft = null)
    {
        replacing = true;
        try
        {
            LastValidGoal = goal;
            PurposeIndex = (draft?.Purpose ?? goal?.Purpose) switch { PcrPurpose.Identification => 1, PcrPurpose.Cloning => 2, _ => 0 };
            StartText = draft?.StartText ?? goal?.Start?.ToString() ?? ""; EndText = draft?.EndText ?? goal?.End?.ToString() ?? "";
            MinText = draft?.MinText ?? (goal?.MarkerMinProduct is > 0 ? goal.MarkerMinProduct.ToString() : "");
            MaxText = draft?.MaxText ?? (goal?.MarkerMaxProduct is > 0 ? goal.MarkerMaxProduct.ToString() : "");
            if (goal?.Purpose == PcrPurpose.Cloning) CloningLimits.Load(null, goal.CloningLimits);
        }
        finally { replacing = false; }
        ValidateEdit();
    }

    public PcrPurposeInput Copy()
    {
        var copy = new PcrPurposeInput { PurposeIndex = PurposeIndex, StartText = StartText, EndText = EndText, MinText = MinText, MaxText = MaxText, FollowPurposeDefaults = FollowPurposeDefaults };
        copy.CloningLimits.Load(CloningLimits.Snapshot());
        copy.LastValidGoal = LastValidGoal;
        return copy;
    }
}

public partial class MainViewModel
{
    public PcrPurposeInput PurposeInput { get; } = new();
    public PcrDesignGoal? PcrGoal
    {
        get => PurposeInput.ReadGoal();
        set { PurposeInput.Load(value); if (PurposeInput.FollowPurposeDefaults) ApplyDefaultFields(); }
    }

    private bool applyingDefaultFields;
    private void ApplyDefaultFields()
    {
        var p = PurposeDefaults.For(PurposeInput.UsesCoordinates ? (PurposeInput.IsIdentification ? PcrPurpose.Identification : PcrPurpose.Cloning) : null);
        applyingDefaultFields = true;
        try
        {
            MinLength = PurposeInput.UsesCoordinates ? "" : p.MinLength.ToString();
            OptLength = PurposeInput.UsesCoordinates ? "" : p.OptLength.ToString();
            MaxLength = PurposeInput.UsesCoordinates ? "" : p.MaxLength.ToString();
            MinTm = p.MinTm.ToString(System.Globalization.CultureInfo.InvariantCulture);
            OptTm = p.OptTm.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MaxTm = p.MaxTm.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MaxTmDifference = PurposeInput.UsesCoordinates ? "" : p.MaxTmDifference.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MinGc = PurposeInput.UsesCoordinates ? "" : PurposeDefaults.MinGc.ToString();
            MaxGc = PurposeInput.UsesCoordinates ? "" : PurposeDefaults.MaxGc.ToString();
            if (!PurposeInput.UsesCoordinates)
            {
                MinProduct = PurposeDefaults.ExpressionMinProduct.ToString(); MaxProduct = PurposeDefaults.ExpressionMaxProduct.ToString();
            }
        }
        finally { applyingDefaultFields = false; }
        if (!loading) dirty = true;
    }
}
