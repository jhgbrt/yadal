using System.IO.Compression;
using System.Text;

namespace Net.Code.ADONet.Playground;

/// <summary>
/// The playground's state in its address: <c>?sample=quickstart/run-some-sql</c> for an unchanged sample, or
/// <c>?code=…</c> with the code deflated and base64url-encoded. Unknown or undecodable parameters are ignored.
/// </summary>
internal sealed record PlaygroundLink(string? Sample = null, string? Code = null)
{
    public string ToQuery() => Sample is not null
        ? "?sample=" + Uri.EscapeDataString(Sample)
        : "?code=" + Encode(Code ?? string.Empty);

    public static PlaygroundLink Parse(string? query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in (query ?? string.Empty).TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
            {
                values.TryAdd(pair[..separator], Uri.UnescapeDataString(pair[(separator + 1)..]));
            }
        }

        if (values.TryGetValue("sample", out var sample) && Samples.Find(sample) is not null)
        {
            return new PlaygroundLink(Sample: sample);
        }

        if (values.TryGetValue("code", out var code) && TryDecode(code, out var text) && text.Length > 0)
        {
            return new PlaygroundLink(Code: text);
        }

        return new PlaygroundLink();
    }

    /// <summary>UTF-8, raw deflate, base64url without padding.</summary>
    public static string Encode(string text)
    {
        using var buffer = new MemoryStream();
        using (var deflate = new DeflateStream(buffer, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            deflate.Write(Encoding.UTF8.GetBytes(text));
        }

        return Convert.ToBase64String(buffer.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static bool TryDecode(string encoded, out string text)
    {
        text = string.Empty;
        try
        {
            var base64 = encoded.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
            using var deflate = new DeflateStream(new MemoryStream(Convert.FromBase64String(base64)), CompressionMode.Decompress);
            using var reader = new StreamReader(deflate, Encoding.UTF8);
            text = reader.ReadToEnd();
            return true;
        }
        catch (Exception e) when (e is FormatException or InvalidDataException)
        {
            return false;
        }
    }
}
