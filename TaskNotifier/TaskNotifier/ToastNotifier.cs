using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using TaskNotifier.Core;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace TaskNotifier;

/// <summary>Notifiche Windows (toast) per task nuovi, chiusi e commenti nuovi.</summary>
public static class ToastNotifier
{
    /// <summary>Identificatore dell'app per Windows: senza di lui le toast di un'app non impacchettata non compaiono.</summary>
    public const string AppId = "TaskNotifier.App";

    private const string ShortcutName = "Task Gitea.lnk";

    [DllImport("shell32.dll")]
    private static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string appId);

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr pbc, int flags, ref Guid riid, out IPropertyStore store);

    /// <summary>Registra l'AppUserModelID e crea il collegamento nel menu Start. Va chiamato all'avvio.</summary>
    public static void Initialize()
    {
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppId))
            {
                key.SetValue("DisplayName", "Task Gitea");
                key.SetValue("ShowInSettings", 1, RegistryValueKind.DWord);
            }
            SetCurrentProcessExplicitAppUserModelID(AppId);
            EnsureStartMenuShortcut();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Registrazione AppUserModelID fallita: {ex.Message}");
        }
    }

    /// <summary>Crea (o aggiorna) il collegamento nel menu Start con l'AppUserModelID impostato.</summary>
    private static void EnsureStartMenuShortcut()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ShortcutName);

        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = Environment.ProcessPath;
        link.WorkingDirectory = AppContext.BaseDirectory;
        link.Save();

        var iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); // IPropertyStore
        int hr = SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0x2 /* GPS_READWRITE */, ref iid, out var store);
        Marshal.ThrowExceptionForHR(hr);
        try
        {
            var key = new PROPERTYKEY
            {
                fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), // System.AppUserModel.ID
                pid = 5
            };
            var value = new PROPVARIANT { vt = 31 /* VT_LPWSTR */, p = Marshal.StringToCoTaskMemUni(AppId) };
            try
            {
                Marshal.ThrowExceptionForHR(store.SetValue(ref key, ref value));
                Marshal.ThrowExceptionForHR(store.Commit());
            }
            finally
            {
                Marshal.FreeCoTaskMem(value.p);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    /// <summary>
    /// Mostra una notifica nello stile dell'app: logo rotondo, titolo in grassetto, due righe di dettaglio.
    /// headline = tipo di evento, title = contenuto principale, subtitle = riferimento (numero e repository).
    /// </summary>
    public static void Show(string headline, string title, string subtitle)
    {
        try
        {
            var xml = "<toast><visual><binding template=\"ToastGeneric\">"
                    + $"<text>{SecurityElement.Escape(headline)}</text>"
                    + $"<text>{SecurityElement.Escape(title)}</text>"
                    + $"<text hint-style=\"captionSubtle\">{SecurityElement.Escape(subtitle)}</text>"
                    + "</binding></visual></toast>";

            var doc = new XmlDocument();
            doc.LoadXml(xml);
            ToastNotificationManager.CreateToastNotifier(AppId).Show(new ToastNotification(doc));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Toast fallito per {title}: {ex.Message}");
        }
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        int GetCount(out uint count);
        int GetAt(uint index, out PROPERTYKEY key);
        int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        int Commit();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPVARIANT
    {
        public ushort vt;
        public ushort r1, r2, r3;
        public IntPtr p;
        public IntPtr pad;
    }
}
