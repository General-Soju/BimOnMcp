using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BimOnMcpShared
{
    // Metadata only. Close each append before proceeding so a host crash cannot
    // strand the most recent state in a process-local timer queue.
    public sealed class JobAudit : IDisposable
    {
        private readonly object _gate = new object();
        private readonly string _file;
        private int _dropped;
        private bool _disposed;
        private volatile bool _writeFailed;
        public int Dropped => Volatile.Read(ref _dropped);
        public bool WriteFailed => _writeFailed;
        public JobAudit(string directory, string instanceId)
        {
            _file = Path.Combine(directory, "jobs-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + instanceId + ".jsonl");
            try
            {
                Directory.CreateDirectory(directory);
                foreach (var file in Directory.GetFiles(directory, "jobs-*.jsonl"))
                {
                    if (file == _file) continue;
                    try
                    {
                        var parts = Path.GetFileNameWithoutExtension(file).Split('-');
                        if (parts.Length != 4 || !int.TryParse(parts[2], out int pid) ||
                            !long.TryParse(parts[3], out long ticks) || !Exited(pid, ticks)) continue;
                        if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.Date.AddDays(-7))
                            File.Delete(file);
                        else Reconcile(file, parts[2] + "-" + parts[3] + ":");
                    }
                    catch { _writeFailed = true; } // Concurrent recovery or an inaccessible file.
                }
            }
            catch { _writeFailed = true; }
        }
        private static bool Exited(int pid, long ticks)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                return process.HasExited || process.StartTime.ToUniversalTime().Ticks != ticks;
            }
            catch (ArgumentException) { return true; }
            catch { return false; } // Unknown identity: never touch a possibly live host.
        }
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private static void Reconcile(string path, string prefix)
        {
            // Exclusive writer makes concurrent starts idempotent. Never replay work.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
            if (stream.Length > 11 * 1024 * 1024) return;
            var pending = new Dictionary<string, JObject>();
            using var reader = new StreamReader(stream, Utf8, true, 4096, true);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                try
                {
                    var row = JObject.Parse(line);
                    string id = row["JobId"]?.ToString() ?? "";
                    if (!id.StartsWith(prefix, StringComparison.Ordinal) || !Guid.TryParseExact(id.Substring(prefix.Length), "N", out _)) continue;
                    var status = row["Status"]?.ToString();
                    if (status == "queued" || status == "running") pending[id] = row;
                    else if (status != null) pending.Remove(id);
                }
                catch (JsonException) { } // Allow a torn final record.
            }
            if (pending.Count == 0) return;
            stream.Seek(-1, SeekOrigin.End);
            if (stream.ReadByte() != 10) stream.WriteByte(10);
            using var writer = new StreamWriter(stream, Utf8, 4096, true);
            foreach (var pair in pending)
            {
                // The actual end time and side effects are unknown even if 'queued' was last seen.
                var row = pair.Value;
                writer.WriteLine(JsonConvert.SerializeObject(new { schema = 2, utc = DateTime.UtcNow,
                    JobId = pair.Key, Operation = row["Operation"], SourceTool = row["SourceTool"],
                    TestRun = row["TestRun"], CreatedUtc = row["CreatedUtc"], StartedUtc = row["StartedUtc"],
                    Status = "unknown", ErrorCode = "HOST_EXITED_INCOMPLETE", Verification = "not_checked",
                    LastObservedStatus = row["Status"], DeadlineUtc = row["DeadlineUtc"] }));
            }
        }
        public void Record(JobSnapshot job)
        {
            lock (_gate)
            {
                if (_disposed) return;
                try
                {
                    if (File.Exists(_file) && new FileInfo(_file).Length >= 10 * 1024 * 1024)
                    { Interlocked.Increment(ref _dropped); return; }
                    var row = JsonConvert.SerializeObject(new { schema = 2, utc = DateTime.UtcNow,
                        version = typeof(JobAudit).Assembly.GetName().Version?.ToString(),
                        job.JobId, job.SourceTool, job.Operation, job.TestRun, job.DocumentId, job.Status,
                        job.ErrorCode, job.ExceptionType, job.FailureStage, job.CancelRequested,
                        job.CreatedUtc, job.StartedUtc, job.FinishedUtc, job.DeadlineUtc, job.StartDeadlineSeconds,
                        job.QueueMs, job.ExecutionMs, job.EngineMs, job.SetupMs, job.ScriptMs, job.CommitMs,
                        job.TransactionsBefore, job.TransactionsAfter, job.Verification, job.ResultTruncated });
                    File.AppendAllText(_file, row + Environment.NewLine, Utf8);
                }
                catch { _writeFailed = true; Interlocked.Increment(ref _dropped); }
            }
        }
        public void Flush() { lock (_gate) { } } // All writes close synchronously.
        public void Dispose() { lock (_gate) _disposed = true; }
    }
}
