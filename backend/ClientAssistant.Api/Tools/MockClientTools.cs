using System.Text.Json;
using System.Text.Json.Nodes;
using ClientAssistant.Api.Models;

namespace ClientAssistant.Api.Tools;

/// <summary>
/// Demo tools backed by made-up data, so the app runs without any external systems.
/// All clients and prices are fictional.
/// </summary>
public class MockClientTools : IClientTools
{
    private record Holding(string Ticker, int Quantity);
    private record Client(string Id, string Name, string RiskProfile, List<Holding> Holdings);

    private static readonly Dictionary<string, decimal> Prices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ASML"] = 812.40m,
        ["ADYEN"] = 1425.10m,
        ["MSFT"] = 431.75m,
        ["NESN"] = 88.20m,
        ["IWDA"] = 96.35m,
        ["SHELL"] = 31.80m,
    };

    private static readonly List<Client> Clients =
    [
        new("C001", "Anna de Vries", "Defensive", [new("IWDA", 1200), new("NESN", 300), new("SHELL", 500)]),
        new("C002", "Mark Jansen", "Growth", [new("ASML", 150), new("ADYEN", 40), new("MSFT", 120)]),
        new("C003", "Sophie Bakker", "Balanced", [new("IWDA", 600), new("ASML", 60), new("NESN", 200)]),
    ];

    private record Contact(string ClientId, string Date, string Channel, string Summary);

    private static readonly List<Contact> Contacts =
    [
        new("C001", "2026-11-12", "Meeting", "Annual review. Wants to keep risk low."),
        new("C002", "2026-11-28", "Phone", "Asked about reducing tech exposure."),
    ];

    public JsonArray Definitions() => new JsonArray(
        new JsonObject
        {
            ["name"] = "list_clients",
            ["description"] = "Lists all clients of the relationship manager with their id, name and risk profile.",
            ["input_schema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject(),
            },
        },
        new JsonObject
        {
            ["name"] = "get_portfolio",
            ["description"] = "Returns the holdings of one client, with the current value of each position and the total.",
            ["input_schema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["client_id"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "The client id, for example C001.",
                    },
                },
                ["required"] = new JsonArray("client_id"),
            },
        },
        new JsonObject
        {
            ["name"] = "get_stock_price",
            ["description"] = "Returns the current price in euros of one ticker, for example ASML.",
            ["input_schema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["ticker"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "The ticker symbol.",
                    },
                },
                ["required"] = new JsonArray("ticker"),
            },
        },
        new JsonObject
        {
            ["name"] = "get_client_contact_history",
            ["description"] = "Returns the past contact moments with one client (date, channel and summary), newest first.",
            ["input_schema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["client_id"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "The client id, for example C001.",
                    },
                },
                ["required"] = new JsonArray("client_id"),
            },
        });

    public string Execute(string name, JsonObject input) => name switch
    {
        "list_clients" => ListClients(),
        "get_portfolio" => GetPortfolio(ReadString(input, "client_id")),
        "get_stock_price" => GetStockPrice(ReadString(input, "ticker")),
        "get_client_contact_history" => GetContactHistory(ReadString(input, "client_id")),
        _ => Serialize(new { error = $"Unknown tool '{name}'." }),
    };

    private static string ListClients() =>
        Serialize(Clients.Select(c => new { id = c.Id, name = c.Name, riskProfile = c.RiskProfile }));

    private static string GetPortfolio(string clientId)
    {
        var client = Clients.FirstOrDefault(c => c.Id.Equals(clientId, StringComparison.OrdinalIgnoreCase));
        if (client is null)
            return Serialize(new { error = $"No client with id '{clientId}'." });

        var positions = client.Holdings
            .Select(h => new { ticker = h.Ticker, quantity = h.Quantity, value = h.Quantity * Prices[h.Ticker] })
            .ToList();

        return Serialize(new
        {
            client = client.Name,
            riskProfile = client.RiskProfile,
            positions,
            totalValue = positions.Sum(p => p.value),
            currency = "EUR",
        });
    }

    private static string GetStockPrice(string ticker) =>
        Prices.TryGetValue(ticker, out var price)
            ? Serialize(new { ticker = ticker.ToUpperInvariant(), price, currency = "EUR" })
            : Serialize(new { error = $"No price available for '{ticker}'." });

    private static string GetContactHistory(string clientId)
    {
        var client = Clients.FirstOrDefault(c => c.Id.Equals(clientId, StringComparison.OrdinalIgnoreCase));
        if (client is null)
            return Serialize(new { error = $"No client with id '{clientId}'." });

        var contacts = Contacts
            .Where(c => c.ClientId == client.Id)
            .OrderByDescending(c => c.Date)
            .Select(c => new { date = c.Date, channel = c.Channel, summary = c.Summary })
            .ToList();

        return Serialize(new { client = client.Name, contacts });
    }

    private static string ReadString(JsonObject input, string key) =>
        input[key]?.GetValue<string>() ?? string.Empty;

    private static string Serialize(object value) => JsonSerializer.Serialize(value, JsonDefaults.Web);
}
