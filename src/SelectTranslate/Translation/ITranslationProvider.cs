using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SelectTranslate.Translation;

public interface ITranslationProvider
{
    /// <summary>Short display label, e.g. the model name.</summary>
    string DisplayName { get; }

    IAsyncEnumerable<string> StreamAsync(string text, string targetLanguage, string promptTemplate, CancellationToken ct);

    Task TestConnectionAsync(CancellationToken ct);
}
