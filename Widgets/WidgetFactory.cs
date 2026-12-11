using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WinUI.Core;

namespace WinUI.Widgets;

internal enum WidgetId
{
    Clock,
    Cpu,
    Ram,
    Battery,
    Storage,
    Media,
    Weather,
    Network,
    QuickControl,
    FocusTimer,
    Clipboard,
    MiniPill
}

/// <summary>
/// Metadata and factory for instantiating independent desktop widget instances.
/// </summary>
internal static class WidgetFactory
{
    public static readonly WidgetId[] AllWidgets =
    [
        WidgetId.Clock,
        WidgetId.Cpu,
        WidgetId.Ram,
        WidgetId.Battery,
        WidgetId.Storage,
        WidgetId.Media,
        WidgetId.Weather,
        WidgetId.Network,
        WidgetId.QuickControl,
        WidgetId.FocusTimer,
        WidgetId.Clipboard,
        WidgetId.MiniPill
    ];

    public static string GetLocalizedName(WidgetId id) => id switch
    {
        WidgetId.Clock => Loc.Shared.IsArabic ? "الساعة والتقويم" : "Clock & Date",
        WidgetId.Cpu => Loc.Shared.CpuTitle,
        WidgetId.Ram => Loc.Shared.RamTitle,
        WidgetId.Battery => Loc.Shared.IsArabic ? "البطارية" : "Battery",
        WidgetId.Storage => Loc.Shared.StorageTitle,
        WidgetId.Media => Loc.Shared.MediaTitle,
        WidgetId.Weather => Loc.Shared.WeatherTitle,
        WidgetId.Network => Loc.Shared.NetworkTitle,
        WidgetId.QuickControl => Loc.Shared.QuickControlTitle,
        WidgetId.FocusTimer => Loc.Shared.FocusTimerTitle,
        WidgetId.Clipboard => Loc.Shared.ClipboardTitle,
        WidgetId.MiniPill => Loc.Shared.MiniPillName,
        _ => id.ToString()
    };

    public static (int Width, int Height) GetDesktopLogicalSize(WidgetId id) => id switch
    {
        WidgetId.Clock => (448, 156),
        WidgetId.Cpu => (265, 136),
        WidgetId.Ram => (265, 160),
        WidgetId.Battery => (320, 140),
        WidgetId.Storage => (265, 146),
        WidgetId.Media => (448, 108),
        WidgetId.Weather => (320, 154),
        WidgetId.Network => (320, 134),
        WidgetId.QuickControl => (448, 164),
        WidgetId.FocusTimer => (340, 146),
        WidgetId.Clipboard => (448, 170),
        WidgetId.MiniPill => (340, 62),
        _ => (280, 140)
    };

    public static (IThemedWidget Widget, FrameworkElement Element, Action<int> TickAction) CreateDesktopInstance(
        WidgetId id,
        DispatcherQueue dispatcher,
        SystemTelemetry telemetry,
        NetworkTelemetry networkTelemetry,
        ClockStyleKind clockStyle)
    {
        switch (id)
        {
            case WidgetId.Clock:
                var clock = new ClockWidget();
                clock.SetStyle(clockStyle);
                return (clock, clock.Element, _ => clock.Update());

            case WidgetId.Cpu:
                var cpu = new CpuRingWidget();
                cpu.Update(telemetry.Sample());
                return (cpu, cpu.Element, _ => cpu.Update(telemetry.Sample()));

            case WidgetId.Ram:
                var ram = new RamMatrixWidget();
                ram.Update(telemetry.Sample());
                return (ram, ram.Element, _ => ram.Update(telemetry.Sample()));

            case WidgetId.Battery:
                var bat = new BatteryWidget();
                bat.Update(telemetry.Sample());
                return (bat, bat.Element, _ => bat.Update(telemetry.Sample()));

            case WidgetId.Storage:
                var st = new StorageWidget();
                st.Update(telemetry.Sample());
                return (st, st.Element, sec => { if (sec % 5 == 0) st.Update(telemetry.Sample()); });

            case WidgetId.Media:
                var media = new MediaWidget();
                media.RefreshAsync(dispatcher);
                return (media, media.Element, sec => { if (sec % 2 == 0) media.RefreshAsync(dispatcher); });

            case WidgetId.Weather:
                var weather = new WeatherWidget();
                weather.RefreshAsync(dispatcher);
                return (weather, weather.Element, sec => { if (sec % 600 == 0) weather.RefreshAsync(dispatcher); });

            case WidgetId.Network:
                var net = new NetworkWidget();
                net.Update(networkTelemetry.Sample());
                return (net, net.Element, _ => net.Update(networkTelemetry.Sample()));

            case WidgetId.QuickControl:
                var qc = new QuickControlWidget();
                return (qc, qc.Element, sec => { if (sec % 3 == 0) qc.RefreshVolume(); });

            case WidgetId.FocusTimer:
                var focus = new FocusTimerWidget(dispatcher);
                return (focus, focus.Element, _ => { });

            case WidgetId.Clipboard:
                var clip = new ClipboardWidget(dispatcher);
                return (clip, clip.Element, _ => { });

            case WidgetId.MiniPill:
                var pill = new MiniPillWidget();
                pill.RefreshAsync(dispatcher, telemetry.Sample());
                return (pill, pill.Element, sec => { if (sec % 2 == 0) pill.RefreshAsync(dispatcher, telemetry.Sample()); });

            default:
                throw new ArgumentOutOfRangeException(nameof(id));
        }
    }
}
