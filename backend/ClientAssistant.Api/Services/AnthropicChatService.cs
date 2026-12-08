using System.Text;
using System.Text.Json.Nodes;
using ClientAssistant.Api.Models;

namespace ClientAssistant.Api.Services;

/// <summary>
/// Talks to the Anthropic Messages API with streaming. Every piece of text
/// is forwarded to the caller as soon as it arrives.
/// </summary>
public class AnthropicChatService
{
    private const string SystemPrompt =
        "You are an assistant for relationship managers at a private bank. " +
        "Answer briefly and clearly in plain text, without markdown.";

    private readonly HttpClient _http;
    private readonly string? _apiKey;
    private readonly string _model;

    public AnthropicChatService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["ANTHROPIC_API_KEY"];
        _model = config["Anthropic:Model"] ?? "claude-haiku-5-5";
    }

    public async Task StreamReplyAsync(
        IReadOnlyList<ChatMessage> history,
        Func<StreamEvent, Task> send,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
            throw new InvalidOperationException("ANTHROPIC_API_KEY is not set.");

        var messages = new JsonArray();
        foreach (var message in history)
            messages.Add(new JsonObject { ["role"] = message.Role, ["content"] = message.Content });

        var body = new JsonObject
        {
            ["model"] = _model,
            ["max_tokens"] = 1024,
            ["stream"] = true,
            ["system"] = SystemPrompt,
            ["messages"] = messages,
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/messages")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        // ResponseHeadersRead lets us start reading before the whole answer is there.
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException($"Anthropic API returned {(int)response.StatusCode}: {error}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            // The API sends lines like "event: ..." and "data: {...}". The data line has everything we need.
            if (!line.StartsWith("data:", StringComparison.Ordinal))
                continue;

            var data = line["data:".Length..].Trim();
            if (data.Length == 0)
                continue;

            var evt = JsonNode.Parse(data);
            switch (evt?["type"]?.GetValue<string>())
            {
                case "content_block_delta":
                    var delta = evt["delta"];
                    if (delta?["type"]?.GetValue<string>() == "text_delta")
                        await send(new StreamEvent("text", Text: delta["text"]!.GetValue<string>()));
                    break;

                case "error":
                    throw new InvalidOperationException(
                        evt["error"]?["message"]?.GetValue<string>() ?? "The Anthropic API returned an error.");
            }
        }
    }
}
