using System.IO;

namespace WidgetPoC
{
    /// <summary>
    /// Simple file-based logger for debugging startup and runtime failures.
    /// Writes to %TEMP%\SportsScores.log for easy inspection even when the app crashes.
    /// </summary>
    public static class AppLogger
    {
        private static readonly string LogPath = Path.Combine(
            Path.GetTempPath(),
            "SportsScores.log");

        static AppLogger()
        {
            // Clear old log on app startup
            try
            {
                if (File.Exists(LogPath))
                    File.Delete(LogPath);
                Log("AppLogger initialized");
            }
            catch { }
        }

        public static void Log(string message)
        {
            try
            {
                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
            catch { }
        }

        public static void LogException(Exception ex)
        {
            try
            {
                string msg = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] EXCEPTION: {ex.GetType().Name}\n{ex.Message}\n{ex.StackTrace}\n";
                File.AppendAllText(LogPath, msg);
            }
            catch { }
        }
    }
}
