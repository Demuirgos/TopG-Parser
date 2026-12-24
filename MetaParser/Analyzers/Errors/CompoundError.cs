namespace MetaParser.Analyzers.Errors
{
    public class CompoundError : SyntaxAnalyzerError
    {
        public SyntaxAnalyzerError?[] Errors { get; set; }

        public CompoundError(SyntaxAnalyzerError?[] errors)
            : base(BuildMessage(errors), AggregateSeverity(errors))
        {
            Errors = errors ?? Array.Empty<SyntaxAnalyzerError>();
        }

        public CompoundError(string message, SyntaxAnalyzerError?[] errors)
            : base(message, AggregateSeverity(errors))
        {
            Errors = errors ?? Array.Empty<SyntaxAnalyzerError>();
        }

        public CompoundError(string message)
            : base(message)
        {
            Errors = Array.Empty<SyntaxAnalyzerError>();
        }

        private static AnalyzerSeverity AggregateSeverity(SyntaxAnalyzerError?[] errors) =>
            errors is { Length: > 0 } && errors.Any(e => e?.Severity == AnalyzerSeverity.Error)
                ? AnalyzerSeverity.Error
                : AnalyzerSeverity.Warning;

        private static string BuildMessage(SyntaxAnalyzerError?[] errors) =>
            $"{errors?.Length ?? 0} issue(s) detected:\n" +
            (errors is { Length: > 0 }
                ? errors.Select(e => $"\t- [{e?.Severity}] {e?.Message}.\n").Aggregate((a, b) => a + b)
                : string.Empty);
    }
}
