namespace ClientAssistant.Api.Models;

/// <summary>One message in the conversation, as sent by the front end.</summary>
public record ChatMessage(string Role, string Content);

/// <summary>The body of POST /api/chat: the whole conversation so far.</summary>
public record ChatRequest(List<ChatMessage> Messages);

/// <summary>The assistant's answer.</summary>
public record ChatResponse(string Reply);
