using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SelectTranslate.Config;
using SelectTranslate.Localization;

namespace SelectTranslate.Translation;

/// <summary>
/// Single provider for every OpenAI-compatible endpoint, including local Ollama (/v1/chat/completions).
/// </summary>
public sealed class OpenAiCompatibleProvider : ITranslationProvider
{
    private readonly HttpClient _http;
    private readonly string _kind;
    private readonly string _baseUrl;
    private readonly string _model;
    private readonly string _apiKey;

    public OpenAiCompatibleProvider(HttpClient http, AppConfig config)
    {
        _http = http;
        _kind = (config.Provider ?? "").Trim().ToLowerInvariant();
        _baseUrl = NormalizeBaseUrl(_kind, config.BaseUrl);
        _model = (config.Model ?? "").Trim();
        _apiKey = (config.ApiKey ?? "").Trim();
    }

    public string DisplayName => _kind == "ollama" ? $"Ollama · {_model}" : _model;

    private string Endpoint => _baseUrl + "/chat/completions";

    public static string NormalizeBaseUrl(string kind, string? baseUrl)
    {
        var url = (baseUrl ?? "").Trim().TrimEnd('/');
        if (url.Length == 0)
        {
            return "";
        }

        const string chatSuffix = "/chat/completions";
        if (url.EndsWith(chatSuffix, StringComparison.OrdinalIgnoreCase))
        {
            url = url[..^chatSuffix.Length];
        }

        if (kind == "ollama" && !url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            url += "/v1";
        }

        return url;
    }

    public async IAsyncEnumerable<string> StreamAsync(
        string text,
        string targetLanguage,
        string promptTemplate,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var prompt = PromptBuilder.Build(promptTemplate, targetLanguage);
        var payload = new ChatRequest
        {
            Model = _model,
            Messages = new List<ChatMessage>
            {
                new() { Role = "system", Content = prompt },
                new() { Role = "user", Content = text },
            },
            Stream = true,
            Temperature = 0.2,
        };

        using var request = CreateRequest(payload);
        using var response = await SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new TranslationException(MapStatusError((int)response.StatusCode, errorBody));
        }

        var mediaType = response.Content.Headers.ContentType?.MediaType ?? "";
        if (mediaType.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase)
            || mediaType.Contains("ndjson", StringComparison.OrdinalIgnoreCase))
        {
            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await foreach (var data in SseParser.ReadDataEventsAsync(stream, ct).ConfigureAwait(false))
            {
                var content = ExtractContent(data);
                if (!string.IsNullOrEmpty(content))
                {
                    yield return content;
                }
            }

            yield break;
        }

        // Some proxies ignore stream:true and return a plain JSON body or an SSE body without the right content type.
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (body.TrimStart().StartsWith("data:", StringComparison.Ordinal))
        {
            foreach (var data in SseParser.ReadDataEvents(body))
            {
                var content = ExtractContent(data);
                if (!string.IsNullOrEmpty(content))
                {
                    yield return content;
                }
            }

            yield break;
        }

        var full = ExtractContent(body);
        if (!string.IsNullOrEmpty(full))
        {
            yield return full;
            yield break;
        }

        throw new TranslationException(Loc.Get("Err_Unparseable"));
    }

    public async Task TestConnectionAsync(CancellationToken ct)
    {
        var payload = new ChatRequest
        {
            Model = _model,
            Messages = new List<ChatMessage>
            {
                new() { Role = "system", Content = "Connectivity test. Reply with OK." },
                new() { Role = "user", Content = "ping" },
            },
            Stream = false,
            Temperature = 0,
            MaxTokens = 8,
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

        using var request = CreateRequest(payload);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TranslationException(Loc.Get("Err_ConnectTimeout"));
        }
        catch (HttpRequestException ex)
        {
            throw MapConnectionException(ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new TranslationException(MapStatusError((int)response.StatusCode, body));
            }

            ChatChunk? chunk = null;
            try
            {
                if (body.TrimStart().StartsWith("data:", StringComparison.Ordinal))
                {
                    var data = SseParser.ReadDataEvents(body).FirstOrDefault();
                    if (data != null)
                    {
                        chunk = JsonSerializer.Deserialize(data, TranslationJsonContext.Default.ChatChunk);
                    }
                }
                else
                {
                    chunk = JsonSerializer.Deserialize(body, TranslationJsonContext.Default.ChatChunk);
                }
            }
            catch (JsonException)
            {
                chunk = null;
            }

            if (chunk?.Error != null && !string.IsNullOrWhiteSpace(chunk.Error.Message))
            {
                throw new TranslationException(Loc.Format("Err_ModelError", chunk.Error.Message.Trim()));
            }

            if (chunk?.Choices == null || chunk.Choices.Count == 0)
            {
                throw new TranslationException(Loc.Get("Err_FormatNotOpenAi"));
            }
        }
    }

    private HttpRequestMessage CreateRequest(ChatRequest payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        if (_apiKey.Length > 0)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        var json = JsonSerializer.Serialize(payload, TranslationJsonContext.Default.ChatRequest);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TranslationException(Loc.Get("Err_Timeout"));
        }
        catch (HttpRequestException ex)
        {
            throw MapConnectionException(ex);
        }
    }

    private static string? ExtractContent(string data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        ChatChunk? chunk;
        try
        {
            chunk = JsonSerializer.Deserialize(data, TranslationJsonContext.Default.ChatChunk);
        }
        catch (JsonException)
        {
            return null;
        }

        if (chunk == null)
        {
            return null;
        }

        if (chunk.Error != null && !string.IsNullOrWhiteSpace(chunk.Error.Message))
        {
            throw new TranslationException(Loc.Format("Err_ModelError", chunk.Error.Message.Trim()));
        }

        if (chunk.Choices == null || chunk.Choices.Count == 0)
        {
            return null;
        }

        foreach (var choice in chunk.Choices)
        {
            var content = choice.Delta?.Content;
            if (string.IsNullOrEmpty(content))
            {
                content = choice.Message?.Content;
            }

            if (!string.IsNullOrEmpty(content))
            {
                return content;
            }
        }

        return null;
    }

    private static string ExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "";
        }

        try
        {
            var chunk = JsonSerializer.Deserialize(body, TranslationJsonContext.Default.ChatChunk);
            var message = chunk?.Error?.Message;
            if (!string.IsNullOrWhiteSpace(message))
            {
                message = message.Trim().ReplaceLineEndings(" ");
                return message.Length > 200 ? message[..200] + "…" : message;
            }
        }
        catch (JsonException)
        {
            // Not JSON; ignore.
        }

        return "";
    }

    private string MapStatusError(int status, string body)
    {
        var serverMessage = ExtractErrorMessage(body);
        var detail = string.IsNullOrWhiteSpace(serverMessage) ? "" : Loc.Format("Err_DetailSuffix", serverMessage);
        return status switch
        {
            401 or 403 => Loc.Get("Err_ApiKeyInvalid"),
            404 => Loc.Format("Err_NotFound", detail),
            429 => Loc.Format("Err_RateLimited", detail),
            400 => Loc.Format("Err_BadRequest", detail),
            >= 500 => Loc.Format("Err_Server", status, detail),
            _ => Loc.Format("Err_GenericStatus", status, detail),
        };
    }

    private TranslationException MapConnectionException(HttpRequestException ex)
    {
        LogService.Warn($"Connection to {_baseUrl} failed: {ex.Message}");
        var message = _kind == "ollama"
            ? Loc.Format("Err_ConnectOllama", _baseUrl, _model)
            : Loc.Format("Err_ConnectOpenAi", _baseUrl);
        return new TranslationException(message, ex);
    }
}
