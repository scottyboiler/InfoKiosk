using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace WidgetPoC.SportsScores
{
    /// <summary>
    /// Represents the result of a scoreboard data retrieval operation.
    /// </summary>
    /// <typeparam name="T">The type of game (must inherit from Game)</typeparam>
    public class ScoreboardResult<T> where T : Game
    {
        /// <summary>
        /// Gets a value indicating whether the operation was successful.
        /// </summary>
        public bool IsSuccess { get; init; }

        /// <summary>
        /// Gets the list of games if the operation was successful.
        /// </summary>
        public List<T>? Games { get; init; }

        /// <summary>
        /// Gets the error message if the operation failed.
        /// </summary>
        public string? ErrorMessage { get; init; }

        /// <summary>
        /// Creates a successful result with the specified games.
        /// </summary>
        /// <param name="games">The list of games.</param>
        /// <returns>A successful ScoreboardResult.</returns>
        public static ScoreboardResult<T> Success(List<T> games)
        {
            return new ScoreboardResult<T>
            {
                IsSuccess = true,
                Games = games,
                ErrorMessage = null
            };
        }

        /// <summary>
        /// Creates a failed result with the specified error message.
        /// </summary>
        /// <param name="errorMessage">The error message describing the failure.</param>
        /// <returns>A failed ScoreboardResult.</returns>
        public static ScoreboardResult<T> Failure(string errorMessage)
        {
            return new ScoreboardResult<T>
            {
                IsSuccess = false,
                Games = null,
                ErrorMessage = errorMessage
            };
        }
    }

    /// <summary>
    /// Base class representing a sports game with common properties.
    /// </summary>
    public abstract class Game
    {
        /// <summary>
        /// Gets the unique identifier for the game.
        /// </summary>
        public string Id { get; init; } = string.Empty;

        /// <summary>
        /// Gets the name of the game (e.g., "Team A at Team B").
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets the date and time when the game is scheduled.
        /// </summary>
        public DateTime GameDate { get; init; }

        /// <summary>
        /// Gets the current status of the game.
        /// </summary>
        public GameStatus Status { get; init; } = new GameStatus();

        /// <summary>
        /// Gets the home team information.
        /// </summary>
        public TeamInfo HomeTeam { get; init; } = new TeamInfo();

        /// <summary>
        /// Gets the away team information.
        /// </summary>
        public TeamInfo AwayTeam { get; init; } = new TeamInfo();

        /// <summary>
        /// Gets the URL to view the game details on ESPN.com.
        /// </summary>
        public string? GameUrl { get; init; }

        /// <summary>
        /// Gets the first team for UI display ordering.
        /// Completed games show the winner first; otherwise away team remains first.
        /// </summary>
        public TeamInfo DisplayFirstTeam
        {
            get
            {
                if (ShouldShowHomeTeamFirst)
                {
                    return HomeTeam;
                }
                else
                {
                    return AwayTeam;
                }
            }
        }

        /// <summary>
        /// Gets a value indicating whether the first displayed team is the home team.
        /// </summary>
        public bool IsDisplayFirstTeamHome
        {
            get
            {
                if (ShouldShowHomeTeamFirst)
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Gets a value indicating whether the second displayed team is the home team.
        /// </summary>
        public bool IsDisplaySecondTeamHome
        {
            get
            {
                if (ShouldShowHomeTeamFirst)
                {
                    return false;
                }
                else
                {
                    return true;
                }
            }
        }

        /// <summary>
        /// Gets the second team for UI display ordering.
        /// Completed games show the loser second; otherwise home team remains second.
        /// </summary>
        public TeamInfo DisplaySecondTeam
        {
            get
            {
                if (ShouldShowHomeTeamFirst)
                {
                    return AwayTeam;
                }
                else
                {
                    return HomeTeam;
                }
            }
        }

        /// <summary>
        /// Gets the separator text shown between displayed teams.
        /// Uses "v." when home team is listed first; otherwise uses "@".
        /// </summary>
        public string DisplayTeamSeparator
        {
            get
            {
                if (ShouldShowHomeTeamFirst)
                {
                    return "v.";
                }
                else
                {
                    return "@";
                }
            }
        }

        /// <summary>
        /// Gets the league identifier for the game type (e.g., MLB, CFB, NFL, CBB).
        /// </summary>
        public string LeagueIdentifier
        {
            get
            {
                if (this is MlbGame)
                {
                    return "MLB";
                }
                else if (this is CfbGame)
                {
                    return "CFB";
                }
                else if (this is NflGame)
                {
                    return "NFL";
                }
                else if (this is CbbGame)
                {
                    return "CBB";
                }
                else
                {
                    return string.Empty;
                }
            }
        }

        /// <summary>
        /// Gets the game status prefixed with league identifier.
        /// </summary>
        public string DisplayStatusWithLeague
        {
            get
            {
                string statusText;
                if (Status != null)
                {
                    if (string.IsNullOrWhiteSpace(Status.StatusDisplay) == false)
                    {
                        statusText = Status.StatusDisplay;
                    }
                    else
                    {
                        statusText = string.Empty;
                    }
                }
                else
                {
                    statusText = string.Empty;
                }

                if (string.IsNullOrWhiteSpace(LeagueIdentifier))
                {
                    return statusText;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(statusText))
                    {
                        return LeagueIdentifier;
                    }
                    else
                    {
                        return LeagueIdentifier + " " + statusText;
                    }
                }
            }
        }

        private bool ShouldShowHomeTeamFirst
        {
            get
            {
                if (Status.IsCompleted)
                {
                    if (HomeTeam.Score > AwayTeam.Score)
                    {
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// Represents a Major League Baseball game.
    /// </summary>
    public class MlbGame : Game
    {
    }

    /// <summary>
    /// Represents a college football game.
    /// </summary>
    public class CfbGame : Game
    {
    }

    /// <summary>
    /// Represents an NFL football game.
    /// </summary>
    public class NflGame : Game
    {
    }

    /// <summary>
    /// Represents a college basketball game.
    /// </summary>
    public class CbbGame : Game
    {
    }

    /// <summary>
    /// Represents information about a baseball team in a game.
    /// </summary>
    public class TeamInfo
    {
        /// <summary>
        /// Gets the full display name of the team.
        /// </summary>
        public string DisplayName { get; init; } = string.Empty;

        /// <summary>
        /// Gets the team's abbreviation (e.g., "NYY", "BOS").
        /// </summary>
        public string Abbreviation { get; init; } = string.Empty;

        /// <summary>
        /// Gets the team's ranking when provided by the source feed.
        /// </summary>
        public int? Ranking { get; init; }

        /// <summary>
        /// Gets the team rank text for UI display, including parentheses when ranked (e.g., "(12)").
        /// Returns empty text when the team is unranked.
        /// </summary>
        public string DisplayRankText
        {
            get
            {
                if (Ranking.HasValue)
                {
                    return "(" + Ranking.Value.ToString() + ")";
                }
                else
                {
                    return string.Empty;
                }
            }
        }

        /// <summary>
        /// Gets the team short text for UI display, preferring abbreviation when available.
        /// </summary>
        public string DisplayTeamShortName
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Abbreviation) == false)
                {
                    return Abbreviation;
                }
                else
                {
                    return DisplayName;
                }
            }
        }

        /// <summary>
        /// Gets the team text for UI display, prepending rank when available (e.g., "(15) GONZ").
        /// </summary>
        public string DisplayTeamName
        {
            get
            {
                if (Ranking.HasValue)
                {
                    return DisplayRankText + " " + DisplayTeamShortName;
                }
                else
                {
                    return DisplayTeamShortName;
                }
            }
        }

        /// <summary>
        /// Gets the URL to the team's logo image.
        /// </summary>
        public string? LogoUrl { get; init; }

        /// <summary>
        /// Gets the team's record (e.g., "95-67").
        /// </summary>
        public string? Record { get; init; }

        /// <summary>
        /// Gets the team's current score in the game.
        /// </summary>
        public int Score { get; init; }

        /// <summary>
        /// Gets or sets the decoded bitmap image for the team logo.
        /// </summary>
        public object? LogoBitmap { get; set; }

        /// <summary>
        /// Gets or sets the display score string (empty if game hasn't started).
        /// </summary>
        public string? DisplayScore { get; set; }

        /// <summary>
        /// Gets or sets whether this team is the winner of a completed game.
        /// </summary>
        public bool IsWinner { get; set; }
    }

    /// <summary>
    /// Represents the status of a sports game (supports both baseball and football).
    /// </summary>
    public class GameStatus
    {
        /// <summary>
        /// Gets the name of the status (e.g., "STATUS_SCHEDULED", "STATUS_IN_PROGRESS", "STATUS_FINAL").
        /// </summary>
        public string StatusName { get; init; } = string.Empty;

        /// <summary>
        /// Gets the state of the game (e.g., "pre", "in", "post").
        /// </summary>
        public string State { get; init; } = string.Empty;

        /// <summary>
        /// Gets a value indicating whether the game has been completed.
        /// </summary>
        public bool IsCompleted { get; init; }

        /// <summary>
        /// Gets the current inning number (1-9+). Null for pre-game or post-game states. Baseball only.
        /// </summary>
        public int? CurrentInning { get; init; }

        /// <summary>
        /// Gets or sets the human-readable inning display (e.g., "Top 5th", "Bot 3rd", "Mid 7th"). Null for pre-game or post-game states. Baseball only.
        /// </summary>
        public string? InningDisplay { get; set; }

        /// <summary>
        /// Gets the last fully completed inning number. Null for pre-game or post-game states. Baseball only.
        /// For "Top 5th", this would be 4 (4 complete innings). For "Bot 5th", this would be 5 (top half of 5th is complete).
        /// </summary>
        public int? LastCompletedInning { get; init; }

        /// <summary>
        /// Gets the current quarter number (1-4). Null for pre-game or post-game states. Football only.
        /// </summary>
        public int? Quarter { get; init; }

        /// <summary>
        /// Gets the clock time remaining in the current quarter (e.g., "8:45", "0:23"). Football only.
        /// </summary>
        public string? Clock { get; init; }

        /// <summary>
        /// Gets or sets the unified status display string for the ticker.
        /// For baseball: "Top 5th", "Bot 3rd", game time, etc.
        /// For football: "Q3 8:45", "Halftime", "Final", game time, etc.
        /// </summary>
        public string? StatusDisplay { get; set; }
    }

    internal class SportsScores
    {
        private static readonly HttpClient _httpClient;
        private const string EspnMlbScoreboardUrl = "https://site.api.espn.com/apis/site/v2/sports/baseball/mlb/scoreboard";
        private const string EspnCfbScoreboardUrl = "https://site.api.espn.com/apis/site/v2/sports/football/college-football/scoreboard";
        private const string EspnNflScoreboardUrl = "https://site.api.espn.com/apis/site/v2/sports/football/nfl/scoreboard";
        private const string EspnCbbScoreboardUrl = "https://site.api.espn.com/apis/site/v2/sports/basketball/mens-college-basketball/scoreboard";

        static SportsScores()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.GZip
                                       | System.Net.DecompressionMethods.Deflate
                                       | System.Net.DecompressionMethods.Brotli
            };
            _httpClient = new HttpClient(handler);
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/149.0.0.0 Safari/537.36");
            _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/plain, */*");
            _httpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
            _httpClient.DefaultRequestHeaders.Add("Cache-Control", "max-age=0");
            _httpClient.DefaultRequestHeaders.Add("Upgrade-Insecure-Requests", "1");
            _httpClient.DefaultRequestHeaders.Referrer = new Uri("https://www.espn.com/");
            _httpClient.Timeout = TimeSpan.FromSeconds(12);
        }

        /// <summary>
        /// Retrieves the current MLB scoreboard data from ESPN API.
        /// </summary>
        /// <returns>A ScoreboardResult containing the list of games or an error message.</returns>
        public async Task<ScoreboardResult<MlbGame>> GetMlbScoreboardAsync()
        {
            try
            {
                string jsonResponse = await _httpClient.GetStringAsync(EspnMlbScoreboardUrl);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                EspnScoreboardResponse? response = JsonSerializer.Deserialize<EspnScoreboardResponse>(jsonResponse, options);

                if (response == null)
                {
                    return ScoreboardResult<MlbGame>.Failure("Failed to deserialize API response");
                }
                else
                {
                    List<MlbGame> games = MapToMlbGames(response);
                    return ScoreboardResult<MlbGame>.Success(games);
                }
            }
            catch (HttpRequestException ex)
            {
                return ScoreboardResult<MlbGame>.Failure($"Network error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                return ScoreboardResult<MlbGame>.Failure($"Request timeout: {ex.Message}");
            }
            catch (JsonException ex)
            {
                return ScoreboardResult<MlbGame>.Failure($"JSON parsing error: {ex.Message}");
            }
            catch (Exception ex)
            {
                return ScoreboardResult<MlbGame>.Failure($"Unexpected error: {ex.Message}");
            }
        }

        /// <summary>
        /// Retrieves the current college football scoreboard data from ESPN API.
        /// </summary>
        /// <returns>A ScoreboardResult containing the list of games or an error message.</returns>
        public async Task<ScoreboardResult<CfbGame>> GetCollegeFootballScoreboardAsync()
        {
            try
            {
                string jsonResponse = await _httpClient.GetStringAsync(EspnCfbScoreboardUrl);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                EspnScoreboardResponse? response = JsonSerializer.Deserialize<EspnScoreboardResponse>(jsonResponse, options);

                if (response == null)
                {
                    return ScoreboardResult<CfbGame>.Failure("Failed to deserialize API response");
                }
                else
                {
                    List<CfbGame> games = MapToCfbGames(response);
                    return ScoreboardResult<CfbGame>.Success(games);
                }
            }
            catch (HttpRequestException ex)
            {
                return ScoreboardResult<CfbGame>.Failure($"Network error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                return ScoreboardResult<CfbGame>.Failure($"Request timeout: {ex.Message}");
            }
            catch (JsonException ex)
            {
                return ScoreboardResult<CfbGame>.Failure($"JSON parsing error: {ex.Message}");
            }
            catch (Exception ex)
            {
                return ScoreboardResult<CfbGame>.Failure($"Unexpected error: {ex.Message}");
            }
        }

        /// <summary>
        /// Retrieves the current NFL scoreboard data from ESPN API.
        /// </summary>
        /// <returns>A ScoreboardResult containing the list of games or an error message.</returns>
        public async Task<ScoreboardResult<NflGame>> GetNflScoreboardAsync()
        {
            try
            {
                string jsonResponse = await _httpClient.GetStringAsync(EspnNflScoreboardUrl);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                EspnScoreboardResponse? response = JsonSerializer.Deserialize<EspnScoreboardResponse>(jsonResponse, options);

                if (response == null)
                {
                    return ScoreboardResult<NflGame>.Failure("Failed to deserialize API response");
                }
                else
                {
                    List<NflGame> games = MapToNflGames(response);
                    return ScoreboardResult<NflGame>.Success(games);
                }
            }
            catch (HttpRequestException ex)
            {
                return ScoreboardResult<NflGame>.Failure($"Network error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                return ScoreboardResult<NflGame>.Failure($"Request timeout: {ex.Message}");
            }
            catch (JsonException ex)
            {
                return ScoreboardResult<NflGame>.Failure($"JSON parsing error: {ex.Message}");
            }
            catch (Exception ex)
            {
                return ScoreboardResult<NflGame>.Failure($"Unexpected error: {ex.Message}");
            }
        }

        /// <summary>
        /// Retrieves the current college basketball scoreboard data from ESPN API.
        /// </summary>
        /// <returns>A ScoreboardResult containing the list of games or an error message.</returns>
        public async Task<ScoreboardResult<CbbGame>> GetCollegeBasketballScoreboardAsync()
        {
            try
            {
                string jsonResponse = await _httpClient.GetStringAsync(EspnCbbScoreboardUrl);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                EspnScoreboardResponse? response = JsonSerializer.Deserialize<EspnScoreboardResponse>(jsonResponse, options);

                if (response == null)
                {
                    return ScoreboardResult<CbbGame>.Failure("Failed to deserialize API response");
                }
                else
                {
                    List<CbbGame> games = MapToCbbGames(response);
                    return ScoreboardResult<CbbGame>.Success(games);
                }
            }
            catch (HttpRequestException ex)
            {
                return ScoreboardResult<CbbGame>.Failure($"Network error: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                return ScoreboardResult<CbbGame>.Failure($"Request timeout: {ex.Message}");
            }
            catch (JsonException ex)
            {
                return ScoreboardResult<CbbGame>.Failure($"JSON parsing error: {ex.Message}");
            }
            catch (Exception ex)
            {
                return ScoreboardResult<CbbGame>.Failure($"Unexpected error: {ex.Message}");
            }
        }

        /// <summary>
        /// Calculates the last fully completed inning based on the current inning and display text.
        /// </summary>
        /// <param name="currentInning">The current inning number.</param>
        /// <param name="inningDisplay">The human-readable inning display (e.g., "Top 5th", "Bot 3rd").</param>
        /// <returns>The last completed inning number, or null if it cannot be determined.</returns>
        private int? CalculateLastCompletedInning(int? currentInning, string? inningDisplay)
        {
            if (currentInning == null || string.IsNullOrWhiteSpace(inningDisplay))
            {
                return null;
            }
            else
            {
                // Both values present, proceed with calculation
            }

            string lowerDisplay = inningDisplay.ToLower();

            if (lowerDisplay.Contains("top"))
            {
                // Top of inning means previous inning is fully complete
                if (currentInning.Value > 1)
                {
                    return currentInning.Value - 1;
                }
                else
                {
                    // Top of 1st inning, no innings completed yet
                    return 0;
                }
            }
            else if (lowerDisplay.Contains("bot") || lowerDisplay.Contains("bottom"))
            {
                // Bottom of inning means top half is complete, but the full inning is not yet complete
                // Last fully completed inning is the previous inning
                // Example: "Bot 5th" means we're in bottom of 5th, so 4 full innings are complete
                if (currentInning.Value > 1)
                {
                    return currentInning.Value - 1;
                }
                else
                {
                    // Bottom of 1st inning, no full innings completed yet
                    return 0;
                }
            }
            else if (lowerDisplay.Contains("mid"))
            {
                // Middle of inning means we're between top and bottom
                if (currentInning.Value > 1)
                {
                    return currentInning.Value - 1;
                }
                else
                {
                    // Middle of 1st inning
                    return 0;
                }
            }
            else if (lowerDisplay.Contains("end"))
            {
                // End of inning means this inning just completed
                return currentInning.Value;
            }
            else
            {
                // Unknown format, return previous inning as safe default
                if (currentInning.Value > 1)
                {
                    return currentInning.Value - 1;
                }
                else
                {
                    return 0;
                }
            }
        }

        /// <summary>
        /// Extracts a team ranking from ESPN competitor data when available.
        /// </summary>
        /// <param name="competitor">The ESPN competitor object.</param>
        /// <returns>The ranking value when present and valid; otherwise null.</returns>
        private int? ExtractTeamRanking(EspnCompetitor competitor)
        {
            if (competitor.CuratedRank != null)
            {
                if (competitor.CuratedRank.Current > 0 && competitor.CuratedRank.Current < 99)
                {
                    return competitor.CuratedRank.Current;
                }
                else
                {
                    return null;
                }
            }
            else
            {
                return null;
            }
        }

        /// <summary>
        /// Calculates the football game status display string.
        /// </summary>
        /// <param name="quarter">The current quarter number (1-4).</param>
        /// <param name="clock">The clock time remaining (e.g., "8:45").</param>
        /// <param name="detail">The status detail from ESPN API.</param>
        /// <param name="state">The game state (pre, in, post).</param>
        /// <param name="gameDate">The game date for scheduled games.</param>
        /// <returns>The formatted status display string.</returns>
        private string? CalculateFootballStatus(int? quarter, string? clock, string? detail, string? state, DateTime gameDate)
        {
            if (state == null)
            {
                return null;
            }
            else
            {
                // State exists, proceed
            }

            if (state.Equals("pre", StringComparison.OrdinalIgnoreCase))
            {
                // Game hasn't started — show "Today", "Tom.", or the date depending on when it is scheduled
                string time = gameDate.ToString("h:mm tt");
                if (gameDate.Date == DateTime.Today)
                {
                    return "Today " + time;
                }
                else if (gameDate.Date == DateTime.Today.AddDays(1))
                {
                    return "Tom. " + time;
                }
                else
                {
                    return gameDate.ToString("M/d") + " " + time;
                }
            }
            else if (state.Equals("post", StringComparison.OrdinalIgnoreCase))
            {
                // Game is over
                if (!string.IsNullOrWhiteSpace(detail))
                {
                    return detail;
                }
                else
                {
                    return "Final";
                }
            }
            else if (state.Equals("in", StringComparison.OrdinalIgnoreCase))
            {
                // Game is in progress
                if (!string.IsNullOrWhiteSpace(detail))
                {
                    // Use detail if available (handles "Halftime", "End of 1st Quarter", etc.)
                    string lowerDetail = detail.ToLower();
                    if (lowerDetail.Contains("halftime"))
                    {
                        return "Halftime";
                    }
                    else if (lowerDetail.Contains("end"))
                    {
                        return detail;
                    }
                    else
                    {
                        // Regular in-game status
                    }
                }
                else
                {
                    // Detail not available, use quarter and clock
                }

                if (quarter.HasValue && !string.IsNullOrWhiteSpace(clock))
                {
                    return $"Q{quarter.Value} {clock}";
                }
                else if (quarter.HasValue)
                {
                    return $"Q{quarter.Value}";
                }
                else if (!string.IsNullOrWhiteSpace(detail))
                {
                    return detail;
                }
                else
                {
                    return "In Progress";
                }
            }
            else
            {
                // Unknown state, return detail if available
                if (!string.IsNullOrWhiteSpace(detail))
                {
                    return detail;
                }
                else
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Extracts the game URL from the ESPN links array, prioritizing summary and event links.
        /// </summary>
        /// <param name="links">The list of ESPN link objects.</param>
        /// <returns>The game URL string, or null if no valid link is found.</returns>
        private string? ExtractGameUrl(List<EspnLink>? links)
        {
            if (links == null || links.Count == 0)
            {
                return null;
            }
            else
            {
                // Links exist, proceed with extraction
            }

            // First pass: look for links with "summary" or "event" in their rel array
            foreach (var link in links)
            {
                if (link == null || link.Rel == null)
                {
                    continue;
                }
                else
                {
                    // Link and rel array exist, check relations
                }

                foreach (var relation in link.Rel)
                {
                    if (relation == null)
                    {
                        continue;
                    }
                    else
                    {
                        // Relation exists, check value
                    }

                    if (relation.Equals("summary", StringComparison.OrdinalIgnoreCase) ||
                        relation.Equals("event", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(link.Href))
                        {
                            return link.Href;
                        }
                        else
                        {
                            // Href is empty, continue searching
                        }
                    }
                    else
                    {
                        // Relation is not summary or event, continue
                    }
                }
            }

            // Second pass: return the first valid href if no priority link was found
            foreach (var link in links)
            {
                if (link != null && !string.IsNullOrWhiteSpace(link.Href))
                {
                    return link.Href;
                }
                else
                {
                    // Link or href is invalid, continue
                }
            }

            // No valid links found
            return null;
        }

        /// <summary>
        /// Maps ESPN API DTO objects to simplified MlbGame model objects.
        /// </summary>
        /// <param name="response">The ESPN scoreboard response.</param>
        /// <returns>A list of MlbGame objects.</returns>
        private List<MlbGame> MapToMlbGames(EspnScoreboardResponse response)
        {
            var games = new List<MlbGame>();

            if (response.Events == null)
            {
                return games;
            }
            else
            {
                // Events exist, proceed with mapping
            }

            foreach (var espnEvent in response.Events)
            {
                if (espnEvent == null)
                {
                    continue;
                }
                else
                {
                    // Event is valid, proceed
                }

                if (espnEvent.Competitions == null || espnEvent.Competitions.Count == 0)
                {
                    continue;
                }
                else
                {
                    // Competitions exist, proceed
                }

                var competition = espnEvent.Competitions[0];
                if (competition.Competitors == null || competition.Competitors.Count < 2)
                {
                    continue;
                }
                else
                {
                    // At least 2 competitors exist, proceed
                }

                TeamInfo? homeTeam = null;
                TeamInfo? awayTeam = null;

                foreach (var competitor in competition.Competitors)
                {
                    if (competitor == null || competitor.Team == null)
                    {
                        continue;
                    }
                    else
                    {
                        // Competitor and team are valid, proceed
                    }

                    int score = 0;
                    if (!string.IsNullOrEmpty(competitor.Score))
                    {
                        int.TryParse(competitor.Score, out score);
                    }
                    else
                    {
                        // Score is empty, use default of 0
                    }

                    string? recordSummary = null;
                    if (competitor.Records != null && competitor.Records.Count > 0)
                    {
                        recordSummary = competitor.Records[0]?.Summary;
                    }
                    else
                    {
                        // No records available
                    }

                    var teamInfo = new TeamInfo
                    {
                        DisplayName = competitor.Team.DisplayName ?? string.Empty,
                        Abbreviation = competitor.Team.Abbreviation ?? string.Empty,
                        Ranking = ExtractTeamRanking(competitor),
                        LogoUrl = competitor.Team.Logo,
                        Record = recordSummary,
                        Score = score
                    };

                    if (competitor.HomeAway == "home")
                    {
                        homeTeam = teamInfo;
                    }
                    else if (competitor.HomeAway == "away")
                    {
                        awayTeam = teamInfo;
                    }
                    else
                    {
                        // Unknown home/away value, skip
                    }
                }

                if (homeTeam == null || awayTeam == null)
                {
                    continue;
                }
                else
                {
                    // Both teams found, proceed with game creation
                }

                DateTime gameDate = DateTime.MinValue;
                if (!string.IsNullOrEmpty(espnEvent.Date))
                {
                    DateTime.TryParse(espnEvent.Date, out gameDate);
                }
                else
                {
                    // Date is empty, use default
                }

                int? currentInning = null;
                string? inningDisplay = null;
                int? lastCompletedInning = null;

                if (espnEvent.Status != null)
                {
                    if (espnEvent.Status.Period > 0)
                    {
                        currentInning = espnEvent.Status.Period;
                    }
                    else
                    {
                        // Period is 0 or negative, leave as null
                    }

                    if (espnEvent.Status.Type != null && !string.IsNullOrWhiteSpace(espnEvent.Status.Type.Detail))
                    {
                        inningDisplay = espnEvent.Status.Type.Detail;
                        lastCompletedInning = CalculateLastCompletedInning(currentInning, inningDisplay);
                    }
                    else
                    {
                        // Detail is empty, leave as null
                    }
                }
                else
                {
                    // Status is null, leave all values as null
                }

                var gameStatus = new GameStatus
                {
                    StatusName = espnEvent.Status?.Type?.Name ?? string.Empty,
                    State = espnEvent.Status?.Type?.State ?? string.Empty,
                    IsCompleted = espnEvent.Status?.Type?.Completed ?? false,
                    CurrentInning = currentInning,
                    InningDisplay = inningDisplay,
                    LastCompletedInning = lastCompletedInning
                };

                string? gameUrl = ExtractGameUrl(espnEvent.Links);

                var game = new MlbGame
                {
                    Id = espnEvent.Id ?? string.Empty,
                    Name = espnEvent.Name ?? string.Empty,
                    GameDate = gameDate,
                    Status = gameStatus,
                    HomeTeam = homeTeam,
                    AwayTeam = awayTeam,
                    GameUrl = gameUrl
                };

                //Debug.WriteLine(game.AwayTeam.Abbreviation + "@" + game.HomeTeam.Abbreviation + " - " + game.GameDate);
                games.Add(game);
            }

            return games;
        }

        /// <summary>
        /// Maps ESPN API DTO objects to simplified CfbGame model objects.
        /// </summary>
        /// <param name="response">The ESPN scoreboard response.</param>
        /// <returns>A list of CfbGame objects.</returns>
        private List<CfbGame> MapToCfbGames(EspnScoreboardResponse response)
        {
            var games = new List<CfbGame>();

            if (response.Events == null)
            {
                return games;
            }
            else
            {
                // Events exist, proceed with mapping
            }

            foreach (var espnEvent in response.Events)
            {
                if (espnEvent == null)
                {
                    continue;
                }
                else
                {
                    // Event is valid, proceed
                }

                if (espnEvent.Competitions == null || espnEvent.Competitions.Count == 0)
                {
                    continue;
                }
                else
                {
                    // Competitions exist, proceed
                }

                var competition = espnEvent.Competitions[0];
                if (competition.Competitors == null || competition.Competitors.Count < 2)
                {
                    continue;
                }
                else
                {
                    // At least 2 competitors exist, proceed
                }

                TeamInfo? homeTeam = null;
                TeamInfo? awayTeam = null;

                foreach (var competitor in competition.Competitors)
                {
                    if (competitor == null || competitor.Team == null)
                    {
                        continue;
                    }
                    else
                    {
                        // Competitor and team are valid, proceed
                    }

                    int score = 0;
                    if (!string.IsNullOrEmpty(competitor.Score))
                    {
                        int.TryParse(competitor.Score, out score);
                    }
                    else
                    {
                        // Score is empty, use default of 0
                    }

                    string? recordSummary = null;
                    if (competitor.Records != null && competitor.Records.Count > 0)
                    {
                        recordSummary = competitor.Records[0]?.Summary;
                    }
                    else
                    {
                        // No records available
                    }

                    var teamInfo = new TeamInfo
                    {
                        DisplayName = competitor.Team.DisplayName ?? string.Empty,
                        Abbreviation = competitor.Team.Abbreviation ?? string.Empty,
                        Ranking = ExtractTeamRanking(competitor),
                        LogoUrl = competitor.Team.Logo,
                        Record = recordSummary,
                        Score = score
                    };

                    if (competitor.HomeAway == "home")
                    {
                        homeTeam = teamInfo;
                    }
                    else if (competitor.HomeAway == "away")
                    {
                        awayTeam = teamInfo;
                    }
                    else
                    {
                        // Unknown home/away value, skip
                    }
                }

                if (homeTeam == null || awayTeam == null)
                {
                    continue;
                }
                else
                {
                    // Both teams found, proceed with game creation
                }

                DateTime gameDate = DateTime.MinValue;
                if (!string.IsNullOrEmpty(espnEvent.Date))
                {
                    DateTime.TryParse(espnEvent.Date, out gameDate);
                }
                else
                {
                    // Date is empty, use default
                }

                int? quarter = null;
                string? clock = null;
                string? statusDisplay = null;

                if (espnEvent.Status != null)
                {
                    if (espnEvent.Status.Period > 0)
                    {
                        quarter = espnEvent.Status.Period;
                    }
                    else
                    {
                        // Period is 0 or negative, leave as null
                    }

                    clock = espnEvent.Status.DisplayClock;

                    if (espnEvent.Status.Type != null)
                    {
                        statusDisplay = CalculateFootballStatus(quarter, clock, espnEvent.Status.Type.Detail, espnEvent.Status.Type.State, gameDate);
                    }
                    else
                    {
                        // Status type is null
                    }
                }
                else
                {
                    // Status is null, leave all values as null
                }

                var gameStatus = new GameStatus
                {
                    StatusName = espnEvent.Status?.Type?.Name ?? string.Empty,
                    State = espnEvent.Status?.Type?.State ?? string.Empty,
                    IsCompleted = espnEvent.Status?.Type?.Completed ?? false,
                    Quarter = quarter,
                    Clock = clock,
                    StatusDisplay = statusDisplay
                };

                string? gameUrl = ExtractGameUrl(espnEvent.Links);

                var game = new CfbGame
                {
                    Id = espnEvent.Id ?? string.Empty,
                    Name = espnEvent.Name ?? string.Empty,
                    GameDate = gameDate,
                    Status = gameStatus,
                    HomeTeam = homeTeam,
                    AwayTeam = awayTeam,
                    GameUrl = gameUrl
                };

                games.Add(game);
            }

            return games;
        }

        /// <summary>
        /// Maps ESPN API DTO objects to simplified NflGame model objects.
        /// </summary>
        /// <param name="response">The ESPN scoreboard response.</param>
        /// <returns>A list of NflGame objects.</returns>
        private List<NflGame> MapToNflGames(EspnScoreboardResponse response)
        {
            var games = new List<NflGame>();

            if (response.Events == null)
            {
                return games;
            }
            else
            {
                // Events exist, proceed with mapping
            }

            foreach (var espnEvent in response.Events)
            {
                if (espnEvent == null)
                {
                    continue;
                }
                else
                {
                    // Event is valid, proceed
                }

                if (espnEvent.Competitions == null || espnEvent.Competitions.Count == 0)
                {
                    continue;
                }
                else
                {
                    // Competitions exist, proceed
                }

                var competition = espnEvent.Competitions[0];
                if (competition.Competitors == null || competition.Competitors.Count < 2)
                {
                    continue;
                }
                else
                {
                    // At least 2 competitors exist, proceed
                }

                TeamInfo? homeTeam = null;
                TeamInfo? awayTeam = null;

                foreach (var competitor in competition.Competitors)
                {
                    if (competitor == null || competitor.Team == null)
                    {
                        continue;
                    }
                    else
                    {
                        // Competitor and team are valid, proceed
                    }

                    int score = 0;
                    if (!string.IsNullOrEmpty(competitor.Score))
                    {
                        int.TryParse(competitor.Score, out score);
                    }
                    else
                    {
                        // Score is empty, use default of 0
                    }

                    string? recordSummary = null;
                    if (competitor.Records != null && competitor.Records.Count > 0)
                    {
                        recordSummary = competitor.Records[0]?.Summary;
                    }
                    else
                    {
                        // No records available
                    }

                    var teamInfo = new TeamInfo
                    {
                        DisplayName = competitor.Team.DisplayName ?? string.Empty,
                        Abbreviation = competitor.Team.Abbreviation ?? string.Empty,
                        Ranking = ExtractTeamRanking(competitor),
                        LogoUrl = competitor.Team.Logo,
                        Record = recordSummary,
                        Score = score
                    };

                    if (competitor.HomeAway == "home")
                    {
                        homeTeam = teamInfo;
                    }
                    else if (competitor.HomeAway == "away")
                    {
                        awayTeam = teamInfo;
                    }
                    else
                    {
                        // Unknown home/away value, skip
                    }
                }

                if (homeTeam == null || awayTeam == null)
                {
                    continue;
                }
                else
                {
                    // Both teams found, proceed with game creation
                }

                DateTime gameDate = DateTime.MinValue;
                if (!string.IsNullOrEmpty(espnEvent.Date))
                {
                    DateTime.TryParse(espnEvent.Date, out gameDate);
                }
                else
                {
                    // Date is empty, use default
                }

                int? quarter = null;
                string? clock = null;
                string? statusDisplay = null;

                if (espnEvent.Status != null)
                {
                    if (espnEvent.Status.Period > 0)
                    {
                        quarter = espnEvent.Status.Period;
                    }
                    else
                    {
                        // Period is 0 or negative, leave as null
                    }

                    clock = espnEvent.Status.DisplayClock;

                    if (espnEvent.Status.Type != null)
                    {
                        statusDisplay = CalculateFootballStatus(quarter, clock, espnEvent.Status.Type.Detail, espnEvent.Status.Type.State, gameDate);
                    }
                    else
                    {
                        // Status type is null
                    }
                }
                else
                {
                    // Status is null, leave all values as null
                }

                var gameStatus = new GameStatus
                {
                    StatusName = espnEvent.Status?.Type?.Name ?? string.Empty,
                    State = espnEvent.Status?.Type?.State ?? string.Empty,
                    IsCompleted = espnEvent.Status?.Type?.Completed ?? false,
                    Quarter = quarter,
                    Clock = clock,
                    StatusDisplay = statusDisplay
                };

                string? gameUrl = ExtractGameUrl(espnEvent.Links);

                var game = new NflGame
                {
                    Id = espnEvent.Id ?? string.Empty,
                    Name = espnEvent.Name ?? string.Empty,
                    GameDate = gameDate,
                    Status = gameStatus,
                    HomeTeam = homeTeam,
                    AwayTeam = awayTeam,
                    GameUrl = gameUrl
                };

                games.Add(game);
            }

            return games;
        }

        /// <summary>
        /// Maps ESPN API DTO objects to simplified CbbGame model objects.
        /// </summary>
        /// <param name="response">The ESPN scoreboard response.</param>
        /// <returns>A list of CbbGame objects.</returns>
        private List<CbbGame> MapToCbbGames(EspnScoreboardResponse response)
        {
            var games = new List<CbbGame>();

            if (response.Events == null)
            {
                return games;
            }
            else
            {
                // Events exist, proceed with mapping
            }

            foreach (var espnEvent in response.Events)
            {
                if (espnEvent == null)
                {
                    continue;
                }
                else
                {
                    // Event is valid, proceed
                }

                if (espnEvent.Competitions == null || espnEvent.Competitions.Count == 0)
                {
                    continue;
                }
                else
                {
                    // Competitions exist, proceed
                }

                var competition = espnEvent.Competitions[0];
                if (competition.Competitors == null || competition.Competitors.Count < 2)
                {
                    continue;
                }
                else
                {
                    // At least 2 competitors exist, proceed
                }

                TeamInfo? homeTeam = null;
                TeamInfo? awayTeam = null;

                foreach (var competitor in competition.Competitors)
                {
                    if (competitor == null || competitor.Team == null)
                    {
                        continue;
                    }
                    else
                    {
                        // Competitor and team are valid, proceed
                    }

                    int score = 0;
                    if (!string.IsNullOrEmpty(competitor.Score))
                    {
                        int.TryParse(competitor.Score, out score);
                    }
                    else
                    {
                        // Score is empty, use default of 0
                    }

                    string? recordSummary = null;
                    if (competitor.Records != null && competitor.Records.Count > 0)
                    {
                        recordSummary = competitor.Records[0]?.Summary;
                    }
                    else
                    {
                        // No records available
                    }

                    var teamInfo = new TeamInfo
                    {
                        DisplayName = competitor.Team.DisplayName ?? string.Empty,
                        Abbreviation = competitor.Team.Abbreviation ?? string.Empty,
                        Ranking = ExtractTeamRanking(competitor),
                        LogoUrl = competitor.Team.Logo,
                        Record = recordSummary,
                        Score = score
                    };

                    if (competitor.HomeAway == "home")
                    {
                        homeTeam = teamInfo;
                    }
                    else if (competitor.HomeAway == "away")
                    {
                        awayTeam = teamInfo;
                    }
                    else
                    {
                        // Unknown home/away value, skip
                    }
                }

                if (homeTeam == null || awayTeam == null)
                {
                    continue;
                }
                else
                {
                    // Both teams found, proceed with game creation
                }

                DateTime gameDate = DateTime.MinValue;
                if (!string.IsNullOrEmpty(espnEvent.Date))
                {
                    DateTime.TryParse(espnEvent.Date, out gameDate);
                }
                else
                {
                    // Date is empty, use default
                }

                int? quarter = null;
                string? clock = null;
                string? statusDisplay = null;

                if (espnEvent.Status != null)
                {
                    if (espnEvent.Status.Period > 0)
                    {
                        quarter = espnEvent.Status.Period;
                    }
                    else
                    {
                        // Period is 0 or negative, leave as null
                    }

                    clock = espnEvent.Status.DisplayClock;

                    if (espnEvent.Status.Type != null)
                    {
                        statusDisplay = CalculateFootballStatus(quarter, clock, espnEvent.Status.Type.Detail, espnEvent.Status.Type.State, gameDate);
                    }
                    else
                    {
                        // Status type is null
                    }
                }
                else
                {
                    // Status is null, leave all values as null
                }

                var gameStatus = new GameStatus
                {
                    StatusName = espnEvent.Status?.Type?.Name ?? string.Empty,
                    State = espnEvent.Status?.Type?.State ?? string.Empty,
                    IsCompleted = espnEvent.Status?.Type?.Completed ?? false,
                    Quarter = quarter,
                    Clock = clock,
                    StatusDisplay = statusDisplay
                };

                string? gameUrl = ExtractGameUrl(espnEvent.Links);

                var game = new CbbGame
                {
                    Id = espnEvent.Id ?? string.Empty,
                    Name = espnEvent.Name ?? string.Empty,
                    GameDate = gameDate,
                    Status = gameStatus,
                    HomeTeam = homeTeam,
                    AwayTeam = awayTeam,
                    GameUrl = gameUrl
                };

                games.Add(game);
            }

            return games;
        }
    }

    #region ESPN API DTOs

    internal class EspnScoreboardResponse
    {
        [JsonPropertyName("events")]
        public List<EspnEvent>? Events { get; set; }
    }

    internal class EspnEvent
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("date")]
        public string? Date { get; set; }

        [JsonPropertyName("status")]
        public EspnStatus? Status { get; set; }

        [JsonPropertyName("competitions")]
        public List<EspnCompetition>? Competitions { get; set; }

        [JsonPropertyName("links")]
        public List<EspnLink>? Links { get; set; }
    }

    internal class EspnCompetition
    {
        [JsonPropertyName("competitors")]
        public List<EspnCompetitor>? Competitors { get; set; }
    }

    internal class EspnCompetitor
    {
        [JsonPropertyName("homeAway")]
        public string? HomeAway { get; set; }

        [JsonPropertyName("team")]
        public EspnTeam? Team { get; set; }

        [JsonPropertyName("score")]
        public string? Score { get; set; }

        [JsonPropertyName("curatedRank")]
        public EspnCuratedRank? CuratedRank { get; set; }

        [JsonPropertyName("records")]
        public List<EspnRecord>? Records { get; set; }
    }

    internal class EspnCuratedRank
    {
        [JsonPropertyName("current")]
        public int Current { get; set; }
    }

    internal class EspnTeam
    {
        [JsonPropertyName("displayName")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("abbreviation")]
        public string? Abbreviation { get; set; }

        [JsonPropertyName("logo")]
        public string? Logo { get; set; }
    }

    internal class EspnStatus
    {
        [JsonPropertyName("type")]
        public EspnStatusType? Type { get; set; }

        [JsonPropertyName("period")]
        public int Period { get; set; }

        [JsonPropertyName("displayClock")]
        public string? DisplayClock { get; set; }
    }

    internal class EspnStatusType
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("state")]
        public string? State { get; set; }

        [JsonPropertyName("completed")]
        public bool Completed { get; set; }

        [JsonPropertyName("detail")]
        public string? Detail { get; set; }

        [JsonPropertyName("shortDetail")]
        public string? ShortDetail { get; set; }
    }

    internal class EspnRecord
    {
        [JsonPropertyName("summary")]
        public string? Summary { get; set; }
    }

    internal class EspnLink
    {
        [JsonPropertyName("href")]
        public string? Href { get; set; }

        [JsonPropertyName("rel")]
        public List<string>? Rel { get; set; }

        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }

    #endregion
}
