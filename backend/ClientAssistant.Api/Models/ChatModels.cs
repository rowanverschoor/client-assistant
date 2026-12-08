using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ClientAssistant.Api.Models;

/// <summary>One message in the conversation, as sent by the front end.</summary>
public record ChatMessage(string Role, string Content);

/// <summary>The body of POST /api/chat: the whole conversation so far.</summary>
public record ChatRequest(List<ChatMessage> Messages);

/// <summary>
/// One event streamed to the front end over Server-Sent Events.
/// Type is "text" (a piece of the answer), "tool" (a tool is being called),
/// "done" (the answer is complete) or "error".
/// </summary>
public record StreamEvent(string Type, string? Text = null, string? Tool = null);

/// <summary>A tool call the model asked for.</summary>
public record ToolCall(string Id, string Name, JsonObject Input);

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
