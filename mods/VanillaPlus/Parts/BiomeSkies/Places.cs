using System;
using Microsoft.Xna.Framework;

namespace BiomeSkies
{
    /// <summary>The weather and air of one biome. All numbers mix smoothly, so two skies can blend into each other.</summary>
    struct Place
    {
        public float Air;               // 1 = like on Earth. Less makes a darker, more violet sky.
        public float Haze;              // dust and moisture: 1 = clear day
        public Vector3 HazeTint;
        public float Cover;             // low clouds: 0 = none, 1 = closed
        public float Base, Top;         // their underside and top, km
        public float Thick;             // how much light they swallow
        public float Ragged;            // how torn the edges are
        public float Tower;             // 0 = flat layers, 1 = heaps
        public float Storm;             // how dark the underside is
        public float Streaks;           // high ice clouds
        public float Wind;              // km per second
        public float NorthernLights;    // at night
        public float Halo;              // ring of ice around the sun
        public float Stars, DayStars;
        public Vector3 CloudTint, Grade;

        public static Place Mix(Place a, Place b, float t)
        {
            Place p = new Place();
            p.Air = F(a.Air, b.Air, t); p.Haze = F(a.Haze, b.Haze, t); p.HazeTint = Vector3.Lerp(a.HazeTint, b.HazeTint, t);
            p.Cover = F(a.Cover, b.Cover, t); p.Base = F(a.Base, b.Base, t); p.Top = F(a.Top, b.Top, t);
            p.Thick = F(a.Thick, b.Thick, t); p.Ragged = F(a.Ragged, b.Ragged, t); p.Tower = F(a.Tower, b.Tower, t);
            p.Storm = F(a.Storm, b.Storm, t); p.Streaks = F(a.Streaks, b.Streaks, t); p.Wind = F(a.Wind, b.Wind, t);
            p.NorthernLights = F(a.NorthernLights, b.NorthernLights, t); p.Halo = F(a.Halo, b.Halo, t);
            p.Stars = F(a.Stars, b.Stars, t); p.DayStars = F(a.DayStars, b.DayStars, t);
            p.CloudTint = Vector3.Lerp(a.CloudTint, b.CloudTint, t); p.Grade = Vector3.Lerp(a.Grade, b.Grade, t);
            return p;
        }

        static float F(float a, float b, float t) { return a + (b - a) * t; }
    }

    /// <summary>
    /// The skies and where they are. The game lays its biomes out as rings around the start: every 4400 blocks the
    /// order turns around, so walking on leads back through the same biomes.
    /// </summary>
    static class Places
    {
        const float Turn = 4400f;

        // Where the blend into each next sky starts and ends, in blocks from the start: a little before the ground changes and
        // a little after. In the new land the borders wave by up to 90 blocks, so its blends are wider.
        static readonly float[] GameLand = { 160, 340, 860, 1040, 1560, 1740, 2260, 2440, 2960, 3240, 3500, 3760 };
        static readonly float[] NewLand = { 480, 720, 1180, 1420, 1780, 2020, 2480, 2720, 3080, 3360, 3480, 3720 };

        /// <summary>Fair weather: white heaps in a clear blue sky.</summary>
        public static readonly Place Forest = Make(1f, 1f, 1f, 1f, 1f, 0.47f, 1.5f, 3.0f, 9f, 0.62f, 0.8f, 0.25f, 0.35f, 0.010f);
        /// <summary>Warm and humid: tall towers over a milky horizon.</summary>
        public static readonly Place Lagoon = Make(1.05f, 1.9f, 0.92f, 1f, 1.04f, 0.52f, 1.0f, 4.6f, 11f, 0.55f, 1f, 0.35f, 0.5f, 0.007f);
        /// <summary>Dust in the air, hardly a cloud, long streaks of ice far up.</summary>
        public static readonly Place Desert = Make(0.85f, 4.2f, 1f, 0.74f, 0.46f, 0.16f, 3.2f, 4.2f, 5f, 0.7f, 0.5f, 0.1f, 0.6f, 0.012f);
        /// <summary>Thin, clear air, and heavy broken clouds driven over the peaks.</summary>
        public static readonly Place Mountains = Make(0.8f, 0.55f, 0.95f, 1f, 1.05f, 0.64f, 1.1f, 2.7f, 14f, 0.66f, 0.55f, 0.75f, 0.3f, 0.022f);
        /// <summary>Pale ice clouds with a ring around the sun, and northern lights at night.</summary>
        public static readonly Place Arctic = Make(0.95f, 1.5f, 0.97f, 1f, 1.05f, 0.30f, 0.9f, 1.6f, 5f, 0.5f, 0.15f, 0.2f, 0.85f, 0.014f);
        /// <summary>The Drop, where the land falls away: a storm that never breaks.</summary>
        public static readonly Place Drop = Make(0.9f, 2.6f, 0.86f, 0.84f, 1f, 0.86f, 0.8f, 3.4f, 16f, 0.6f, 0.4f, 1f, 0.2f, 0.028f);
        /// <summary>The Edge, where the world stops: almost no air, so the stars show even by day.</summary>
        public static readonly Place Edge = Make(0.16f, 0.12f, 0.9f, 0.8f, 1.1f, 0f, 1.5f, 3f, 6f, 0.6f, 0.5f, 0.3f, 0.25f, 0.010f);

        static readonly Place[] Order;

        static Places()
        {
            Arctic.NorthernLights = 1f; Arctic.Halo = 1f; Arctic.Grade = new Vector3(0.96f, 1f, 1.05f);
            Mountains.Grade = new Vector3(0.96f, 0.99f, 1.04f);
            Lagoon.Grade = new Vector3(0.97f, 1.03f, 1f);
            Desert.Grade = new Vector3(1.05f, 1f, 0.94f);
            Drop.Grade = new Vector3(0.90f, 0.86f, 1f); Drop.Stars = 0.6f; Drop.CloudTint = new Vector3(0.80f, 0.78f, 0.88f);
            Edge.DayStars = 0.4f; Edge.Stars = 1.7f; Edge.Grade = new Vector3(1f, 0.95f, 1.08f); Edge.NorthernLights = 0.25f;
            // After the changes above, because this copies them.
            Order = new[] { Lagoon, Desert, Mountains, Arctic, Drop, Edge };
        }

        static Place Make(float air, float haze, float hr, float hg, float hb, float cover, float from, float to, float thick,
            float ragged, float tower, float storm, float streaks, float wind)
        {
            Place p = new Place();
            p.Air = air; p.Haze = haze; p.HazeTint = new Vector3(hr, hg, hb);
            p.Cover = cover; p.Base = from; p.Top = to; p.Thick = thick; p.Ragged = ragged; p.Tower = tower;
            p.Storm = storm; p.Streaks = streaks; p.Wind = wind;
            p.Stars = 1f; p.CloudTint = Vector3.One; p.Grade = Vector3.One;
            return p;
        }

        /// <summary>The sky over a spot in the world, already blended with its neighbor near a border.</summary>
        /// <param name="newLand">The world has the wider areas of the mod New Worlds 0.4.</param>
        public static Place At(float x, float z, bool newLand)
        {
            double far = Math.Sqrt((double)x * x + (double)z * z);
            int turns = (int)(far / Turn);
            float d = (float)(far - turns * (double)Turn);
            if ((turns & 1) != 0) d = Turn - d;

            float[] at = newLand ? NewLand : GameLand;
            Place p = Forest;
            for (int i = 0; i < Order.Length; i++) p = Next(p, Order[i], d, at[2 * i], at[2 * i + 1]);
            return p;
        }

        static Place Next(Place before, Place after, float d, float from, float to)
        {
            if (d <= from) return before;
            if (d >= to) return after;
            float t = (d - from) / (to - from);
            return Place.Mix(before, after, t * t * (3 - 2 * t));
        }
    }
}
