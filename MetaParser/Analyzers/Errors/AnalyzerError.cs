namespace MetaParser.Analyzers.Errors
{
    public class SyntaxAnalyzerError
    {
        public string Message { get; set; }
        
        public SyntaxAnalyzerError(string message)
        {
            Message = message;
        }
    }
}