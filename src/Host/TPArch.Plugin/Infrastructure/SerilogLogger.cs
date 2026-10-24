using System;
using System.IO;
using Serilog;
using TPArch.Core.Abstractions;

namespace TPArch.Plugin.Infrastructure
{
    /// <summary>Ghi log ra %LocalAppData%\TP-Arch\logs\tparch-YYYYMMDD.log (giữ 14 ngày).</summary>
    internal sealed class SerilogLogger : ITpaLogger
    {
        private readonly ILogger _logger;

        private SerilogLogger(ILogger logger)
        {
            _logger = logger;
        }

        public static string LogDirectory { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TP-Arch", "logs");

        public static SerilogLogger Create()
        {
            Directory.CreateDirectory(LogDirectory);
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File(
                    Path.Combine(LogDirectory, "tparch-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14,
                    shared: true)
                .CreateLogger();

            return new SerilogLogger(Log.Logger);
        }

        public static void Shutdown() => Log.CloseAndFlush();

        public void Info(string message) => _logger.Information(message);

        public void Warn(string message) => _logger.Warning(message);

        public void Error(string message, Exception? exception = null) => _logger.Error(exception, message);
    }
}
