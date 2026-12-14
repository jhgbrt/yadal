using System.Text.RegularExpressions;

namespace Net.Code.ADONet;

internal static class StringExtensions
{
    extension(string str)
    {
        public string ToUpperRemoveSpecialChars()
            => string.IsNullOrEmpty(str) ? str : Regex.Replace(str, @"([^\w]|_)", "").ToUpperInvariant();

        public string ToPascalCase() => str?.Aggregate(
            (sb: new StringBuilder(), transform: (Func<char, char>)char.ToUpper),
            (t, c) => char.IsLetterOrDigit(c) ? (t.sb.Append(t.transform(c)), char.ToLower) : (t.sb, char.ToUpper)
            ).sb.ToString() ?? string.Empty;

        public string PascalCaseToSentence()
            => string.IsNullOrEmpty(str) ? str : string.Join(" ", SplitUpperCase(str));

        public string ToUpperWithUnderscores()
            => string.Join("_", SplitUpperCase(str).Select(s => s.ToUpperInvariant()));

        public string ToLowerWithUnderscores()
            => string.Join("_", SplitUpperCase(str).Select(s => s.ToLowerInvariant()));

        public string NoOp()
            => str;
    }

    // Splits at each word start: an upper case letter after a lower case letter or a digit ("OrderDate"
    // -> "Order", "Date"), or the last capital of a run that is followed by a lower case letter
    // ("XMLParser" -> "XML", "Parser"). A run of capitals is one word: "OrderID" -> "Order", "ID".
    private static IEnumerable<string> SplitUpperCase(string source)
    {
        var wordStart = 0;
        for (var i = 1; i < source.Length; i++)
        {
            var previous = source[i - 1];
            var startsWord = char.IsUpper(source[i])
                && (char.IsLower(previous) || char.IsDigit(previous)
                    || (char.IsUpper(previous) && i + 1 < source.Length && char.IsLower(source[i + 1])));
            if (startsWord)
            {
                yield return source.Substring(wordStart, i - wordStart);
                wordStart = i;
            }
        }
        yield return source.Substring(wordStart);
    }
}
