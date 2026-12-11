using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WinUI.Core;

internal readonly record struct DailyForecast(string DayName, int HighC, int LowC, int Code);

internal sealed record WeatherSnapshot(
    bool IsAvailable,
    string City,
    int TempC,
    int WeatherCode,
    IReadOnlyList<DailyForecast> Forecast);

/// <summary>
/// Non-blocking Open-Meteo weather service with 20-minute cache and graceful offline fallback.
/// </summary>
internal sealed class WeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    private WeatherSnapshot? _cached;
    private long _lastFetchTick;

    public async Task<WeatherSnapshot> GetAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        long now = Environment.TickCount64;
        if (!forceRefresh && _cached is { IsAvailable: true } && now - _lastFetchTick < 20 * 60 * 1000)
            return _cached;

        try
        {
            var (city, lat, lon) = await ResolveLocationAsync(cancellationToken);
            string url = string.Create(
                CultureInfo.InvariantCulture,
                $"https://api.open-meteo.com/v1/forecast?latitude={lat:0.####}&longitude={lon:0.####}&current=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5");

            using HttpResponseMessage resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            resp.EnsureSuccessStatusCode();
            await using var jsonStream = await resp.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(jsonStream, cancellationToken: cancellationToken);
            JsonElement root = doc.RootElement;
            JsonElement cur = root.GetProperty("current");
            int temp = (int)Math.Round(cur.GetProperty("temperature_2m").GetDouble());
            int code = cur.GetProperty("weather_code").GetInt32();

            JsonElement daily = root.GetProperty("daily");
            JsonElement dates = daily.GetProperty("time");
            JsonElement highs = daily.GetProperty("temperature_2m_max");
            JsonElement lows = daily.GetProperty("temperature_2m_min");
            JsonElement codes = daily.GetProperty("weather_code");

            var list = new List<DailyForecast>(4);
            int count = Math.Min(5, dates.GetArrayLength());
            for (int i = 1; i < count; i++)
            {
                DateTime dt = DateTime.Parse(dates[i].GetString()!, CultureInfo.InvariantCulture);
                string day = dt.ToString("ddd", CultureInfo.InvariantCulture);
                list.Add(new DailyForecast(
                    day,
                    (int)Math.Round(highs[i].GetDouble()),
                    (int)Math.Round(lows[i].GetDouble()),
                    codes[i].GetInt32()));
            }

            _cached = new WeatherSnapshot(true, city, temp, code, list);
            _lastFetchTick = now;
            return _cached;
        }
        catch
        {
            return _cached ?? new WeatherSnapshot(false, Loc.Shared.WeatherOffline, 0, -1, []);
        }
    }

    private static async Task<(string City, double Lat, double Lon)> ResolveLocationAsync(CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage resp = await Http.GetAsync(
                "http://ip-api.com/json/?fields=status,city,lat,lon",
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("status", out var st) && st.GetString() == "success")
            {
                return (
                    root.GetProperty("city").GetString() ?? "Local",
                    root.GetProperty("lat").GetDouble(),
                    root.GetProperty("lon").GetDouble());
            }
        }
        catch
        {
            // Fallback below
        }

        // Default to Istanbul if geo endpoint blocked
        return ("Istanbul", 41.0082, 28.9784);
    }

    public static string DescribeCode(int code) => code switch
    {
        0 => Loc.Shared.IsArabic ? "صافي" : "Clear",
        1 or 2 or 3 => Loc.Shared.IsArabic ? "غائم جزئياً" : "Partly Cloudy",
        45 or 48 => Loc.Shared.IsArabic ? "ضباب" : "Foggy",
        51 or 53 or 55 or 61 or 63 or 65 => Loc.Shared.IsArabic ? "ممطر" : "Rain",
        71 or 73 or 75 => Loc.Shared.IsArabic ? "ثلج" : "Snow",
        95 or 96 or 99 => Loc.Shared.IsArabic ? "عاصف" : "Storm",
        _ => Loc.Shared.IsArabic ? "معتدل" : "Fair"
    };
}
