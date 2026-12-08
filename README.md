# Client Assistant

An AI assistant for relationship managers at a private bank, built with Angular and .NET 8.

Work in progress.

## Run it locally

**API:**

```bash
cd backend/ClientAssistant.Api
export ANTHROPIC_API_KEY=your-key-here
dotnet run
```

Runs on http://localhost:5080. Check http://localhost:5080/api/health.

**Front end:**

```bash
cd frontend
npm install
npx ng serve
```

Open http://localhost:4200. The dev server forwards `/api` to the API (see `proxy.conf.json`).
