using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace WinUI.Controls;

/// <summary>
/// Crisp Lucide/Feather-inspired vector SVG Path icons rendered natively with rounded caps.
/// </summary>
internal static class VectorIcons
{
    public static FrameworkElement Settings(double size = 15) => Build(size, 1.75,
        "M12 15 A3 3 0 1 0 12 9 A3 3 0 1 0 12 15 Z",
        "M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1Z");

    public static FrameworkElement Pin(double size = 14) => Build(size, 1.8,
        "M12 17v5",
        "M9 10.76a2 2 0 0 1-1.11 1.79l-1.78.9A2 2 0 0 0 5 15.24V16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-.76a2 2 0 0 0-1.11-1.79l-1.78-.9A2 2 0 0 1 15 10.76V7a1 1 0 0 1 1-1 2 2 0 0 0 0-4H8a2 2 0 0 0 0 4 1 1 0 0 1 1 1z");

    public static FrameworkElement Minimize(double size = 14) => Build(size, 2.0, "M5 12h14");
    public static FrameworkElement Close(double size = 14) => Build(size, 2.0, "M18 6L6 18", "M6 6l12 12");

    public static FrameworkElement Switcher(double size = 16) => Build(size, 1.8,
        "M4 7a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2z",
        "M16 9h2a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2h-7a2 2 0 0 1-2-2v-2");

    public static FrameworkElement Globe(double size = 15) => Build(size, 1.75,
        "M12 22 A10 10 0 1 0 12 2 A10 10 0 1 0 12 22 Z",
        "M2 12h20",
        "M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z");

    public static FrameworkElement Play(double size = 15) => Build(size, 2.0, "M7 4l13 8-13 8V4z");
    public static FrameworkElement Pause(double size = 15) => Build(size, 2.2, "M9 5v14", "M15 5v14");
    public static FrameworkElement PrevTrack(double size = 14) => Build(size, 1.9, "M19 20L9 12l10-8v16z", "M5 19V5");
    public static FrameworkElement NextTrack(double size = 14) => Build(size, 1.9, "M5 4l10 8-10 8V4z", "M19 5v14");
    public static FrameworkElement MusicNote(double size = 18) => Build(size, 1.8,
        "M9 18V5l12-2v13",
        "M6 21 A3 3 0 1 0 6 15 A3 3 0 1 0 6 21 Z",
        "M18 19 A3 3 0 1 0 18 13 A3 3 0 1 0 18 19 Z");

    public static FrameworkElement CloudSun(double size = 20) => Build(size, 1.8,
        "M12 2v2", "M4.93 4.93l1.41 1.41", "M20 12h2", "M19.07 4.93l-1.41 1.41",
        "M15.947 12.65a4 4 0 0 0-5.925-4.128",
        "M13 22H7a5 5 0 1 1 4.9-6H13a3 3 0 0 1 0 6z");

    public static FrameworkElement Wifi(double size = 14) => Build(size, 1.85,
        "M5 13a10 10 0 0 1 14 0", "M8.5 16.5a5 5 0 0 1 7 0", "M2 8.82a15 15 0 0 1 20 0", "M12 20h.01");

    public static FrameworkElement Bluetooth(double size = 14) => Build(size, 1.85,
        "M7 7l10 10-5 5V2l5 5L7 17");

    public static FrameworkElement Volume(double size = 15) => Build(size, 1.85,
        "M11 5L6 9H2v6h4l5 4V5z", "M15.54 8.46a5 5 0 0 1 0 7.07", "M19.07 4.93a10 10 0 0 1 0 14.14");

    public static FrameworkElement VolumeMute(double size = 15) => Build(size, 1.85,
        "M11 5L6 9H2v6h4l5 4V5z", "M22 9l-6 6", "M16 9l6 6");

    public static FrameworkElement Keyboard(double size = 14) => Build(size, 1.8,
        "M4 5h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2z",
        "M6 9h.01", "M10 9h.01", "M14 9h.01", "M18 9h.01", "M8 13h8");

    public static FrameworkElement Sliders(double size = 14) => Build(size, 1.8,
        "M4 21v-7", "M4 10V3", "M12 21v-9", "M12 8V3", "M20 21v-5", "M20 12V3",
        "M1 14h6", "M9 8h6", "M17 16h6");

    public static FrameworkElement LayoutGrid(double size = 14) => Build(size, 1.8,
        "M3 3h7v7H3z", "M14 3h7v7h-7z", "M14 14h7v7h-7z", "M3 14h7v7H3z");

    public static FrameworkElement Mic(double size = 15) => Build(size, 1.85,
        "M12 2a3 3 0 0 0-3 3v7a3 3 0 0 0 6 0V5a3 3 0 0 0-3-3z",
        "M19 10v2a7 7 0 0 1-14 0v-2",
        "M12 19v3");

    public static FrameworkElement MicOff(double size = 15) => Build(size, 1.85,
        "M2 2l20 20",
        "M18.89 13.23A7.12 7.12 0 0 0 19 12v-2",
        "M5 10v2a7 7 0 0 0 12 5",
        "M15 9.34V5a3 3 0 0 0-5.68-1.33",
        "M9 9v3a3 3 0 0 0 5.12 2.12",
        "M12 19v3");

    public static FrameworkElement Download(double size = 15) => Build(size, 1.85,
        "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4",
        "M7 10l5 5 5-5",
        "M12 15V3");

    public static FrameworkElement Refresh(double size = 14) => Build(size, 1.85,
        "M21 12a9 9 0 0 0-9-9 9.75 9.75 0 0 0-6.74 2.74L3 8",
        "M3 3v5h5",
        "M3 12a9 9 0 0 0 9 9 9.75 9.75 0 0 0 6.74-2.74L21 16",
        "M16 16h5v5");

    public static FrameworkElement Trash(double size = 15) => Build(size, 1.85,
        "M3 6h18",
        "M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6",
        "M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2",
        "M10 11v6",
        "M14 11v6");

    /// <summary>
    /// Official Nasseq interlocking ribbon mark matching Assets/Branding/nasseq-icon.svg.
    /// </summary>
    public static FrameworkElement NasseqMark(double size = 24)
    {
        const string ribbonPath = "M21 67V32a6 6 0 0 1 6-6h10.5a5 5 0 0 1 3.6 1.5L59 45.4V54L36 31v33a5 5 0 0 1-5 5h-8a2 2 0 0 1-2-2Z";
        var canvas = new Canvas { Width = 96, Height = 96 };
        canvas.Children.Add(new Border
        {
            Width = 96,
            Height = 96,
            CornerRadius = new CornerRadius(22),
            Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 0x21, 0x19, 0x36))
        });
        canvas.Children.Add(new Path
        {
            Fill = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 0xE5, 0xDD, 0xFF)),
            Data = ParsePath(ribbonPath)
        });
        canvas.Children.Add(new Path
        {
            Fill = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 0xB6, 0xA2, 0xF5)),
            Data = ParsePath(ribbonPath),
            RenderTransform = new RotateTransform { CenterX = 48, CenterY = 48, Angle = 180 }
        });

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = canvas
        };
    }

    public static void SetStroke(FrameworkElement iconRoot, Brush brush)
    {
        if (iconRoot is Viewbox vb && vb.Child is Canvas canvas)
        {
            foreach (UIElement child in canvas.Children)
            {
                if (child is Path p)
                    p.Stroke = brush;
            }
        }
    }

    private static FrameworkElement Build(double size, double strokeWidth, params string[] pathDataList)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        foreach (string data in pathDataList)
        {
            var path = new Path
            {
                StrokeThickness = strokeWidth,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Data = ParsePath(data)
            };
            canvas.Children.Add(path);
        }

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = canvas
        };
    }

    private static Geometry ParsePath(string data) =>
        (Geometry)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            $"<Geometry xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">{data}</Geometry>");
}
