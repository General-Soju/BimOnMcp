using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BimOnAcadPlugin
{
    // No Autodesk, WPF, JSON or shared-plugin dependencies: usable during startup failures.
    internal sealed class AcadDiagnosticLog
    {
        private readonly object _gate = new();
        private readonly Func<string> _path;
        private readonly Func<DateTime> _clock;
        private readonly long _maxBytes;
        private readonly Dictionary<string, DateTime> _lastReported = new();
        public string LastError { get; private set; } = "none";
        public string WriteFailure { get; private set; } = "none";
        public int SuppressedErrors { get; private set; }

        public AcadDiagnosticLog(Func<string> path, long maxBytes = 1024 * 1024, Func<DateTime>? clock = null)
        { _path = path; _maxBytes = maxBytes; _clock = clock ?? (() => DateTime.UtcNow); }

        public string PathDescription
        {
            get { try { return _path(); } catch (Exception ex) { return "unavailable: " + ex.Message; } }
        }

        public void Info(string stage, string message)
        { lock (_gate) Append(stage, message); }

        // Throttle by fixed call-site, not by document/message data. Preserve the latest failure in memory.
        public bool Error(string stage, Exception error, bool throttle = false)
        {
            lock (_gate)
            {
                var summary = error.GetBaseException().Message.Replace("\r", " ").Replace("\n", " ");
                if (summary.Length > 300) summary = summary.Substring(0, 300) + "...";
                LastError = $"{stage}: {error.GetBaseException().GetType().Name}: {summary}";
                var now = _clock();
                if (throttle && _lastReported.TryGetValue(stage, out var previous) && now - previous < TimeSpan.FromSeconds(30))
                { SuppressedErrors++; return false; }
                _lastReported[stage] = now;
                Append(stage, error.ToString());
                return true;
            }
        }

        private void Append(string stage, string message)
        {
            try
            {
                var path = _path();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                // Bound a single record as well as the file. No request bodies or script source are logged.
                if (message.Length > 16384) message = message.Substring(0, 16384) + " [truncated]";
                var line = $"{_clock():O} [{stage}] {message}{Environment.NewLine}";
                if (File.Exists(path) && new FileInfo(path).Length + Encoding.UTF8.GetByteCount(line) > _maxBytes)
                {
                    if (File.Exists(path + ".2")) File.Delete(path + ".2");
                    if (File.Exists(path + ".1")) File.Move(path + ".1", path + ".2");
                    File.Move(path, path + ".1");
                }
                File.AppendAllText(path, line, new UTF8Encoding(false));
                WriteFailure = "none";
            }
            catch (Exception ex) { WriteFailure = ex.GetType().Name + ": " + ex.Message; }
        }
    }

    internal static class AcadDiagnostics
    {
        internal static readonly AcadDiagnosticLog Log = new(() => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BimOnAI", "Logs", "AutoCAD", $"BimOnAcad-{Environment.ProcessId}.log"));
    }
}
