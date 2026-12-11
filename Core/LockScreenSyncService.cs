using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.System.UserProfile;
using WinUI.Theming;

namespace WinUI.Core;

/// <summary>
/// Renders a sleek Nasseq Liquid-Glass clock, date, and weather card onto the user's wallpaper
/// and syncs it as the Windows Win+L Lock Screen background cleanly.
/// </summary>
internal static class LockScreenSyncService
{
    private static readonly string OutputPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Nasseq", "lockscreen-sync.png");

    public static async Task<bool> SyncNowAsync(WeatherSnapshot? weather = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath)!);
            RenderLockScreenComposite(weather);

            StorageFile file = await StorageFile.GetFileFromPathAsync(OutputPath);
            await LockScreen.SetImageFileAsync(file);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void RenderLockScreenComposite(WeatherSnapshot? weather)
    {
        const int w = 1920;
        const int h = 1080;

        using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        string wp = DesktopPresetService.GetCurrentWindowsWallpaper();
        if (!string.IsNullOrWhiteSpace(wp) && File.Exists(wp))
        {
            try
            {
                using var bgImg = Image.FromFile(wp);
                g.DrawImage(bgImg, 0, 0, w, h);
                using var dim = new SolidBrush(Color.FromArgb(72, 10, 12, 18));
                g.FillRectangle(dim, 0, 0, w, h);
            }
            catch
            {
                DrawFallbackBackdrop(g, w, h);
            }
        }
        else
        {
            DrawFallbackBackdrop(g, w, h);
        }

        GlassTheme theme = ThemeManager.Shared.Current;
        Color accent = Color.FromArgb(255, theme.Accent.R, theme.Accent.G, theme.Accent.B);

        // Center frosted glass widget card
        var cardRect = new RectangleF(620, 290, 680, 320);
        using (var cardPath = RoundedRect(cardRect, 36))
        {
            using var cardBrush = new LinearGradientBrush(
                new PointF(cardRect.Left, cardRect.Top),
                new PointF(cardRect.Right, cardRect.Bottom),
                Color.FromArgb(165, 22, 24, 34),
                Color.FromArgb(135, 14, 16, 24));
            g.FillPath(cardBrush, cardPath);

            using var borderPen = new Pen(Color.FromArgb(145, accent.R, accent.G, accent.B), 2.5f);
            g.DrawPath(borderPen, cardPath);
        }

        DateTime now = DateTime.Now;
        string timeStr = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        string dateStr = now.ToString("dddd, dd MMM yyyy", Loc.Shared.IsArabic ? new CultureInfo("ar-SA") : CultureInfo.InvariantCulture);

        using var timeFont = new Font("Segoe UI", 92, FontStyle.Bold, GraphicsUnit.Pixel);
        using var dateFont = new Font("Segoe UI", 28, FontStyle.Regular, GraphicsUnit.Pixel);
        using var subFont = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel);

        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var whiteBrush = new SolidBrush(Color.White);
        using var subBrush = new SolidBrush(Color.FromArgb(225, 230, 242));
        using var accentBrush = new SolidBrush(accent);

        g.DrawString(timeStr, timeFont, whiteBrush, new RectangleF(620, 320, 680, 120), sfCenter);
        g.DrawString(dateStr, dateFont, subBrush, new RectangleF(620, 446, 680, 48), sfCenter);

        string bottomText = weather is { IsAvailable: true }
            ? $"{Loc.Shared.BrandName}  ·  {weather.City} {weather.TempC}°C ({WeatherService.DescribeCode(weather.WeatherCode)})"
            : $"{Loc.Shared.BrandName}  ·  {Loc.Shared.AppSubtitle}";
        g.DrawString(bottomText, subFont, accentBrush, new RectangleF(620, 514, 680, 48), sfCenter);

        bmp.Save(OutputPath, ImageFormat.Png);
    }

    private static void DrawFallbackBackdrop(Graphics g, int w, int h)
    {
        using var brush = new LinearGradientBrush(
            new Point(0, 0), new Point(w, h),
            Color.FromArgb(16, 16, 26), Color.FromArgb(26, 18, 36));
        g.FillRectangle(brush, 0, 0, w, h);
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
