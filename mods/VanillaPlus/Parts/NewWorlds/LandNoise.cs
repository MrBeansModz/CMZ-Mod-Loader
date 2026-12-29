using System;

namespace NewWorlds
{
    /// <summary>
    /// Smooth random numbers that depend only on the world's seed. Nothing in it changes after it is made, because
    /// the game builds land on several threads. Part of the land's recipe: see the warning in Land.
    /// </summary>
    class LandNoise
    {
        readonly int[] _p = new int[512];

        public LandNoise(int seed)
        {
            Random random = new Random(seed);
            int[] order = new int[256];
            for (int i = 0; i < 256; i++) order[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = random.Next(i + 1), t = order[i];
                order[i] = order[j];
                order[j] = t;
            }
            for (int i = 0; i < 512; i++) _p[i] = order[i & 255];
        }

        static float Fade(float t) { return t * t * t * (t * (t * 6 - 15) + 10); }

        static float Mix(float t, float a, float b) { return a + t * (b - a); }

        static float Slope(int hash, float x, float y, float z)
        {
            hash &= 15;
            float u = hash < 8 ? x : y, v = hash < 4 ? y : hash == 12 || hash == 14 ? x : z;
            return ((hash & 1) == 0 ? u : -u) + ((hash & 2) == 0 ? v : -v);
        }

        /// <summary>About -1 to 1.</summary>
        public float At(float x, float y, float z)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y), zi = (int)Math.Floor(z);
            x -= xi; y -= yi; z -= zi;
            xi &= 255; yi &= 255; zi &= 255;
            float u = Fade(x), v = Fade(y), w = Fade(z);
            int a = _p[xi] + yi, aa = _p[a] + zi, ab = _p[a + 1] + zi, b = _p[xi + 1] + yi, ba = _p[b] + zi, bb = _p[b + 1] + zi;
            float near = Mix(v, Mix(u, Slope(_p[aa], x, y, z), Slope(_p[ba], x - 1, y, z)),
                Mix(u, Slope(_p[ab], x, y - 1, z), Slope(_p[bb], x - 1, y - 1, z)));
            float far = Mix(v, Mix(u, Slope(_p[aa + 1], x, y, z - 1), Slope(_p[ba + 1], x - 1, y, z - 1)),
                Mix(u, Slope(_p[ab + 1], x, y - 1, z - 1), Slope(_p[bb + 1], x - 1, y - 1, z - 1)));
            return Mix(w, near, far);
        }

        /// <summary>Large shapes with smaller and smaller ones on top.</summary>
        public float Sum(float x, float z, float scale, int layers)
        {
            float sum = 0, size = 1, total = 0;
            for (int i = 0; i < layers; i++)
            {
                sum += size * At(x * scale, z * scale, i * 7.3f + 0.5f);
                total += size;
                size *= 0.5f;
                scale *= 2;
            }
            return sum / total;
        }

        /// <summary>A number for one spot on the map, 0 to 65535.</summary>
        public int Pick(int x, int z)
        {
            return _p[_p[x & 255] + (z & 255)] * 256 + _p[_p[(x >> 3) + 91 & 255] + (z + 57 & 255)];
        }
    }
}
