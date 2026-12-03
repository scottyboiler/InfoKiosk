using System.Globalization;
using System.Windows;

namespace WidgetPoC
{
    public partial class AppSettingsDialog : Window
    {
        public TimerSettings? UpdatedSettings { get; private set; }

        public AppSettingsDialog(TimerSettings settings)
        {
            InitializeComponent();
            cmbPurdueSchedule.ItemsSource = MainWindow.PurdueSchedules.Options;
            PopulateFields(settings);
        }

        private void PopulateFields(TimerSettings settings)
        {
            txtContentRefreshIntervalMinutes.Text = settings.ContentRefreshIntervalMinutes.ToString(CultureInfo.InvariantCulture);
            txtOutlookRefreshIntervalMinutes.Text = settings.OutlookRefreshIntervalMinutes.ToString(CultureInfo.InvariantCulture);
            txtOutlookItemHighlightToleranceMinutes.Text = settings.OutlookItemHighlightToleranceMinutes.ToString(CultureInfo.InvariantCulture);
            txtClockUpdateIntervalSeconds.Text = settings.ClockUpdateIntervalSeconds.ToString(CultureInfo.InvariantCulture);
            txtFeedRotationIntervalMinutes.Text = settings.FeedRotationIntervalMinutes.ToString(CultureInfo.InvariantCulture);
            txtFadeOutDurationMilliseconds.Text = settings.FadeOutDurationMilliseconds.ToString(CultureInfo.InvariantCulture);
            txtFadeInDurationMilliseconds.Text = settings.FadeInDurationMilliseconds.ToString(CultureInfo.InvariantCulture);
            txtTargetScreenIndex.Text = settings.TargetScreenIndex.ToString(CultureInfo.InvariantCulture);
            txtTickerScrollIntervalMilliseconds.Text = settings.TickerScrollIntervalMilliseconds.ToString(CultureInfo.InvariantCulture);
            txtTickerScrollPixelsPerTick.Text = settings.TickerScrollPixelsPerTick.ToString(CultureInfo.InvariantCulture);
            txtPurdueGameCount.Text = settings.PurdueGameCount.ToString(CultureInfo.InvariantCulture);
            cmbPurdueSchedule.SelectedValue = settings.PurdueScheduleId;
            txtFavoriteMlbTeams.Text = string.Join(", ", settings.FavoriteMlbTeams);
            txtFavoriteCfbTeams.Text = string.Join(", ", settings.FavoriteCfbTeams);
            txtFavoriteNflTeams.Text = string.Join(", ", settings.FavoriteNflTeams);
            txtFavoriteCbbTeams.Text = string.Join(", ", settings.FavoriteCbbTeams);
            chkEnableWeatherBasedBackground.IsChecked = settings.EnableWeatherBasedBackground;
            txtWeatherLatitude.Text = settings.WeatherLatitude.ToString(CultureInfo.InvariantCulture);
            txtWeatherLongitude.Text = settings.WeatherLongitude.ToString(CultureInfo.InvariantCulture);
            txtCurrentConditionsXmlUrl.Text = settings.CurrentConditionsXmlUrl;
            chkReopenLastScratchPad.IsChecked = settings.ReopenLastScratchPad;
            chkLightMode.IsChecked = settings.LightMode;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (TryBuildSettingsFromFields(out TimerSettings? settings, out string? validationMessage) == false)
            {
                System.Windows.MessageBox.Show(validationMessage ?? "Invalid setting value.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (settings == null)
            {
                System.Windows.MessageBox.Show("Unable to save settings.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            UpdatedSettings = settings;
            DialogResult = true;
            Close();
        }

        internal bool TryBuildSettingsFromFields(out TimerSettings? settings, out string? validationMessage)
        {
            settings = null;
            validationMessage = null;

            if (TryParseInt(txtContentRefreshIntervalMinutes.Text, "ContentRefreshIntervalMinutes", out int contentRefreshIntervalMinutes) == false)
            {
                validationMessage = "ContentRefreshIntervalMinutes must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtOutlookRefreshIntervalMinutes.Text, "OutlookRefreshIntervalMinutes", out int outlookRefreshIntervalMinutes) == false)
            {
                validationMessage = "OutlookRefreshIntervalMinutes must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtOutlookItemHighlightToleranceMinutes.Text, "OutlookItemHighlightToleranceMinutes", out int outlookItemHighlightToleranceMinutes) == false)
            {
                validationMessage = "OutlookItemHighlightToleranceMinutes must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtClockUpdateIntervalSeconds.Text, "ClockUpdateIntervalSeconds", out int clockUpdateIntervalSeconds) == false)
            {
                validationMessage = "ClockUpdateIntervalSeconds must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtFeedRotationIntervalMinutes.Text, "FeedRotationIntervalMinutes", out int feedRotationIntervalMinutes) == false)
            {
                validationMessage = "FeedRotationIntervalMinutes must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtFadeOutDurationMilliseconds.Text, "FadeOutDurationMilliseconds", out int fadeOutDurationMilliseconds) == false)
            {
                validationMessage = "FadeOutDurationMilliseconds must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtFadeInDurationMilliseconds.Text, "FadeInDurationMilliseconds", out int fadeInDurationMilliseconds) == false)
            {
                validationMessage = "FadeInDurationMilliseconds must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtTargetScreenIndex.Text, "TargetScreenIndex", out int targetScreenIndex) == false)
            {
                validationMessage = "TargetScreenIndex must be a non-negative integer.";
                return false;
            }

            if (TryParseInt(txtTickerScrollIntervalMilliseconds.Text, "TickerScrollIntervalMilliseconds", out int tickerScrollIntervalMilliseconds) == false)
            {
                validationMessage = "TickerScrollIntervalMilliseconds must be a non-negative integer.";
                return false;
            }

            if (TryParseDouble(txtTickerScrollPixelsPerTick.Text, out double tickerScrollPixelsPerTick) == false)
            {
                validationMessage = "TickerScrollPixelsPerTick must be a valid number.";
                return false;
            }

            if (TryParseInt(txtPurdueGameCount.Text, "PurdueGameCount", out int purdueGameCount) == false)
            {
                validationMessage = "PurdueGameCount must be a non-negative integer.";
                return false;
            }

            if (cmbPurdueSchedule.SelectedItem is not MainWindow.PurdueSchedules.ScheduleOption selectedSchedule)
            {
                validationMessage = "Select a Purdue schedule type.";
                return false;
            }

            if (TryParseDouble(txtWeatherLatitude.Text, out double weatherLatitude) == false)
            {
                validationMessage = "WeatherLatitude must be a valid number.";
                return false;
            }

            if (TryParseDouble(txtWeatherLongitude.Text, out double weatherLongitude) == false)
            {
                validationMessage = "WeatherLongitude must be a valid number.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtCurrentConditionsXmlUrl.Text))
            {
                validationMessage = "CurrentConditionsXmlUrl must not be empty.";
                return false;
            }

            if (weatherLatitude < -90.0 || weatherLatitude > 90.0)
            {
                validationMessage = "WeatherLatitude must be between -90 and 90.";
                return false;
            }

            if (weatherLongitude < -180.0 || weatherLongitude > 180.0)
            {
                validationMessage = "WeatherLongitude must be between -180 and 180.";
                return false;
            }

            settings = new TimerSettings
            {
                ContentRefreshIntervalMinutes = contentRefreshIntervalMinutes,
                OutlookRefreshIntervalMinutes = outlookRefreshIntervalMinutes,
                OutlookItemHighlightToleranceMinutes = outlookItemHighlightToleranceMinutes,
                ClockUpdateIntervalSeconds = clockUpdateIntervalSeconds,
                FeedRotationIntervalMinutes = feedRotationIntervalMinutes,
                FadeOutDurationMilliseconds = fadeOutDurationMilliseconds,
                FadeInDurationMilliseconds = fadeInDurationMilliseconds,
                TargetScreenIndex = targetScreenIndex,
                TickerScrollIntervalMilliseconds = tickerScrollIntervalMilliseconds,
                TickerScrollPixelsPerTick = tickerScrollPixelsPerTick,
                PurdueGameCount = purdueGameCount,
                PurdueScheduleId = selectedSchedule.Id,
                FavoriteMlbTeams = ParseTeams(txtFavoriteMlbTeams.Text),
                FavoriteCfbTeams = ParseTeams(txtFavoriteCfbTeams.Text),
                FavoriteNflTeams = ParseTeams(txtFavoriteNflTeams.Text),
                FavoriteCbbTeams = ParseTeams(txtFavoriteCbbTeams.Text),
                EnableWeatherBasedBackground = chkEnableWeatherBasedBackground.IsChecked == true,
                WeatherLatitude = weatherLatitude,
                WeatherLongitude = weatherLongitude,
                CurrentConditionsXmlUrl = txtCurrentConditionsXmlUrl.Text.Trim(),
                ReopenLastScratchPad = chkReopenLastScratchPad.IsChecked == true,
                LightMode = chkLightMode.IsChecked == true
            };

            return true;
        }

        private static bool TryParseInt(string input, string settingName, out int value)
        {
            bool parsed = int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
            if (parsed == false)
            {
                return false;
            }

            if (value < 0)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(settingName))
            {
                return false;
            }

            return true;
        }

        private static bool TryParseDouble(string input, out double value)
        {
            bool parsedInvariant = double.TryParse(input, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
            if (parsedInvariant)
            {
                return true;
            }

            bool parsedCurrent = double.TryParse(input, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out value);
            if (parsedCurrent)
            {
                return true;
            }

            return false;
        }

        private static List<string> ParseTeams(string input)
        {
            List<string> teams = new List<string>();
            string[] split = input.Split(',');
            foreach (string item in split)
            {
                string team = item.Trim();
                if (string.IsNullOrWhiteSpace(team) == false)
                {
                    teams.Add(team.ToUpperInvariant());
                }
                else
                {
                    // Empty value ignored
                }
            }

            return teams;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
