namespace QpcrPrimerStudio.Core;

public sealed record PurposeDefaults(int MinLength, int OptLength, int MaxLength,
    double MinTm, double OptTm, double MaxTm, double MaxTmDifference)
{
    public const int MinGc = 40, MaxGc = 60;
    public const int ExpressionMinProduct = 70, ExpressionMaxProduct = 150;
    public const int UnrestrictedMinLength = 15, UnrestrictedMaxLength = 35;
    public const double UnrestrictedTmDifference = 100;
    public static PurposeDefaults Expression { get; } = new(18, 20, 24, 58, 60, 62, 2);
    public static PurposeDefaults Identification { get; } = new(UnrestrictedMinLength, 20, UnrestrictedMaxLength, 57, 60, 63, UnrestrictedTmDifference);
    public static PurposeDefaults Cloning => Identification;

    public static PurposeDefaults For(PcrPurpose? purpose) => purpose switch
    {
        null => Expression, PcrPurpose.Identification => Identification, PcrPurpose.Cloning => Cloning,
        _ => throw new ArgumentOutOfRangeException(nameof(purpose))
    };

    public DesignParameters ApplyTo(DesignParameters p) => p with
    {
        MinLength = MinLength, OptLength = OptLength, MaxLength = MaxLength,
        MinTm = MinTm, OptTm = OptTm, MaxTm = MaxTm, MaxTmDifference = MaxTmDifference,
        MinGc = this == Expression ? MinGc : 0, MaxGc = this == Expression ? MaxGc : 100,
        MinProduct = this == Expression ? ExpressionMinProduct : p.MinProduct,
        MaxProduct = this == Expression ? ExpressionMaxProduct : p.MaxProduct
    };
}
