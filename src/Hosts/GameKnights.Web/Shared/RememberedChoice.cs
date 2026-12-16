using System.Text.Json;
using Microsoft.JSInterop;

namespace GameKnights.Web.Shared;

/// <summary>
/// A viewer's view choice (a switch, a filter) kept in the browser, per club and page, not per night (FR-101-3).
/// Storage that is blocked or holds something unreadable gives the defaults.
/// </summary>
public static class RememberedChoice
{
    public static string Key(string clubHost, string page, string choice) => $"gk:{clubHost}:{page}:{choice}";

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value);

    public static T Parse<T>(string? stored, T defaults)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return defaults;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(stored) ?? defaults;
        }
        catch (JsonException)
        {
            return defaults;
        }
    }

    public static async Task<T> ReadAsync<T>(IJSRuntime js, string key, T defaults)
    {
        try
        {
            return Parse(await js.InvokeAsync<string?>("localStorage.getItem", key), defaults);
        }
        catch (Exception e) when (e is JSException or JSDisconnectedException or InvalidOperationException)
        {
            return defaults;
        }
    }

    public static async Task WriteAsync<T>(IJSRuntime js, string key, T value)
    {
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", key, Serialize(value));
        }
        catch (Exception e) when (e is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // Blocked storage: the choice just isn't remembered.
        }
    }
}
