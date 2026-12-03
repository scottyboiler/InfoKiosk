using System;
using System.Collections.Generic;
using System.Text;

namespace WidgetPoC
{
    public sealed class WeatherAlert
    {
        public string Severity { get; init; } = "";

        public string Title { get; init; } = "";
        public string Description { get; init; } = "";

        public DateOnly StartDate { get; init; }
        public TimeOnly StartTime { get; init; }

        public DateOnly EndDate { get; init; }
        public TimeOnly EndTime { get; init; }

        public string Url { get; init; } = "";

        // Useful dashboard fields
        public string Event { get; init; } = "";
        public string Urgency { get; init; } = "";
        public string Certainty { get; init; } = "";
        public string Instructions { get; init; } = "";
    }
}
