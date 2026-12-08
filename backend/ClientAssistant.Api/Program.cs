using ClientAssistant.Api.Models;
using ClientAssistant.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient<AnthropicChatService>(client =>
{
    client.BaseAddress = new Uri("https://api.anthropic.com/");
    client.Timeout = TimeSpan.FromMinutes(2);
});

var allowedOrigin = builder.Configuration["Cors:AllowedOrigin"] ?? "http://localhost:4200";
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigin).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/api/chat", async (ChatRequest request, AnthropicChatService chat, ILogger<Program> logger, CancellationToken ct) =>
{
    var allowedRoles = new[] { "user", "assistant" };
    if (request.Messages is not { Count: > 0 } ||
        request.Messages.Any(m => !allowedRoles.Contains(m.Role) || string.IsNullOrWhiteSpace(m.Content)))
    {
        return Results.BadRequest(new { error = "Send at least one message with role 'user' or 'assistant' and some content." });
    }

    try
    {
        var reply = await chat.GetReplyAsync(request.Messages, ct);
        return Results.Ok(new ChatResponse(reply));
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        logger.LogError(ex, "Chat request failed");
        return Results.Problem("Something went wrong. Check the API logs.");
    }
});

app.Run();
