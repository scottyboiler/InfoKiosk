using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace WidgetPoC
{
    public sealed class NwsAlertService
    {
        private readonly HttpClient _httpClient;

        public NwsAlertService(HttpClient httpClient)
        {
            _httpClient = httpClient;

            _httpClient.BaseAddress =
                new Uri("https://api.weather.gov/");

            // NWS requires a User-Agent that identifies the application.
            _httpClient.DefaultRequestHeaders.UserAgent.Clear();
            _httpClient.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("CustomDashboard", "1.0"));

            _httpClient.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue(
                    "(dashboard@example.com)"));

            _httpClient.DefaultRequestHeaders.Accept.Clear();
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue(
                    "application/geo+json"));
        }

        public async Task<List<WeatherAlert>> GetActiveAlertsAsync(
            double latitude,
            double longitude,
            CancellationToken cancellationToken = default)
        {
            string url =
                $"alerts/active?point={latitude},{longitude}";

            using HttpResponseMessage response =
                await _httpClient.GetAsync(
                    url,
                    cancellationToken);

            response.EnsureSuccessStatusCode();

            await using Stream stream =
                await response.Content.ReadAsStreamAsync(
                    cancellationToken);

            using JsonDocument document =
                await JsonDocument.ParseAsync(
                    stream,
                    cancellationToken: cancellationToken);

            var alerts = new List<WeatherAlert>();

            if (!document.RootElement.TryGetProperty(
                    "features",
                    out JsonElement features))
            {
                return alerts;
            }

            foreach (JsonElement feature in features.EnumerateArray())
            {
                JsonElement properties =
                    feature.GetProperty("properties");

                DateTimeOffset? starts = GetDateTime(
                    properties,
                    "onset");

                // Some products may not provide onset.
                starts ??= GetDateTime(
                    properties,
                    "effective");

                DateTimeOffset? ends = GetDateTime(
                    properties,
                    "expires");

                if (starts is null || ends is null)
                    continue;

                alerts.Add(new WeatherAlert
                {
                    Severity = GetString(
                        properties,
                        "severity"),

                    Title = GetString(
                        properties,
                        "headline"),

                    Description = GetString(
                        properties,
                        "description"),

                    StartDate =
                        DateOnly.FromDateTime(
                            starts.Value.LocalDateTime),

                    StartTime =
                        TimeOnly.FromDateTime(
                            starts.Value.LocalDateTime),

                    EndDate =
                        DateOnly.FromDateTime(
                            ends.Value.LocalDateTime),

                    EndTime =
                        TimeOnly.FromDateTime(
                            ends.Value.LocalDateTime),

                    Url = GetAlertUrl(feature)
                });
            }

            return alerts;
        }

        private static string GetString(
            JsonElement element,
            string propertyName)
        {
            if (element.TryGetProperty(
                    propertyName,
                    out JsonElement property) &&
                property.ValueKind != JsonValueKind.Null)
            {
                return property.GetString() ?? "";
            }

            return "";
        }

        private static DateTimeOffset? GetDateTime(
            JsonElement element,
            string propertyName)
        {
            string value =
                GetString(element, propertyName);

            return DateTimeOffset.TryParse(
                value,
                out DateTimeOffset result)
                    ? result
                    : null;
        }

        private static string GetAlertUrl(
            JsonElement feature)
        {
            // GeoJSON feature "id" identifies the individual
            // NWS alert resource.
            return feature.TryGetProperty(
                       "id",
                       out JsonElement id)
                ? id.GetString() ?? ""
                : "";
        }
    }
}
