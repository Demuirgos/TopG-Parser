[AttributeUsage(AttributeTargets.All)]
public class AnalyzerOrderAttribute : Attribute
{
    public int Value { get; set; }

    public AnalyzerOrderAttribute(int value)
    {
        Value = value;
    }
}