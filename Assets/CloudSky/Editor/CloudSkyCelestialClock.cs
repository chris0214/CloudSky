using System;
using CosineKitty;
using UnityEngine;

namespace CloudSky.Editor
{
    public static class CloudSkyCelestialClock
    {
        public sealed class Frame
        {
            public DateTime Utc;
            public Vector3 Sun, Moon, MoonNorth;
            public Matrix4x4 EquatorialToWorld;
        }

        private static string cachedKey;
        private static Frame cachedFrame;

        public static Vector3Int Calendar(CloudSkyProfile profile)
        {
            int year = Mathf.Clamp(profile.CalendarYear, 1900, 2100);
            int month = Mathf.Clamp(profile.CalendarMonth, 1, 12);
            return new Vector3Int(year, month,
                Mathf.Clamp(profile.CalendarDay, 1, DateTime.DaysInMonth(year, month)));
        }

        public static Vector3Int AdvanceCalendar(Vector3Int calendar, int days)
        {
            DateTime date = new DateTime(calendar.x, calendar.y, calendar.z).AddDays(days);
            return new Vector3Int(date.Year, date.Month, date.Day);
        }

        public static DateTime GetUtc(CloudSkyProfile profile)
        {
            int year = Mathf.Clamp(profile.CalendarYear, 1900, 2100);
            int month = Mathf.Clamp(profile.CalendarMonth, 1, 12);
            int day = Mathf.Clamp(profile.CalendarDay, 1, DateTime.DaysInMonth(year, month));
            return new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc)
                .AddHours(Mathf.Clamp(profile.SolarTimeHours, 0f, 24f)
                    - Mathf.Clamp(profile.UtcOffsetHours, -12f, 14f));
        }

        public static Frame Evaluate(CloudSkyProfile profile)
        {
            DateTime utc = GetUtc(profile);
            float latitude = Mathf.Clamp(profile.Latitude, -90f, 90f);
            float longitude = Mathf.Clamp(profile.Longitude, -180f, 180f);
            float altitude = Mathf.Clamp(profile.AtmosphereAltitude, 3f, 99000f);
            float north = Mathf.Repeat(profile.WorldNorthDegrees, 360f);
            string key = utc.Ticks + "/" + latitude.ToString("R") + "/" + longitude.ToString("R")
                + "/" + altitude.ToString("R") + "/" + north.ToString("R");
            if (key == cachedKey && cachedFrame != null)
                return cachedFrame;
            var time = new AstroTime(utc);
            var observer = new Observer(latitude, longitude, altitude);
            Quaternion heading = Quaternion.AngleAxis(north, Vector3.up);
            RotationMatrix rotation = Astronomy.Rotation_EQJ_HOR(time, observer);
            var matrix = Matrix4x4.identity;
            for (int axis = 0; axis < 3; ++axis)
            {
                AstroVector basis = Astronomy.RotateVector(rotation, new AstroVector(
                    axis == 0 ? 1 : 0, axis == 1 ? 1 : 0, axis == 2 ? 1 : 0, time));
                matrix.SetColumn(axis, (Vector4)(heading * ToUnity(basis)));
            }
            var frame = new Frame { Utc = utc, EquatorialToWorld = matrix };
            frame.Sun = BodyDirection(Body.Sun, time, observer, heading);
            frame.Moon = BodyDirection(Body.Moon, time, observer, heading);
            frame.MoonNorth = heading * ToUnity(Astronomy.RotateVector(rotation,
                Astronomy.RotationAxis(Body.Moon, time).north));
            cachedKey = key;
            return cachedFrame = frame;
        }

        private static Vector3 BodyDirection(Body body, AstroTime time, Observer observer,
            Quaternion heading)
        {
            Equatorial coordinates = Astronomy.Equator(body, time, observer,
                EquatorEpoch.OfDate, Aberration.Corrected);
            Topocentric horizontal = Astronomy.Horizon(time, observer, coordinates.ra,
                coordinates.dec, Refraction.None);
            double azimuth = horizontal.azimuth * Math.PI / 180.0;
            double elevation = horizontal.altitude * Math.PI / 180.0;
            return heading * new Vector3((float)(Math.Sin(azimuth) * Math.Cos(elevation)),
                (float)Math.Sin(elevation), (float)(Math.Cos(azimuth) * Math.Cos(elevation)));
        }

        private static Vector3 ToUnity(AstroVector horizontal)
        {
            // Astronomy HOR is north, west, up; Unity is east, up, north here.
            return new Vector3((float)-horizontal.y, (float)horizontal.z, (float)horizontal.x);
        }

        public static Vector3 EquatorialDirection(double raHours, double declinationDegrees)
        {
            double alpha = raHours * Math.PI / 12.0;
            double delta = declinationDegrees * Math.PI / 180.0;
            return new Vector3((float)(Math.Cos(delta) * Math.Cos(alpha)),
                (float)(Math.Cos(delta) * Math.Sin(alpha)), (float)Math.Sin(delta));
        }

        public static Matrix4x4 GetEquatorialToWorld(CloudSkyProfile profile)
        {
            if (profile.SunMode == CloudSkySunMode.Astronomical)
                return Evaluate(profile).EquatorialToWorld;
            var basis = Matrix4x4.identity;
            basis.SetColumn(0, Vector3.forward);
            basis.SetColumn(1, Vector3.right);
            basis.SetColumn(2, Vector3.up);
            return Matrix4x4.Rotate(Quaternion.Euler(profile.StarRotation)) * basis;
        }

        public static float MoonRotation(CloudSkyProfile profile)
        {
            Frame frame = Evaluate(profile);
            Vector3 moon = frame.Moon;
            Vector3 reference = Mathf.Abs(moon.y) < 0.999f ? Vector3.up : Vector3.forward;
            Vector3 right = Vector3.Cross(reference, moon).normalized;
            Vector3 up = Vector3.Cross(moon, right);
            Vector3 lunarNorth = Vector3.ProjectOnPlane(frame.MoonNorth, moon).normalized;
            return profile.MoonRotation + Mathf.Atan2(Vector3.Dot(lunarNorth, right),
                Vector3.Dot(lunarNorth, up)) * Mathf.Rad2Deg;
        }
    }
}
