namespace MetaParser.Analyzers.Errors
{
    public class SyntaxAnalyzerError
    {
        public string Message { get; set; }
        public AnalyzerSeverity Severity { get; set; }

        public SyntaxAnalyzerError(string message, AnalyzerSeverity severity = AnalyzerSeverity.Error)
        {
            Message = message;
            Severity = severity;
        }
    }
}
