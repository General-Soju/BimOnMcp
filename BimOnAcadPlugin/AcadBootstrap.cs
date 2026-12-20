using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(BimOnAcadPlugin.AcadBootstrap))]
[assembly: CommandClass(typeof(BimOnAcadPlugin.AcadBootstrap))]

namespace BimOnAcadPlugin
{
    // Keep the loader/commands independent of Shared and WPF types. Resolve them only inside guarded calls.
    public sealed class AcadBootstrap : IExtensionApplication
    {
        private static bool _initialized;

        public void Initialize()
        {
            AcadDiagnostics.Log.Info("initialize.begin", Identity());
            _initialized = Run("initialize", InitializeCore);
            if (_initialized) Message("Loaded. Use BIMON or BIMONAI to open the palette; BIMONDIAG for diagnostics.");
        }

        public void Terminate()
        {
            Run("terminate", TerminateCore);
            _initialized = false;
        }

        [CommandMethod("BIMON")]
        public static void OpenAlias() => Open();

        [CommandMethod("BIMONAI")]
        public static void Open()
        {
            if (!_initialized)
            {
                Message("Initialization failed. Run BIMONDIAG; correct the reported cause and restart AutoCAD.");
                return;
            }
            Run("palette.open", OpenCore);
        }

        [CommandMethod("BIMONDIAG")]
        public static void Diagnose()
        {
            var log = AcadDiagnostics.Log;
            // A fresh append tests whether logging currently works, without hiding the previous error.
            log.Info("diagnostics", Identity());
            Message($"{Identity()}\nInitialized: {_initialized}\nLog: {log.PathDescription}" +
                $"\nLast error: {log.LastError}\nLog write error: {log.WriteFailure}" +
                $"\nRepeated errors suppressed: {log.SuppressedErrors}");
            if (_initialized) Run("diagnostics.host", DescribeCore);
        }

        internal static bool Run(string stage, Action action)
        {
            try { action(); AcadDiagnostics.Log.Info(stage + ".ok", "Completed"); return true; }
            catch (System.Exception ex) { Report(stage, ex); return false; }
        }

        internal static void Report(string stage, System.Exception ex, bool throttle = false)
        {
            var log = AcadDiagnostics.Log;
            if (!log.Error(stage, ex, throttle)) return;
            Message($"{log.LastError}\nRun BIMONDIAG. Log: {log.PathDescription}" +
                (log.WriteFailure == "none" ? "" : $"\nLog could not be written: {log.WriteFailure}"));
        }

        // Called only from AutoCAD's lifecycle/command/Idle callbacks, never from pipe worker threads.
        internal static void Message(string text)
        {
            try { AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[BimOn] " + text + "\n"); }
            catch (System.Exception) { /* File diagnostics remain available if no editor exists. */ }
        }

        private static string Identity() => $"Plugin {typeof(AcadBootstrap).Assembly.GetName().Version}; " +
            $"PID {Environment.ProcessId}; {RuntimeInformation.FrameworkDescription}; " +
            $"DLL {typeof(AcadBootstrap).Assembly.Location}";

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void InitializeCore() => AcadApp.Initialize();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TerminateCore() => AcadApp.Terminate();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OpenCore() => AcadApp.OpenPalette();
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DescribeCore() => Message(AcadApp.DiagnosticState());
    }
}
