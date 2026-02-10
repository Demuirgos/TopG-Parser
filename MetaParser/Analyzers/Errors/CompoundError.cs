namespace MetaParser.Analyzers.Errors
{
    public class CompoundError : SyntaxAnalyzerError
    {
        public SyntaxAnalyzerError?[] Errors { get; set; }

        public CompoundError(SyntaxAnalyzerError?[] errors)
            : base($"Multiple errors detected ({errors?.Length ?? 0} errors) :\n {errors.Select(e => $"\t- {e?.Message}.\n").Aggregate((a, b) => a + b)}")
        {
            Errors = errors ?? Array.Empty<SyntaxAnalyzerError>();
        }

        public CompoundError(string message, SyntaxAnalyzerError?[] errors)
            : base(message)
        {
            Errors = errors ?? Array.Empty<SyntaxAnalyzerError>();
        }

        public CompoundError(string message)
            : base(message)
        {
            Errors = Array.Empty<SyntaxAnalyzerError>();
        }
    }
}