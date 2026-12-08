using System.Text.Json;
using ClientAssistant.Api.Models;
using ClientAssistant.Api.Services;
using ClientAssistant.Api.Tools;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IClientTools, MockClientTools>();
builder.Services.AddHttpClient<AnthropicChatService>(client =>
{
    client.BaseAddress = new Uri("https://api.anthropic.com/");
    client.Timeout = TimeSpan.FromMinutes(5);
});

var allowedOrigin = builder.Configuration["Cors:AllowedOrigin"] ?? "http://localhost:4200";
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigin).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

// Streams the answer as Server-Sent Events: one "data: {json}" line per event.
app.MapPost("/api/chat", async (ChatRequest request, AnthropicChatService chat, HttpContext context, ILogger<Program> logger) =>
{
    var allowedRoles = new[] { "user", "assistant" };
    if (request.Messages is not { Count: > 0 } ||
        request.Messages.Any(m => !allowedRoles.Contains(m.Role) || string.IsNullOrWhiteSpace(m.Content)))
    {
        return Results.BadRequest(new { error = "Send at least one message with role 'user' or 'assistant' and some content." });
    }

    var ct = context.RequestAborted;
    context.Response.ContentType = "text/event-stream";
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.Headers["X-Accel-Buffering"] = "no";

    async Task Send(StreamEvent streamEvent)
    {
        var json = JsonSerializer.Serialize(streamEvent, JsonDefaults.Web);
        await context.Response.WriteAsync($"data: {json}\n\n", ct);
        await context.Response.Body.FlushAsync(ct);
    }

    try
    {
        await chat.StreamReplyAsync(request.Messages, Send, ct);
        await Send(new StreamEvent("done"));
    }
    catch (OperationCanceledException)
    {
        // The browser closed the connection; nothing left to do.
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Chat request failed");
        await Send(new StreamEvent("error", Text: "Something went wrong. Check the API logs."));
    }

    return Results.Empty;
});

app.Run();
