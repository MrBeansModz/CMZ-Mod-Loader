using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace Meadow
{
    /// <summary>Random numbers that depend only on a place in the world, so everybody sees the same plants there.</summary>
    class Dice
    {
        uint _state;

        public static uint Hash(int x, int y, int z, int salt)
        {
            uint h = (uint)x * 0x8DA6B343u ^ (uint)y * 0xD8163841u ^ (uint)z * 0xCB1AB31Fu ^ (uint)salt * 0x9E3779B1u;
            h = (h ^ h >> 15) * 0x2C1B3C6Du;
            h = (h ^ h >> 12) * 0x297A2D39u;
            return h ^ h >> 15;
        }

        public void Seed(int x, int y, int z, int salt) { _state = Hash(x, y, z, salt) | 1; }

        /// <summary>0 to 1, never 1.</summary>
        public float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state >> 8) * (1f / 16777216f);
        }

        public float Next(float low, float high) { return low + (high - low) * Next(); }
        public int Pick(int count) { return (int)(Next() * count); }

        /// <summary>Smooth hills and valleys from 0 to 1, about "size" blocks wide. Has no seams between chunks.</summary>
        public static float Patches(float x, float z, float size, int salt)
        {
            x /= size; z /= size;
            int a = (int)Math.Floor(x), b = (int)Math.Floor(z);
            float u = x - a, w = z - b;
            u = u * u * (3 - 2 * u);
            w = w * w * (3 - 2 * w);
            return (Lattice(a, b, salt) * (1 - u) + Lattice(a + 1, b, salt) * u) * (1 - w)
                 + (Lattice(a, b + 1, salt) * (1 - u) + Lattice(a + 1, b + 1, salt) * u) * w;
        }

        static float Lattice(int x, int z, int salt) { return (Hash(x, 0, z, salt) >> 8) * (1f / 16777216f); }
    }

    /// <summary>Builds plants from quads in a buffer that is used again for the next chunk.</summary>
    class Shapes
    {
        /// <summary>Four corners each, and the renderer's indices have 16 bits.</summary>
        public const int MostQuads = 16000;
        const float Turn = (float)(Math.PI * 2);
        const float OneX = 1f / PlantArt.Columns, OneY = 1f / PlantArt.Rows;
        const float HalfX = 0.5f / (PlantArt.Columns * PlantArt.Tile), HalfY = 0.5f / (PlantArt.Rows * PlantArt.Tile);

        readonly Dice _dice;
        PlantVertex[] _corners = new PlantVertex[4 * 2048];
        int _count;
        float _low, _high;

        // The same for all corners of a plant.
        byte _sun, _torch, _rank;
        Vector3 _tint;
        float _tileX, _tileY;

        public Shapes(Dice dice) { _dice = dice; }

        public int Quads { get { return _count / 4; } }
        public void Clear() { _count = 0; _low = float.MaxValue; _high = float.MinValue; }

        public PlantVertex[] Take(out float low, out float high)
        {
            PlantVertex[] all = new PlantVertex[_count];
            Array.Copy(_corners, all, _count);
            low = _count == 0 ? 0 : _low;
            high = _count == 0 ? 0 : _high;
            return all;
        }

        /// <summary>Call before each plant. False if there is no room for one more.</summary>
        public bool Begin(int light, float lowRank, Vector3 tint)
        {
            if (_count > (MostQuads - 200) * 4) return false;       // no plant has 200 quads
            if (_count + 800 > _corners.Length) Array.Resize(ref _corners, Math.Min(MostQuads * 4, _corners.Length * 2));
            _sun = (byte)((light & 15) * 17);
            _torch = (byte)((light >> 4 & 15) * 17);
            _rank = (byte)_dice.Next(lowRank, 255);
            _tint = tint;
            return true;
        }

        void Picture(Plant plant)
        {
            _tileX = (int)plant % PlantArt.Columns * OneX;
            _tileY = (int)plant / PlantArt.Columns * OneY;
        }

        /// <summary>u and v from 0 to 1 within the picture, v from top to bottom. Half a pixel at its rim is never used.</summary>
        void Corner(float x, float y, float z, float u, float v, float shade, float wind, float glow)
        {
            u = _tileX + MathHelper.Clamp(u * OneX, HalfX, OneX - HalfX);
            v = _tileY + MathHelper.Clamp(v * OneY, HalfY, OneY - HalfY);
            PlantVertex c = new PlantVertex();
            c.Place = new Vector3(x, y, z);
            c.Tint = new Color(Part(_tint.X * shade * 128), Part(_tint.Y * shade * 128), Part(_tint.Z * shade * 128), (int)_rank);
            c.Uv = new NormalizedShort2(u, v);
            c.Light = new Color((int)_sun, (int)_torch, Part(wind), Part(glow));
            _corners[_count++] = c;
            if (y < _low) _low = y;
            if (y > _high) _high = y;
        }

        static int Part(float f) { return f <= 0 ? 0 : f >= 255 ? 255 : (int)(f + 0.5f); }

        /// <summary>One upright picture. "used" is the part of the picture's height, from its foot, that has anything on it.</summary>
        void Card(float x, float y, float z, float angle, float width, float height, float used, float tiltX, float tiltZ, float foot, float tip, float wind)
        {
            float ux = (float)Math.Cos(angle) * width / 2, uz = (float)Math.Sin(angle) * width / 2;
            // A little twist, so that no two cards look like the same flat board.
            float twist = _dice.Next(-0.16f, 0.16f), tx = ux - uz * twist, tz = uz + ux * twist;
            float left = _dice.Next() < 0.5f ? 0 : 1, top = 1 - used;
            tiltX *= used; tiltZ *= used; height *= used;
            Corner(x - ux, y, z - uz, left, 1, foot, 0, 0);
            Corner(x - tx + tiltX, y + height, z - tz + tiltZ, left, top, tip, wind, 0);
            Corner(x + tx + tiltX, y + height, z + tz + tiltZ, 1 - left, top, tip, wind, 0);
            Corner(x + ux, y, z + uz, 1 - left, 1, foot, 0, 0);
        }

        /// <summary>Cards through one middle, tilted a little to either side.</summary>
        public void Crossed(Plant plant, float x, float y, float z, float width, float height, float used, int cards, float tilt, float stiff)
        {
            Picture(plant);
            float angle = _dice.Next(0, Turn), wind = Math.Min(255, 230 * height * used) * (1 - stiff);
            for (int i = 0; i < cards; i++)
            {
                float a = angle + i * (float)Math.PI / cards, t = _dice.Next(-tilt, tilt);
                Card(x, y, z, a, width, height, used, -(float)Math.Sin(a) * t, (float)Math.Cos(a) * t, 0.70f, used < 1 ? 1.14f : 1.08f, wind);
            }
        }

        /// <summary>Three fans of fronds that lean outward and leave a hollow in the middle, like a real fern.</summary>
        public void Fern(Plant plant, float x, float y, float z, float width, float height)
        {
            Picture(plant);
            float angle = _dice.Next(0, Turn);
            for (int i = 0; i < 3; i++)
            {
                float a = angle + i * Turn / 3 + _dice.Next(-0.2f, 0.2f), out1 = _dice.Next(0.28f, 0.46f) * height;
                float dx = -(float)Math.Sin(a), dz = (float)Math.Cos(a);
                Card(x + dx * 0.03f, y, z + dz * 0.03f, a, width, height * _dice.Next(0.88f, 1f), 1, dx * out1, dz * out1, 0.62f, 1.10f, 110 * height);
            }
        }

        /// <summary>A picture that lies on the ground. Its corners rise a little, so that it does not look painted on.</summary>
        public void Flat(Plant plant, float x, float y, float z, float width, float lift)
        {
            Picture(plant);
            float a = _dice.Next(0, Turn), ux = (float)Math.Cos(a) * width / 2, uz = (float)Math.Sin(a) * width / 2;
            float shade = _dice.Next(0.9f, 1.08f);
            Corner(x - ux + uz, y + lift * _dice.Next(0.7f, 1.5f), z - uz - ux, 0, 1, shade, 0, 0);
            Corner(x - ux - uz, y + lift * _dice.Next(0.7f, 1.5f), z - uz + ux, 0, 0, shade, 0, 0);
            Corner(x + ux - uz, y + lift * _dice.Next(0.7f, 1.5f), z + uz + ux, 1, 0, shade, 0, 0);
            Corner(x + ux + uz, y + lift * _dice.Next(0.7f, 1.5f), z + uz - ux, 1, 1, shade, 0, 0);
        }

        /// <summary>Crossed pictures that hang from a ceiling at height y.</summary>
        public void Hanging(Plant plant, float x, float y, float z, float width, float length)
        {
            Picture(plant);
            float angle = _dice.Next(0, Turn);
            for (int i = 0; i < 2; i++)
            {
                float a = angle + i * Turn / 4, ux = (float)Math.Cos(a) * width / 2, uz = (float)Math.Sin(a) * width / 2;
                float left = _dice.Next() < 0.5f ? 0 : 1, sway = Math.Min(90, 30 * length);
                Corner(x - ux, y - length, z - uz, left, 1, 1.05f, sway, 0);
                Corner(x - ux, y, z - uz, left, 0, 0.72f, 0, 0);
                Corner(x + ux, y, z + uz, 1 - left, 0, 0.72f, 0, 0);
                Corner(x + ux, y - length, z + uz, 1 - left, 1, 1.05f, sway, 0);
            }
        }

        /// <summary>
        /// One block of a vine on a wall. x and z are the middle of the wall's face, (dx, dz) points away from it. "near" and
        /// "far" are how far its two sides stand off the wall. Pieces that follow each other have the same corners.
        /// </summary>
        public void Vine(Plant plant, float x, float y, float z, int dx, int dz, float near, float far, int piece, int lightAbove, int lightBelow)
        {
            Picture(plant);
            float ux = -dz * 0.56f, uz = dx * 0.56f;           // neighbors reach into each other
            float top = piece * 0.012f, low = top + 0.012f, swayTop = Math.Min(70, piece * 12), swayLow = Math.Min(70, piece * 12 + 12);
            float shadeTop = piece == 0 ? 0.9f : 1;
            Lit(lightBelow);
            Corner(x - ux + dx * (near + low), y, z - uz + dz * (near + low), 0, 1, 1, swayLow, 0);
            Lit(lightAbove);
            Corner(x - ux + dx * (near + top), y + 1, z - uz + dz * (near + top), 0, 0, shadeTop, swayTop, 0);
            Corner(x + ux + dx * (far + top), y + 1, z + uz + dz * (far + top), 1, 0, shadeTop, swayTop, 0);
            Lit(lightBelow);
            Corner(x + ux + dx * (far + low), y, z + uz + dz * (far + low), 1, 1, 1, swayLow, 0);
        }

        void Lit(int light)
        {
            _sun = (byte)((light & 15) * 17);
            _torch = (byte)((light >> 4 & 15) * 17);
        }

        // A round cap from its rim to its middle: how far out, how high, and how bright under light from above.
        static readonly float[] CapOut = { 1f, 0.92f, 0.60f, 0f }, CapUp = { 0f, 0.36f, 0.78f, 0.98f }, CapShade = { 0.70f, 0.88f, 1.08f, 1.18f },
            CapGlow = { 0.42f, 0.55f, 0.72f, 0.82f };

        /// <summary>A real mushroom: a round cap with gills below it on a stem, about 30 quads. "size" is its height.</summary>
        public void Mushroom(Plant plant, float x, float y, float z, float size, float glow)
        {
            Picture(plant);
            int sides = size > 0.3f ? 8 : 6;
            float r = size * _dice.Next(0.36f, 0.46f), dome = r * _dice.Next(0.62f, 0.85f), stemHigh = size - dome * 0.98f;
            float stem = r * _dice.Next(0.22f, 0.28f), spin = _dice.Next(0, Turn);
            float leanX = _dice.Next(-0.16f, 0.16f) * size, leanZ = _dice.Next(-0.16f, 0.16f) * size;
            float capX = x + leanX, capZ = z + leanZ, capY = y + stemHigh;

            for (int i = 0; i < 5; i++)
            {
                float a = spin + i * Turn / 5, b = spin + (i + 1) * Turn / 5;
                float ax = (float)Math.Cos(a), az = (float)Math.Sin(a), bx = (float)Math.Cos(b), bz = (float)Math.Sin(b);
                float u = i / 10f, w = (i + 1) / 10f, sa = Side(ax, az), sb = Side(bx, bz);
                Corner(x + ax * stem * 1.35f, y - 0.01f, z + az * stem * 1.35f, u, 1, 0.68f * sa, 0, glow * 0.12f);
                Corner(capX + ax * stem, capY + 0.01f, capZ + az * stem, u, 0, 0.92f * sa, 0, glow * 0.45f);
                Corner(capX + bx * stem, capY + 0.01f, capZ + bz * stem, w, 0, 0.92f * sb, 0, glow * 0.45f);
                Corner(x + bx * stem * 1.35f, y - 0.01f, z + bz * stem * 1.35f, w, 1, 0.68f * sb, 0, glow * 0.12f);
            }
            for (int i = 0; i < sides; i++)
            {
                float a = spin + i * Turn / sides, b = spin + (i + 1) * Turn / sides;
                float ax = (float)Math.Cos(a), az = (float)Math.Sin(a), bx = (float)Math.Cos(b), bz = (float)Math.Sin(b);
                // The cap sits level with the lean of its stem.
                float ta = -(ax * leanX + az * leanZ) * 0.8f * r / size, tb = -(bx * leanX + bz * leanZ) * 0.8f * r / size;
                float u = 0.5f + 0.5f * i / sides, w = 0.5f + 0.5f * (i + 1) / sides, sa = Side(ax, az), sb = Side(bx, bz);
                u = Math.Max(u, 0.5f + 0.5f / PlantArt.Tile);
                for (int k = 0; k < 3; k++)
                {
                    float o = CapOut[k] * r, p = CapOut[k + 1] * r, h = capY + CapUp[k] * dome, g = capY + CapUp[k + 1] * dome;
                    float v = 0.745f * (1 - k / 3f), t = 0.745f * (1 - (k + 1) / 3f);
                    Corner(capX + ax * o, h + ta * CapOut[k], capZ + az * o, u, v, CapShade[k] * sa, 0, glow * CapGlow[k] * sa);
                    Corner(capX + ax * p, g + ta * CapOut[k + 1], capZ + az * p, u, t, CapShade[k + 1] * sa, 0, glow * CapGlow[k + 1] * sa);
                    Corner(capX + bx * p, g + tb * CapOut[k + 1], capZ + bz * p, w, t, CapShade[k + 1] * sb, 0, glow * CapGlow[k + 1] * sb);
                    Corner(capX + bx * o, h + tb * CapOut[k], capZ + bz * o, w, v, CapShade[k] * sb, 0, glow * CapGlow[k] * sb);
                }
                // The gills rise a little toward the stem.
                Corner(capX + ax * r, capY + ta, capZ + az * r, u, 0.76f, 0.66f, 0, glow * 0.7f);
                Corner(capX + bx * r, capY + tb, capZ + bz * r, w, 0.76f, 0.66f, 0, glow * 0.7f);
                Corner(capX, capY + dome * 0.14f, capZ, (u + w) / 2, 1, 0.45f, 0, glow * 0.85f);
                Corner(capX, capY + dome * 0.14f, capZ, (u + w) / 2, 1, 0.45f, 0, glow * 0.85f);
            }
        }

        // The sun side of round things is a little brighter, or they would look flat.
        static float Side(float x, float z) { return 1 + 0.09f * x + 0.05f * z; }

        /// <summary>A low stone with five to seven faces.</summary>
        public void Stone(float x, float y, float z, float size)
        {
            Picture(Plant.Pebbles);
            const int sides = 5;
            float spin = _dice.Next(0, Turn), flat = _dice.Next(0.42f, 0.75f), narrow = _dice.Next(0.65f, 1f);
            float s = (float)Math.Sin(spin), c = (float)Math.Cos(spin), u = _dice.Next(0.2f, 0.8f), v = _dice.Next(0.2f, 0.8f);
            float topX = _dice.Next(-0.15f, 0.15f), topZ = _dice.Next(-0.15f, 0.15f);
            for (int i = 0; i < sides; i++)
            {
                float ax, az, bx, bz, kx, kz, lx, lz;
                Rim(i, sides, narrow, s, c, out ax, out az);
                Rim(i + 1, sides, narrow, s, c, out bx, out bz);
                kx = ax * 0.62f + topX; kz = az * 0.62f + topZ; lx = bx * 0.62f + topX; lz = bz * 0.62f + topZ;
                float ha = flat * (1 - 0.10f * (i % 2)), hb = flat * (1 - 0.10f * ((i + 1) % sides % 2)), sa = 0.80f * Side(ax * 2, az * 2), sb = 0.80f * Side(bx * 2, bz * 2);
                Corner(x + ax * size, y - 0.02f, z + az * size, u + ax * 0.2f, v + az * 0.2f, sa * 0.72f, 0, 0);
                Corner(x + kx * size, y + ha * size, z + kz * size, u + kx * 0.12f, v + kz * 0.12f, sa * 1.15f, 0, 0);
                Corner(x + lx * size, y + hb * size, z + lz * size, u + lx * 0.12f, v + lz * 0.12f, sb * 1.15f, 0, 0);
                Corner(x + bx * size, y - 0.02f, z + bz * size, u + bx * 0.2f, v + bz * 0.2f, sb * 0.72f, 0, 0);
            }
            // The top, five corners from a quad and a triangle.
            for (int part = 0; part < 2; part++)
                for (int k = 0; k < 4; k++)
                {
                    int i = part == 0 ? k : k == 0 ? 0 : k == 1 ? 3 : 4;
                    float ax, az;
                    Rim(i, sides, narrow, s, c, out ax, out az);
                    ax = ax * 0.62f + topX; az = az * 0.62f + topZ;
                    Corner(x + ax * size, y + flat * (1 - 0.10f * (i % 2)) * size, z + az * size, u + ax * 0.12f, v + az * 0.12f, 1.12f, 0, 0);
                }
        }

        static void Rim(int i, int sides, float narrow, float s, float c, out float x, out float z)
        {
            i %= sides;
            float a = i * Turn / sides + (i % 2) * 0.35f, u = (float)Math.Cos(a), w = (float)Math.Sin(a) * narrow;
            x = u * c - w * s;
            z = u * s + w * c;
        }

        /// <summary>A leaf that swims at height y, slightly raised at its rim.</summary>
        public void LilyPad(float x, float y, float z, float radius)
        {
            Picture(Plant.LilyPad);
            float a = _dice.Next(0, Turn), ux = (float)Math.Cos(a) * radius, uz = (float)Math.Sin(a) * radius, shade = _dice.Next(0.85f, 1.12f);
            float rim = radius * 0.10f;
            for (int i = 0; i < 4; i++)
            {
                int p = i == 0 || i == 3 ? -1 : 1, q = i < 2 ? -1 : 1;
                Pad(x, y, z, ux, uz, 0, 0, shade * 0.9f, 0);
                Pad(x, y, z, ux, uz, p, 0, shade, rim);
                Pad(x, y, z, ux, uz, p, q, shade * 1.06f, rim * 1.6f);
                Pad(x, y, z, ux, uz, 0, q, shade, rim);
            }
        }

        void Pad(float x, float y, float z, float ux, float uz, int p, int q, float shade, float rise)
        {
            Corner(x + ux * p - uz * q, y + rise, z + uz * p + ux * q, 0.25f + 0.245f * p, 0.25f + 0.245f * q, shade, 0, 0);
        }

        /// <summary>A water lily: two bowls of petals and a yellow middle.</summary>
        public void LilyFlower(float x, float y, float z, float size)
        {
            Picture(Plant.LilyPad);
            float spin = _dice.Next(0, Turn);
            Bowl(x, y, z, size, 7, spin, 0.95f, 0.42f, 0.86f);
            Bowl(x, y + size * 0.05f, z, size * 0.85f, 6, spin + 0.4f, 0.55f, 0.80f, 1.08f);
            float m = size * 0.2f, h = y + size * 0.34f;
            Corner(x - m, h, z, 0.05f, 0.75f, 1.1f, 0, 0);
            Corner(x, h, z + m, 0.25f, 0.55f, 1.1f, 0, 0);
            Corner(x + m, h, z, 0.45f, 0.75f, 1.1f, 0, 0);
            Corner(x, h, z - m, 0.25f, 0.95f, 1.1f, 0, 0);
        }

        void Bowl(float x, float y, float z, float size, int petals, float spin, float outward, float up, float shade)
        {
            for (int i = 0; i < petals; i++)
            {
                float a = spin + i * Turn / petals, dx = (float)Math.Cos(a), dz = (float)Math.Sin(a), w = size * 0.32f;
                float foot = size * 0.06f, tip = size * outward, s = shade * Side(dx, dz);
                Corner(x + dx * foot + dz * w, y, z + dz * foot - dx * w, 0.51f, 0.49f, s * 0.78f, 0, 0);
                Corner(x + dx * tip + dz * w, y + size * up, z + dz * tip - dx * w, 0.51f, 0.01f, s * 1.1f, 0, 0);
                Corner(x + dx * tip - dz * w, y + size * up, z + dz * tip + dx * w, 0.99f, 0.01f, s * 1.1f, 0, 0);
                Corner(x + dx * foot - dz * w, y, z + dz * foot + dx * w, 0.99f, 0.49f, s * 0.78f, 0, 0);
            }
        }
    }
}
