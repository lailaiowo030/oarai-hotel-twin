using System;

namespace Oarai.Environment
{
    public struct SkyPosition
    {
        /// <summary>Degrees clockwise from true north.</summary>
        public double Azimuth;
        /// <summary>Degrees above the horizon (with atmospheric refraction).</summary>
        public double Elevation;
        public double Declination;
    }

    public struct SunTimes
    {
        public DateTimeOffset Sunrise, SolarNoon, Sunset;
        public bool AlwaysUp, AlwaysDown;
    }

    /// <summary>
    /// Sun position (NOAA solar calculator algorithm, accurate to well under 0.1° for this century) and an
    /// approximate moon position and phase, for the hotel's latitude / longitude.
    /// </summary>
    public static class SolarCalculator
    {
        const double Deg = Math.PI / 180.0;

        public static double JulianDay(DateTimeOffset t) => t.UtcDateTime.Ticks / 864000000000.0 + 1721425.5;

        static double Norm360(double a) { a %= 360.0; return a < 0 ? a + 360.0 : a; }

        static void SunCore(double jd, out double decl, out double eqTimeMinutes, out double apparentLong)
        {
            double T = (jd - 2451545.0) / 36525.0;
            double L0 = Norm360(280.46646 + T * (36000.76983 + T * 0.0003032));
            double M = 357.52911 + T * (35999.05029 - 0.0001537 * T);
            double e = 0.016708634 - T * (0.000042037 + 0.0000001267 * T);
            double C = Math.Sin(M * Deg) * (1.914602 - T * (0.004817 + 0.000014 * T))
                     + Math.Sin(2 * M * Deg) * (0.019993 - 0.000101 * T)
                     + Math.Sin(3 * M * Deg) * 0.000289;
            double trueLong = L0 + C;
            double omega = 125.04 - 1934.136 * T;
            apparentLong = trueLong - 0.00569 - 0.00478 * Math.Sin(omega * Deg);
            double eps0 = 23.0 + (26.0 + (21.448 - T * (46.815 + T * (0.00059 - T * 0.001813))) / 60.0) / 60.0;
            double eps = eps0 + 0.00256 * Math.Cos(omega * Deg);
            decl = Math.Asin(Math.Sin(eps * Deg) * Math.Sin(apparentLong * Deg)) / Deg;
            double y = Math.Tan(eps * Deg / 2); y *= y;
            double eq = y * Math.Sin(2 * L0 * Deg) - 2 * e * Math.Sin(M * Deg)
                      + 4 * e * y * Math.Sin(M * Deg) * Math.Cos(2 * L0 * Deg)
                      - 0.5 * y * y * Math.Sin(4 * L0 * Deg) - 1.25 * e * e * Math.Sin(2 * M * Deg);
            eqTimeMinutes = 4.0 * eq / Deg;
        }

        public static SkyPosition Sun(DateTimeOffset time, double latitude, double longitude)
        {
            double jd = JulianDay(time);
            SunCore(jd, out var decl, out var eqTime, out _);
            double utcMinutes = time.UtcDateTime.TimeOfDay.TotalMinutes;
            double trueSolar = utcMinutes + eqTime + 4.0 * longitude;
            double hourAngle = trueSolar / 4.0 - 180.0;
            return Horizontal(hourAngle, decl, latitude, true);
        }

        static SkyPosition Horizontal(double hourAngleDeg, double declDeg, double latDeg, bool refraction)
        {
            double ha = hourAngleDeg * Deg, d = declDeg * Deg, lat = latDeg * Deg;
            double cosZ = Math.Sin(lat) * Math.Sin(d) + Math.Cos(lat) * Math.Cos(d) * Math.Cos(ha);
            cosZ = Math.Max(-1.0, Math.Min(1.0, cosZ));
            double elev = 90.0 - Math.Acos(cosZ) / Deg;
            double az = Math.Atan2(Math.Sin(ha), Math.Cos(ha) * Math.Sin(lat) - Math.Tan(d) * Math.Cos(lat)) / Deg + 180.0;
            if (refraction) elev += Refraction(elev);
            return new SkyPosition { Azimuth = Norm360(az), Elevation = elev, Declination = declDeg };
        }

        /// <summary>Atmospheric refraction in degrees (NOAA approximation).</summary>
        static double Refraction(double elev)
        {
            if (elev > 85.0) return 0.0;
            double te = Math.Tan(elev * Deg);
            double r;
            if (elev > 5.0) r = 58.1 / te - 0.07 / (te * te * te) + 0.000086 / Math.Pow(te, 5);
            else if (elev > -0.575) r = 1735.0 + elev * (-518.2 + elev * (103.4 + elev * (-12.79 + elev * 0.711)));
            else r = -20.772 / te;
            return r / 3600.0;
        }

        /// <summary>Sunrise, solar noon and sunset on the given local date (offset = the hotel's UTC offset).</summary>
        public static SunTimes Times(DateTime localDate, TimeSpan utcOffset, double latitude, double longitude)
        {
            var noonGuess = new DateTimeOffset(localDate.Year, localDate.Month, localDate.Day, 12, 0, 0, utcOffset);
            SunCore(JulianDay(noonGuess), out var decl, out var eqTime, out _);
            double noonUtcMinutes = 720.0 - 4.0 * longitude - eqTime;
            var midnightUtc = new DateTimeOffset(localDate.Year, localDate.Month, localDate.Day, 0, 0, 0, utcOffset).ToUniversalTime();
            var result = new SunTimes { SolarNoon = UtcFromMinutes(midnightUtc, noonUtcMinutes).ToOffset(utcOffset) };
            double cosH = (Math.Cos(90.833 * Deg) / (Math.Cos(latitude * Deg) * Math.Cos(decl * Deg))) - Math.Tan(latitude * Deg) * Math.Tan(decl * Deg);
            if (cosH > 1) { result.AlwaysDown = true; return result; }
            if (cosH < -1) { result.AlwaysUp = true; return result; }
            double H = Math.Acos(cosH) / Deg;
            result.Sunrise = UtcFromMinutes(midnightUtc, noonUtcMinutes - 4.0 * H).ToOffset(utcOffset);
            result.Sunset = UtcFromMinutes(midnightUtc, noonUtcMinutes + 4.0 * H).ToOffset(utcOffset);
            return result;
        }

        static DateTimeOffset UtcFromMinutes(DateTimeOffset localMidnightUtc, double utcMinutesOfDay)
        {
            // utcMinutesOfDay is measured from 00:00 UTC of the UTC date of local noon; anchor on that date.
            var localNoonUtc = localMidnightUtc.AddHours(12);
            var utcDate = new DateTimeOffset(localNoonUtc.UtcDateTime.Date, TimeSpan.Zero);
            return utcDate.AddMinutes(utcMinutesOfDay);
        }

        /// <summary>Approximate moon position (about 1°) and illuminated fraction 0–1.</summary>
        public static SkyPosition Moon(DateTimeOffset time, double latitude, double longitude, out double illumination)
        {
            double jd = JulianDay(time);
            double d = jd - 2451545.0;
            double L = Norm360(218.316 + 13.176396 * d);
            double M = Norm360(134.963 + 13.064993 * d);
            double F = Norm360(93.272 + 13.229350 * d);
            double lon = L + 6.289 * Math.Sin(M * Deg);
            double lat = 5.128 * Math.Sin(F * Deg);
            double eps = 23.439 - 0.0000004 * d;
            double sinDec = Math.Sin(lat * Deg) * Math.Cos(eps * Deg) + Math.Cos(lat * Deg) * Math.Sin(eps * Deg) * Math.Sin(lon * Deg);
            double dec = Math.Asin(sinDec) / Deg;
            double ra = Math.Atan2(Math.Sin(lon * Deg) * Math.Cos(eps * Deg) - Math.Tan(lat * Deg) * Math.Sin(eps * Deg), Math.Cos(lon * Deg)) / Deg;
            double gmst = Norm360(280.46061837 + 360.98564736629 * d);
            double lst = Norm360(gmst + longitude);
            double ha = Norm360(lst - ra);
            if (ha > 180) ha -= 360;
            SunCore(jd, out _, out _, out var sunLong);
            double elong = Math.Acos(Math.Cos((lon - sunLong) * Deg) * Math.Cos(lat * Deg)) / Deg;
            illumination = (1.0 - Math.Cos(elong * Deg)) * 0.5;
            return Horizontal(ha, dec, latitude, true);
        }
    }
}
