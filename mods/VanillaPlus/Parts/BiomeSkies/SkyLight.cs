using System;
using Microsoft.Xna.Framework;

namespace BiomeSkies
{
    /// <summary>Everything the sky depends on at one moment: sun, moon, air and the light they give.</summary>
    class SkyLight
    {
        // Kept in step with the game's own dawn (6 to 9) and dusk (18 to 21).
        const float Sunrise = 6.75f, Sunset = 19.75f;
        const float SunHeight = 62f, MoonHeight = 50f;      // degrees at their highest
        const float Planet = 6360f, Eye = 0.3f, AirTop = 8f, HazeTop = 1.2f;
        const int Steps = 12;

        public Place Place;
        public float Hour, Hell;
        public Vector3 Sun, Moon, Light;            // directions
        public Vector3 SunPower, AirSun, MoonPower, LightColor, Grade, AmbientHigh, AmbientLow, AirColor, HazeColor, NightGlow;
        public float Stars, MoonShown, Night, Exposure;
        public Vector4 Wind;
        public float Seconds;

        public void Set(Place place, float timeOfDay, bool hell)
        {
            Place = place;
            Hell = hell ? 1f : 0f;
            Hour = timeOfDay * 24f;
            float sunUp, moonUp;
            Where(Hour, out Sun, out sunUp, out Moon, out moonUp);

            AirColor = new Vector3(0.0058f, 0.0135f, 0.0331f) * place.Air;
            HazeColor = place.HazeTint * (0.012f * place.Haze);
            Night = Smooth(4f, -12f, sunUp);
            float moonlight = Smooth(-1f, 14f, moonUp) * Night;
            SunPower = new Vector3(20f, 19.4f, 18.6f) * Smooth(-18f, -8f, sunUp);
            // Under a closed storm even the air below the clouds is dark.
            AirSun = SunPower * (1 - 0.8f * place.Storm * Smooth(0.45f, 0.85f, place.Cover));
            MoonPower = new Vector3(0.36f, 0.50f, 0.76f) * moonlight;
            MoonShown = Smooth(-0.5f, 5f, moonUp) * Smooth(2f, -6f, sunUp);
            NightGlow = new Vector3(0.0022f, 0.0042f, 0.0105f) * Night * (0.35f + 0.65f * Math.Min(1f, place.Air));
            Stars = Math.Max(place.Stars * Smooth(-3f, -13f, sunUp), place.DayStars);
            Exposure = 0.215f + 0.5f * Night;

            // A low sun turns the whole picture a little warmer.
            Grade = place.Grade * Vector3.Lerp(Vector3.One, new Vector3(1.12f, 0.90f, 0.84f), Smooth(14f, 1f, Math.Abs(sunUp)));

            // The clouds hang higher than the ground, so the sun reaches them a little longer.
            bool bySun = sunUp > -5f;
            Light = bySun ? Sun : Moon;
            Vector3 there = Through(Light.Y + (float)Math.Sqrt(2 * place.Base / Planet), place.Base);
            LightColor = bySun ? SunPower * there * Smooth(-5f, -1f, sunUp) : MoonPower * there;

            Vector3 high = Vector3.Zero, low = Vector3.Zero;
            for (int i = 0; i < 4; i++)
            {
                float a = MathHelper.PiOver2 * i + 0.6f, x = (float)Math.Cos(a), z = (float)Math.Sin(a);
                high += From(Vector3.Normalize(new Vector3(x, 1.1f, z)));
                low += From(Vector3.Normalize(new Vector3(x, 0.12f, z)));
            }
            AmbientHigh = high * 0.25f * 0.9f;
            AmbientLow = low * 0.25f * 0.42f + LightColor * Math.Max(Light.Y, 0) * 0.018f;
        }

        /// <summary>
        /// Sun and moon share one track and take turns on it, like the single light in the game: where the sun goes
        /// down the moon comes up. That way the light on the ground never jumps.
        /// </summary>
        static void Where(float hour, out Vector3 sun, out float sunUp, out Vector3 moon, out float moonUp)
        {
            float turn = (hour / 24f + 0.625f) * MathHelper.TwoPi - 0.236f;
            float day = Sunset - Sunrise, since = hour - Sunrise;
            if (since < 0) since += 24f;
            sunUp = since < day ? SunHeight * (float)Math.Sin(Math.PI * since / day)
                : -SunHeight * (float)Math.Sin(Math.PI * (since - day) / (24f - day));
            moonUp = since < day ? -MoonHeight * (float)Math.Sin(Math.PI * since / day)
                : MoonHeight * (float)Math.Sin(Math.PI * (since - day) / (24f - day));
            sun = Direction(turn, sunUp);
            moon = Direction(turn, moonUp);
        }

        static Vector3 Direction(float turn, float up)
        {
            float a = MathHelper.ToRadians(up), c = (float)Math.Cos(a);
            return new Vector3(-(float)Math.Sin(turn) * c, (float)Math.Sin(a), (float)Math.Cos(turn) * c);
        }

        /// <summary>The direction for the light on blocks. Like in the game it never gets flatter than about 11 degrees.</summary>
        public Vector3 GroundLight
        {
            get
            {
                Vector3 d = Sun.Y >= Moon.Y ? Sun : Moon;
                float y = Math.Max(d.Y, 0.2f), side = (float)Math.Sqrt((1 - y * y) / Math.Max(d.X * d.X + d.Z * d.Z, 1e-6f));
                return new Vector3(d.X * side, y, d.Z * side);
            }
        }

        /// <summary>The finished screen color of the horizon in the direction someone looks, for fading far ground into it.</summary>
        public Color Horizon(Vector3 look)
        {
            Vector3 c;
            if (Hell > 0) c = new Vector3(1f, 0.16f, 0.025f) * 0.13f;
            else
            {
                float angle = (float)Math.Atan2(look.Z, look.X);
                c = Vector3.Zero;
                for (int i = -1; i <= 1; i++)
                    c += From(Vector3.Normalize(new Vector3((float)Math.Cos(angle + i * 0.6f), 0.015f, (float)Math.Sin(angle + i * 0.6f))));
                c = c / 3f + NightGlow * 1.37f;
            }
            c = c * Grade * Exposure;
            return new Color(Screen(c.X), Screen(c.Y), Screen(c.Z));
        }

        static float Screen(float c)
        {
            c = MathHelper.Clamp(c * (2.51f * c + 0.03f) / (c * (2.43f * c + 0.59f) + 0.14f), 0, 1);
            return (float)Math.Pow(c, 1 / 2.2);
        }

        Vector3 From(Vector3 dir) { return Air(dir, Sun, AirSun) + Air(dir, Moon, MoonPower); }

        /// <summary>How much of the light from outside is left at this height.</summary>
        Vector3 Through(float m, float height)
        {
            float mass = AirMass(m);
            return Exp(-(AirColor * (float)Math.Exp(-height / AirTop) * AirTop + HazeColor * (float)Math.Exp(-height / HazeTop) * HazeTop * 0.9f) * mass
                - Ozone * Math.Min(mass, 30f));
        }

        static readonly Vector3 Ozone = new Vector3(0.0007f, 0.0019f, 0.0001f) * 14f;

        static float AirMass(float m) { m = Math.Max(m, -0.117f); return 1f / Math.Max(m + 0.025f * (float)Math.Exp(-11 * m), 0.0015f); }

        static Vector3 Exp(Vector3 v) { return new Vector3((float)Math.Exp(v.X), (float)Math.Exp(v.Y), (float)Math.Exp(v.Z)); }

        /// <summary>The same as Air in BiomeSkies.fx.</summary>
        Vector3 Air(Vector3 dir, Vector3 light, Vector3 power)
        {
            if (power == Vector3.Zero) return power;
            float mu = Vector3.Dot(dir, light);
            float phaseAir = 0.0597f * (1 + mu * mu), phaseHaze = 0.035f * (float)Math.Pow(1.58 - 1.52 * mu, -1.5) + 0.03f;
            float r = Planet + Eye, b = r * dir.Y;
            float far = Math.Min((float)Math.Sqrt(b * (double)b + 100.0 * r) - b, 320f), last = 0;
            Vector3 seen = Vector3.Zero, total = Vector3.Zero;
            for (int i = 0; i < Steps; i++)
            {
                float s = (i + 1f) / Steps, t = far * s * s * s, middle = (t + last) * 0.5f, size = t - last;
                last = t;
                float h = Math.Max((float)(Math.Sqrt((double)r * r + (double)middle * middle + 2.0 * middle * b) - Planet), 0);
                float air = (float)Math.Exp(-h / AirTop), haze = (float)Math.Exp(-h / HazeTop);
                Vector3 step = (AirColor * air + HazeColor * haze) * size;
                float up = light.Y + middle * (dir.X * light.X + dir.Z * light.Z) / Planet + (float)Math.Sqrt(2 * h / Planet), mass = AirMass(up), later = AirMass(up + 0.13f);
                Vector3 column = AirColor * air * AirTop + HazeColor * haze * HazeTop * 0.9f;
                Vector3 arriving = Exp(-column * mass - Ozone * Math.Min(mass, 30f)), soft = Exp((column * later + Ozone * Math.Min(later, 30f)) * -0.35f) * (0.055f * MathHelper.Clamp((light.Y + 0.16f) * 5.5f, 0, 1));
                seen += Exp(-(total + step * 0.5f)) * (AirColor * air * (arriving * phaseAir + soft) + HazeColor * haze * 0.95f * (arriving * phaseHaze + soft)) * size;
                total += step;
            }
            return seen * power;
        }

        /// <summary>0 at a, 1 at b, soft in between.</summary>
        static float Smooth(float a, float b, float v)
        {
            float t = MathHelper.Clamp((v - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }

        public SkyLight Copy() { return (SkyLight)MemberwiseClone(); }
    }
}
