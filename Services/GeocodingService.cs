using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Converts a Philippine street address into Latitude/Longitude coordinates using
/// OpenStreetMap's Nominatim API, with in-memory caching to avoid redundant lookups.
/// </summary>
public class GeocodingService : IGeocodingService
{
    private static readonly ConcurrentDictionary<string, GeocodeResult> Cache = new(StringComparer.OrdinalIgnoreCase);

    private readonly HttpClient _httpClient;

    public GeocodingService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<GeocodeResult?> LookupAddressAsync(string address, CancellationToken ct = default)
    {
        var trimmed = address?.Trim() ?? string.Empty;
        if (trimmed.Length < 4) return null;

        if (Cache.TryGetValue(trimmed, out var cached))
        {
            return cached;
        }

        try
        {
            var url = $"https://nominatim.openstreetmap.org/search?format=json&limit=1&countrycodes=ph&q={Uri.EscapeDataString(trimmed)}";
            var results = await _httpClient.GetFromJsonAsync<List<NominatimResult>>(url, ct);

            if (results is { Count: > 0 } &&
                double.TryParse(results[0].Lat, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) &&
                double.TryParse(results[0].Lon, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            {
                var geocode = new GeocodeResult(lat, lon, results[0].DisplayName);
                Cache[trimmed] = geocode;
                return geocode;
            }
        }
        catch
        {
            // Gracefully return null when offline, rate-limited, or cancelled
        }

        return null;
    }

    private sealed class NominatimResult
    {
        [JsonPropertyName("lat")]
        public string Lat { get; set; } = string.Empty;

        [JsonPropertyName("lon")]
        public string Lon { get; set; } = string.Empty;

        [JsonPropertyName("display_name")]
        public string DisplayName { get; set; } = string.Empty;
    }
}
