namespace Questify.Domain;

public sealed class QualityRulesFixture
{
    public QualityRulesFixture(string a, string b, string c)
    {
        _ = (a, b, c);
    }

    public static string Format(string first, string second, string third) => $"{first}-{second}-{third}";
}
