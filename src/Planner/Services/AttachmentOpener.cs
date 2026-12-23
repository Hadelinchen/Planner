using System.Diagnostics;

namespace Planner.Services;

public static class AttachmentOpener
{
    public static void OpenLink(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Der Link ist ungültig.", nameof(url));
        }

        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    public static void OpenFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Die Anhangsdatei wurde nicht gefunden.", path);
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
