using System.Text;
using System.Text.Json.Nodes;
using ClientAssistant.Api.Models;

namespace ClientAssistant.Api.Services;

/// <summary>Sends the conversation to the Anthropic Messages API and returns the answer.</summary>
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

    public async Task<string> GetReplyAsync(IReadOnlyList<ChatMessage> history, CancellationToken ct)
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
            ["system"] = SystemPrompt,
            ["messages"] = messages,
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/messages")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        using var response = await _http.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Anthropic API returned {(int)response.StatusCode}: {json}");

        // The answer is a list of content blocks; join the text blocks.
        var content = JsonNode.Parse(json)?["content"]?.AsArray() ?? new JsonArray();
        var reply = new StringBuilder();
        foreach (var block in content)
        {
            if (block?["type"]?.GetValue<string>() == "text")
                reply.Append(block["text"]!.GetValue<string>());
        }

        return reply.ToString();
    }
}
