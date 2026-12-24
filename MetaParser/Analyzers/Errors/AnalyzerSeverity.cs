namespace MetaParser.Analyzers.Errors
{
    public enum AnalyzerSeverity
    {
        // Flags a construct that is legal but likely unintended; codegen proceeds.
        Warning,
        // Flags a construct codegen cannot safely produce a working parser for; codegen must refuse.
        Error
    }
}
