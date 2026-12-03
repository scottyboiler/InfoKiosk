using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media.Imaging;

namespace WidgetPoC
{

    public sealed class PurdueGame
    {
        // Identification

        public int Id { get; set; }
        public int ScheduleId { get; set; }

        // Scheduling

        public DateTimeOffset Datetime { get; set; }
        public DateTimeOffset? DatetimeEnd { get; set; }

        public bool IsAllDay { get; set; }

        [JsonConverter(typeof(PurdueNullableBooleanConverter))]
        public bool? Tba { get; set; }
        public string? TbaText { get; set; }
        public bool HideTbaText { get; set; }

        public string? Status { get; set; }
        public string? StatusText { get; set; }

        // Opponent

        public int? OpponentId { get; set; }
        public string? OpponentName { get; set; }
        public int? OpponentLogoId { get; set; }
        public string? OpponentSchoolName { get; set; }
        public string? OpponentRanking { get; set; }

        public PurdueLogo? OpponentLogo { get; set; }

        // Second opponent

        public int? SecondOpponentId { get; set; }
        public string? SecondOpponentName { get; set; }
        public int? SecondOpponentLogoId { get; set; }
        public string? SecondOpponentSchoolName { get; set; }
        public string? SecondOpponentRanking { get; set; }

        // Purdue ranking

        public string? Ranking { get; set; }

        // Location

        public string? Location { get; set; }
        public string? LocationUrl { get; set; }

        public string? VenueType { get; set; }
        public string? Venue { get; set; }

        public bool NeutralEvent { get; set; }
        public string? NeutralEventPreposition { get; set; }

        public bool HideVsAt { get; set; }

        // Conference and competition

        public bool IsConference { get; set; }
        public int? ConferenceId { get; set; }

        public bool IsExhibition { get; set; }
        public bool IsIfNecessary { get; set; }

        public int? SeasonTypeId { get; set; }
        public int? TournamentId { get; set; }

        // Game results and statistics

        public bool HasBoxScore { get; set; }
        public string? BoxScoreUrl { get; set; }

        public int? WmtStatsGameId { get; set; }
        public string? WmtStatsIframeUrl { get; set; }

        public int? WmtStats2GameId { get; set; }
        public string? WmtStats2IframeUrl { get; set; }
        public string? WmtStats2CompactIframeUrl { get; set; }

        public int? StatbroadcastId { get; set; }
        public int? PdfId { get; set; }

        // Articles

        public int? PreEventArticleId { get; set; }
        public int? PostEventArticleId { get; set; }

        // Promotions

        public string? PromoTitle { get; set; }
        public string? PromoLink { get; set; }

        public int? PresentedById { get; set; }
        public string? PresentedByUrl { get; set; }

        public int? PresentedBySponsorId { get; set; }

        public string? MoreDetailsText { get; set; }

        // Visibility

        public bool HideFromAllSportsSchedule { get; set; }
        public bool HideCurrentTeamLogo { get; set; }
        public bool HideFromSpecificSportSchedule { get; set; }
        public bool HideFromSideRailSchedule { get; set; }
        public bool HideFromScheduleTicker { get; set; }

        // Convenience properties

        [JsonIgnore]
        public string? OpponentLogoUrl => OpponentLogo?.Url;

        [JsonIgnore]
        public BitmapSource? PurdueLogoBitmap { get; set; }

        [JsonIgnore]
        public BitmapSource? OpponentLogoBitmap { get; set; }

        [JsonIgnore]
        public string DisplayPurdueName
        {
            get
            {
                if (NeutralEvent || string.Equals(VenueType, "neutral", StringComparison.OrdinalIgnoreCase))
                {
                    return "Purdue (neutral)";
                }
                if (string.Equals(VenueType, "home", StringComparison.OrdinalIgnoreCase))
                {
                    return "Purdue vs.";
                }
                if (string.Equals(VenueType, "away", StringComparison.OrdinalIgnoreCase))
                {
                    return "Purdue @";
                }
                return "Purdue";
            }
        }

        [JsonIgnore]
        public string DisplayOpponentName
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(OpponentName))
                {
                    return OpponentName;
                }
                if (!string.IsNullOrWhiteSpace(OpponentSchoolName))
                {
                    return OpponentSchoolName;
                }
                return "Opponent TBA";
            }
        }

        [JsonIgnore]
        public string DisplayGameDateTime
        {
            get
            {
                string date = EasternDateTime.ToString("ddd M/d", CultureInfo.InvariantCulture);
                if (Tba == true || IsAllDay)
                {
                    if (!HideTbaText && !string.IsNullOrWhiteSpace(TbaText))
                    {
                        return date + " " + TbaText;
                    }
                    return date + " Time TBA";
                }
                return EasternDateTime.ToString("ddd M/d h:mm tt", CultureInfo.InvariantCulture) + " ET";
            }
        }

        [JsonIgnore]
        public DateTimeOffset EasternDateTime
        {
            get
            {
                TimeZoneInfo eastern =
                    TimeZoneInfo.FindSystemTimeZoneById(
                        "America/New_York");

                return TimeZoneInfo.ConvertTime(
                    Datetime,
                    eastern);
            }
        }
    }

    public sealed class PurdueNullableBooleanConverter : JsonConverter<bool?>
    {
        public override bool HandleNull => true;

        public override bool? Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return null;
            }

            if (reader.TokenType == JsonTokenType.True)
            {
                return true;
            }

            if (reader.TokenType == JsonTokenType.False)
            {
                return false;
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                string? value = reader.GetString();
                if (string.Equals(value, "time_tba", StringComparison.Ordinal))
                {
                    return true;
                }

                if (bool.TryParse(value, out bool parsedValue))
                {
                    return parsedValue;
                }

                throw new JsonException(
                    $"Expected a boolean string for tba, 'time_tba', or null, but received '{value}'.");
            }

            throw new JsonException(
                $"Expected a boolean, string, or null for tba, but received {reader.TokenType}.");
        }

        public override void Write(
            Utf8JsonWriter writer,
            bool? value,
            JsonSerializerOptions options)
        {
            if (value.HasValue)
            {
                writer.WriteBooleanValue(value.Value);
            }
            else
            {
                writer.WriteNullValue();
            }
        }
    }
}
