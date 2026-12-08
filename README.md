# Client Assistant

An AI assistant for relationship managers at a private bank. You ask a question in an Angular chat screen, a .NET API passes it to Claude, Claude calls tools to look up clients, portfolios and prices, and the answer streams back word by word.

All client data and prices are fictional.

## How it works

```
Angular chat  --POST /api/chat-->  .NET API  --streaming request-->  Anthropic Messages API
     ^                                |                                       |
     |                                |  <-- "use tool get_portfolio" --------|
     |                                |  runs the tool, sends the result back -->
     |                                |  <-- text, piece by piece -------------|
     '---- Server-Sent Events --------'
```

1. **Front end** (`frontend/`): Angular with signals. `ChatService` posts the whole conversation and reads the Server-Sent Events stream with `fetch`, because the browser's `EventSource` only supports GET.
2. **API** (`backend/ClientAssistant.Api/`): a minimal ASP.NET Core API with one endpoint, `POST /api/chat`. It answers with `text/event-stream` and writes one `data: {json}` line per event.
3. **Tool calling** (`Services/AnthropicChatService.cs`): calls the Anthropic Messages API with `stream: true`. Text deltas go straight to the browser. When Claude stops with `tool_use`, the API runs the tools, adds the results to the conversation and asks Claude again, up to five rounds.
4. **Tools** (`Tools/`): `IClientTools` defines the tools; `MockClientTools` answers them with demo data. A real version (a CRM or market data API) can replace it without touching the chat service.

No NuGet packages are needed: the API talks to Anthropic over plain `HttpClient`.

## Run it locally

You need the .NET 8 SDK, Node.js 22 and an Anthropic API key.

**API** (in one terminal):

```bash
cd backend/ClientAssistant.Api
dotnet user-secrets set ANTHROPIC_API_KEY "sk-ant-..."   # once
dotnet run
```

User secrets are stored outside the repository and are only loaded in the Development environment. An `ANTHROPIC_API_KEY` environment variable also works, and takes precedence over the stored secret.

The API runs on http://localhost:5080. Check http://localhost:5080/api/health.

**Front end** (in a second terminal):

```bash
cd frontend
npm install
npx ng serve
```

Open http://localhost:4200. The dev server forwards `/api` to the API (see `proxy.conf.json`).

To use a different model, change `Anthropic:Model` in `appsettings.json`.

## Ideas to build next

- A real data source behind `IClientTools`
- Rendering markdown in answers
- Tests for the SSE parsing in `AnthropicChatService`
- A "stop generating" button that cancels the request
