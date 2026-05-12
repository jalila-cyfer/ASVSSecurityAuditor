namespace ASVSSecurityAuditor.Core.DTOs;

public static class CodeScanEvidenceBuilder
{
    public static List<CodeScanEvidenceLineDto> Build(string content, int problemLineNumber, int contextLines = 2)
    {
        var lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length == 0 || problemLineNumber <= 0)
        {
            return [];
        }

        var startLine = Math.Max(1, problemLineNumber - contextLines);
        var endLine = Math.Min(lines.Length, problemLineNumber + contextLines);

        var evidence = new List<CodeScanEvidenceLineDto>();
        for (var lineNumber = startLine; lineNumber <= endLine; lineNumber++)
        {
            evidence.Add(new CodeScanEvidenceLineDto
            {
                LineNumber = lineNumber,
                Content = lines[lineNumber - 1],
                IsProblemLine = lineNumber == problemLineNumber
            });
        }

        return evidence;
    }
}
