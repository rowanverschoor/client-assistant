using System.Text.Json.Nodes;

namespace ClientAssistant.Api.Tools;

/// <summary>
/// The tools the model may call. Swapping this interface for a real
/// implementation (a CRM or market data API) does not change the chat service.
/// </summary>
public interface IClientTools
{
    /// <summary>Tool definitions in the format the Anthropic Messages API expects.</summary>
    JsonArray Definitions();

    /// <summary>Runs a tool and returns its result as a string (usually JSON).</summary>
    string Execute(string name, JsonObject input);
}
