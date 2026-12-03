using Microsoft.Extensions.Configuration;
using Microsoft.VisualBasic.FileIO;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.ServiceModel.Syndication;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Xml;
using System.Xml.Linq;
using WidgetPoC.SportsScores;
using XamlAnimatedGif;
using static System.Windows.Forms.LinkLabel;
using Brushes = System.Windows.Media.Brushes;
using Control = System.Windows.Controls.Control;


namespace WidgetPoC
{
    //reusable RSS news feed item
    public record FeedItem(string Title, string? ThumbnailUrl, string? Url);

    //reusable Outlook calendar item
    public record CalendarItem(DateTime EventDate, string EventTime, string Subject, string Location, bool IsHighlighted, string EntryID)
    {
        public string? TeamsJoinUrl { get; init; }
        public bool HasTeamsJoinUrl => TeamsJoinUrl != null;
        public string DisplayText => $"{EventTime} — {Subject} ({Location})";
    }

    // Configuration class for timer intervals
    public class TimerSettings
    {
        public int ContentRefreshIntervalMinutes { get; set; } = 5;
        public int OutlookRefreshIntervalMinutes { get; set; } = 5;
        public int OutlookItemHighlightToleranceMinutes { get; set; } = 15;
        public int ClockUpdateIntervalSeconds { get; set; } = 1;
        public int FeedRotationIntervalMinutes { get; set; } = 2;
        public int FadeOutDurationMilliseconds { get; set; } = 400;
        public int FadeInDurationMilliseconds { get; set; } = 400;
        public int TargetScreenIndex { get; set; } = 0;

        /// <summary>
        /// Maximum number of upcoming Purdue games to display. Zero hides the schedule.
        /// </summary>
        public int PurdueGameCount { get; set; } = 5;

        /// <summary>
        /// Purdue schedule ID to display. Defaults to men's basketball.
        /// </summary>
        public int PurdueScheduleId { get; set; } = MainWindow.PurdueSchedules.MensBasketball;

        /// <summary>
        /// Timer interval in milliseconds for ticker auto-scroll updates.
        /// Lower values = faster updates (smoother). Typical range: 30-100ms. Default: 50ms.
        /// </summary>
        public int TickerScrollIntervalMilliseconds { get; set; } = 50;

        /// <summary>
        /// Number of pixels to scroll per timer tick for ticker auto-scroll.
        /// Lower values = slower, smoother scrolling. Typical range: 0.3-2.0. Default: 0.5.
        /// </summary>
        public double TickerScrollPixelsPerTick { get; set; } = 0.5;

        /// <summary>
        /// List of favorite MLB team abbreviations (e.g., "NYY", "BOS", "LAD").
        /// </summary>
        public List<string> FavoriteMlbTeams { get; set; } = new();

        /// <summary>
        /// List of favorite CFB team abbreviations (e.g., "ND", "MICH", "OSU").
        /// </summary>
        public List<string> FavoriteCfbTeams { get; set; } = new();

        /// <summary>
        /// List of favorite NFL team abbreviations (e.g., "KC", "IND", "PIT").
        /// </summary>
        public List<string> FavoriteNflTeams { get; set; } = new();

        /// <summary>
        /// List of favorite college basketball team abbreviations (e.g., "DUKE", "UNC", "PUR").
        /// </summary>
        public List<string> FavoriteCbbTeams { get; set; } = new();

        public bool LightMode { get; set; } = false;
        public bool EnableWeatherBasedBackground { get; set; } = false;
        public double WeatherLatitude { get; set; } = 39.9556;
        public double WeatherLongitude { get; set; } = -86.0139;
        public string CurrentConditionsXmlUrl { get; set; } = "https://forecast.weather.gov/xml/current_obs/KUMP.xml";

        /// <summary>
        /// Reopen the most recently saved Scratch Pad at startup unless explicitly disabled.
        /// </summary>
        public bool ReopenLastScratchPad { get; set; } = true;
    }

    // User preferences that are written at runtime and restored on next launch
    public class UserPreferences
    {
        public bool ShowMlbGames { get; set; } = true;
        public bool ShowCfbGames { get; set; } = true;
        public bool ShowNflGames { get; set; } = true;
        public bool ShowCbbGames { get; set; } = true;
        public string? LastSavedScratchPadFilePath { get; set; }
    }

    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private enum WeatherBackgroundBucket
        {
            Clear,
            Cloudy,
            Precipitation
        }

        private sealed class PurdueScheduleGame
        {
            public DateTime StartDateTime { get; init; }
            public string DisplayTime { get; init; } = string.Empty;
            public string Subject { get; init; } = string.Empty;
            public string Location { get; init; } = string.Empty;
        }

        private sealed class OpenMeteoCurrent
        {
            public int weather_code { get; set; }
            public int is_day { get; set; }
        }

        private sealed class OpenMeteoResponse
        {
            public OpenMeteoCurrent? current { get; set; }
        }

        public static class PurdueSchedules
        {
            public const int Football = 801;
            public const int MensBasketball = 840;
            public const int WomensBasketball = 841;
            public const int WomensVolleyball = 805;

            public sealed record ScheduleOption(int Id, string Name);

            public static IReadOnlyList<ScheduleOption> Options { get; } = Array.AsReadOnly(new[]
            {
                new ScheduleOption(MensBasketball, "Men's Basketball"),
                new ScheduleOption(WomensBasketball, "Women's Basketball"),
                new ScheduleOption(Football, "Football"),
                new ScheduleOption(WomensVolleyball, "Women's Volleyball")
            });
        }
        static MainWindow()
        {
            _weatherHttpClient.Timeout = TimeSpan.FromSeconds(8);
            _feedHttpClient.Timeout = TimeSpan.FromSeconds(12);
        }

        // Used to attach to the already-running Outlook process without launching a new one
        [DllImport("oleaut32.dll")]
        private static extern int GetActiveObject(ref Guid rclsid, IntPtr pvReserved,[MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

        // Position this window behind all other windows on the display (Z-order bottom)
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd,IntPtr hWndInsertAfter, int x, int y, int cx, int cy,uint uFlags);

        private static readonly IntPtr HWND_BOTTOM = new(1);

        private static readonly Guid OutlookAppClsid = new("0006F03A-0000-0000-C000-000000000046");

       // Timers used to refresh the data
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _outlookRefreshTimer;
        private readonly DispatcherTimer _clockTimer;
        private static readonly HttpClient _weatherHttpClient = new HttpClient();
        private static readonly HttpClient _feedHttpClient = new HttpClient();
        private static readonly TimeSpan _refreshNetworkTimeout = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan _htmlContentReloadInterval = TimeSpan.FromMinutes(10);
        private int _isRefreshContentRunning;
        private DateTime _lastHtmlContentReloadUtc = DateTime.MinValue;
        private bool _isScratchPadDirty;
        private bool _suppressScratchPadDirtyTracking;
        private string? _scratchPadSavedFilePath;
        private string? _lastSavedScratchPadFilePath;
        private bool _hasLoaded;
        private DateTime _outlookCalendarDate = DateTime.Today;
        private readonly System.Windows.Forms.NotifyIcon _trayIcon;

        private bool _isLightMode = false;


        // Feed rotation fields - store all items in memory and track current display position
        private readonly List<FeedItem> _allNewsItems = new();
        private readonly List<FeedItem> _allSportsItems = new();
        private readonly List<FeedItem> _allBreakingNewsItems = new();
        private int _currentNewsIndex = 0;
        private int _currentSportsIndex = 0;
        private int _currentBreakingNewsIndex = 0;
        private readonly DispatcherTimer _rotationTimer;
        private readonly TimerSettings _timerSettings;
        internal static readonly string UserPreferencesFilePath = System.IO.Path.Combine(AppContext.BaseDirectory, "userprefs.json");

        // Ticker auto-scroll fields
        private readonly DispatcherTimer _tickerScrollTimer;
        private ScrollViewer? _tickerScrollViewer;
        private readonly List<WidgetPoC.SportsScores.Game> _tickerGames = new();
        // Width of one complete pass through _tickerGames; the ticker wraps by this amount for a seamless loop.
        private double _tickerCycleWidth;
        private readonly Dictionary<string, BitmapImage> _decodedBitmapCache = new Dictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);
        private readonly object _decodedBitmapCacheLock = new object();
        private const int MaxDecodedBitmapCacheEntries = 500;

        // Ticker sport filter state
        private bool _showMlbGames = true;
        private bool _showCfbGames = true;
        private bool _showNflGames = true;
        private bool _showCbbGames = true;

        // Suppresses SaveUserPreferences during InitializeComponent and the MainWindow_Loaded restore
        private bool _suppressPreferencesSave = true;

        // Cache fetched games so toggles do not re-fetch data
        private readonly List<WidgetPoC.SportsScores.MlbGame> _mlbGames = new();
        private readonly List<WidgetPoC.SportsScores.CfbGame> _cfbGames = new();
        private readonly List<WidgetPoC.SportsScores.NflGame> _nflGames = new();
        private readonly List<WidgetPoC.SportsScores.CbbGame> _cbbGames = new();

        // Cache favorite team games for static display
        private readonly List<WidgetPoC.SportsScores.Game> _favoriteGames = new();

        //HyperLinks
        public record LinkItem(string Title, string Url);

        public ObservableCollection<LinkItem> Links { get; } = new();

        public MainWindow()
        {
            InitializeComponent();
            this.Loaded += MainWindow_Loaded;
            this.Closing += MainWindow_Closing;

            // Load timer configuration from appsettings.json
            _timerSettings = LoadTimerSettings();
            _isLightMode = _timerSettings.LightMode;
            ApplyTheme();
            SizeChanged += (sender, e) => UpdateLightGradientGeometry(e.NewSize);

            //Refresh content every few minutes to keep the radar, traffic, and RSS feeds up to date.
            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(_timerSettings.ContentRefreshIntervalMinutes) };
            _refreshTimer.Tick += (s, e) => RefreshContent();
            _refreshTimer.Start();

            //Refresh Outlook calendar data independently from external sources.
            _outlookRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(_timerSettings.OutlookRefreshIntervalMinutes) };
            _outlookRefreshTimer.Tick += (s, e) =>
            {
                LogOutlook("Refresh timer tick.");
                RefreshOutlook();
            };
            _outlookRefreshTimer.Start();
            LogOutlook($"Refresh timer started; interval={_outlookRefreshTimer.Interval}; process={Environment.ProcessId}; apartment={Thread.CurrentThread.GetApartmentState()}.");

            //Update the clock every second to keep the time display current.
            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_timerSettings.ClockUpdateIntervalSeconds) };
            _clockTimer.Tick += (s, e) => TextBlockParent.Text = DateTime.Now.ToString("dddd, MMMM dd, yyyy hh:mm:ss tt");
            _clockTimer.Start();

            //Rotation timer for cycling through feed items every 2 minutes (controlled by checkbox).
            _rotationTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(_timerSettings.FeedRotationIntervalMinutes) };
            _rotationTimer.Tick += (s, e) => RotateAllFeeds();
            // Do NOT start the timer here - the checkbox controls when it starts

            //Ticker auto-scroll timer for vertical scrolling effect.
            _tickerScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(_timerSettings.TickerScrollIntervalMilliseconds) };
            _tickerScrollTimer.Tick += TickerScrollTimer_Tick;
            // Do NOT start the timer here - it starts after lstTicker is populated

            var trayMenu = new System.Windows.Forms.ContextMenuStrip();
            trayMenu.Items.Add("Restore", null, (s, e) => RestoreFromTray());
            trayMenu.Items.Add("Exit", null, (s, e) =>
            {
                RestoreFromTray();
                Close();
            });
            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = System.Drawing.SystemIcons.Application,
                Text = "RSS Widget",
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
            StateChanged += MainWindow_StateChanged;
            Closed += MainWindow_Closed;

            // Do not refresh in the constructor. Network work here can block window creation
            // and leave the process running with no visible main window handle.
            // First refresh is scheduled from Loaded after the window is created.
        }

        private TimerSettings LoadTimerSettings()
        {
            TimerSettings settings = new TimerSettings();

            try
            {
                string appSettingsPath = GetAppSettingsPath();
                if (File.Exists(appSettingsPath) == false)
                {
                    return settings;
                }

                string json = File.ReadAllText(appSettingsPath);
                string normalizedJson = NormalizeMalformedNewlineTokens(json);
                if (string.Equals(json, normalizedJson, StringComparison.Ordinal) == false)
                {
                    File.WriteAllText(appSettingsPath, normalizedJson);
                }

                JsonNode? parsed = JsonNode.Parse(normalizedJson, null, new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                });

                if (parsed is JsonObject rootObject)
                {
                    JsonNode? timerSettingsNode = rootObject["TimerSettings"];
                    if (timerSettingsNode != null)
                    {
                        TimerSettings? loadedSettings = timerSettingsNode.Deserialize<TimerSettings>();
                        if (loadedSettings != null)
                        {
                            settings = loadedSettings;
                        }
                        else
                        {
                            // Unable to deserialize TimerSettings. Keep defaults.
                        }
                    }
                    else
                    {
                        // Config section not found, use defaults.
                    }
                }
                else
                {
                    // Invalid JSON root format, use defaults.
                }
            }
            catch (Exception ex)
            {
                // Failed to load configuration, use defaults
                System.Diagnostics.Debug.WriteLine($"Failed to load timer settings: {ex.Message}");
            }

            return settings;
        }

        private UserPreferences LoadUserPreferences()
        {
            try
            {
                if (File.Exists(UserPreferencesFilePath))
                {
                    string json = File.ReadAllText(UserPreferencesFilePath);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        UserPreferences? prefs = System.Text.Json.JsonSerializer.Deserialize<UserPreferences>(json);
                        if (prefs != null)
                        {
                            return prefs;
                        }
                        else
                        {
                            // Deserialization returned null, use defaults
                        }
                    }
                    else
                    {
                        // File is empty, use defaults
                    }
                }
                else
                {
                    // File does not exist yet, use defaults
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load user preferences: {ex.Message}");
            }

            return new UserPreferences();
        }

        private void SaveUserPreferences()
        {
            if (_suppressPreferencesSave)
            {
                return;
            }

            try
            {
                UserPreferences prefs = new UserPreferences
                {
                    ShowMlbGames = _showMlbGames,
                    ShowCfbGames = _showCfbGames,
                    ShowNflGames = _showNflGames,
                    ShowCbbGames = _showCbbGames,
                    LastSavedScratchPadFilePath = _lastSavedScratchPadFilePath
                };

                string json = System.Text.Json.JsonSerializer.Serialize(prefs, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(UserPreferencesFilePath, json);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Unable to save user preferences: {ex.Message}", "Preferences Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void RefreshContent()
        {
            if (System.Threading.Interlocked.CompareExchange(ref _isRefreshContentRunning, 1, 0) != 0)
            {
                Debug.WriteLine("[Perf] RefreshContent skipped because a previous refresh is still running.");
                return;
            }

            Stopwatch refreshStopwatch = Stopwatch.StartNew();
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            using CancellationTokenSource refreshCancellation = new CancellationTokenSource(_refreshNetworkTimeout);
            CancellationToken refreshToken = refreshCancellation.Token;
            try
            {
                // Radar is an HLS video stream loaded once in MainWindow_Loaded; no per-refresh action needed.

                //Set the traffic image; Setting to null forces the image to reload, which is important for a traffic cam that updates every few seconds.
                //Traffic.Source = null;
                //Traffic.Source = CreateDecodedImage("https://public.carsprogram.org/cameras/IN/INDOT_205_gTkZegjt5LFH3-EU.flv.png",decodePixelWidth: 400);

                //Load the RSS feeds
                if (lstNews.Items.Count > 0)
                {
                    lstNews.Items.Clear();
                }
                if (lstSports.Items.Count > 0)
                {
                    lstSports.Items.Clear();
                }
                if (lstBreakingNews.Items.Count > 0)
                {
                    lstBreakingNews.Items.Clear();
                }

                //https://www.wthr.com/rss
                Stopwatch feedLoadStopwatch = Stopwatch.StartNew();
                Task loadNewsTask = LoadFeedAsync("https://www.wthr.com/feeds/syndication/rss/news/local", _allNewsItems, refreshToken);
                Task loadSportsTask = LoadFeedAsync("https://www.wthr.com/feeds/syndication/rss/sports", _allSportsItems, refreshToken);
                Task loadBreakingTask = LoadFeedAsync("https://www.wthr.com/feeds/syndication/rss/news/nation-world", _allBreakingNewsItems, refreshToken);
                await Task.WhenAll(loadNewsTask, loadSportsTask, loadBreakingTask);
                feedLoadStopwatch.Stop();
                Debug.WriteLine($"[Perf] Feed load completed in {feedLoadStopwatch.ElapsedMilliseconds} ms");

                // Reset indices to start from the beginning after refreshing content
                _currentNewsIndex = 0;
                _currentSportsIndex = 0;
                _currentBreakingNewsIndex = 0;

                // Fetch sports scores while cursor is still active — all network I/O completes before cursor is released
                Stopwatch sportsLoadStopwatch = Stopwatch.StartNew();
                await this.GetSportsScores().WaitAsync(refreshToken);
                sportsLoadStopwatch.Stop();
                Debug.WriteLine($"[Perf] Sports score load completed in {sportsLoadStopwatch.ElapsedMilliseconds} ms");
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("[Perf] RefreshContent network-bound work timed out or was canceled.");
                //TextBlockUpdated.Text = "Last Update: Timed out";
                return;
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }

            try
            {
                // Display the first batch of items from each feed — animations run after cursor is cleared
                Stopwatch feedDisplayStopwatch = Stopwatch.StartNew();
                Task newsDisplayTask = DisplayFeedBatch(_allNewsItems, lstNews, _currentNewsIndex);
                Task sportsDisplayTask = DisplayFeedBatch(_allSportsItems, lstSports, _currentSportsIndex);
                Task breakingNewsDisplayTask = DisplayFeedBatch(_allBreakingNewsItems, lstBreakingNews, _currentBreakingNewsIndex);
                await Task.WhenAll(newsDisplayTask, sportsDisplayTask, breakingNewsDisplayTask);
                feedDisplayStopwatch.Stop();
                Debug.WriteLine($"[Perf] Feed display animations completed in {feedDisplayStopwatch.ElapsedMilliseconds} ms");

                //Update the status bar with the last refresh time
                //TextBlockUpdated.Text = "Last Update: " + DateTime.Now.ToString("t");

                await ReloadHtmlContentWebViewAsync();

                Stopwatch weatherStopwatch = Stopwatch.StartNew();
                await UpdateWeatherBackgroundAsync();
                weatherStopwatch.Stop();
                Debug.WriteLine($"[Perf] Weather background update completed in {weatherStopwatch.ElapsedMilliseconds} ms");

                // Use a dedicated timeout token so current conditions are not canceled by the overall refresh budget.
                using CancellationTokenSource currentConditionsCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                Stopwatch currentConditionsStopwatch = Stopwatch.StartNew();
                await UpdateCurrentConditionsAsync(currentConditionsCancellation.Token);
                currentConditionsStopwatch.Stop();
                Debug.WriteLine($"[Perf] Current conditions update completed in {currentConditionsStopwatch.ElapsedMilliseconds} ms");

                using CancellationTokenSource alertsCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                Stopwatch alertsStopwatch = Stopwatch.StartNew();
                await GetAlerts(alertsCancellation.Token);
                alertsStopwatch.Stop();
                Debug.WriteLine($"[Perf] Alerts update completed in {alertsStopwatch.ElapsedMilliseconds} ms");

                RichTextBoxScratchPad.Focus();
            }
            finally
            {
                refreshStopwatch.Stop();
                Debug.WriteLine($"[Perf] RefreshContent total duration {refreshStopwatch.ElapsedMilliseconds} ms");
                System.Threading.Interlocked.Exchange(ref _isRefreshContentRunning, 0);
            }
        }

        private async Task UpdateCurrentConditionsAsync(CancellationToken cancellationToken)
        {
            string currentConditionsUrl;
            if (string.IsNullOrWhiteSpace(_timerSettings.CurrentConditionsXmlUrl))
            {
                currentConditionsUrl = "https://forecast.weather.gov/xml/current_obs/KMQJ.xml";
            }
            else
            {
                currentConditionsUrl = _timerSettings.CurrentConditionsXmlUrl;
            }

            Stopwatch totalStopwatch = Stopwatch.StartNew();
            Debug.WriteLine("[Perf] CurrentConditions start Url=" + currentConditionsUrl + " HttpTimeout=" + _weatherHttpClient.Timeout.TotalSeconds.ToString(CultureInfo.InvariantCulture) + "s TokenCanBeCanceled=" + cancellationToken.CanBeCanceled + " TokenIsCanceled=" + cancellationToken.IsCancellationRequested);

            try
            {
                Stopwatch requestStopwatch = Stopwatch.StartNew();
                using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, currentConditionsUrl);
                request.Headers.TryAddWithoutValidation("User-Agent", "WidgetPoC/1.0 (.NET 10; Windows)");
                request.Headers.TryAddWithoutValidation("Accept", "application/xml, text/xml;q=0.9, */*;q=0.8");

                using HttpResponseMessage response = await _weatherHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                requestStopwatch.Stop();
                Debug.WriteLine("[Perf] CurrentConditions headers received StatusCode=" + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture) + " ElapsedMs=" + requestStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));

                txtCurrentConditions.Text = "🌤";

                if (response.IsSuccessStatusCode == false)
                {
                    totalStopwatch.Stop();
                    Debug.WriteLine("[Perf] CurrentConditions non-success status completed ElapsedMs=" + totalStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
                    txtCurrentConditions.Text += "Current conditions unavailable";
                    return;
                }

                Stopwatch contentReadStopwatch = Stopwatch.StartNew();
                string content = await response.Content.ReadAsStringAsync(cancellationToken);
                contentReadStopwatch.Stop();
                Debug.WriteLine("[Perf] CurrentConditions body read completed Bytes=" + content.Length.ToString(CultureInfo.InvariantCulture) + " ElapsedMs=" + contentReadStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));

                Stopwatch parseStopwatch = Stopwatch.StartNew();
                XDocument xml = XDocument.Parse(content);
                parseStopwatch.Stop();
                Debug.WriteLine("[Perf] CurrentConditions XML parse completed ElapsedMs=" + parseStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));

                XElement? root = xml.Root;
                if (root == null)
                {
                    totalStopwatch.Stop();
                    Debug.WriteLine("[Perf] CurrentConditions XML root missing ElapsedMs=" + totalStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
                    txtCurrentConditions.Text += "Current conditions unavailable";
                    return;
                }

                string temperatureText = BuildTemperatureText(root);
                string windText = BuildWindText(root);
                txtCurrentConditions.Text += "Current Conditions - Temp: " + temperatureText + "   Wind: " + windText;

                totalStopwatch.Stop();
                Debug.WriteLine("[Perf] CurrentConditions completed successfully ElapsedMs=" + totalStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
            }
            catch (OperationCanceledException ex)
            {
                totalStopwatch.Stop();

                string innerTypeName;
                if (ex.InnerException == null)
                {
                    innerTypeName = "none";
                }
                else
                {
                    innerTypeName = ex.InnerException.GetType().FullName ?? "unknown";
                }

                string innerMessage;
                if (ex.InnerException == null)
                {
                    innerMessage = "none";
                }
                else
                {
                    innerMessage = ex.InnerException.Message;
                }

                Debug.WriteLine("[Perf] CurrentConditions canceled ElapsedMs=" + totalStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " TokenIsCanceled=" + cancellationToken.IsCancellationRequested + " HttpTimeoutSeconds=" + _weatherHttpClient.Timeout.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " ExceptionType=" + ex.GetType().FullName + " InnerExceptionType=" + innerTypeName + " InnerExceptionMessage=" + innerMessage);
                txtCurrentConditions.Text = "Current conditions unavailable";
            }
            catch (Exception ex)
            {
                totalStopwatch.Stop();
                Debug.WriteLine($"Current conditions update failed: {ex.Message}");
                Debug.WriteLine("[Perf] CurrentConditions failed ElapsedMs=" + totalStopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ExceptionType=" + ex.GetType().FullName);
                txtCurrentConditions.Text = "Current conditions unavailable";
            }
        }

        private static string BuildTemperatureText(XElement root)
        {
            string? tempF = root.Element("temp_f")?.Value;
            if (string.IsNullOrWhiteSpace(tempF) == false)
            {
                return tempF.Trim() + "°F";
            }

            string? temperatureString = root.Element("temperature_string")?.Value;
            if (string.IsNullOrWhiteSpace(temperatureString) == false)
            {
                return temperatureString.Trim();
            }

            return "N/A";
        }

        private static string BuildWindText(XElement root)
        {
            string? windDirection = root.Element("wind_dir")?.Value;
            string? windMph = root.Element("wind_mph")?.Value;
            if (string.IsNullOrWhiteSpace(windDirection) == false && string.IsNullOrWhiteSpace(windMph) == false)
            {
                return windDirection.Trim() + " " + windMph.Trim() + " mph";
            }

            string? windString = root.Element("wind_string")?.Value;
            if (string.IsNullOrWhiteSpace(windString) == false)
            {
                return windString.Trim();
            }

            return "N/A";
        }

        private void ApplyTheme()
        {
            Uri themeUri;
            if (_timerSettings.LightMode)
            {
                themeUri = new Uri("pack://application:,,,/WidgetPoC;component/Themes/Light.xaml", UriKind.Absolute);
            }
            else
            {
                themeUri = new Uri("pack://application:,,,/WidgetPoC;component/Themes/Dark.xaml", UriKind.Absolute);
            }

            bool wasSuppressingDirtyTracking = _suppressScratchPadDirtyTracking;
            _suppressScratchPadDirtyTracking = true;
            try
            {
                Resources.MergedDictionaries[0] = new ResourceDictionary { Source = themeUri };
                double width = ActualWidth;
                double height = ActualHeight;
                if (width <= 0 || height <= 0)
                {
                    width = Width;
                    height = Height;
                }
                UpdateLightGradientGeometry(new System.Windows.Size(width, height));
                SetResourceReference(BackgroundProperty, "WindowBackgroundBrush");
            }
            finally
            {
                _suppressScratchPadDirtyTracking = wasSuppressingDirtyTracking;
            }
        }

        internal void UpdateLightGradientGeometry(System.Windows.Size size)
        {
            if (!_timerSettings.LightMode)
            {
                return;
            }

            var brush = ((LinearGradientBrush)Resources["WindowBackgroundBrush"]).Clone();
            // Equal absolute axes keep a true 45-degree angle; projection covers the whole window.
            double extent = (size.Width + size.Height) / 2.0;
            brush.EndPoint = new System.Windows.Point(extent, extent);
            Resources.MergedDictionaries[0]["WindowBackgroundBrush"] = brush;
        }

        internal async Task UpdateWeatherBackgroundAsync()
        {
            if (_timerSettings.LightMode || _timerSettings.EnableWeatherBasedBackground == false)
            {
                ApplyDefaultNightGradientBackground();
                return;
            }

            try
            {
                OpenMeteoResponse? weather = await GetCurrentWeatherAsync(_timerSettings.WeatherLatitude, _timerSettings.WeatherLongitude);
                if (_timerSettings.LightMode)
                {
                    SetResourceReference(BackgroundProperty, "WindowBackgroundBrush");
                    return;
                }

                if (weather == null || weather.current == null)
                {
                    ApplyDefaultNightGradientBackground();
                    return;
                }

                if (weather.current.is_day != 1)
                {
                    ApplyDefaultNightGradientBackground();
                    return;
                }

                WeatherBackgroundBucket bucket = ClassifyWeatherBucket(weather.current.weather_code);
                ApplyDaytimeWeatherBackground(bucket);
            }
            catch
            {
                ApplyDefaultNightGradientBackground();
            }
        }

        private static async Task<OpenMeteoResponse?> GetCurrentWeatherAsync(double latitude, double longitude)
        {
            string latText = latitude.ToString(CultureInfo.InvariantCulture);
            string lonText = longitude.ToString(CultureInfo.InvariantCulture);
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + latText + "&longitude=" + lonText + "&current=weather_code,is_day";

            using HttpResponseMessage response = await _weatherHttpClient.GetAsync(url);
            if (response.IsSuccessStatusCode == false)
            {
                return null;
            }

            string content = await response.Content.ReadAsStringAsync();
            OpenMeteoResponse? data = JsonSerializer.Deserialize<OpenMeteoResponse>(content);
            return data;
        }

        private static WeatherBackgroundBucket ClassifyWeatherBucket(int weatherCode)
        {
            if (weatherCode == 0 || weatherCode == 1)
            {
                return WeatherBackgroundBucket.Clear;
            }

            if (weatherCode == 2 || weatherCode == 3 || weatherCode == 45 || weatherCode == 48)
            {
                return WeatherBackgroundBucket.Cloudy;
            }

            return WeatherBackgroundBucket.Precipitation;
        }

        private void ApplyDaytimeWeatherBackground(WeatherBackgroundBucket bucket)
        {
            if (bucket == WeatherBackgroundBucket.Clear)
            {
                this.Background = CreateGradientBrush("#FF0B1624", "#FF14263C", "#FF223A57", "#FF15273B", "#FF0D1A2A");
                //this.Background = CreateGradientBrush("#FF0C1A2B", "#FF1A3552", "#FFD8DDD2", "#FFB8BEAF", "#FF13253A");
            }
            else if (bucket == WeatherBackgroundBucket.Cloudy)
            {
                this.Background = CreateGradientBrush("#FF1A222A", "#FF26313D", "#FF303D4B", "#FF273340", "#FF1D2731");
            }
            else
            {
                this.Background = CreateGradientBrush("#FF121518", "#FF1A1E24", "#FF20252D", "#FF1A2027", "#FF12171D");
            }
        }

        private void ApplyDefaultNightGradientBackground()
        {
            if (_timerSettings.LightMode)
            {
                SetResourceReference(BackgroundProperty, "WindowBackgroundBrush");
            }
            else
            {
                this.Background = CreateGradientBrush("#FF060606", "#FF101010", "#FF1A1A1A", "#FF262626", "#FF020202");
            }
        }

        private static LinearGradientBrush CreateGradientBrush(string c1, string c2, string c3, string c4, string c5)
        {
            LinearGradientBrush brush = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 1)
            };

            brush.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(c1), 0.0));
            brush.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(c2), 0.25));
            brush.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(c3), 0.50));
            brush.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(c4), 0.75));
            brush.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(c5), 1.0));

            return brush;
        }

        private async Task ReloadHtmlContentWebViewAsync(bool forceReload = false)
        {
            if (HtmlContentWebView == null)
            {
                return;
            }
            else
            {
                // HtmlContentWebView exists
            }

            if (HtmlContentWebView.CoreWebView2 == null)
            {
                await HtmlContentWebView.EnsureCoreWebView2Async();
            }
            else
            {
                // CoreWebView2 already initialized
            }

            if (forceReload == false)
            {
                DateTime utcNow = DateTime.UtcNow;
                if (_lastHtmlContentReloadUtc != DateTime.MinValue)
                {
                    TimeSpan elapsedSinceLastReload = utcNow - _lastHtmlContentReloadUtc;
                    if (elapsedSinceLastReload < _htmlContentReloadInterval)
                    {
                        return;
                    }
                }
            }

            HtmlContentWebView.NavigateToString(BuildHtmlContentPanelHtml());
            _lastHtmlContentReloadUtc = DateTime.UtcNow;
        }

        private static void LogOutlook(string message)
        {
            string entry = $"[Outlook] {message}";
            Debug.WriteLine(entry);
            AppLogger.Log(entry);
        }

        private static void LogOutlookFailure(string stage, Exception exception)
        {
            LogOutlook($"Failure at {stage}; type={exception.GetType().FullName}; HRESULT=0x{exception.HResult:X8}; stack={exception.StackTrace}");
        }

        private void RefreshOutlook()
        {
            LogOutlook($"Refresh requested; UI thread={Dispatcher.CheckAccess()}; loaded={IsLoaded}; visible={IsVisible}.");
            try
            {
                if (lstOutlook != null)
                {
                    RefreshOutlookCalendar();
                }
                else
                {
                    LogOutlook("Refresh skipped: lstOutlook is null.");
                }
            }
            catch (Exception ex)
            {
                LogOutlookFailure("RefreshOutlook", ex);

                // Try to display error in ListBox if it exists
                if (lstOutlook != null)
                {
                    try
                    {
                        lstOutlook.Items.Clear();
                        lstOutlook.Items.Add($"Error loading calendar: {ex.Message}");
                    }
                    catch (Exception displayException)
                    {
                        LogOutlookFailure("displaying refresh error", displayException);
                    }
                }
            }
        }

        private async Task LoadFeedAsync(string url, List<FeedItem> storageList, CancellationToken cancellationToken, string? fallbackImageUrl = null)
        {
            storageList.Clear();
            List<FeedItem> items = await GetFeedItemsAsync(url, cancellationToken);

            foreach (FeedItem item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                FeedItem displayItem;
                if (fallbackImageUrl != null && item.ThumbnailUrl == null)
                {
                    displayItem = item with { ThumbnailUrl = fallbackImageUrl };
                }
                else
                {
                    displayItem = item;
                }
                storageList.Add(displayItem);
            }
        }

        private async Task DisplayFeedBatch(List<FeedItem> allItems, System.Windows.Controls.ListBox targetListBox, int startIndex)
        {
            // Fade out animation
            var fadeOut = new DoubleAnimation
            {
                From = 1.0,
                To = 0.0,
                Duration = TimeSpan.FromMilliseconds(_timerSettings.FadeOutDurationMilliseconds)
            };

            var fadeOutComplete = new TaskCompletionSource<bool>();
            fadeOut.Completed += (s, e) => fadeOutComplete.SetResult(true);

            targetListBox.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            await fadeOutComplete.Task;

            // Clear and populate while faded out
            targetListBox.Items.Clear();

            // Check if the list is null or empty
            if (allItems == null || allItems.Count == 0)
            {
                // Fade back in even if empty
                var fadeInEmpty = new DoubleAnimation
                {
                    From = 0.0,
                    To = 1.0,
                    Duration = TimeSpan.FromMilliseconds(_timerSettings.FadeInDurationMilliseconds)
                };
                targetListBox.BeginAnimation(UIElement.OpacityProperty, fadeInEmpty);
                return;
            }
            else
            {
                // List has items, proceed with display
            }

            // Check if startIndex is valid
            if (startIndex < 0 || startIndex >= allItems.Count)
            {
                // Fade back in even if invalid index
                var fadeInInvalid = new DoubleAnimation
                {
                    From = 0.0,
                    To = 1.0,
                    Duration = TimeSpan.FromMilliseconds(_timerSettings.FadeInDurationMilliseconds)
                };
                targetListBox.BeginAnimation(UIElement.OpacityProperty, fadeInInvalid);
                return;
            }
            else
            {
                // Valid start index, proceed
            }

            // Calculate how many items to display (max 5, or less if fewer remain)
            int itemsToDisplay = Math.Min(5, allItems.Count - startIndex);

            // Add items to the ListBox
            for (int i = 0; i < itemsToDisplay; i++)
            {
                targetListBox.Items.Add(allItems[startIndex + i]);
            }

            // Fade in animation
            var fadeIn = new DoubleAnimation
            {
                From = 0.0,
                To = 1.0,
                Duration = TimeSpan.FromMilliseconds(_timerSettings.FadeInDurationMilliseconds)
            };

            var fadeInComplete = new TaskCompletionSource<bool>();
            fadeIn.Completed += (s, e) => fadeInComplete.SetResult(true);

            targetListBox.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            await fadeInComplete.Task;
        }

        private async void RotateAllFeeds()
        {
            // Advance News feed index
            _currentNewsIndex += 5;
            if (_currentNewsIndex >= _allNewsItems.Count)
            {
                _currentNewsIndex = 0;
            }
            else
            {
                // Index is still within bounds
            }

            // Advance Sports feed index
            _currentSportsIndex += 5;
            if (_currentSportsIndex >= _allSportsItems.Count)
            {
                _currentSportsIndex = 0;
            }
            else
            {
                // Index is still within bounds
            }

            // Advance Breaking News feed index
            _currentBreakingNewsIndex += 5;
            if (_currentBreakingNewsIndex >= _allBreakingNewsItems.Count)
            {
                _currentBreakingNewsIndex = 0;
            }
            else
            {
                // Index is still within bounds
            }

            // Display the updated batches
            await DisplayFeedBatch(_allNewsItems, lstNews, _currentNewsIndex);
            await DisplayFeedBatch(_allSportsItems, lstSports, _currentSportsIndex);
            await DisplayFeedBatch(_allBreakingNewsItems, lstBreakingNews, _currentBreakingNewsIndex);

            // Refresh Outlook to update highlight status based on current time
            RefreshOutlook();
        }

        private static string FormatGameDate(DateTime gameDate)
        {
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);
            string time = gameDate.ToString("h:mm tt");

            if (gameDate.Date == today)
            {
                return "Today " + time;
            }
            else if (gameDate.Date == tomorrow)
            {
                return "Tom. " + time;
            }
            else
            {
                return gameDate.ToString("M/d") + " " + time;
            }
        }

        // Decodes a remote image at its on-screen size instead of the full source resolution, which is
        // the real memory win here (a large source is never fully realized in memory). The image loads
        // asynchronously (WPF default) so a slow or unreachable URL never blocks or crashes startup.
        // It is intentionally NOT frozen: a BitmapImage with a remote UriSource is still downloading when
        // EndInit returns, so calling Freeze() would throw "This Freezable cannot be frozen".
        private static BitmapImage CreateDecodedImage(string url, int decodePixelWidth)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.DecodePixelWidth = decodePixelWidth;
            bmp.UriSource = new Uri(url, UriKind.Absolute);
            bmp.EndInit();
            return bmp;
        }

        private void lstNews_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstNews.SelectedItem is FeedItem item && !string.IsNullOrEmpty(item.Url))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Url) { UseShellExecute = true });

            lstNews.SelectedItem = null;
        }

        private void lstSports_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstSports.SelectedItem is FeedItem item && !string.IsNullOrEmpty(item.Url))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Url) { UseShellExecute = true });

            lstSports.SelectedItem = null;
        }
        
        private void lstBreakingNews_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstBreakingNews.SelectedItem is FeedItem item && !string.IsNullOrEmpty(item.Url))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Url) { UseShellExecute = true });

            lstBreakingNews.SelectedItem = null;
        }

        private static string BuildRadarHtml()
        {
            return """
                <!DOCTYPE html>
                <html>
                <body style="margin:0;background:#000;overflow:hidden;">
                  <video autoplay muted playsinline loop
                         style="width:100%;height:100%;display:block;"
                         src="https://wx.tegnaone.com/wthr/v1/index.m3u8">
                  </video>
                </body>
                </html>
                """;
        }

        private async Task LoadPurdueScheduleDetailsAsync()
        {
            try
            {
                //CSV Implementation
                /*
                string schedulePath = System.IO.Path.Combine(AppContext.BaseDirectory, "Resources", "PurdueHoops2026.csv");
                int gameCount = 2;
                if (File.Exists(schedulePath) == false)
                {
                    txtPurdueScheduleDetails.Text = "Schedule file not found.";
                    return;
                }

                List<PurdueScheduleGame> games = ParsePurdueSchedule(schedulePath);
                DateTime now = DateTime.Now;
                List<PurdueScheduleGame> nextGames = games
                    .Where(g => g.StartDateTime >= now)
                    .OrderBy(g => g.StartDateTime)
                    .Take(2)
                    .ToList();

                if (nextGames.Count == 0)
                {
                    txtPurdueScheduleDetails.Text = "No upcoming games.";
                    return;
                }

                StringBuilder details = new StringBuilder();
                foreach (PurdueScheduleGame game in nextGames)
                {
                    //details.AppendLine(FormatPurdueScheduleLine(game));
                    gameCount--;
                    details.Append(FormatPurdueScheduleLine(game));
                    if(gameCount>0)
                    {
                        details.Append(", ");
                    }
                }

                txtPurdueScheduleDetails.Text = details.ToString().TrimEnd();
                */

                //API Implementation
                /*
                 * public static class PurdueSchedules
                    {
                        public const int Football = 801;
                        public const int MensBasketball = 840;
                        public const int WomensBasketball = 841;
                        public const int WomensVolleyball = 805;
                    }
                 */
                if (!PurdueSchedules.Options.Any(option => option.Id == _timerSettings.PurdueScheduleId))
                {
                    throw new InvalidOperationException($"Unsupported Purdue schedule ID: {_timerSettings.PurdueScheduleId}. Select a schedule in settings.");
                }
                using var httpClient = new HttpClient();
                var upcomingGames = await GetPurdueScheduleGamesAsync(httpClient, _timerSettings.PurdueGameCount, _timerSettings.PurdueScheduleId);

                lstPurdueSchedule.Items.Clear();
                
                foreach (var purdueGame in upcomingGames)
                {
                    lstPurdueSchedule.Items.Add(purdueGame);
                }

                /*txtPurdueScheduleDetails.Text = string.Empty;
                if (_timerSettings.PurdueGameCount == 0)
                {
                    txtPurdueScheduleDetails.Text = "Purdue schedule disabled in settings.";
                }
                else if (lstPurdueSchedule.Items.Count == 0)
                {
                    txtPurdueScheduleDetails.Text = "No upcoming games.";
                }*/
            }
            catch (Exception ex)
            {
                //txtPurdueScheduleDetails.Text = "Unable to load schedule.";
                Debug.WriteLine($"Failed to load Purdue schedule: {ex.Message}");
            }
        }

        internal static async Task<List<PurdueGame>> GetPurdueScheduleGamesAsync(HttpClient httpClient, int gameCount, int scheduleId = PurdueSchedules.MensBasketball)
        {
            if (gameCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(gameCount), "Purdue game count must be non-negative.");
            }
            if (gameCount == 0)
            {
                return new List<PurdueGame>();
            }

            var service = new PurdueGameService(httpClient);
            var games = await service.GetGamesAsync(scheduleId, PurdueGameFilter.Upcoming);
            var upcomingGames = games.Take(gameCount).ToList();
            if (upcomingGames.Count > 0)
            {
                await PurdueLogoLoader.LoadAsync(httpClient, upcomingGames);
            }
            return upcomingGames;
        }

        private static List<PurdueScheduleGame> ParsePurdueSchedule(string schedulePath)
        {
            List<PurdueScheduleGame> games = new List<PurdueScheduleGame>();
            using TextFieldParser parser = new TextFieldParser(schedulePath);
            parser.TextFieldType = FieldType.Delimited;
            parser.SetDelimiters(",");
            parser.HasFieldsEnclosedInQuotes = true;

            if (parser.EndOfData == false)
            {
                parser.ReadLine();
            }

            while (parser.EndOfData == false)
            {
                string[]? fields = parser.ReadFields();
                if (fields == null)
                {
                    continue;
                }

                if (fields.Length < 4)
                {
                    continue;
                }

                string startDateText = fields[0].Trim();
                string startTimeText = fields[1].Trim();
                string subject = fields[2].Trim();
                string location = fields[3].Trim();

                if (DateTime.TryParseExact(startDateText, "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime startDate) == false)
                {
                    continue;
                }

                DateTime startDateTime;
                string displayTime;
                if (string.Equals(startTimeText, "TBD", StringComparison.OrdinalIgnoreCase))
                {
                    startDateTime = startDate.Date.AddHours(23).AddMinutes(59);
                    displayTime = "TBD";
                }
                else if (DateTime.TryParse(startTimeText, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedTime))
                {
                    startDateTime = startDate.Date.Add(parsedTime.TimeOfDay);
                    displayTime = parsedTime.ToString("h:mm tt", CultureInfo.InvariantCulture);
                }
                else
                {
                    startDateTime = startDate.Date.AddHours(23).AddMinutes(59);
                    displayTime = "TBD";
                }

                PurdueScheduleGame game = new PurdueScheduleGame
                {
                    StartDateTime = startDateTime,
                    DisplayTime = displayTime,
                    Subject = subject,
                    Location = location
                };

                games.Add(game);
            }

            return games;
        }

        private static string FormatPurdueScheduleLine(PurdueScheduleGame game)
        {
            //return game.StartDateTime.ToString("ddd M/d", CultureInfo.InvariantCulture) + " " + game.DisplayTime + " - " + game.Subject;
            return game.StartDateTime.ToString("ddd M/d", CultureInfo.InvariantCulture) + " " + game.DisplayTime + " " + game.Subject.Replace("Purdue ", "");
        }

        private string BuildHtmlContentPanelHtml()
        {
            string darkFilter = string.Empty;
            if(!_isLightMode)
            {
                darkFilter = "filter: invert(90%) hue-rotate(110deg); brightness(80%); contrast(15%); saturate(150%);";
            }

            string _result = $$"""
                <!doctype html>
                <html lang="en">
                <head>
                  <meta charset="utf-8">
                  <meta name="viewport" content="width=device-width, initial-scale=1">
                  <title>Office to Home Traffic Route</title>
                  <style>
                    html, body { width: 50%; height: 50%; margin: 0; overflow: hidden; background: #eef2f5;}
                    iframe { position: fixed; inset: 0; width: 100%; height: 100%; border: 0; {{darkFilter}}}
                  </style>
                </head>
                <body>
                  <iframe
                    title="Traffic-aware route from office to home"
                    src="https://maps.google.com/maps?saddr=11100%20USA%20Pkwy%2C%20Fishers%2C%20IN%2046037&daddr=15924%20Chapel%20Park%20Dr%20E%2C%20Noblesville%2C%20IN%2046060&dirflg=d&layer=traffic&output=embed"
                    allowfullscreen
                    loading="eager"
                    referrerpolicy="no-referrer-when-downgrade">
                  </iframe>
                </body>
                </html>
                """;

            return _result;
        }

        private void lstOutlook_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstOutlook.SelectedItem is CalendarItem calItem && !string.IsNullOrEmpty(calItem.EntryID))
            {
                OpenOutlookAppointment(calItem.EntryID);
            }

            lstOutlook.SelectedItem = null;
        }

        internal static string? FindTeamsJoinUrl(string? body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(
                body, @"https?://[^\s<>""']+", System.Text.RegularExpressions.RegexOptions.IgnoreCase,
                TimeSpan.FromSeconds(1)))
            {
                string candidate = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '}');
                if (IsTeamsJoinUrl(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        internal static bool IsTeamsJoinUrl(string? value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
                uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.Equals(uri.Host, "teams.microsoft.com", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string path = uri.AbsolutePath;
            foreach (string prefix in new[] { "/l/meetup-join/", "/meet/" })
            {
                if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && path.Length > prefix.Length)
                {
                    return true;
                }
            }

            return false;
        }

        private void JoinTeams_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (sender is not Hyperlink link || link.DataContext is not CalendarItem item || !IsTeamsJoinUrl(item.TeamsJoinUrl))
            {
                System.Windows.MessageBox.Show("This appointment does not have a valid Teams meeting link.", "Join Teams", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(item.TeamsJoinUrl!) { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                System.Windows.MessageBox.Show($"Unable to open the Teams meeting: {ex.Message}", "Join Teams Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenOutlookAppointment(string entryID)
        {
            object? comObj = null;
            dynamic? outlook = null;
            dynamic? session = null;
            dynamic? appointment = null;

            try
            {
                var clsid = OutlookAppClsid;
                int hr = GetActiveObject(ref clsid, IntPtr.Zero, out comObj);
                if (hr != 0 || comObj == null)
                {
                    return;
                }

                outlook = comObj;
                session = outlook.Session;
                if (session == null)
                {
                    return;
                }

                appointment = session.GetItemFromID(entryID);
                if (appointment != null)
                {
                    appointment.Display();
                }
            }
            catch (Exception)
            {
                // Silently handle errors when opening appointments
            }
            finally
            {
                ReleaseComObject(appointment);
                ReleaseComObject(session);
                ReleaseComObject(outlook);
            }

            static void ReleaseComObject(object? o)
            {
                if (o != null && Marshal.IsComObject(o))
                {
                    Marshal.FinalReleaseComObject(o);
                }
            }
        }

        private void chkEnableRotation_Checked(object sender, RoutedEventArgs e)
        {
            if (_rotationTimer != null)
            {
                _rotationTimer.Start();
            }
            else
            {
                // Timer not initialized yet
            }
        }

        private void chkEnableRotation_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_rotationTimer != null)
            {
                _rotationTimer.Stop();
            }
            else
            {
                // Timer not initialized yet
            }
        }

        private void chkShowMlb_Checked(object sender, RoutedEventArgs e)
        {
            _showMlbGames = true;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private void chkShowMlb_Unchecked(object sender, RoutedEventArgs e)
        {
            _showMlbGames = false;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private void chkShowCfb_Checked(object sender, RoutedEventArgs e)
        {
            _showCfbGames = true;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private void chkShowCfb_Unchecked(object sender, RoutedEventArgs e)
        {
            _showCfbGames = false;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private void chkShowNfl_Checked(object sender, RoutedEventArgs e)
        {
            _showNflGames = true;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private void chkShowNfl_Unchecked(object sender, RoutedEventArgs e)
        {
            _showNflGames = false;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private void chkShowCbb_Checked(object sender, RoutedEventArgs e)
        {
            _showCbbGames = true;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private void chkShowCbb_Unchecked(object sender, RoutedEventArgs e)
        {
            _showCbbGames = false;
            RefreshTickerDisplay();
            SaveUserPreferences();
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LogOutlook($"MainWindow Loaded; startup already entered={_hasLoaded}.");
            if (_hasLoaded)
            {
                LogOutlook("Skipping repeated startup initialization.");
                return;
            }

            _hasLoaded = true;
            Stopwatch startupStopwatch = Stopwatch.StartNew();
            var screens = System.Windows.Forms.Screen.AllScreens;
            System.Windows.Forms.Screen target;
            if (screens.Length > _timerSettings.TargetScreenIndex)
            {
                target = screens[_timerSettings.TargetScreenIndex];
            }
            else
            {
                target = screens[0];
            }
            var workArea = target.WorkingArea;

            // Screen.WorkingArea is in physical pixels; WPF uses device-independent units.
            var source = PresentationSource.FromVisual(this);
            double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

            double areaLeft   = workArea.Left   / dpiX;
            double areaTop    = workArea.Top    / dpiY;
            double areaWidth  = workArea.Width  / dpiX;
            double areaHeight = workArea.Height / dpiY;

            //Pinned to the right with a 20px margin
            //this.Left = areaLeft + areaWidth - this.ActualWidth - 20;
            //this.Top  = areaTop + 20;

            //Pinned to the left with no margin
            this.Left = areaLeft;
            this.Top  = areaTop;

            //Full screen on the target monitor
            this.Width = areaWidth;
            this.Height = areaHeight;

            // Position this window at the back of the Z-order so it stays visible but behind all other windows.
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, 0x0001 | 0x0002); // SWP_NOSIZE | SWP_NOMOVE

            //Section Headers
            txtCriticalAlerts.Text = "\u26A0 Critical Alerts";
            txtNews.Text = "\uD83D\uDCC4 Local News";
            txtSports.Text = "\uD83C\uDFC0 Sports Headlines";
            txtBreakingNews.Text = "\uD83D\uDEA8 Breaking News";
            //txtCurrentRadar.Text = "\uD83C\uDF24 Current Conditions";
            TextBlockOutlookHeader.Text = "\uD83D\uDCC5 Today's Calendar (" + DateTime.Today.ToString("ddd M/dd")  + ")";
            TextBlockSportsTickerHeader.Text = "\uD83C\uDFC8 Sports Schedule";
            TextBlockFavLinksHeader.Text = "\U0001F517 Favorite Links";
            TextBlockScratchPadHeader.Text = "\uD83D\uDCDD Scratch Pad";

            btnRefresh.Content = "\u267B";
            MarkScratchPadClean();

            UserPreferences userPrefs = LoadUserPreferences();
            _showMlbGames = userPrefs.ShowMlbGames;
            _showCfbGames = userPrefs.ShowCfbGames;
            _showNflGames = userPrefs.ShowNflGames;
            _showCbbGames = userPrefs.ShowCbbGames;
            chkShowMlb.IsChecked = _showMlbGames;
            chkShowCfb.IsChecked = _showCfbGames;
            chkShowNfl.IsChecked = _showNflGames;
            chkShowCbb.IsChecked = _showCbbGames;
            _suppressPreferencesSave = false;

            RestoreScratchPad(userPrefs);

            await LoadPurdueScheduleDetailsAsync();


            //Hyperlinks for favorite links
            Links.Add(new LinkItem("\u25CF Infinite Home (Incognito)", "action://open-infinite-home"));
            Links.Add(new LinkItem("⸻⸻⸻⸻⸻", ""));
            Links.Add(new LinkItem("\u25CF Clarity", "https://clarityppm.1dc.com/niku/nu"));
            Links.Add(new LinkItem("\u25CF FUEL", "https://fiservcorp.sharepoint.com/sites/fuel-home"));
            Links.Add(new LinkItem("⸻⸻⸻⸻⸻", ""));
            Links.Add(new LinkItem("\u25CF CNN", "https://cnn.com"));
            Links.Add(new LinkItem("\u25CF ESPN", "https://espn.com"));
            Links.Add(new LinkItem("\u25CF Indystar", "https://indystar.com"));
            Links.Add(new LinkItem("\u25CF WTHR", "https://wthr.com"));
            Links.Add(new LinkItem("\u25CF USA Today", "https://usatoday.com"));

            DataContext = this;
            LogOutlook("Starting initial calendar refresh before weather/WebView initialization.");
            RefreshOutlook();
            LogOutlook("Initial calendar refresh returned; continuing weather/WebView initialization.");
            await LoadWeatherWidgetAsync();
            await UpdateCurrentConditionsAsync(CancellationToken.None);

           //Traffic map
            await ReloadHtmlContentWebViewAsync(forceReload: true);

            // Initialize the radar WebView2 and load the HLS video stream
            await RadarWebView.EnsureCoreWebView2Async();
            RadarWebView.CoreWebView2.IsMuted = true;
            RadarWebView.CoreWebView2.NavigationCompleted += async (s, e) =>
            {
                if (e.IsSuccess)
                {
                    await RadarWebView.CoreWebView2.ExecuteScriptAsync("""
                        (function () {
                            const video = document.querySelector("video");
                            if (video) {
                                video.requestFullscreen();
                            } else {
                                // No video element found.
                            }
                        })();
                    """);
                }
                else
                {
                    // Navigation failed.
                }
            };
            RadarWebView.Source = new Uri("https://wx.tegnaone.com/wthr/v1/index.m3u8");
            //RadarWebView.NavigateToString(BuildRadarHtml());

            // Schedule first refresh only after the window has been created and shown.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RefreshContent));
            LogOutlook("Queueing post-WebView calendar refresh.");
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RefreshOutlook));

            // Start rotation timer if checkbox is checked by default
            //if (chkEnableRotation.IsChecked == true)
            //{
                _rotationTimer.Start();
            //}
            //else
            //{
                // Checkbox is not checked, timer remains stopped
            //}

            // Wire up ticker hover events to pause/resume scrolling
            lstTicker.MouseEnter += (s, e) => _tickerScrollTimer.Stop();
            lstTicker.MouseLeave += (s, e) => _tickerScrollTimer.Start();

            // A wider viewport may require more repeated copies to keep the loop seamless.
            lstTicker.SizeChanged += (s, e) => _tickerCycleWidth = 0;

            startupStopwatch.Stop();
            Debug.WriteLine($"[Perf] MainWindow_Loaded completed in {startupStopwatch.ElapsedMilliseconds} ms");
        }

        private async Task LoadWeatherWidgetAsync()
        {
            /*const string weatherHtml = """
                <!DOCTYPE html>
                <html>
                <head>
                    <meta charset="utf-8" />
                    <style>
                        html, body {
                            margin: 0;
                            padding: 0;
                            background: transparent;
                            overflow: hidden;
                        }
                    </style>
                </head>
                <body>
                    <div id="ww_5e9cfa3584e9d" v='1.3' loc='id' a='{"t":"horizontal","lang":"en","sl_lpl":1,"ids":["wl3959"],"font":"Arial","sl_ics":"one_a","sl_sot":"fahrenheit","cl_bkg":"image","cl_font":"#FFFFFF","cl_cloud":"#FFFFFF","cl_persp":"#81D4FA","cl_sun":"#FFC107","cl_moon":"#FFC107","cl_thund":"#FF5722"}'>More forecasts: <a href="https://oneweather.org/new_york_city/30_days/" id="ww_5e9cfa3584e9d_u" target="_blank">Weather New York 30 days</a></div>
                    <script async src="https://app3.weatherwidget.org/js/?id=ww_5e9cfa3584e9d"></script>
                </body>
                </html>
                """;*/

            const string weatherHtml = """
                <!DOCTYPE html>
                               <html>
                               <head>
                                   <meta charset="utf-8" />
                                   <style>
                                       html, body {
                                           margin: 0;
                                           padding-top: 10px;
                                           background: black;
                                           overflow: hidden;
                                       }
                                   </style>
                               </head>
                               <body>
                                    <div
                                      data-meteomatics-weather-widget="horizontal"
                                      data-meteomatics-weather-widget-color="primary"
                                      data-meteomatics-weather-widget-title="Fishers"
                                      data-meteomatics-weather-widget-latitude="39.9559"
                                      data-meteomatics-weather-widget-longitude="-85.9601"
                                      data-meteomatics-weather-widget-measurement-unit-temperature="fahrenheit">
                                    </div>
                                    <link rel="stylesheet" href="https://widget.meteomatics.com/v2/meteomatics-weather-widget.css" />
                                    <script async src="https://widget.meteomatics.com/v2/meteomatics-weather-widget.js"></script>
                                </body>
                                </html>
                """;

            //await WeatherWidgetView.EnsureCoreWebView2Async();
            //WeatherWidgetView.NavigateToString(weatherHtml);
        }

        private async Task<List<FeedItem>> GetFeedItemsAsync(string url, CancellationToken cancellationToken)
        {
            using HttpResponseMessage response = await _feedHttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            string xmlContent = await response.Content.ReadAsStringAsync(cancellationToken);

            return await Task.Run(() => ParseFeedItemsFromXml(xmlContent, cancellationToken), cancellationToken);
        }

        private static List<FeedItem> ParseFeedItemsFromXml(string xmlContent, CancellationToken cancellationToken)
        {
            List<FeedItem> items = new List<FeedItem>();
            string title = string.Empty;

            using StringReader stringReader = new StringReader(xmlContent);
            using XmlReader reader = XmlReader.Create(stringReader);

            SyndicationFeed? feed = SyndicationFeed.Load(reader);
            if (feed == null)
            {
                return items;
            }

            foreach (SyndicationItem item in feed.Items.OrderByDescending(i => i.PublishDate))
            {
                cancellationToken.ThrowIfCancellationRequested();

                string? thumbnailUrl = null;
                if(item.PublishDate <= DateTime.Now.AddHours(-24))
                {
                    break; // Skip items older than 24 hours
                }

                // Prefer media:thumbnail
                SyndicationElementExtension? thumbExt = item.ElementExtensions.FirstOrDefault(e => e.OuterName == "thumbnail");
                if (thumbExt != null)
                {
                    thumbnailUrl = ((XElement)XNode.ReadFrom(thumbExt.GetReader())).Attribute("url")?.Value;
                }

                // Fall back to media:content
                if (thumbnailUrl == null)
                {
                    SyndicationElementExtension? contentExt = item.ElementExtensions.FirstOrDefault(e => e.OuterName == "content");
                    if (contentExt != null)
                    {
                        thumbnailUrl = ((XElement)XNode.ReadFrom(contentExt.GetReader())).Attribute("url")?.Value;
                    }
                }

                // Fall back to <image> child element (e.g., CBS feeds)
                if (thumbnailUrl == null)
                {
                    SyndicationElementExtension? imageExt = item.ElementExtensions.FirstOrDefault(e => e.OuterName == "image");
                    if (imageExt != null)
                    {
                        XElement imageElement = (XElement)XNode.ReadFrom(imageExt.GetReader());
                        thumbnailUrl = imageElement.Attribute("url")?.Value
                            ?? imageElement.Elements().FirstOrDefault(e => e.Name.LocalName == "url")?.Value
                            ?? imageElement.Value;

                        if (string.IsNullOrWhiteSpace(thumbnailUrl))
                        {
                            thumbnailUrl = null;
                        }
                    }
                }

                // Fall back to enclosure link
                if (thumbnailUrl == null)
                {
                    thumbnailUrl = item.Links
                        .FirstOrDefault(l => l.RelationshipType == "enclosure" &&
                                             l.MediaType?.StartsWith("image/") == true)
                        ?.Uri?.ToString();
                }

                string? itemUrl = item.Links
                    .FirstOrDefault(l => l.RelationshipType == "alternate")
                    ?.Uri?.ToString()
                    ?? item.Links.FirstOrDefault()?.Uri?.ToString();

                if(item.Title.Text.Length>=70)
                {
                    title = item.Title.Text.Substring(0, 69) + "...";
                }
                else
                {
                    title = item.Title.Text;
                }
                title += " (" + item.PublishDate.ToString("MM/dd") + ")";
                items.Add(new FeedItem(title.Trim(), thumbnailUrl, itemUrl));
            }

            return items;
        }

        private void ScratchNew_Click(object sender, RoutedEventArgs e)
        {
            _suppressScratchPadDirtyTracking = true;
            try
            {
                RichTextBoxScratchPad.Document = new FlowDocument(new Paragraph(new Run(string.Empty)));
            }
            finally
            {
                _suppressScratchPadDirtyTracking = false;
            }

            _scratchPadSavedFilePath = null;
            MarkScratchPadClean();
        }

        private void ScratchSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_scratchPadSavedFilePath))
            {
                PromptAndSaveScratchPad();
            }
            else
            {
                SaveScratchPadToFile(_scratchPadSavedFilePath);
            }
        }

        private void RichTextBoxScratchPad_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressScratchPadDirtyTracking)
            {
                return;
            }

            _isScratchPadDirty = true;
            UpdateScratchPadHeader();
        }

        internal bool SaveScratchPadToFile(string filePath)
        {
            // Keep the theme resource expression while exporting readable text for other editors.
            var originalForeground = RichTextBoxScratchPad.Foreground;
            RichTextBoxScratchPad.SetCurrentValue(Control.ForegroundProperty, Brushes.Black);

            try
            {
                using (var fs = new System.IO.FileStream(filePath, System.IO.FileMode.Create, System.IO.FileAccess.Write))
                {
                    var range = new TextRange(RichTextBoxScratchPad.Document.ContentStart, RichTextBoxScratchPad.Document.ContentEnd);
                    var ext = System.IO.Path.GetExtension(filePath);
                    if (string.Equals(ext, ".rtf", StringComparison.OrdinalIgnoreCase))
                    {
                        range.Save(fs, System.Windows.DataFormats.Rtf);
                    }
                    else
                    {
                        range.Save(fs, System.Windows.DataFormats.Text);
                    }
                }

                _scratchPadSavedFilePath = filePath;
                _lastSavedScratchPadFilePath = System.IO.Path.GetFullPath(filePath);
                MarkScratchPadClean();
                SaveUserPreferences();

                return true;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Unable to save Scratch Pad: {ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            finally
            {
                RichTextBoxScratchPad.SetCurrentValue(Control.ForegroundProperty, originalForeground);
            }
        }

        internal void RestoreScratchPad(UserPreferences preferences)
        {
            _lastSavedScratchPadFilePath = preferences.LastSavedScratchPadFilePath;
            if (_timerSettings.ReopenLastScratchPad && !string.IsNullOrWhiteSpace(_lastSavedScratchPadFilePath))
            {
                LoadScratchPadFromFile(_lastSavedScratchPadFilePath);
            }
        }

        private void LoadScratchPadFromFile(string filePath)
        {
            try
            {
                FlowDocument document;
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    document = ReadScratchPadDocument(stream, filePath);
                }

                _suppressScratchPadDirtyTracking = true;
                try
                {
                    RichTextBoxScratchPad.Document = document;
                }
                finally
                {
                    _suppressScratchPadDirtyTracking = false;
                }

                _scratchPadSavedFilePath = filePath;
                MarkScratchPadClean();
                TextBlockScratchPadHeader.Text = TextBlockScratchPadHeader.Text + " (" + System.IO.Path.GetFileName(filePath) + ")";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is System.Security.SecurityException)
            {
                System.Windows.MessageBox.Show($"Unable to reopen Scratch Pad '{filePath}': {ex.Message}", "Scratch Pad Load Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        internal static FlowDocument ReadScratchPadDocument(Stream stream, string filePath)
        {
            var document = new FlowDocument();
            var range = new TextRange(document.ContentStart, document.ContentEnd);
            if (string.Equals(System.IO.Path.GetExtension(filePath), ".rtf", StringComparison.OrdinalIgnoreCase))
            {
                range.Load(stream, System.Windows.DataFormats.Rtf);
                ClearBlackScratchPadForeground(document);
            }
            else
            {
                range.Load(stream, System.Windows.DataFormats.Text);
            }

            return document;
        }

        private static void ClearBlackScratchPadForeground(DependencyObject element)
        {
            if (element.ReadLocalValue(TextElement.ForegroundProperty) is SolidColorBrush brush && brush.Color == Colors.Black)
            {
                element.ClearValue(TextElement.ForegroundProperty);
            }

            foreach (object child in LogicalTreeHelper.GetChildren(element))
            {
                if (child is DependencyObject childElement)
                {
                    ClearBlackScratchPadForeground(childElement);
                }
            }
        }

        private bool PromptAndSaveScratchPad()
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Rich Text (*.rtf)|*.rtf|Text (*.txt)|*.txt"
            };

            if (dlg.ShowDialog() == true)
            {
                return SaveScratchPadToFile(dlg.FileName);
            }

            return false;
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            e.Cancel = !ConfirmScratchPadClose();
        }

        private bool ConfirmScratchPadClose()
        {
            if (_isScratchPadDirty == false)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(_scratchPadSavedFilePath) == false)
            {
                return SaveScratchPadToFile(_scratchPadSavedFilePath);
            }

            var result = System.Windows.MessageBox.Show(
                "Save changes to Scratch Pad before closing?",
                "Unsaved Scratch Pad",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                return PromptAndSaveScratchPad();
            }
            else if (result == MessageBoxResult.No)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        private void MarkScratchPadClean()
        {
            _isScratchPadDirty = false;
            UpdateScratchPadHeader();
        }

        private void UpdateScratchPadHeader()
        {
            if (_isScratchPadDirty)
            {
                //TextBlockScratchPadHeader.Text = "\uD83D\uDCDD Scratch Pad";
                if (!TextBlockScratchPadHeader.Text.EndsWith("*)"))
                {
                    TextBlockScratchPadHeader.Text = TextBlockScratchPadHeader.Text.Replace(")", "*)");
                }
                
            }
            else
            {
                //TextBlockScratchPadHeader.Text = "\uD83D\uDCDD Scratch Pad";
                TextBlockScratchPadHeader.Text=TextBlockScratchPadHeader.Text.Replace("*)", ")");
            }
        }

        private void ScratchBold_Click(object sender, RoutedEventArgs e)
        {
            EditingCommands.ToggleBold.Execute(null, RichTextBoxScratchPad);
        }

        private void ScratchItalic_Click(object sender, RoutedEventArgs e)
        {
            EditingCommands.ToggleItalic.Execute(null, RichTextBoxScratchPad);
        }

        private void ScratchUnderline_Click(object sender, RoutedEventArgs e)
        {
            EditingCommands.ToggleUnderline.Execute(null, RichTextBoxScratchPad);
        }

        private void ScratchBullets_Click(object sender, RoutedEventArgs e)
        {
            EditingCommands.ToggleBullets.Execute(null, RichTextBoxScratchPad);
        }

        private void btnRefresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshContent();
        }

        private void btnSettings_Click(object sender, RoutedEventArgs e)
        {
            TimerSettings editableSettings = CloneTimerSettings(_timerSettings);
            AppSettingsDialog dialog = new AppSettingsDialog(editableSettings)
            {
                Owner = this
            };

            bool? result = dialog.ShowDialog();
            if (result == true)
            {
                if (dialog.UpdatedSettings != null)
                {
                    ApplyTimerSettings(dialog.UpdatedSettings);
                    bool saved = SaveTimerSettingsToAppSettings(dialog.UpdatedSettings);
                    if (saved)
                    {
                        System.Windows.MessageBox.Show("Settings saved. The app will now restart.", "Settings", MessageBoxButton.OK, MessageBoxImage.Information);
                        RestartApplication();
                    }
                    else
                    {
                        // Save failed and error message has already been shown.
                    }
                }
                else
                {
                    // Dialog closed with true but no settings were returned.
                }
            }
            else
            {
                // User canceled or closed the dialog.
            }
        }

        private void btnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized)
            {
                Hide();
            }
        }

        private void RestoreFromTray()
        {
            if (!IsVisible)
            {
                Show();
            }

            WindowState = WindowState.Normal;
            Activate();
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            _refreshTimer.Stop();
            _outlookRefreshTimer.Stop();
            _clockTimer.Stop();
            _rotationTimer.Stop();
            _tickerScrollTimer.Stop();
            _trayIcon.Visible = false;
            _trayIcon.ContextMenuStrip?.Dispose();
            _trayIcon.Dispose();
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        internal static TimerSettings CloneTimerSettings(TimerSettings source)
        {
            return new TimerSettings
            {
                ContentRefreshIntervalMinutes = source.ContentRefreshIntervalMinutes,
                OutlookRefreshIntervalMinutes = source.OutlookRefreshIntervalMinutes,
                OutlookItemHighlightToleranceMinutes = source.OutlookItemHighlightToleranceMinutes,
                ClockUpdateIntervalSeconds = source.ClockUpdateIntervalSeconds,
                FeedRotationIntervalMinutes = source.FeedRotationIntervalMinutes,
                FadeOutDurationMilliseconds = source.FadeOutDurationMilliseconds,
                FadeInDurationMilliseconds = source.FadeInDurationMilliseconds,
                TargetScreenIndex = source.TargetScreenIndex,
                PurdueGameCount = source.PurdueGameCount,
                PurdueScheduleId = source.PurdueScheduleId,
                TickerScrollIntervalMilliseconds = source.TickerScrollIntervalMilliseconds,
                TickerScrollPixelsPerTick = source.TickerScrollPixelsPerTick,
                FavoriteMlbTeams = new List<string>(source.FavoriteMlbTeams),
                FavoriteCfbTeams = new List<string>(source.FavoriteCfbTeams),
                FavoriteNflTeams = new List<string>(source.FavoriteNflTeams),
                FavoriteCbbTeams = new List<string>(source.FavoriteCbbTeams),
                LightMode = source.LightMode,
                EnableWeatherBasedBackground = source.EnableWeatherBasedBackground,
                WeatherLatitude = source.WeatherLatitude,
                WeatherLongitude = source.WeatherLongitude,
                CurrentConditionsXmlUrl = source.CurrentConditionsXmlUrl,
                ReopenLastScratchPad = source.ReopenLastScratchPad
            };
        }

        internal void ApplyTimerSettings(TimerSettings updatedSettings)
        {
            _timerSettings.ContentRefreshIntervalMinutes = updatedSettings.ContentRefreshIntervalMinutes;
            _timerSettings.OutlookRefreshIntervalMinutes = updatedSettings.OutlookRefreshIntervalMinutes;
            _timerSettings.OutlookItemHighlightToleranceMinutes = updatedSettings.OutlookItemHighlightToleranceMinutes;
            _timerSettings.ClockUpdateIntervalSeconds = updatedSettings.ClockUpdateIntervalSeconds;
            _timerSettings.FeedRotationIntervalMinutes = updatedSettings.FeedRotationIntervalMinutes;
            _timerSettings.FadeOutDurationMilliseconds = updatedSettings.FadeOutDurationMilliseconds;
            _timerSettings.FadeInDurationMilliseconds = updatedSettings.FadeInDurationMilliseconds;
            _timerSettings.TargetScreenIndex = updatedSettings.TargetScreenIndex;
            _timerSettings.PurdueGameCount = updatedSettings.PurdueGameCount;
            _timerSettings.PurdueScheduleId = updatedSettings.PurdueScheduleId;
            _timerSettings.TickerScrollIntervalMilliseconds = updatedSettings.TickerScrollIntervalMilliseconds;
            _timerSettings.TickerScrollPixelsPerTick = updatedSettings.TickerScrollPixelsPerTick;
            _timerSettings.FavoriteMlbTeams = new List<string>(updatedSettings.FavoriteMlbTeams);
            _timerSettings.FavoriteCfbTeams = new List<string>(updatedSettings.FavoriteCfbTeams);
            _timerSettings.FavoriteNflTeams = new List<string>(updatedSettings.FavoriteNflTeams);
            _timerSettings.FavoriteCbbTeams = new List<string>(updatedSettings.FavoriteCbbTeams);
            _timerSettings.LightMode = updatedSettings.LightMode;
            _isLightMode = _timerSettings.LightMode;
            _timerSettings.EnableWeatherBasedBackground = updatedSettings.EnableWeatherBasedBackground;
            _timerSettings.WeatherLatitude = updatedSettings.WeatherLatitude;
            _timerSettings.WeatherLongitude = updatedSettings.WeatherLongitude;
            _timerSettings.CurrentConditionsXmlUrl = updatedSettings.CurrentConditionsXmlUrl;
            _timerSettings.ReopenLastScratchPad = updatedSettings.ReopenLastScratchPad;
            ApplyTheme();

            _refreshTimer.Interval = TimeSpan.FromMinutes(_timerSettings.ContentRefreshIntervalMinutes);
            _outlookRefreshTimer.Interval = TimeSpan.FromMinutes(_timerSettings.OutlookRefreshIntervalMinutes);
            _clockTimer.Interval = TimeSpan.FromSeconds(_timerSettings.ClockUpdateIntervalSeconds);
            _rotationTimer.Interval = TimeSpan.FromMinutes(_timerSettings.FeedRotationIntervalMinutes);
            _tickerScrollTimer.Interval = TimeSpan.FromMilliseconds(_timerSettings.TickerScrollIntervalMilliseconds);
        }

        private bool SaveTimerSettingsToAppSettings(TimerSettings updatedSettings)
        {
            try
            {
                string appSettingsPath = GetAppSettingsPath();
                JsonObject rootObject;

                if (File.Exists(appSettingsPath))
                {
                    string existingJson = File.ReadAllText(appSettingsPath);
                    existingJson = NormalizeMalformedNewlineTokens(existingJson);
                    JsonNode? parsed = JsonNode.Parse(existingJson, null, new JsonDocumentOptions
                    {
                        CommentHandling = JsonCommentHandling.Skip,
                        AllowTrailingCommas = true
                    });

                    if (parsed is JsonObject parsedObject)
                    {
                        rootObject = parsedObject;
                    }
                    else
                    {
                        rootObject = new JsonObject();
                    }
                }
                else
                {
                    rootObject = new JsonObject();
                }

                rootObject["TimerSettings"] = JsonSerializer.SerializeToNode(updatedSettings);

                JsonSerializerOptions options = new JsonSerializerOptions
                {
                    WriteIndented = true
                };

                string outputJson = rootObject.ToJsonString(options);
                File.WriteAllText(appSettingsPath, outputJson);
                return true;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Unable to save appsettings.json: {ex.Message}", "Settings Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private static string GetAppSettingsPath()
        {
            return System.IO.Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        }

        private static string NormalizeMalformedNewlineTokens(string json)
        {
            string normalized = json.Replace("`r`n", Environment.NewLine, StringComparison.Ordinal);
            normalized = normalized.Replace("`n", Environment.NewLine, StringComparison.Ordinal);
            normalized = normalized.Replace("`r", Environment.NewLine, StringComparison.Ordinal);
            return normalized;
        }

        private void RestartApplication()
        {
            string? executablePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                System.Windows.MessageBox.Show("Unable to determine application path for restart.", "Restart Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            else
            {
                // Executable path available.
            }

            if (!ConfirmScratchPadClose())
            {
                return;
            }

            ProcessStartInfo restartInfo = new ProcessStartInfo(executablePath)
            {
                UseShellExecute = true
            };

            try
            {
                Process.Start(restartInfo);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                System.Windows.MessageBox.Show($"Unable to restart the application: {ex.Message}", "Restart Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            _isScratchPadDirty = false;
            System.Windows.Application.Current.Shutdown();
        }

        private void PreviousOutlookDay_Click(object sender, RoutedEventArgs e)
        {
            _outlookCalendarDate = _outlookCalendarDate.AddDays(-1);
            RefreshOutlook();
        }

        private void NextOutlookDay_Click(object sender, RoutedEventArgs e)
        {
            _outlookCalendarDate = _outlookCalendarDate.AddDays(1);
            RefreshOutlook();
        }

        private void TodayOutlookDay_Click(object sender, RoutedEventArgs e)
        {
            _outlookCalendarDate = DateTime.Today;
            RefreshOutlook();
        }

        internal static string BuildOutlookCalendarFilter(DateTime selectedDate, DateTime now)
        {
            if (selectedDate.Date == now.Date)
            {
                return $"[End] > '{now:g}' AND [Start] <= '{now.Date.AddHours(17):g}'";
            }
            else if (selectedDate.Date == DateTime.MaxValue.Date)
            {
                return $"[End] > '{selectedDate.Date:g}'";
            }
            else
            {
                return $"[End] > '{selectedDate.Date:g}' AND [Start] < '{selectedDate.Date.AddDays(1):g}'";
            }
        }

        private void RefreshOutlookCalendar()
        {
            LogOutlook("RefreshOutlookCalendar entered.");
            Stopwatch refreshStopwatch = Stopwatch.StartNew();
            string stage = "initialization";
            // Defensive check - ensure ListBox is initialized
            if (lstOutlook == null)
            {
                LogOutlook("Calendar refresh skipped: lstOutlook is null.");
                return;
            }

            DateTime selectedDate = _outlookCalendarDate;
            DateTime now = DateTime.Now;
            if (selectedDate == now.Date)
            {
                TextBlockOutlookHeader.Text = "\uD83D\uDCC5 Today's Calendar (" + selectedDate.ToString("ddd M/dd") + ")";
            }
            else
            {
                TextBlockOutlookHeader.Text = "\uD83D\uDCC5 Calendar (" + selectedDate.ToString("ddd M/dd") + ")";
            }
            btnPreviousOutlookDay.IsEnabled = selectedDate > DateTime.MinValue.Date;
            btnNextOutlookDay.IsEnabled = selectedDate < DateTime.MaxValue.Date;

            object? comObj = null;
            dynamic? outlook = null;
            dynamic? session = null;
            dynamic? calendar = null;
            dynamic? items = null;
            dynamic? upcoming = null;

            List<CalendarItem> calendarItems = new List<CalendarItem>();
            try
            {
                stage = "GetActiveObject";
                LogOutlook("Connecting to running classic Outlook via GetActiveObject.");
                var clsid = OutlookAppClsid;
                int hr = GetActiveObject(ref clsid, IntPtr.Zero, out comObj);
                LogOutlook($"GetActiveObject returned HRESULT=0x{(uint)hr:X8}; object present={comObj != null}.");
                if (hr != 0)
                {
                    bool isNewOutlook = System.Diagnostics.Process.GetProcessesByName("olk").Length > 0;
                    bool isClassic    = System.Diagnostics.Process.GetProcessesByName("OUTLOOK").Length > 0;
                    LogOutlook($"Outlook connection unavailable; classic running={isClassic}; new Outlook running={isNewOutlook}.");

                    if (isNewOutlook && !isClassic)
                    {
                        lstOutlook.Items.Clear();
                        lstOutlook.Items.Add(" New Outlook detected — COM automation not supported.");
                    }
                    else
                    {
                        lstOutlook.Items.Clear();
                        lstOutlook.Items.Add($"Open Outlook to see calendar. (hr=0x{(uint)hr:X8})");
                    }
                    return;
                }

                outlook  = comObj;
                stage = "Outlook.Session";
                LogOutlook("Reading Outlook session.");
                session  = outlook.Session;
                stage = "GetDefaultFolder(Calendar)";
                LogOutlook("Opening default calendar folder.");
                calendar = session.GetDefaultFolder(9); // 9 = olFolderCalendar
                stage = "calendar.Items and recurrence configuration";
                items    = calendar.Items;
                items.Sort("[Start]");
                items.IncludeRecurrences = true;

                string filter = BuildOutlookCalendarFilter(selectedDate, now);
                stage = "Items.Restrict";
                LogOutlook($"Applying filter: {filter}; culture={CultureInfo.CurrentCulture.Name}; selected date={selectedDate:yyyy-MM-dd}; now={now:O}.");
                upcoming = items.Restrict(filter);
                LogOutlook("Filter returned; starting enumeration (maximum 10 appointments).");
                stage = "enumerating restricted appointments";

                int shown = 0;
                foreach (dynamic appt in upcoming)
                {
                    stage = $"reading fields for appointment #{shown + 1}";
                    LogOutlook($"Reading appointment #{shown + 1} fields.");
                    string location = appt.Location;
                    if (string.IsNullOrEmpty(location))
                    {
                        location = "No location";
                    }
                    else
                    {
                        location = location.Replace("USA IN Fishers ", "");
                        location = location.Replace("Microsoft Teams Meeting", "Teams");
                    }

                    DateTime startDateTime = appt.Start;
                    string eventTime = startDateTime.ToString("t"); // Short time format (e.g., "2:30 PM")
                    string subject = appt.Subject;
                    string entryID = appt.EntryID;

                    // Calculate if item should be highlighted (within tolerance window)
                    TimeSpan timeUntilEvent = startDateTime - DateTime.Now;
                    bool isHighlighted = false;
                    if (selectedDate == now.Date && timeUntilEvent.TotalMinutes > 0 && timeUntilEvent.TotalMinutes <= _timerSettings.OutlookItemHighlightToleranceMinutes)
                    {
                        isHighlighted = true;
                    }
                    else
                    {
                        isHighlighted = false;
                    }

                    try
                    {
                        stage = $"reading Body for appointment #{shown + 1}";
                        LogOutlook($"Reading appointment #{shown + 1} body for Teams detection.");
                        string? joinUrl = null;
                        try
                        {
                            string? body = appt.Body;
                            stage = $"Teams URL extraction for appointment #{shown + 1}";
                            joinUrl = FindTeamsJoinUrl(body);
                        }
                        catch (COMException bodyException)
                        {
                            LogOutlook($"Body unavailable for appointment #{shown + 1}; HRESULT=0x{bodyException.HResult:X8}. Showing it without Join.");
                        }

                        stage = $"adding appointment #{shown + 1}";
                        calendarItems.Add(new CalendarItem(startDateTime, eventTime, subject, location, isHighlighted, entryID)
                        {
                            TeamsJoinUrl = joinUrl
                        });
                        LogOutlook($"Appointment #{shown + 1} prepared; highlighted={isHighlighted}; Teams link present={joinUrl != null}.");
                    }
                    finally
                    {
                        ReleaseComObject(appt);
                    }

                    shown++;
                    stage = "enumerating restricted appointments";
                    if (shown >= 10)
                    {
                        break;
                    }
                    else
                    {
                        // Continue to next appointment
                    }
                }

                stage = "publishing calendar items to ListBox";
                LogOutlook($"Enumeration complete; prepared={calendarItems.Count}. Publishing calendar items.");
                lstOutlook.Items.Clear();
                if (calendarItems.Count > 0)
                {
                    foreach (var item in calendarItems)
                    {
                        lstOutlook.Items.Add(item);
                    }
                }
                else
                {
                    if (selectedDate == now.Date)
                    {
                        lstOutlook.Items.Add("No upcoming appointments");
                    }
                    else
                    {
                        lstOutlook.Items.Add("No appointments for " + selectedDate.ToString("d"));
                    }
                    LogOutlook("No appointments matched.");
                }

                LogOutlook($"ListBox updated; items={lstOutlook.Items.Count}; visible={lstOutlook.IsVisible}; size={lstOutlook.ActualWidth:F0}x{lstOutlook.ActualHeight:F0}.");
            }
            catch (Exception ex)
            {
                LogOutlookFailure(stage, ex);
                LogOutlook($"Prepared before failure={calendarItems.Count}. Replacing list with error message.");
                lstOutlook.Items.Clear();
                lstOutlook.Items.Add($"Calendar unavailable: {ex.Message}");
            }
            finally
            {
                // Every member access above (Session, GetDefaultFolder, Items, Restrict, each appointment)
                // returns a distinct COM object whose RCW must be released, or native memory grows on each
                // refresh. Release in reverse creation order; guard so non-COM values are skipped safely.
                //ReleaseComObject(next);
                ReleaseComObject(upcoming);
                ReleaseComObject(items);
                LogOutlook("Releasing calendar COM objects.");
                ReleaseComObject(calendar);
                ReleaseComObject(session);
                ReleaseComObject(outlook);
                refreshStopwatch.Stop();
                LogOutlook($"Calendar refresh finished; elapsed={refreshStopwatch.ElapsedMilliseconds}ms; last stage={stage}.");
            }

            static void ReleaseComObject(object? o)
            {
                if (o != null && Marshal.IsComObject(o))
                    Marshal.FinalReleaseComObject(o);
            }
        }

        private async Task GetSportsScores()
        {
            try
            {
                var sportsScores = new WidgetPoC.SportsScores.SportsScores();

                // Clear cached game lists
                _mlbGames.Clear();
                _cfbGames.Clear();
                _nflGames.Clear();
                _cbbGames.Clear();

                // Fetch MLB, college football, NFL, and college basketball data concurrently
                var mlbTask = sportsScores.GetMlbScoreboardAsync();
                var cfbTask = sportsScores.GetCollegeFootballScoreboardAsync();
                var nflTask = sportsScores.GetNflScoreboardAsync();
                var cbbTask = sportsScores.GetCollegeBasketballScoreboardAsync();
                await Task.WhenAll(mlbTask, cfbTask, nflTask, cbbTask);

                var mlbResult = await mlbTask;
                var cfbResult = await cfbTask;
                var nflResult = await nflTask;
                var cbbResult = await cbbTask;

                // Store MLB games in cache
                if (mlbResult.IsSuccess && mlbResult.Games != null)
                {
                    _mlbGames.AddRange(mlbResult.Games);
                }
                else
                {
                    // MLB fetch failed or no games
                }

                // Store CFB games in cache
                if (cfbResult.IsSuccess && cfbResult.Games != null)
                {
                    _cfbGames.AddRange(cfbResult.Games);
                }
                else
                {
                    // CFB fetch failed or no games
                }

                // Store NFL games in cache
                if (nflResult.IsSuccess && nflResult.Games != null)
                {
                    _nflGames.AddRange(nflResult.Games);
                }
                else
                {
                    // NFL fetch failed or no games
                }

                // Store CBB games in cache
                if (cbbResult.IsSuccess && cbbResult.Games != null)
                {
                    _cbbGames.AddRange(cbbResult.Games);
                }
                else
                {
                    // CBB fetch failed or no games
                }

                // Refresh the ticker display based on current filter settings
                RefreshTickerDisplay();

                // Refresh the favorite teams display
                RefreshFavoriteTeamsDisplay();
            }
            catch (Exception ex)
            {
                _tickerScrollTimer.Stop();
                _tickerGames.Clear();
                _tickerCycleWidth = 0;
                lstTicker.Items.Clear();
                lstTicker.Items.Add($"Error fetching sports scores: {ex.Message}");
            }
        }

        private void RefreshTickerDisplay()
        {
            if (lstTicker == null)
            {
                return;
            }

            lstTicker.Items.Clear();
            _tickerGames.Clear();
            _tickerCycleWidth = 0;

            // Stop ticker scroll timer while updating
            if (_tickerScrollTimer != null)
            {
                _tickerScrollTimer.Stop();
            }
            else
            {
                // Timer not initialized
            }

            // Combine filtered games based on toggle states
            var filteredGames = new List<WidgetPoC.SportsScores.Game>();

            if (_showMlbGames)
            {
                filteredGames.AddRange(_mlbGames);
            }
            else
            {
                // MLB games hidden by user
            }

            if (_showCfbGames)
            {
                filteredGames.AddRange(_cfbGames);
            }
            else
            {
                // CFB games hidden by user
            }

            if (_showNflGames)
            {
                filteredGames.AddRange(_nflGames);
            }
            else
            {
                // NFL games hidden by user
            }

            if (_showCbbGames)
            {
                filteredGames.AddRange(_cbbGames);
            }
            else
            {
                // CBB games hidden by user
            }

            // Handle case where no sports are selected
            if (_showMlbGames == false && _showCfbGames == false && _showNflGames == false && _showCbbGames == false)
            {
                lstTicker.Items.Add("No sports selected.");
                return;
            }
            else
            {
                // At least one sport is selected
            }

            // Handle case where no games are available for selected sports
            if (filteredGames.Count == 0)
            {
                lstTicker.Items.Add("No games available for selected sports.");
                return;
            }
            else
            {
                // Games are available
            }

            // Process and display each game
            foreach (var game in filteredGames)
            {
                // Set status display for baseball games
                if (game is WidgetPoC.SportsScores.MlbGame mlbGame)
                {
                    if (mlbGame.Status.InningDisplay != null)
                    {
                        if (mlbGame.Status.InningDisplay.Equals("Scheduled"))
                        {
                            mlbGame.Status.InningDisplay = FormatGameDate(mlbGame.GameDate);
                        }
                        else
                        {
                            // Use existing InningDisplay
                        }
                        mlbGame.Status.StatusDisplay = mlbGame.Status.InningDisplay;
                    }
                    else
                    {
                        mlbGame.Status.StatusDisplay = FormatGameDate(mlbGame.GameDate);
                    }
                }
                else
                {
                    // Football game - StatusDisplay already set in MapToCfbGames
                }

                // Decode team logos at display size for better performance
                game.HomeTeam.LogoBitmap = CreateDecodedBitmap(game.HomeTeam.LogoUrl, 20);
                game.AwayTeam.LogoBitmap = CreateDecodedBitmap(game.AwayTeam.LogoUrl, 20);

                // Only show scores if the game has started (not in pre-game state)
                if (game.Status.State.Equals("pre", StringComparison.OrdinalIgnoreCase))
                {
                    game.HomeTeam.DisplayScore = "";
                    game.AwayTeam.DisplayScore = "";
                }
                else
                {
                    game.HomeTeam.DisplayScore = game.HomeTeam.Score.ToString();
                    game.AwayTeam.DisplayScore = game.AwayTeam.Score.ToString();
                }

                // Mark the winner if the game is complete
                if (game.Status.IsCompleted)
                {
                    if (game.HomeTeam.Score > game.AwayTeam.Score)
                    {
                        game.HomeTeam.IsWinner = true;
                        game.AwayTeam.IsWinner = false;
                    }
                    else if (game.AwayTeam.Score > game.HomeTeam.Score)
                    {
                        game.AwayTeam.IsWinner = true;
                        game.HomeTeam.IsWinner = false;
                    }
                    else
                    {
                        // Tie game
                        game.HomeTeam.IsWinner = false;
                        game.AwayTeam.IsWinner = false;
                    }
                }
                else
                {
                    game.HomeTeam.IsWinner = false;
                    game.AwayTeam.IsWinner = false;
                }

                lstTicker.Items.Add(game);
                _tickerGames.Add(game);
            }

            // Add a repeated copy so the loop length can be measured; more copies are added once the viewport width is known.
            AddTickerLoopCopy();

            // Start auto-scrolling after games are loaded
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(StartTickerAutoScroll));
        }

        private void FilterFavoriteGames()
        {
            _favoriteGames.Clear();

            // Check if any favorite teams are configured
            bool hasMlbFavorites = _timerSettings.FavoriteMlbTeams != null && _timerSettings.FavoriteMlbTeams.Count > 0;
            bool hasCfbFavorites = _timerSettings.FavoriteCfbTeams != null && _timerSettings.FavoriteCfbTeams.Count > 0;
            bool hasNflFavorites = _timerSettings.FavoriteNflTeams != null && _timerSettings.FavoriteNflTeams.Count > 0;
            bool hasCbbFavorites = _timerSettings.FavoriteCbbTeams != null && _timerSettings.FavoriteCbbTeams.Count > 0;

            if (!hasMlbFavorites && !hasCfbFavorites && !hasNflFavorites && !hasCbbFavorites)
            {
                return;
            }
            else
            {
                // At least one sport has favorite teams configured
            }

            HashSet<string> mlbFavorites = CreateFavoriteLookup(_timerSettings.FavoriteMlbTeams);
            HashSet<string> cfbFavorites = CreateFavoriteLookup(_timerSettings.FavoriteCfbTeams);
            HashSet<string> nflFavorites = CreateFavoriteLookup(_timerSettings.FavoriteNflTeams);
            HashSet<string> cbbFavorites = CreateFavoriteLookup(_timerSettings.FavoriteCbbTeams);

            AddFavoriteGames(_mlbGames, mlbFavorites);
            AddFavoriteGames(_cfbGames, cfbFavorites);
            AddFavoriteGames(_nflGames, nflFavorites);
            AddFavoriteGames(_cbbGames, cbbFavorites);
        }

        private static HashSet<string> CreateFavoriteLookup(List<string>? favoriteTeams)
        {
            HashSet<string> lookup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (favoriteTeams == null)
            {
                return lookup;
            }

            foreach (string team in favoriteTeams)
            {
                if (string.IsNullOrWhiteSpace(team) == false)
                {
                    lookup.Add(team);
                }
            }

            return lookup;
        }

        private void AddFavoriteGames(IEnumerable<WidgetPoC.SportsScores.Game> games, HashSet<string> favorites)
        {
            if (favorites.Count == 0)
            {
                return;
            }

            foreach (WidgetPoC.SportsScores.Game game in games)
            {
                if (game == null)
                {
                    continue;
                }

                if (IsFavoriteAbbreviation(game.HomeTeam.Abbreviation, favorites) || IsFavoriteAbbreviation(game.AwayTeam.Abbreviation, favorites))
                {
                    _favoriteGames.Add(game);
                }
            }
        }

        private static bool IsFavoriteAbbreviation(string? abbreviation, HashSet<string> favorites)
        {
            if (string.IsNullOrWhiteSpace(abbreviation))
            {
                return false;
            }

            return favorites.Contains(abbreviation);
        }

        private void RefreshFavoriteTeamsDisplay()
        {
            if (lstFavoriteTeams == null)
            {
                return;
            }
            else
            {
                // Control exists, proceed
            }

            lstFavoriteTeams.Items.Clear();

            // Filter games to find favorites
            FilterFavoriteGames();

            // Handle case where no favorite teams are configured for any sport
            bool hasMlbFavorites = _timerSettings.FavoriteMlbTeams != null && _timerSettings.FavoriteMlbTeams.Count > 0;
            bool hasCfbFavorites = _timerSettings.FavoriteCfbTeams != null && _timerSettings.FavoriteCfbTeams.Count > 0;
            bool hasNflFavorites = _timerSettings.FavoriteNflTeams != null && _timerSettings.FavoriteNflTeams.Count > 0;
            bool hasCbbFavorites = _timerSettings.FavoriteCbbTeams != null && _timerSettings.FavoriteCbbTeams.Count > 0;

            if (!hasMlbFavorites && !hasCfbFavorites && !hasNflFavorites && !hasCbbFavorites)
            {
                lstFavoriteTeams.Items.Add("Add favorite teams to appsettings.json");
                return;
            }
            else
            {
                // Favorite teams configured for at least one sport
            }

            // Handle case where no games found for favorites
            if (_favoriteGames.Count == 0)
            {
                lstFavoriteTeams.Items.Add("No games found for your favorite teams");
                return;
            }
            else
            {
                // Games found
            }

            // Process and display each favorite game
            foreach (var game in _favoriteGames)
            {
                // Set status display for baseball games
                if (game is WidgetPoC.SportsScores.MlbGame mlbGame)
                {
                    if (mlbGame.Status.InningDisplay != null)
                    {
                        if (mlbGame.Status.InningDisplay.Equals("Scheduled"))
                        {
                            mlbGame.Status.InningDisplay = FormatGameDate(mlbGame.GameDate);
                        }
                        else
                        {
                            // Use existing InningDisplay
                        }
                        mlbGame.Status.StatusDisplay = mlbGame.Status.InningDisplay;
                    }
                    else
                    {
                        mlbGame.Status.StatusDisplay = FormatGameDate(mlbGame.GameDate);
                    }
                }
                else
                {
                    // Football game - StatusDisplay already set in MapToCfbGames or MapToNflGames
                }

                // Decode team logos at display size for better performance
                game.HomeTeam.LogoBitmap = CreateDecodedBitmap(game.HomeTeam.LogoUrl, 20);
                game.AwayTeam.LogoBitmap = CreateDecodedBitmap(game.AwayTeam.LogoUrl, 20);

                // Only show scores if the game has started (not in pre-game state)
                if (game.Status.State.Equals("pre", StringComparison.OrdinalIgnoreCase))
                {
                    game.HomeTeam.DisplayScore = "";
                    game.AwayTeam.DisplayScore = "";
                }
                else
                {
                    game.HomeTeam.DisplayScore = game.HomeTeam.Score.ToString();
                    game.AwayTeam.DisplayScore = game.AwayTeam.Score.ToString();
                }

                // Mark the winner if the game is complete
                if (game.Status.IsCompleted)
                {
                    if (game.HomeTeam.Score > game.AwayTeam.Score)
                    {
                        game.HomeTeam.IsWinner = true;
                        game.AwayTeam.IsWinner = false;
                    }
                    else if (game.AwayTeam.Score > game.HomeTeam.Score)
                    {
                        game.AwayTeam.IsWinner = true;
                        game.HomeTeam.IsWinner = false;
                    }
                    else
                    {
                        // Tie game
                        game.HomeTeam.IsWinner = false;
                        game.AwayTeam.IsWinner = false;
                    }
                }
                else
                {
                    game.HomeTeam.IsWinner = false;
                    game.AwayTeam.IsWinner = false;
                }

                lstFavoriteTeams.Items.Add(game);
            }
        }

        private BitmapImage? CreateDecodedBitmap(string? url, int decodeSize)
        {
            if (string.IsNullOrEmpty(url))
            {
                return null;
            }

            string cacheKey = decodeSize.ToString(CultureInfo.InvariantCulture) + "|" + url;
            lock (_decodedBitmapCacheLock)
            {
                if (_decodedBitmapCache.TryGetValue(cacheKey, out BitmapImage? cachedBitmap))
                {
                    return cachedBitmap;
                }
                else
                {
                    // Not cached yet.
                }
            }

            try
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(url, UriKind.Absolute);
                bitmap.DecodePixelWidth = decodeSize;
                bitmap.DecodePixelHeight = decodeSize;
                bitmap.CacheOption = BitmapCacheOption.Default;
                bitmap.EndInit();
                // Don't freeze - let WPF handle the async download

                lock (_decodedBitmapCacheLock)
                {
                    if (_decodedBitmapCache.Count >= MaxDecodedBitmapCacheEntries)
                    {
                        _decodedBitmapCache.Clear();
                    }
                    else
                    {
                        // Cache has capacity.
                    }

                    _decodedBitmapCache[cacheKey] = bitmap;
                }

                return bitmap;
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.WriteLine($"CreateDecodedBitmap: Failed to load {url} - {ex.Message}");
#endif
                return null;
            }
        }

        private void lstTicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (lstTicker.SelectedItem == null)
                {
                    return;
                }
                else
                {
                    // Item is selected, proceed
                }

                if (lstTicker.SelectedItem is WidgetPoC.SportsScores.Game game)
                {
                    if (!string.IsNullOrWhiteSpace(game.GameUrl))
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = game.GameUrl,
                            UseShellExecute = true
                        };
                        System.Diagnostics.Process.Start(psi);
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("Game URL is empty or null");
                    }
                }
                else
                {
                    // Selected item is not a Game, ignore
                }

                lstTicker.SelectedItem = null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error opening game URL: {ex.Message}");
            }
        }

        private void lstFavoriteTeams_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (lstFavoriteTeams.SelectedItem == null)
                {
                    return;
                }
                else
                {
                    // Item is selected, proceed
                }

                if (lstFavoriteTeams.SelectedItem is WidgetPoC.SportsScores.Game game)
                {
                    if (!string.IsNullOrWhiteSpace(game.GameUrl))
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = game.GameUrl,
                            UseShellExecute = true
                        };
                        System.Diagnostics.Process.Start(psi);
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("Game URL is empty or null");
                    }
                }
                else
                {
                    // Selected item is not a Game, ignore
                }

                lstFavoriteTeams.SelectedItem = null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error opening game URL: {ex.Message}");
            }
        }

        private void TickerScrollTimer_Tick(object? sender, EventArgs e)
        {
            if (_tickerScrollViewer == null)
            {
                _tickerScrollViewer = FindScrollViewer(lstTicker);
                if (_tickerScrollViewer == null)
                {
                    return;
                }
                else
                {
                    // ScrollViewer found
                }
            }
            else
            {
                // ScrollViewer already cached
            }

            if (_tickerCycleWidth <= 0)
            {
                if (EnsureTickerLoopContent() == false)
                {
                    return;
                }
                else
                {
                    // Loop is ready
                }
            }
            else
            {
                // Loop already measured
            }

            double currentOffset = _tickerScrollViewer.HorizontalOffset;
            double newOffset = currentOffset + _timerSettings.TickerScrollPixelsPerTick;

            if (newOffset >= _tickerCycleWidth)
            {
                // One full list has passed; the next copy is now in the same position as the start, so wrap seamlessly.
                newOffset -= _tickerCycleWidth;
            }
            else
            {
                // Continue scrolling
            }

            _tickerScrollViewer.ScrollToHorizontalOffset(newOffset);
        }

        private void AddTickerLoopCopy()
        {
            foreach (var game in _tickerGames)
            {
                lstTicker.Items.Add(game);
            }
        }

        private bool EnsureTickerLoopContent()
        {
            if (_tickerScrollViewer == null || _tickerGames.Count == 0)
            {
                return false;
            }
            else
            {
                // Ticker has games to loop
            }

            double cycleWidth = MeasureTickerCycleWidth();
            if (cycleWidth <= 0)
            {
                return false;
            }
            else
            {
                // Cycle width measured
            }

            // Enough copies are needed to scroll one full cycle while still filling the viewport.
            int copiesNeeded = 1 + (int)Math.Ceiling(_tickerScrollViewer.ViewportWidth / cycleWidth);
            int copiesPresent = lstTicker.Items.Count / _tickerGames.Count;
            if (copiesPresent < copiesNeeded)
            {
                for (int i = copiesPresent; i < copiesNeeded; i++)
                {
                    AddTickerLoopCopy();
                }
                lstTicker.UpdateLayout();
            }
            else
            {
                // Enough copies already present
            }

            _tickerCycleWidth = cycleWidth;
            System.Diagnostics.Debug.WriteLine($"[Ticker] Cycle width: {_tickerCycleWidth}; copies: {lstTicker.Items.Count / _tickerGames.Count}");
            return true;
        }

        private double MeasureTickerCycleWidth()
        {
            if (lstTicker.Items.Count < _tickerGames.Count * 2)
            {
                return 0;
            }
            else
            {
                // Repeated copy is present
            }

            var firstContainer = lstTicker.ItemContainerGenerator.ContainerFromIndex(0) as FrameworkElement;
            var firstRepeatContainer = lstTicker.ItemContainerGenerator.ContainerFromIndex(_tickerGames.Count) as FrameworkElement;
            if (firstContainer == null || firstRepeatContainer == null)
            {
                return 0;
            }
            else
            {
                // Containers are generated
            }

            // Distance from the first item to its repeat equals one full pass, including item margins.
            System.Windows.Point repeatPosition = firstRepeatContainer.TranslatePoint(new System.Windows.Point(0, 0), firstContainer);
            return repeatPosition.X;
        }

        private void StartTickerAutoScroll()
        {
            // Force layout update to ensure ListBox is fully rendered
            lstTicker.UpdateLayout();

            _tickerScrollViewer = FindScrollViewer(lstTicker);
            if (_tickerScrollViewer != null)
            {
                System.Diagnostics.Debug.WriteLine($"[Ticker] ScrollViewer FOUND!");
                System.Diagnostics.Debug.WriteLine($"[Ticker] ScrollableWidth: {_tickerScrollViewer.ScrollableWidth}");
                System.Diagnostics.Debug.WriteLine($"[Ticker] ViewportWidth: {_tickerScrollViewer.ViewportWidth}");
                System.Diagnostics.Debug.WriteLine($"[Ticker] ExtentWidth: {_tickerScrollViewer.ExtentWidth}");
                System.Diagnostics.Debug.WriteLine($"[Ticker] Starting timer with interval: {_timerSettings.TickerScrollIntervalMilliseconds}ms");
                System.Diagnostics.Debug.WriteLine($"[Ticker] Pixels per tick: {_timerSettings.TickerScrollPixelsPerTick}");

                _tickerScrollViewer.ScrollToHorizontalOffset(0);
                if (EnsureTickerLoopContent())
                {
                    _tickerScrollTimer.Start();
                    System.Diagnostics.Debug.WriteLine("[Ticker] Timer STARTED");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[Ticker] No games to loop - not scrolling");
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("[Ticker] ERROR: Could not find ScrollViewer - will retry on first tick");
                // Start timer anyway - it will retry finding the ScrollViewer on first tick
                _tickerScrollTimer.Start();
            }
        }

        private ScrollViewer? FindScrollViewer(DependencyObject parent)
        {
            if (parent == null)
            {
                System.Diagnostics.Debug.WriteLine("[FindScrollViewer] Parent is null");
                return null;
            }
            else
            {
                // Parent is not null, proceed with search
            }

            if (parent is ScrollViewer scrollViewer)
            {
                System.Diagnostics.Debug.WriteLine("[FindScrollViewer] Found ScrollViewer!");
                return scrollViewer;
            }
            else
            {
                // Parent is not a ScrollViewer, search children
            }

            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            System.Diagnostics.Debug.WriteLine($"[FindScrollViewer] Searching {childCount} children of {parent.GetType().Name}");

            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child == null)
                {
                    continue;
                }
                else
                {
                    // Child exists, search recursively
                }

                var result = FindScrollViewer(child);
                if (result != null)
                {
                    return result;
                }
                else
                {
                    // Not found in this child, continue searching
                }
            }

            System.Diagnostics.Debug.WriteLine($"[FindScrollViewer] No ScrollViewer found under {parent.GetType().Name}");
            return null;
        }


        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            if (e.Uri == null)
            {
                e.Handled = false;
                return;
            }

            if (e.Uri.OriginalString.Equals("action://open-infinite-home", StringComparison.OrdinalIgnoreCase))
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = @"C:\Program Files\Island\Island\Application\Island.exe",
                    Arguments = "--incognito \"file:///C:/Users/f7vwf44/Documents/Infinite/Home/index.html\"",
                    UseShellExecute = false
                };

                Process.Start(startInfo);
                e.Handled = true;
            }
            else
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.Uri.AbsoluteUri,
                    UseShellExecute = true
                });

                e.Handled = true;
            }
        }   
    
    
        private async Task GetAlerts(CancellationToken cancellationToken)
        {
            using var httpClient = new HttpClient();

            var alertService = new NwsAlertService(httpClient);

            await WriteAlertsAsync(
                async cancellationToken =>
                {
                    return await alertService.GetActiveAlertsAsync(
                        latitude: 39.9568,
                        longitude: -86.0139,
                        cancellationToken: cancellationToken);
                },
                cancellationToken);
        }

        internal async Task WriteAlertsAsync(
            Func<CancellationToken, Task<List<WeatherAlert>>> loadAlertsAsync,
            CancellationToken cancellationToken = default)
        {
            if (loadAlertsAsync == null)
            {
                throw new ArgumentNullException(nameof(loadAlertsAsync));
            }

            if (lstAlerts == null)
            {
                return;
            }

            List<WeatherAlert> alerts = await loadAlertsAsync(cancellationToken);

            lstAlerts.Items.Clear();

            string alertBrushKey;
            if (alerts.Count > 0)
            {
                alertBrushKey = "AlertWarningBrush";
                foreach (WeatherAlert alert in alerts)
                {
                    System.Windows.Controls.ListViewItem alertListItem = new System.Windows.Controls.ListViewItem();
                    alertListItem.Content = BuildAlertListItemText(alert);
                    lstAlerts.Items.Add(alertListItem);
                }
            }
            else
            {
                alertBrushKey = "AlertClearBrush";
                System.Windows.Controls.ListViewItem noAlertsListItem = new System.Windows.Controls.ListViewItem();
                noAlertsListItem.Content = "No active alerts";
                lstAlerts.Items.Add(noAlertsListItem);
            }

            lstAlerts.SetResourceReference(Control.ForegroundProperty, alertBrushKey);
            txtCriticalAlerts.SetResourceReference(TextBlock.ForegroundProperty, alertBrushKey);
        }

        internal static string BuildAlertListItemText(WeatherAlert alert)
        {
            if (alert == null)
            {
                throw new ArgumentNullException(nameof(alert));
            }

            return alert.Severity + " | " + alert.Title + " | Ends: " + alert.EndDate + " " + alert.EndTime;
        }
        
    }
}