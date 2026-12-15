using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SelectTranslate.Translation;

/// <summary>
/// Minimal Server-Sent Events reader tailored for OpenAI-compatible chat completion streams.
/// Pure and dependency-free so it can be reasoned about in isolation.
/// </summary>
public static class SseParser
{
    public static async IAsyncEnumerable<string> ReadDataEventsAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        var data = new StringBuilder();

        while (true)
        {
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line == null)
            {
                break;
            }

            if (line.Length == 0)
            {
                if (data.Length > 0)
                {
                    var payload = data.ToString();
                    data.Clear();
                    if (payload.Trim() == "[DONE]")
                    {
                        yield break;
                    }

                    yield return payload;
                }

                continue;
            }

            if (line[0] == ':')
            {
                // Comment line.
                continue;
            }

            if (!line.StartsWith("data:", System.StringComparison.Ordinal))
            {
                // event:, id:, retry: and unknown fields are ignored.
                continue;
            }

            var value = line.Substring(5);
            if (value.StartsWith(' '))
            {
                value = value.Substring(1);
            }

            if (value.Trim() == "[DONE]")
            {
                if (data.Length > 0)
                {
                    yield return data.ToString();
                    data.Clear();
                }

                yield break;
            }

            if (data.Length > 0)
            {
                data.Append('\n');
            }

            data.Append(value);
        }

        if (data.Length > 0)
        {
            var payload = data.ToString();
            if (payload.Trim() != "[DONE]")
            {
                yield return payload;
            }
        }
    }

    public static IEnumerable<string> ReadDataEvents(string content)
    {
        using var reader = new StringReader(content ?? "");
        var data = new StringBuilder();

        while (true)
        {
            var line = reader.ReadLine();
            if (line == null)
            {
                break;
            }

            if (line.Length == 0)
            {
                if (data.Length > 0)
                {
                    var payload = data.ToString();
                    data.Clear();
                    if (payload.Trim() == "[DONE]")
                    {
                        yield break;
                    }

                    yield return payload;
                }

                continue;
            }

            if (line[0] == ':')
            {
                continue;
            }

            if (!line.StartsWith("data:", System.StringComparison.Ordinal))
            {
                continue;
            }

            var value = line.Substring(5);
            if (value.StartsWith(' '))
            {
                value = value.Substring(1);
            }

            if (value.Trim() == "[DONE]")
            {
                if (data.Length > 0)
                {
                    yield return data.ToString();
                    data.Clear();
                }

                yield break;
            }

            if (data.Length > 0)
            {
                data.Append('\n');
            }

            data.Append(value);
        }

        if (data.Length > 0)
        {
            var payload = data.ToString();
            if (payload.Trim() != "[DONE]")
            {
                yield return payload;
            }
        }
    }
}
