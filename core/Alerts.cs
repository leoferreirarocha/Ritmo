using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using static Ritmo.Data;

namespace Ritmo
{
    // Unpackaged desktop toasts use a per-user Start menu shortcut with a stable AppUserModelID.
    public static class Alerts
    {
        const string AppId="Ritmo.Desktop.Routine";
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }
        [StructLayout(LayoutKind.Sequential, Pack=4)]
        struct PropertyKey { public Guid format; public uint id; }
        [StructLayout(LayoutKind.Explicit,Size=24)]
        struct Value
        {
            [FieldOffset(0)] public ushort type;
            [FieldOffset(8)] public IntPtr text;
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index,out PropertyKey key);
            void GetValue(ref PropertyKey key,out Value value);
            void SetValue(ref PropertyKey key,ref Value value);
            void Commit();
        }
        static void Register()
        {
            string exe=typeof(Alerts).Assembly.Location;
            string programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string path=Path.Combine(programs,"Ritmo Desktop.lnk");
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic shortcut=shell.CreateShortcut(path);
            if (File.Exists(path) && shortcut.Description=="Ritmo desktop notifications" &&
                string.Equals(shortcut.TargetPath,exe,StringComparison.OrdinalIgnoreCase)) return;
            Need(!File.Exists(path) || shortcut.Description=="Ritmo desktop notifications",
                L("There is already a different Ritmo Desktop shortcut.","Já existe outro atalho Ritmo Desktop."));
            shortcut.TargetPath=exe;
            shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
            shortcut.Description="Ritmo desktop notifications";
            shortcut.Save();
            var link=new ShellLink();
            var file=(IPersistFile)link;
            file.Load(path,2);
            var store=(IPropertyStore)link;
            var key=new PropertyKey {format=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),id=5};
            var value=new Value {type=31,text=Marshal.StringToCoTaskMemUni(AppId)};
            try {store.SetValue(ref key,ref value);store.Commit();file.Save(path,true);}
            finally {Marshal.FreeCoTaskMem(value.text);}
        }
        static void Show(string title,string body,bool quiet=false)
        {
            Register();
            var doc=new XmlDocument();
            doc.LoadXml("<toast><visual><binding template='ToastGeneric'><text/><text/></binding></visual></toast>");
            var nodes=doc.GetElementsByTagName("text");
            nodes[0].InnerText=title;
            nodes[1].InnerText=body;
            var toast=new ToastNotification(doc) {Tag=quiet?"verify":"routine",Group="Ritmo",SuppressPopup=quiet};
            var notifier=ToastNotificationManager.CreateToastNotifier(AppId);
            try
            {
                Need(notifier.Setting==NotificationSetting.Enabled,
                    L("Allow notifications for Ritmo in Windows Settings.","Permita notificações do Ritmo nas Configurações do Windows."));
            }
            catch(Exception e) when ((uint)e.HResult==0x80070490)
            {
                // Windows can create the notification settings entry only after the first Show.
            }
            notifier.Show(toast);
        }
        public static void Test(bool quiet=false) => Show(L("Ritmo • Test","Ritmo • Teste"),
            L("Success notifications are ready.","Os avisos de sucesso estão prontos."),quiet);
        public static void OnSuccess(Report row)
        {
            if (!Preferences.Current.notify || row.error!=null || row.sync=="pending" || row.pending!=0) return;
            string body=Path.GetFileName(row.path)+" · "+row.created+L(" new · "," novos · ")+row.existing+
                L(" existing. "," existentes. ")+(row.sync=="sent" ? L("GitHub synced.","GitHub sincronizado.") :
                L("Saved locally.","Salvos localmente."));
            try {Show(L("Routine complete","Rotina concluída"),body);row.notification="sent";}
            catch(Exception ex) {row.notification=ex.Message;}
        }
    }
}
