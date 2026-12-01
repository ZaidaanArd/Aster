using System.Windows.Threading;

namespace DynamicIsland.Services;

public sealed record PrayerTime(string Name, DateTime Time);

/// <summary>
/// Computes daily prayer times locally (standard PrayTimes astronomy) with Kemenag RI parameters:
/// Fajr 20°, Isha 18°, Asr Shafi'i (shadow factor 1), and a 2-minute ihtiyat safety margin.
/// No network: only the saved latitude/longitude are used.
/// </summary>
public sealed class PrayerTimesService : IDisposable
{
    private const double FajrAngle = 20.0;
    private const double IshaAngle = 18.0;
    private const double RiseSetAngle = 0.833;
    private const double IhtiyatMinutes = 2.0;

    private readonly SettingsService _settings;
    private readonly DispatcherTimer _timer;
    private readonly HashSet<DateTime> _announced = new();
    private List<PrayerTime> _today = new();
    private List<PrayerTime> _tomorrow = new();
    private DateTime _computedFor = DateTime.MinValue;

    public event Action? Changed;
    public event Action<PrayerTime>? PrayerArrived;

    public IReadOnlyList<PrayerTime> Today => _today;

    public PrayerTimesService(SettingsService settings)
    {
        _settings = settings;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _timer.Tick += (_, _) => Check();
    }

    public bool IsActive => _settings.Current.PrayerTimes && _settings.Current.HasLocation;

    public void Start()
    {
        Recompute(force: true);
        _timer.Start();
    }

    /// <summary>Call after the location or toggle changes.</summary>
    public void Recompute(bool force = false)
    {
        var today = DateTime.Today;
        if (!force && _computedFor == today)
        {
            return;
        }

        _computedFor = today;
        if (!IsActive)
        {
            _today = new List<PrayerTime>();
            _tomorrow = new List<PrayerTime>();
        }
        else
        {
            var lat = _settings.Current.Latitude!.Value;
            var lon = _settings.Current.Longitude!.Value;
            _today = Compute(today, lat, lon, ResolveOffset(today));
            _tomorrow = Compute(today.AddDays(1), lat, lon, ResolveOffset(today.AddDays(1)));
        }

        Changed?.Invoke();
    }

    /// <summary>The next of the five daily prayers (sunrise excluded).</summary>
    public PrayerTime? Next(DateTime now)
    {
        if (!IsActive)
        {
            return null;
        }

        return _today.Concat(_tomorrow).FirstOrDefault(p => p.Time > now);
    }

    private void Check()
    {
        Recompute();
        if (!IsActive)
        {
            return;
        }

        var now = DateTime.Now;
        foreach (var prayer in _today)
        {
            var since = now - prayer.Time;
            if (since >= TimeSpan.Zero && since < TimeSpan.FromMinutes(2) && _announced.Add(prayer.Time))
            {
                PrayerArrived?.Invoke(prayer);
            }
        }

        Changed?.Invoke();
    }

    private double ResolveOffset(DateTime date)
    {
        var zoneId = _settings.Current.TimeZone;
        try
        {
            if (!string.IsNullOrWhiteSpace(zoneId))
            {
                return TimeZoneInfo.FindSystemTimeZoneById(zoneId).GetUtcOffset(date).TotalHours;
            }
        }
        catch
        {
            // Fall back to this PC's zone.
        }

        return TimeZoneInfo.Local.GetUtcOffset(date).TotalHours;
    }

    // ───────────────────────── Astronomy (PrayTimes.org) ─────────────────────────

    internal static List<PrayerTime> Compute(DateTime date, double lat, double lon, double timeZone)
    {
        var jDate = JulianDate(date.Year, date.Month, date.Day) - lon / (15.0 * 24.0);

        // Initial guesses as day portions, refined once with the sun position at each time.
        double fajr = 5 / 24.0, sunrise = 6 / 24.0, dhuhr = 12 / 24.0, asr = 13 / 24.0, sunset = 18 / 24.0, isha = 18 / 24.0;
        for (var i = 0; i < 2; i++)
        {
            fajr = SunAngleTime(jDate, lat, FajrAngle, fajr, ccw: true) / 24.0;
            sunrise = SunAngleTime(jDate, lat, RiseSetAngle, sunrise, ccw: true) / 24.0;
            dhuhr = MidDay(jDate, dhuhr) / 24.0;
            asr = AsrTime(jDate, lat, 1, asr) / 24.0;
            sunset = SunAngleTime(jDate, lat, RiseSetAngle, sunset, ccw: false) / 24.0;
            isha = SunAngleTime(jDate, lat, IshaAngle, isha, ccw: false) / 24.0;
        }

        var shift = timeZone - lon / 15.0;
        DateTime At(double dayPortion, double minutes) =>
            date.Date.AddHours(dayPortion * 24.0 + shift).AddMinutes(minutes);

        return new List<PrayerTime>
        {
            new("Subuh", At(fajr, IhtiyatMinutes)),
            new("Dzuhur", At(dhuhr, IhtiyatMinutes)),
            new("Ashar", At(asr, IhtiyatMinutes)),
            new("Maghrib", At(sunset, IhtiyatMinutes)),
            new("Isya", At(isha, IhtiyatMinutes))
        };
    }

    private static double JulianDate(int year, int month, int day)
    {
        if (month <= 2)
        {
            year -= 1;
            month += 12;
        }

        var a = Math.Floor(year / 100.0);
        var b = 2 - a + Math.Floor(a / 4.0);
        return Math.Floor(365.25 * (year + 4716)) + Math.Floor(30.6001 * (month + 1)) + day + b - 1524.5;
    }

    private static (double Declination, double Equation) SunPosition(double jd)
    {
        var d = jd - 2451545.0;
        var g = FixAngle(357.529 + 0.98560028 * d);
        var q = FixAngle(280.459 + 0.98564736 * d);
        var l = FixAngle(q + 1.915 * DSin(g) + 0.020 * DSin(2 * g));
        var e = 23.439 - 0.00000036 * d;
        var ra = DArcTan2(DCos(e) * DSin(l), DCos(l)) / 15.0;
        var eqt = q / 15.0 - FixHour(ra);
        var decl = DArcSin(DSin(e) * DSin(l));
        return (decl, eqt);
    }

    private static double MidDay(double jDate, double time)
    {
        var eqt = SunPosition(jDate + time).Equation;
        return FixHour(12 - eqt);
    }

    private static double SunAngleTime(double jDate, double lat, double angle, double time, bool ccw)
    {
        var decl = SunPosition(jDate + time).Declination;
        var noon = MidDay(jDate, time);
        var cos = (-DSin(angle) - DSin(decl) * DSin(lat)) / (DCos(decl) * DCos(lat));
        var t = DArcCos(Math.Clamp(cos, -1, 1)) / 15.0;
        return noon + (ccw ? -t : t);
    }

    private static double AsrTime(double jDate, double lat, double factor, double time)
    {
        var decl = SunPosition(jDate + time).Declination;
        var angle = -DArcCot(factor + DTan(Math.Abs(lat - decl)));
        return SunAngleTime(jDate, lat, angle, time, ccw: false);
    }

    private static double Rad(double d) => d * Math.PI / 180.0;
    private static double Deg(double r) => r * 180.0 / Math.PI;
    private static double DSin(double d) => Math.Sin(Rad(d));
    private static double DCos(double d) => Math.Cos(Rad(d));
    private static double DTan(double d) => Math.Tan(Rad(d));
    private static double DArcSin(double x) => Deg(Math.Asin(x));
    private static double DArcCos(double x) => Deg(Math.Acos(x));
    private static double DArcTan2(double y, double x) => Deg(Math.Atan2(y, x));
    private static double DArcCot(double x) => Deg(Math.Atan(1 / x));
    private static double FixAngle(double a) => a - 360.0 * Math.Floor(a / 360.0);
    private static double FixHour(double a) => a - 24.0 * Math.Floor(a / 24.0);

    public void Dispose() => _timer.Stop();
}
