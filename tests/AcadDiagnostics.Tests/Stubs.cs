// Host-independent boundary tests; these do not claim Autodesk UI/loader certification.
namespace Autodesk.AutoCAD.Runtime
{
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class ExtensionApplicationAttribute(Type type) : Attribute { public Type Type = type; }
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class CommandClassAttribute(Type type) : Attribute { public Type Type = type; }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class CommandMethodAttribute(string name) : Attribute { public string Name = name; }
    public interface IExtensionApplication { void Initialize(); void Terminate(); }
}
namespace Autodesk.AutoCAD.ApplicationServices
{
    public static class Application { public static Manager DocumentManager = new(); }
    public class Manager { public Document? MdiActiveDocument = new(); }
    public class Document { public Editor Editor = new(); }
    public class Editor
    {
        public string Output = "";
        public void WriteMessage(string text) => Output += text;
    }
}
namespace BimOnAcadPlugin
{
    public static class AcadApp
    {
        public static Exception? InitFailure, PaletteFailure;
        public static int Opens;
        public static void Initialize() { if (InitFailure != null) throw InitFailure; }
        public static void Terminate() { }
        public static void OpenPalette() { if (PaletteFailure != null) throw PaletteFailure; Opens++; }
        public static string DiagnosticState() => "stub host state";
    }
}
