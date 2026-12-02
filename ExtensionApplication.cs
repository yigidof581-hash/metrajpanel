// NETLOAD giriş noktası — AutoCAD "NETLOAD" ile bu dll yüklenince çalışır.
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;

namespace MetrajPanel
{
    public sealed class ExtensionApplication : IExtensionApplication
    {
        public void Initialize() { }
        public void Terminate() { }
    }
}