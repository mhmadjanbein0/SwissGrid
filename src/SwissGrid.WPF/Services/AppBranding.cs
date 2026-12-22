using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SwissGrid.WPF.Services;

/// <summary>
/// Name, tagline and logo of the application. The logo is read from Assets/swissgrid.png
/// (and the window icon from Assets/swissgrid.ico). If a file is missing, the program still
/// runs and shows a chess-knight sign instead.
/// </summary>
public static class AppBranding
{
    public const string Name = "SwissGrid";

    /// <summary>Who made the program, shown small at the bottom of the menu.</summary>
    public const string CreditTitle = "Lebanese University";

    public const string CreditSubtitle = "Made by Faculty of Engineering students";

    public const string Tagline = "Chess tournament manager";

    public static string Version
    {
        get
        {
            Version? version = Assembly.GetExecutingAssembly().GetName().Version;
            return version == null ? string.Empty : $"Version {version.ToString(version.Build > 0 ? 3 : 2)}";
        }
    }

    public static ImageSource? Logo { get; } = TryLoad("Assets/swissgrid.png");

    /// <summary>
    /// Loaded as a BitmapFrame (not a BitmapImage) so that every size inside the .ico is kept and
    /// Windows uses the 16/24/32 px knight in the title bar and taskbar instead of shrinking the 256 px logo.
    /// </summary>
    public static ImageSource? WindowIcon { get; } = TryLoadIcon("Assets/swissgrid.ico") ?? Logo;

    private static ImageSource? TryLoadIcon(string path)
    {
        try
        {
            var uri = new Uri($"pack://application:,,,/{path}", UriKind.Absolute);
            if (Application.GetResourceStream(uri) == null)
            {
                return null;
            }

            BitmapFrame frame = BitmapFrame.Create(uri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            frame.Freeze();
            return frame;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }

    public static bool HasLogo => Logo != null;

    public static bool HasNoLogo => Logo == null;

    private static ImageSource? TryLoad(string path)
    {
        try
        {
            var uri = new Uri($"pack://application:,,,/{path}", UriKind.Absolute);
            if (Application.GetResourceStream(uri) == null)
            {
                return null;
            }

            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = uri;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException)
        {
            return null; // resource not included in this build
        }
    }
}
