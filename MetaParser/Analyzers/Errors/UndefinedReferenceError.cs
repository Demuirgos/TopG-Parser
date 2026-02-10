namespace MetaParser.Analyzers.Errors
{
    public class UndefinedReferenceError(string reference) 
        : SyntaxAnalyzerError($"Undefined reference detected: {reference}")
    {
        public string Reference { get; set; } = reference;
        
    }
}