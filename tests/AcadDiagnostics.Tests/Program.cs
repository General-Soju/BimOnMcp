using System.Reflection;
using BimOnAcadPlugin;
using Autodesk.AutoCAD.Runtime;
using AcApplication = Autodesk.AutoCAD.ApplicationServices.Application;

var root = Path.Combine(Path.GetTempPath(), "BimOnAcadDiagnosticsTests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
int passed = 0;
void Check(bool value, string message) { if (!value) throw new Exception(message); }
void Test(string name, Action action) { action(); passed++; Console.WriteLine("PASS " + name); }
Test("aliases dispatch to the same palette operation", () => {
    var methods = typeof(AcadBootstrap).GetMethods().Where(m => m.GetCustomAttribute<CommandMethodAttribute>() != null)
        .ToDictionary(m => m.GetCustomAttribute<CommandMethodAttribute>()!.Name);
    Check(methods.Keys.Order().SequenceEqual(new[] { "BIMON", "BIMONAI", "BIMONDIAG" }), "command catalog");
    new AcadBootstrap().Initialize();
    methods["BIMON"].Invoke(null, null); methods["BIMONAI"].Invoke(null, null);
    Check(AcadApp.Opens == 2, "aliases must use same implementation");
});
Test("initialization dependency failure is captured and commands fail visibly", () => {
    AcadApp.InitFailure = new FileNotFoundException("Missing test dependency", "dependency.dll");
    new AcadBootstrap().Initialize(); var before = AcadApp.Opens;
    AcadBootstrap.OpenAlias(); AcadBootstrap.Diagnose();
    Check(AcadApp.Opens == before, "must not open after startup failure");
    var output = AcApplication.DocumentManager.MdiActiveDocument!.Editor.Output;
    Check(output.Contains("Initialization failed") && output.Contains("Missing test dependency") && output.Contains("Initialized: False"), "actionable diagnostics");
    AcadApp.InitFailure = null; new AcadBootstrap().Initialize();
});
Test("palette errors are reported and a later invocation can recover", () => {
    AcadApp.PaletteFailure = new InvalidOperationException("test palette failure");
    var before = AcadApp.Opens; AcadBootstrap.Open();
    Check(AcadDiagnostics.Log.LastError.Contains("palette.open"), "palette failure stage");
    AcadApp.PaletteFailure = null; AcadBootstrap.OpenAlias();
    Check(AcadApp.Opens == before + 1, "retry after failure");
});
Test("no active drawing does not break error handling", () => {
    var saved = AcApplication.DocumentManager.MdiActiveDocument;
    AcApplication.DocumentManager.MdiActiveDocument = null;
    try { AcadBootstrap.Report("no.editor", new Exception("no drawing")); AcadBootstrap.Diagnose(); }
    finally { AcApplication.DocumentManager.MdiActiveDocument = saved; }
});
Test("logs include inner exceptions and timestamps in release builds", () => {
    var file = Path.Combine(root, "detail.log"); var log = new AcadDiagnosticLog(() => file);
    log.Error("initialize", new InvalidOperationException("outer", new IOException("inner")));
    var text = File.ReadAllText(file);
    Check(text.Contains("outer") && text.Contains("inner") && text.Contains("[initialize]") && text.Contains("T"), "exception chain");
});
Test("locked log reports failure and recovers without throwing", () => {
    var file = Path.Combine(root, "locked.log"); var log = new AcadDiagnosticLog(() => file);
    using (File.Open(file, FileMode.Create, FileAccess.Write, FileShare.None)) {
        log.Error("locked", new Exception("original failure"));
        Check(log.WriteFailure != "none" && log.LastError.Contains("original failure"), "preserve original error");
    }
    log.Info("retry", "write recovered"); Check(log.WriteFailure == "none", "recovery");
});
Test("invalid directory and unavailable path cannot escape logger", () => {
    var parent = Path.Combine(root, "not-a-folder"); File.WriteAllText(parent, "fixture");
    var log = new AcadDiagnosticLog(() => Path.Combine(parent, "x.log"));
    log.Error("path", new Exception("trigger")); Check(log.WriteFailure != "none", "blocked parent");
    var unavailable = new AcadDiagnosticLog(() => throw new UnauthorizedAccessException("denied"));
    unavailable.Info("path", "test"); Check(unavailable.PathDescription.Contains("denied"), "path failure");
});
Test("repeated idle failures are throttled while latest error remains visible", () => {
    var now = DateTime.UtcNow; var file = Path.Combine(root, "idle.log");
    var log = new AcadDiagnosticLog(() => file, clock: () => now);
    Check(log.Error("idle", new Exception("first"), true), "first report");
    Check(!log.Error("idle", new Exception("latest"), true), "second suppressed");
    Check(log.LastError.Contains("latest") && log.SuppressedErrors == 1, "latest retained");
    now += TimeSpan.FromSeconds(31);
    Check(log.Error("idle", new Exception("later"), true), "next interval");
    Check(File.ReadAllLines(file).Length == 2, "bounded duplicate output");
});
Test("rotation retains only active and two backup files", () => {
    var file = Path.Combine(root, "rotate.log"); var log = new AcadDiagnosticLog(() => file, 256);
    for (int i = 0; i < 20; i++) log.Info("rotation", new string('x', 160));
    Check(Directory.GetFiles(root, "rotate.log*").Length == 3, "bounded rotation");
    Check(Directory.GetFiles(root, "rotate.log*").All(p => new FileInfo(p).Length <= 256), "bounded bytes");
});
Test("concurrent writers preserve all records", () => {
    var file = Path.Combine(root, "parallel.log"); var log = new AcadDiagnosticLog(() => file);
    Parallel.For(0, 100, i => log.Info("parallel", i.ToString()));
    Check(File.ReadAllLines(file).Length == 100 && log.WriteFailure == "none", "serialized writes");
});
Test("large exception output is bounded", () => {
    var file = Path.Combine(root, "large.log"); var log = new AcadDiagnosticLog(() => file);
    log.Error("large", new Exception(new string('x', 200000)));
    Check(new FileInfo(file).Length < 18000 && File.ReadAllText(file).Contains("[truncated]"), "record bound");
});
new AcadBootstrap().Terminate();
Console.WriteLine($"PASS {passed} tests; evidence: {root}");
