using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using QRCoder;
using SkiaSharp;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Cosas del sistema operativo: abrir enlaces, portapapeles, avisos de escritorio.</summary>
public static class Shell
{
    public static void Open(string url)
    {
        try
        {
            if (!(url.StartsWith("http://") || url.StartsWith("https://"))) return; // solo enlaces web
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) Process.Start("open", url);
            else Process.Start("xdg-open", url);
        }
        catch { }
    }
}

public static class Cb
{
    public static Window? Main => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public static void Set(string text)
    {
        var cb = TopLevel.GetTopLevel(Main)?.Clipboard;
        _ = cb?.SetTextAsync(text);
    }

    public static async Task<string> GetAsync()
    {
        try
        {
            var cb = TopLevel.GetTopLevel(Main)?.Clipboard;
            return cb == null ? "" : (await cb.GetTextAsync())?.Trim() ?? "";
        }
        catch { return ""; }
    }
}

/// <summary>Avisos de escritorio: Windows (notificación del sistema vía PowerShell), macOS (osascript), Linux (notify-send).</summary>
public sealed class DesktopNotifier : INotifier
{
    public void Notify(string title, string text)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("'", "''");
                var script =
                    "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType=WindowsRuntime] > $null;" +
                    "$x=[Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02);" +
                    $"$t=$x.GetElementsByTagName('text');$t.Item(0).AppendChild($x.CreateTextNode('{Esc(title)}')) > $null;$t.Item(1).AppendChild($x.CreateTextNode('{Esc(text)}')) > $null;" +
                    "$n=[Windows.UI.Notifications.ToastNotification]::new($x);" +
                    "[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\WindowsPowerShell\\v1.0\\powershell.exe').Show($n)";
                var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
                psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-NonInteractive"); psi.ArgumentList.Add("-Command"); psi.ArgumentList.Add(script);
                Process.Start(psi);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                var psi = new ProcessStartInfo("osascript") { UseShellExecute = false };
                psi.ArgumentList.Add("-e");
                // En AppleScript la barra «\» también escapa: se duplica antes de cambiar las comillas, o un «\» final se comería la comilla de cierre.
                static string Mac(string s) => s.Replace("\\", "\\\\").Replace("\"", "'");
                psi.ArgumentList.Add($"display notification \"{Mac(text)}\" with title \"{Mac(title)}\"");
                Process.Start(psi);
            }
            else
            {
                var psi = new ProcessStartInfo("notify-send") { UseShellExecute = false };
                psi.ArgumentList.Add(title); psi.ArgumentList.Add(text);
                Process.Start(psi);
            }
        }
        catch { }
    }
}

/// <summary>Lee una imagen «clásica» (CF_DIB) directo del portapapeles de Windows, con P/Invoke.
/// Hace falta porque Avalonia, bajo .NET 8, no puede leer el formato «System.Drawing.Bitmap» del portapapeles (lo
/// intenta deserializar con BinaryFormatter, que está deshabilitado por seguridad desde .NET 8) y muchos programas
/// (capturas de pantalla, navegadores) ponen la imagen SOLO en el formato clásico, sin una copia en PNG aparte.</summary>
internal static class Win32Clipboard
{
    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr GetClipboardData(uint uFormat);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr hMem);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr hMem);
    [DllImport("kernel32.dll")] private static extern int GlobalSize(IntPtr hMem);
    private const uint CF_DIB = 8;

    /// <summary>Un .bmp completo (con la cabecera de archivo que al DIB del portapapeles le falta), o null si no hay nada así.</summary>
    public static byte[]? ReadDib()
    {
        if (!OperatingSystem.IsWindows() || !OpenClipboard(IntPtr.Zero)) return null;
        try
        {
            if (!IsClipboardFormatAvailable(CF_DIB)) return null;
            var h = GetClipboardData(CF_DIB);
            if (h == IntPtr.Zero) return null;
            var ptr = GlobalLock(h);
            if (ptr == IntPtr.Zero) return null;
            try
            {
                var size = GlobalSize(h);
                if (size < 40) return null;   // menos que una BITMAPINFOHEADER: no es un DIB de verdad
                var dib = new byte[size];
                Marshal.Copy(ptr, dib, 0, size);
                var infoHeaderSize = BitConverter.ToInt32(dib, 0);
                var biBitCount = BitConverter.ToInt16(dib, 14);
                var biCompression = BitConverter.ToInt32(dib, 16);
                var biClrUsed = BitConverter.ToInt32(dib, 32);
                var paletteEntries = biClrUsed != 0 ? biClrUsed : (biBitCount <= 8 ? 1 << biBitCount : 0);
                // BI_BITFIELDS (3): entre la cabecera y los píxeles van 3 DWORD con las máscaras de color (12 bytes) en
                // vez de paleta; es lo normal en un DIB de 16/32 bits que trae del portapapeles (biClrUsed suele venir en 0).
                var maskBytes = biCompression == 3 && biBitCount is 16 or 32 ? 12 : 0;
                var pixelOffset = 14 + infoHeaderSize + maskBytes + paletteEntries * 4;
                var bmp = new byte[14 + dib.Length];
                bmp[0] = (byte)'B'; bmp[1] = (byte)'M';
                BitConverter.GetBytes(bmp.Length).CopyTo(bmp, 2);
                BitConverter.GetBytes(pixelOffset).CopyTo(bmp, 10);
                Array.Copy(dib, 0, bmp, 14, dib.Length);
                return bmp;
            }
            finally { GlobalUnlock(h); }
        }
        finally { CloseClipboard(); }
    }
}

public static class Qr
{
    public static Bitmap? Make(string text)
    {
        try
        {
            using var gen = new QRCodeGenerator();
            using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
            var png = new PngByteQRCode(data).GetGraphic(10);
            return new Bitmap(new MemoryStream(png));
        }
        catch { return null; }
    }
}

/// <summary>Lee archivos para adjuntarlos: las fotos se reducen (JPEG, máx. 2000 px), el texto va dentro del mensaje, lo demás hasta 6 MB.</summary>
public static class AttachReader
{
    private static readonly HashSet<string> TextExt = new() { "md", "txt", "kt", "js", "ts", "py", "c", "h", "cpp", "cs", "java", "json", "csv", "html", "css", "xml", "yml", "yaml", "sh", "ps1", "esl", "n", "log", "sql", "toml", "ini" };

    public static Attachment? FromFile(string path)
    {
        try
        {
            var name = Path.GetFileName(path);
            var ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
            var bytes = File.ReadAllBytes(path);
            var mime = ext switch { "png" => "image/png", "jpg" or "jpeg" => "image/jpeg", "gif" => "image/gif", "webp" => "image/webp", "pdf" => "application/pdf", "json" => "application/json", _ => "application/octet-stream" };
            if (mime.StartsWith("image/")) return FromImageBytes(bytes, name);
            if (TextExt.Contains(ext))
            {
                if (bytes.Length > 150_000) return null;
                return new Attachment(name, "text/plain", null, System.Text.Encoding.UTF8.GetString(bytes), bytes.Length);
            }
            if (bytes.Length > 6_000_000) return null;
            return new Attachment(name, mime, $"data:{mime};base64," + Convert.ToBase64String(bytes), null, bytes.Length);
        }
        catch { return null; }
    }

    /// <summary>Igual que FromFile, pero para bytes de imagen que no vienen de un archivo (pegados del portapapeles).
    /// «name» solo se usa para el nombre que ve la persona; el archivo final siempre es JPEG.</summary>
    public static Attachment? FromImageBytes(byte[] bytes, string name)
    {
        try
        {
            using var bmp = SKBitmap.Decode(bytes);
            if (bmp == null) return null;
            var scale = Math.Min(1.0, 2000.0 / Math.Max(bmp.Width, bmp.Height));
            using var small = scale < 1 ? bmp.Resize(new SKImageInfo((int)(bmp.Width * scale), (int)(bmp.Height * scale)), SKFilterQuality.Medium) : bmp;
            using var img = SKImage.FromBitmap(small);
            using var enc = img.Encode(SKEncodedImageFormat.Jpeg, 85);
            var jpg = enc.ToArray();
            if (jpg.Length > 6_000_000) return null;
            return new Attachment(Path.GetFileNameWithoutExtension(name) + ".jpg", "image/jpeg", "data:image/jpeg;base64," + Convert.ToBase64String(jpg), null, jpg.Length);
        }
        catch { return null; }
    }
}


/// <summary>
/// Windows con «Smart App Control» puede bloquear Avalonia.Win32.Automation.dll (sin firma). Si Windows (o un lector de pantalla, el
/// dictado, etc.) pide el árbol de accesibilidad, Avalonia intenta cargarla y la app se cierra. Si de verdad no se puede cargar,
/// se responde «no tengo accesibilidad» a ese mensaje (WM_GETOBJECT) y la app sigue funcionando.
/// </summary>
public static class AutomationGuard
{
    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr CallWindowProc(IntPtr prev, IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    private static WndProcDelegate? _keep;
    private static IntPtr _previous;

    public static void Install(Window w)
    {
        if (!OperatingSystem.IsWindows()) return;
        try { System.Reflection.Assembly.Load("Avalonia.Win32.Automation"); return; } // se carga bien: no hace falta nada
        catch { }
        try
        {
            var h = w.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (h == IntPtr.Zero) return;
            _keep = (hwnd, msg, wp, lp) => msg == 0x003D /* WM_GETOBJECT */ ? IntPtr.Zero : CallWindowProc(_previous, hwnd, msg, wp, lp);
            _previous = SetWindowLongPtr(h, -4 /* GWLP_WNDPROC */, System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(_keep));
        }
        catch { }
    }
}
