using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;


namespace WidgetPoC
{

    public enum PurdueGameFilter
    {
        Upcoming,
        Past
    }

    public sealed class PurdueGameService
    {
        private const string ApiUrl =
            "https://purduesports.com/website-api/schedule-events";

        private readonly HttpClient _httpClient;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true
        };

        public PurdueGameService(HttpClient httpClient)
        {
            _httpClient = httpClient
                ?? throw new ArgumentNullException(nameof(httpClient));
        }

        public async Task<List<PurdueGame>> GetGamesAsync(
            int scheduleId,
            PurdueGameFilter filter,
            int pageSize = 100,
            CancellationToken cancellationToken = default)
        {
            if (scheduleId <= 0)
                throw new ArgumentOutOfRangeException(nameof(scheduleId));

            if (pageSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(pageSize));

            if (!Enum.IsDefined(filter))
                throw new ArgumentOutOfRangeException(nameof(filter));

            var games = new List<PurdueGame>();

            int page = 1;
            int lastPage;

            do
            {
                string url = BuildUrl(
                    scheduleId,
                    filter,
                    pageSize,
                    page);

                using HttpResponseMessage response =
                    await _httpClient.GetAsync(
                        url,
                        cancellationToken);

                response.EnsureSuccessStatusCode();

                await using Stream stream =
                    await response.Content.ReadAsStreamAsync(
                        cancellationToken);

                PurdueScheduleResponse? result =
                    await JsonSerializer.DeserializeAsync<PurdueScheduleResponse>(
                        stream,
                        JsonOptions,
                        cancellationToken);

                if (result?.Data is null || result.Meta is null)
                {
                    throw new JsonException(
                        "Purdue API returned an invalid response.");
                }

                games.AddRange(result.Data);

                lastPage = result.Meta.LastPage;

                if (lastPage < page)
                {
                    throw new JsonException(
                        "Purdue API returned invalid pagination metadata.");
                }

                page++;

            } while (page <= lastPage);

            return games;
        }

        private static string BuildUrl(
            int scheduleId,
            PurdueGameFilter filter,
            int pageSize,
            int page)
        {
            string filterName = filter switch
            {
                PurdueGameFilter.Upcoming => "upcoming",
                PurdueGameFilter.Past => "past",
                _ => throw new ArgumentOutOfRangeException(nameof(filter))
            };

            string sort = filter == PurdueGameFilter.Upcoming
                ? "datetime"
                : "-datetime";

            var parameters = new Dictionary<string, string>
            {
                ["filter[schedule_id]"] = scheduleId.ToString(),
                [$"filter[{filterName}]"] = "true",
                ["sort"] = sort,
                ["include"] = "opponentLogo",
                ["per_page"] = pageSize.ToString(),
                ["page"] = page.ToString()
            };

            string query = string.Join(
                "&",
                parameters.Select(p =>
                    $"{Uri.EscapeDataString(p.Key)}=" +
                    $"{Uri.EscapeDataString(p.Value)}"));

            return $"{ApiUrl}?{query}";
        }
    }
}
