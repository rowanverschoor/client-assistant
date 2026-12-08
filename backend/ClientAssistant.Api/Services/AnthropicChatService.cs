using System.Text;
using System.Text.Json.Nodes;
using ClientAssistant.Api.Models;
using ClientAssistant.Api.Tools;

namespace ClientAssistant.Api.Services;

/// <summary>
/// Talks to the Anthropic Messages API with streaming and tool calling.
/// Text is forwarded to the caller as soon as it arrives. When the model asks
/// for a tool, the tool runs and the result goes back to the model, until it
/// gives a final answer.
/// </summary>
public class AnthropicChatService
{
    private const int MaxToolRounds = 5;

    private const string SystemPrompt =
        "You are an assistant for relationship managers at a private bank. " +
        "Use the tools to look up clients, portfolios and prices instead of guessing. " +
        "Answer briefly and clearly in plain text, without markdown. " +
        "All data in this demo is fictional; never present it as real financial advice.";

    private readonly HttpClient _http;
    private readonly IClientTools _tools;
    private readonly string? _apiKey;
    private readonly string _model;

    public AnthropicChatService(HttpClient http, IClientTools tools, IConfiguration config)
    {
        _http = http;
        _tools = tools;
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

        for (var round = 0; round < MaxToolRounds; round++)
        {
            var turn = await StreamOneTurnAsync(messages, send, ct);
            if (turn.StopReason != "tool_use")
                return;

            // Keep the model's turn (including its tool calls) in the history,
            // then answer every tool call in one user message.
            messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = turn.Content });

            var results = new JsonArray();
            foreach (var call in turn.ToolCalls)
            {
                await send(new StreamEvent("tool", Tool: call.Name));
                string output;
                try
                {
                    output = _tools.Execute(call.Name, call.Input);
                }
                catch (Exception ex)
                {
                    output = $"Error: {ex.Message}";
                }

                results.Add(new JsonObject
                {
                    ["type"] = "tool_result",
                    ["tool_use_id"] = call.Id,
                    ["content"] = output,
                });
            }

            messages.Add(new JsonObject { ["role"] = "user", ["content"] = results });
        }

        await send(new StreamEvent("text", Text: "\n(Stopped after too many tool calls.)"));
    }

    private record TurnResult(JsonArray Content, List<ToolCall> ToolCalls, string? StopReason);

    private class BlockState(string type, string? id = null, string? name = null)
    {
        public string Type { get; } = type;
        public string? Id { get; } = id;
        public string? Name { get; } = name;
        public StringBuilder Buffer { get; } = new();
    }

    /// <summary>Sends one request and reads the streamed response until it ends.</summary>
    private async Task<TurnResult> StreamOneTurnAsync(JsonArray messages, Func<StreamEvent, Task> send, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["model"] = _model,
            ["max_tokens"] = 1024,
            ["stream"] = true,
            ["system"] = SystemPrompt,
            ["tools"] = _tools.Definitions(),
            ["messages"] = messages.DeepClone(),
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/messages")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException($"Anthropic API returned {(int)response.StatusCode}: {error}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        var content = new JsonArray();
        var toolCalls = new List<ToolCall>();
        var blocks = new Dictionary<int, BlockState>();
        string? stopReason = null;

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
                case "content_block_start":
                {
                    var index = evt["index"]!.GetValue<int>();
                    var block = evt["content_block"]!;
                    blocks[index] = new BlockState(
                        block["type"]!.GetValue<string>(),
                        block["id"]?.GetValue<string>(),
                        block["name"]?.GetValue<string>());
                    break;
                }

                case "content_block_delta":
                {
                    var index = evt["index"]!.GetValue<int>();
                    var delta = evt["delta"]!;
                    if (!blocks.TryGetValue(index, out var state))
                        break;

                    switch (delta["type"]?.GetValue<string>())
                    {
                        case "text_delta":
                            var text = delta["text"]!.GetValue<string>();
                            state.Buffer.Append(text);
                            await send(new StreamEvent("text", Text: text));
                            break;
                        case "input_json_delta":
                            state.Buffer.Append(delta["partial_json"]!.GetValue<string>());
                            break;
                    }
                    break;
                }

                case "content_block_stop":
                {
                    var index = evt["index"]!.GetValue<int>();
                    if (!blocks.TryGetValue(index, out var state))
                        break;

                    if (state.Type == "text" && state.Buffer.Length > 0)
                    {
                        content.Add(new JsonObject { ["type"] = "text", ["text"] = state.Buffer.ToString() });
                    }
                    else if (state.Type == "tool_use")
                    {
                        var json = state.Buffer.Length > 0 ? state.Buffer.ToString() : "{}";
                        var input = JsonNode.Parse(json) as JsonObject ?? new JsonObject();
                        content.Add(new JsonObject
                        {
                            ["type"] = "tool_use",
                            ["id"] = state.Id,
                            ["name"] = state.Name,
                            ["input"] = input.DeepClone(),
                        });
                        toolCalls.Add(new ToolCall(state.Id!, state.Name!, input));
                    }
                    break;
                }

                case "message_delta":
                    stopReason = evt["delta"]?["stop_reason"]?.GetValue<string>() ?? stopReason;
                    break;

                case "error":
                    throw new InvalidOperationException(
                        evt["error"]?["message"]?.GetValue<string>() ?? "The Anthropic API returned an error.");
            }
        }

        return new TurnResult(content, toolCalls, stopReason);
    }
}
