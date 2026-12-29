using System;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;

namespace Meadow
{
    /// <summary>
    /// Decides what grows where in one chunk. The same blocks always give the same plants, because every choice comes from
    /// the place in the world. Each kind of plant throws its own dice, so digging or a setting never changes the others.
    /// Belongs to one thread: its buffers are used again for every chunk.
    /// </summary>
    class Planter
    {
        const int Side = BlockView.Side, Height = BlockView.Height;
        // The dice and patches of each group.
        const int GrassDice = 1, FlowerDice = 2, SmallDice = 3, ShadeDice = 4, SandDice = 5, SnowDice = 6, ReedDice = 7, LilyDice = 8,
            FloorDice = 9, CeilingDice = 10, VineDice = 11, StoneDice = 12, TallPatch = 21, FlowerPatch = 33, KindPatch = 44,
            ColorPatch = 55, DryPatch = 66, SnowPatch = 67, ReedPatch = 68, LilyPatch = 69, GlowPatch = 70, VinePatch = 71;

        // What a block means to plants.
        const byte Air = 1;             // empty
        const byte Tree = 2;            // leaves and logs: the sky still counts as open under them
        const byte Cave = 4;            // floor or ceiling of a natural cave
        const byte Wall = 8;            // vines may grow down over it
        const byte Bed = 16;            // reeds may root in it
        const byte Avoid = 32;          // built by people, or of hell and space: cave plants keep away
        const byte Unknown = 95;
        const byte Shaped = 96;         // not a type of the game: a slab or stairs. Its top or side is not where a full block's is

        static readonly byte[] Uses = FindUses();
        static readonly Plant[] FlowerKinds = { Plant.Poppy, Plant.Cornflower, Plant.Daisy, Plant.Lavender, Plant.Buttercup, Plant.Pink };
        static readonly int[] Dx = { 1, 0, -1, 0 }, Dz = { 0, 1, 0, -1 };
        static readonly Vector3 Plain = new Vector3(1, 1, 1);

        readonly Settings _settings;
        readonly float _amount;
        readonly Dice _dice = new Dice();
        readonly Shapes _surface, _caves;
        readonly byte[] _types = new byte[Side * Side * Height];
        readonly int[] _ground = new int[Side * Side];          // the highest layer that is not air or tree
        readonly int[] _wetTop = new int[Side * Side], _wetLow = new int[Side * Side];
        // One mark for 4 x 4 x 4 blocks. If a cell's own and all marks around it are off, there is nothing within 4 blocks.
        const int Marks = 5, MarkLayers = Height / 4;
        readonly bool[] _marks = new bool[Marks * Marks * MarkLayers], _near = new bool[Marks * Marks * MarkLayers];
        BlockView _view;
        int _worldX, _worldZ;
        bool _anyWater, _anyTaken;

        public Planter(Settings s)
        {
            _settings = s;
            _amount = float.IsNaN(s.Amount) ? 1 : MathHelper.Clamp(s.Amount, 0, 1.5f);
            _surface = new Shapes(_dice);
            _caves = new Shapes(_dice);
        }

        static byte[] FindUses()
        {
            byte[] uses = new byte[Shaped + 1];
            // Lanterns, wood, metal walls, torches to C4, windows, crates, spawn points, doors, stations.
            Set(uses, BlockTypeEnum.Lantern, BlockTypeEnum.FixedLantern, Avoid);
            Set(uses, BlockTypeEnum.Wood, BlockTypeEnum.DiamondWall, Avoid);        // with blood stone and space rock
            Set(uses, BlockTypeEnum.Torch, BlockTypeEnum.TurretBlock, Avoid);
            Set(uses, BlockTypeEnum.TeleportStation, BlockTypeEnum.HellForge, Avoid);
            Set(uses, BlockTypeEnum.SurfaceLava, BlockTypeEnum.DeepLava, Avoid);
            Set(uses, BlockTypeEnum.Rock, BlockTypeEnum.DiamondOre, Cave | Wall);
            Set(uses, BlockTypeEnum.Dirt, BlockTypeEnum.Dirt, Cave | Wall | Bed);
            Set(uses, BlockTypeEnum.Grass, BlockTypeEnum.Sand, Wall | Bed);
            Set(uses, BlockTypeEnum.Leaves, BlockTypeEnum.Leaves, Tree | Wall);
            Set(uses, BlockTypeEnum.Log, BlockTypeEnum.Log, Tree);
            Set(uses, BlockTypeEnum.Empty, BlockTypeEnum.Empty, Air);
            uses[Shaped] = Avoid;
            return uses;
        }

        static void Set(byte[] uses, BlockTypeEnum first, BlockTypeEnum last, int use)
        {
            for (int i = (int)first; i <= (int)last; i++) uses[i] = (byte)use;
        }

        public Growth Grow(BlockView view)
        {
            _view = view;
            _worldX = view.ChunkX * 16;
            _worldZ = view.ChunkZ * 16;
            _surface.Clear();
            _caves.Clear();
            Read();

            for (int z = 0; z < 16; z++)
                for (int x = 0; x < 16; x++)
                {
                    OnGround(x, z);
                    if (_settings.Vines) Vines(x, z);
                    if (_settings.Caves) InCaves(x, z);
                }

            _view = null;
            Growth g = new Growth();
            g.Surface = _surface.Take(out g.SurfaceLow, out g.SurfaceHigh);
            g.Caves = _caves.Take(out g.CavesLow, out g.CavesHigh);
            return g;
        }

        // ---- What is there ----

        void Read()
        {
            int[] blocks = _view.Blocks;
            for (int i = 0; i < _types.Length; i++)
            {
                int raw = blocks[i], type = raw >> 12;
                // Not built yet (then the number is negative), or a block of a mod that this one does not know.
                _types[i] = type >= 0 && type < (int)BlockTypeEnum.NumberOfBlocks ? (byte)type : Unknown;
            }

            foreach (int key in _view.Shaped) _types[key] = Shaped;

            _anyWater = false;
            _anyTaken = _view.Taken.Count > 0;
            for (int c = 0; c < Side * Side; c++)
            {
                int at = c * Height, y = Height - 1;
                while (y >= 0 && (Uses[_types[at + y]] & (Air | Tree)) != 0) y--;
                _ground[c] = y;

                int top = Math.Min(_view.Water[c], Height - 1), low = top;
                while (low >= 0 && (Uses[_types[at + low]] & Air) != 0) low--;
                _wetTop[c] = top;
                _wetLow[c] = low + 1;
                if (top >= 0) _anyWater = true;
            }
            if (_settings.Caves) FindMarks();
        }

        void FindMarks()
        {
            Array.Clear(_marks, 0, _marks.Length);
            Array.Clear(_near, 0, _near.Length);
            for (int c = 0; c < Side * Side; c++)
            {
                int at = c * Height, mark = ((c % Side >> 2) + (c / Side >> 2) * Marks) * MarkLayers, ground = _ground[c];
                for (int y = 0; y < Height; y++)
                {
                    int type = _types[at + y];
                    // Logs belong to trees, but nobody finds a tree under the ground.
                    if ((Uses[type] & Avoid) != 0 || type == (int)BlockTypeEnum.Log && y < ground) _marks[mark + (y >> 2)] = true;
                }
            }
            for (int z = 0; z < Marks; z++)
                for (int x = 0; x < Marks; x++)
                    for (int y = 0; y < MarkLayers; y++)
                    {
                        if (!_marks[(x + z * Marks) * MarkLayers + y]) continue;
                        for (int c = Math.Max(0, z - 1); c <= Math.Min(Marks - 1, z + 1); c++)
                            for (int a = Math.Max(0, x - 1); a <= Math.Min(Marks - 1, x + 1); a++)
                                for (int b = Math.Max(0, y - 1); b <= Math.Min(MarkLayers - 1, y + 1); b++)
                                    _near[(a + c * Marks) * MarkLayers + b] = true;
                    }
        }

        bool NearPeople(int x, int y, int z) { return _near[((x + 1 >> 2) + (z + 1 >> 2) * Marks) * MarkLayers + (y >> 2)]; }

        byte Use(int x, int y, int z) { return y >= Height ? Air : y < 0 ? (byte)0 : Uses[_types[BlockView.Key(x, y, z)]]; }

        bool IsAir(int x, int y, int z) { return (Use(x, y, z) & Air) != 0; }

        bool Wet(int x, int y, int z)
        {
            int c = BlockView.Column(x, z);
            return y <= _wetTop[c] && y >= _wetLow[c];
        }

        BlockTypeEnum Type(int x, int y, int z) { return y < 0 || y >= Height ? BlockTypeEnum.Empty : (BlockTypeEnum)_types[BlockView.Key(x, y, z)]; }

        bool Taken(int x, int y, int z) { return _anyTaken && _view.Taken.Contains(BlockView.Key(x, y, z)); }

        /// <summary>How many cells are free from y upward, at most "most".</summary>
        int Free(int x, int y, int z, int most)
        {
            int n = 0;
            while (n < most && IsAir(x, y + n, z)) n++;
            return n;
        }

        /// <summary>Sun and torches of a cell as the game keeps them. Solid blocks are dark inside, so ask beside them.</summary>
        int Light(int x, int y, int z)
        {
            if (y >= Height) return 15;
            if (y < 0) return 0;
            int own = _view.Raw(x, y, z);
            if (!Block.IsOpaque(own) && _types[BlockView.Key(x, y, z)] != Unknown) return own & 255;
            int sun = 0, torch = 0;
            for (int i = 0; i < 6; i++)
            {
                int a = i < 4 ? x + Dx[i] : x, c = i < 4 ? z + Dz[i] : z, b = i == 4 ? y + 1 : i == 5 ? y - 1 : y;
                if (a < -1 || c < -1 || a > 16 || c > 16 || b < 0 || b >= Height) continue;
                int raw = _view.Raw(a, b, c);
                if (Block.IsOpaque(raw) || _types[BlockView.Key(a, b, c)] == Unknown) continue;
                sun = Math.Max(sun, raw & 15);
                torch = Math.Max(torch, raw >> 4 & 15);
            }
            return sun | torch << 4;
        }

        static Plant Look(Plant first, int next) { return (Plant)((int)first + next); }

        bool Chance(float chance) { return _dice.Next() < chance * _amount; }

        // Every plant has its own shade of green, and so has every part of a meadow.
        Vector3 Green(int x, int z, float bright)
        {
            float area = (Dice.Patches(_worldX + x, _worldZ + z, 13, ColorPatch) - 0.5f) * 0.16f, g = _dice.Next(0.88f, 1.12f) * bright;
            return new Vector3(g * (_dice.Next(0.95f, 1.07f) + area), g, g * (_dice.Next(0.92f, 1.05f) - area));
        }

        // ---- Under the open sky ----

        void OnGround(int x, int z)
        {
            int column = BlockView.Column(x, z), y = _ground[column];
            if (y < 1 || y >= Height - 1 || !IsAir(x, y + 1, z) || Taken(x, y, z)) return;
            BlockTypeEnum soil = Type(x, y, z);
            if (Wet(x, y + 1, z))
            {
                if (_settings.Water) InWater(x, y, z);
                return;
            }
            if (_settings.Water && _anyWater && (soil == BlockTypeEnum.Sand || soil == BlockTypeEnum.Grass) && OnShore(x, y, z)) return;

            if (soil == BlockTypeEnum.Grass) Meadow(x, y, z);
            else if (soil == BlockTypeEnum.Sand) { if (_settings.Desert) Desert(x, y, z); }
            else if (soil == BlockTypeEnum.Snow) { if (_settings.Snow) Snow(x, y, z); }
            else if (soil == BlockTypeEnum.Rock && _settings.Grass)
            {
                _dice.Seed(_worldX + x, 0, _worldZ + z, StoneDice);
                if (Chance(0.02f)) Stones(_surface, x, y, z, Light(x, y + 1, z), Plain);
            }
        }

        void Meadow(int x, int y, int z)
        {
            int wx = _worldX + x, wz = _worldZ + z, light = Light(x, y + 1, z), free = Free(x, y + 1, z, 2);
            bool shade = false;
            for (int i = BlockView.Key(x, y, z) + 2, end = i - y - 2 + Height; i < end; i++)
            {
                if ((Uses[_types[i]] & Tree) == 0) continue;
                // A trunk stands on its own soil, so a log above an empty cell is the roof of a log house.
                if (_types[i] == (byte)BlockTypeEnum.Log) return;
                shade = true;
                break;
            }

            if (_settings.Grass)
            {
                _dice.Seed(wx, 0, wz, GrassDice);
                bool tall = Dice.Patches(wx, wz, 9, TallPatch) > 0.52f;
                if (Chance(0.62f + (tall ? 0.25f : 0)))
                {
                    if (tall && free > 1 && _dice.Next() < 0.62f && !BesideTaken(x, y, z) && _surface.Begin(light, 90, Green(x, z, 1)))
                        _surface.Crossed(Look(Plant.Tall0, _dice.Pick(3)), x + _dice.Next(0.25f, 0.75f), y + 1, z + _dice.Next(0.25f, 0.75f),
                            _dice.Next(1.05f, 1.35f), _dice.Next(0.8f, 1.12f), 1, 3, 0.16f, 0);
                    for (int i = 0; i < 2; i++)
                        if (_surface.Begin(light, 0, Green(x, z, 1)))
                            _surface.Crossed(Look(Plant.Short0, _dice.Pick(3)), x + _dice.Next(0.2f, 0.8f), y + 1, z + _dice.Next(0.2f, 0.8f),
                                _dice.Next(0.8f, 1.15f), _dice.Next(0.65f, 0.98f), 0.62f, 2, 0.12f, 0);
                }
            }

            _dice.Seed(wx, 0, wz, FlowerDice);
            bool flower = _settings.Flowers && Chance(Dice.Patches(wx, wz, 7, FlowerPatch) > 0.54f ? 0.45f : 0.06f);
            if (flower && _surface.Begin(light, 110, new Vector3(1.08f, 1.08f, 1.08f)))
            {
                // One kind leads in each part of the land.
                float kind = MathHelper.Clamp((Dice.Patches(wx, wz, 16, KindPatch) - 0.5f) * 1.5f + 0.5f, 0, 0.999f);
                Plant plant = FlowerKinds[_dice.Next() < 0.72f ? (int)(kind * FlowerKinds.Length) : _dice.Pick(FlowerKinds.Length)];
                float width = _dice.Next(0.58f, 0.8f), high = Math.Min(0.99f, width * _dice.Next(1f, 1.18f) * (plant == Plant.Lavender ? 1.1f : 1));
                _surface.Crossed(plant, x + _dice.Next(0.25f, 0.75f), y + 1, z + _dice.Next(0.25f, 0.75f), width, high, 1, 2, 0.06f, 0);
            }
            if (!_settings.Grass) return;

            _dice.Seed(wx, 0, wz, SmallDice);
            if (!flower && Chance(0.05f) && _surface.Begin(light, 0, Green(x, z, 1.05f)))
            {
                float a = x + 0.5f, c = z + 0.5f;
                _surface.Flat(Plant.Clover, a, y + 1, c, 0.95f, 0.025f);
                _surface.Flat(Plant.Clover, a, y + 1, c, 0.7f, 0.075f);
            }

            _dice.Seed(wx, 0, wz, ShadeDice);
            if (Chance(shade ? 0.30f : 0.012f))
            {
                if (_surface.Begin(light, 80, Green(x, z, 1)))
                    _surface.Fern(Plant.Fern, x + _dice.Next(0.35f, 0.65f), y + 1, z + _dice.Next(0.35f, 0.65f), _dice.Next(1f, 1.25f), _dice.Next(0.7f, 0.9f));
            }
            else if (shade && Chance(0.35f) && _surface.Begin(light, 0, Plain))
                _surface.Flat(Plant.FallenLeaves, x + 0.5f, y + 1, z + 0.5f, 0.95f, 0.025f);
            if (shade && Chance(0.05f))
                Mushrooms(_surface, _dice.Next() < 0.5f ? Plant.RedMushroom : Plant.BrownMushroom, x, y, z, light, 0.2f, 0.36f);
        }

        // Tall grass would hang over the crops in the next bed.
        bool BesideTaken(int x, int y, int z)
        {
            if (!_anyTaken) return false;
            for (int i = 0; i < 4; i++) if (Taken(x + Dx[i], y, z + Dz[i])) return true;
            return false;
        }

        void Desert(int x, int y, int z)
        {
            int wx = _worldX + x, wz = _worldZ + z, light = Light(x, y + 1, z), free = Free(x, y + 1, z, 2);
            _dice.Seed(wx, 0, wz, SandDice);
            bool beach = _anyWater && WaterNear(x, z, 4, y) < 5;
            if (!beach && Dice.Patches(wx, wz, 8, DryPatch) > 0.5f && Chance(0.42f))
            {
                float high = free > 1 ? _dice.Next(0.85f, 1.15f) : 0.85f;
                if (_surface.Begin(light, 60, Green(x, z, 1)))
                    _surface.Crossed(Plant.DryGrass, x + _dice.Next(0.15f, 0.85f), y + 1, z + _dice.Next(0.15f, 0.85f), _dice.Next(1f, 1.4f), high, 0.86f, 3, 0.16f, 0);
            }
            else if (!beach && Chance(0.035f)) DeadBush(x, y, z, light, free, Plain);
            else if (Chance(beach ? 0.02f : 0.05f)) Stones(_surface, x, y, z, light, new Vector3(1.2f, 1.1f, 0.9f));
        }

        void DeadBush(int x, int y, int z, int light, int free, Vector3 tint)
        {
            float width = _dice.Next(1f, 1.4f), high = Math.Min(width * 0.85f, free > 1 ? 2 : 0.95f);
            if (_surface.Begin(light, 90, tint))
                _surface.Crossed(Plant.DeadBush, x + 0.5f, y + 1, z + 0.5f, width, high, 1, 2, 0.08f, 0.75f);
        }

        void Snow(int x, int y, int z)
        {
            int wx = _worldX + x, wz = _worldZ + z, light = Light(x, y + 1, z);
            _dice.Seed(wx, 0, wz, SnowDice);
            if (Chance(Dice.Patches(wx, wz, 8, SnowPatch) > 0.5f ? 0.55f : 0.08f))
            {
                if (_surface.Begin(light, 20, new Vector3(1.25f, 1.25f, 1.25f) * _dice.Next(0.92f, 1.06f)))
                    _surface.Crossed(Plant.FrostGrass, x + _dice.Next(0.15f, 0.85f), y + 1, z + _dice.Next(0.15f, 0.85f), _dice.Next(0.9f, 1.3f), _dice.Next(0.8f, 1.1f), 0.72f, 3, 0.12f, 0.2f);
            }
            else if (Chance(0.05f))
            {
                if (_surface.Begin(light, 80, new Vector3(1.25f, 1.25f, 1.25f)))
                    _surface.Fern(Plant.FrostFern, x + 0.5f, y + 1, z + 0.5f, _dice.Next(1f, 1.2f), _dice.Next(0.75f, 0.92f));
            }
            else if (Chance(0.02f)) DeadBush(x, y, z, light, Free(x, y + 1, z, 2), new Vector3(0.9f, 0.9f, 1));
        }

        // ---- Lakes ----

        /// <summary>How many columns away the nearest water is that this soil lies in or just above. More than "far" if there is none.</summary>
        int WaterNear(int x, int z, int far, int y)
        {
            int best = far + 1;
            for (int c = Math.Max(-1, z - far); c <= Math.Min(16, z + far); c++)
                for (int a = Math.Max(-1, x - far); a <= Math.Min(16, x + far); a++)
                {
                    int i = BlockView.Column(a, c), top = _wetTop[i];
                    if (top < 0 || top < _wetLow[i] || y < top - 1 || y > top + 3) continue;
                    best = Math.Min(best, Math.Max(Math.Abs(a - x), Math.Abs(c - z)));
                }
            return best;
        }

        bool OnShore(int x, int y, int z)
        {
            int near = 3;
            for (int c = Math.Max(-1, z - 2); c <= Math.Min(16, z + 2); c++)
                for (int a = Math.Max(-1, x - 2); a <= Math.Min(16, x + 2); a++)
                {
                    int i = BlockView.Column(a, c);
                    // Only level with the water, where the ground is wet.
                    if (_wetTop[i] == y && _wetLow[i] <= y) near = Math.Min(near, Math.Max(Math.Abs(a - x), Math.Abs(c - z)));
                }
            return near < 3 && Reeds(x, y, z, near == 1 ? 0.45f : 0.2f, 0);
        }

        bool Reeds(int x, int y, int z, float chance, int depth)
        {
            int wx = _worldX + x, wz = _worldZ + z;
            _dice.Seed(wx, 0, wz, ReedDice);
            if (Dice.Patches(wx, wz, 6, ReedPatch) < 0.6f || !Chance(chance)) return false;
            float room = Free(x, y + 1, z, depth + 3);
            if (room < depth + 1.5f) return false;
            int light = Light(x, y + 1 + depth, z);
            int clumps = _dice.Next() < 0.3f ? 2 : 1;           // the lake must stay in sight
            for (int i = 0; i < clumps; i++)
            {
                float high = Math.Min(room, _dice.Next(1.55f, 2.1f) + depth * 0.85f);
                if (_surface.Begin(light, 90, Green(x, z, 0.86f)))
                    _surface.Crossed(Plant.Reed, x + _dice.Next(0.1f, 0.9f), y + 1, z + _dice.Next(0.1f, 0.9f), _dice.Next(1f, 1.3f), high, 1, 2, 0.12f, 0.25f);
            }
            return true;
        }

        void InWater(int x, int y, int z)
        {
            int c = BlockView.Column(x, z), top = _wetTop[c], depth = top - y;
            if ((Use(x, y, z) & Bed) != 0 && depth <= 2 && Reeds(x, y, z, depth == 1 ? 0.45f : 0.22f, depth)) return;

            int wx = _worldX + x, wz = _worldZ + z;
            _dice.Seed(wx, 0, wz, LilyDice);
            if (depth < 2 || depth > 6 || !IsAir(x, top + 1, z) || Dice.Patches(wx, wz, 6, LilyPatch) < 0.5f || !Chance(depth > 5 ? 0.12f : 0.34f)) return;

            // A pad may reach over its cell only where the same lake goes on.
            float lowX = SameLake(x - 1, z, top) ? 0 : 0.38f, highX = SameLake(x + 1, z, top) ? 1 : 0.62f;
            float lowZ = SameLake(x, z - 1, top) ? 0 : 0.38f, highZ = SameLake(x, z + 1, top) ? 1 : 0.62f;
            if (!SameLake(x - 1, z - 1, top) || !SameLake(x + 1, z - 1, top) || !SameLake(x - 1, z + 1, top) || !SameLake(x + 1, z + 1, top))
            {
                lowX = lowZ = 0.38f;
                highX = highZ = 0.62f;
            }
            int light = Light(x, top, z), pads = 1 + _dice.Pick(3);
            float spin = _dice.Next(0, 6.28f), surface = top + 0.87f;
            for (int i = 0; i < pads; i++)
            {
                if (!_surface.Begin(light, 120, Green(x, z, 1))) return;
                float radius = (i == 0 ? _dice.Next(0.3f, 0.4f) : _dice.Next(0.17f, 0.28f)), a = spin + i * 2.4f, away = i == 0 ? 0 : 0.36f + radius;
                float px = x + 0.5f + (float)Math.Cos(a) * away, pz = z + 0.5f + (float)Math.Sin(a) * away;
                px = MathHelper.Clamp(px, x + lowX, x + highX);
                pz = MathHelper.Clamp(pz, z + lowZ, z + highZ);
                // Each at its own height, so that pads that meet do not flicker.
                _surface.LilyPad(px, surface + i * 0.008f + ((wx & 1) + (wz & 1) * 2) * 0.002f, pz, radius);
                if (i == 0 && _dice.Next() < 0.35f && _surface.Begin(light, 150, new Vector3(1.1f, 1.1f, 1.1f)))
                    _surface.LilyFlower(px, surface + 0.012f, pz, _dice.Next(0.17f, 0.23f));
            }
        }

        bool SameLake(int x, int z, int top)
        {
            int c = BlockView.Column(x, z);
            return _wetTop[c] == top && _wetLow[c] <= top;
        }

        // ---- Vines ----

        /// <summary>The vines that hang in this column of cells, on the walls around it.</summary>
        void Vines(int x, int z)
        {
            int column = BlockView.Column(x, z), at = column * Height;
            for (int side = 0; side < 4; side++)
            {
                int wallX = x - Dx[side], wallZ = z - Dz[side], wall = BlockView.Column(wallX, wallZ), wallAt = wall * Height;
                for (int y = Height - 2; y > 1; y--)
                {
                    int type = _types[wallAt + y];
                    if (type != (int)BlockTypeEnum.Grass && type != (int)BlockTypeEnum.Dirt && type != (int)BlockTypeEnum.Leaves) continue;
                    if (_types[at + y] != 0 || _types[at + y - 1] != 0) continue;       // no vine is shorter than two blocks
                    bool leaves = type == (int)BlockTypeEnum.Leaves;
                    if (leaves)
                    {
                        if (_types[wallAt + y + 1] != 0 && _types[at + y + 1] == 0) continue;
                        // Palms and snowy trees have none.
                        BlockTypeEnum below = _ground[wall] < 0 ? BlockTypeEnum.Empty : (BlockTypeEnum)_types[wallAt + _ground[wall]];
                        if (below != BlockTypeEnum.Grass && below != BlockTypeEnum.Dirt) continue;
                    }
                    else if (type == (int)BlockTypeEnum.Grass) { if ((Uses[_types[wallAt + y + 1]] & (Air | Tree)) == 0) continue; }
                    // Dirt under grass is the edge only if something covers the grass from this side.
                    else if (_types[wallAt + y + 1] != (int)BlockTypeEnum.Grass || _types[at + y + 1] == 0) continue;
                    Vine(x, y, z, side, wallAt, leaves);
                }
            }
        }

        void Vine(int x, int y, int z, int side, int wallAt, bool leaves)
        {
            int wallX = _worldX + x - Dx[side], wallZ = _worldZ + z - Dz[side];
            _dice.Seed(wallX * 4 + side, y + _view.BottomY, wallZ, VineDice);
            float chance = Dice.Patches(wallX + wallZ, wallX - wallZ + 40, 4, VinePatch) > 0.5f ? 1.85f : 0.25f;
            if (!Chance(chance * (leaves ? 0.12f : 0.5f))) return;

            int most = leaves ? 2 + _dice.Pick(2) : 2 + _dice.Pick(6), length = 0, loose = 0;
            while (length < most && IsAir(x, y - length, z) && !Wet(x, y - length, z))
            {
                int use = Uses[_types[wallAt + y - length]];
                // Free ends sway below leaves and overhangs, but nothing hangs in front of what people built.
                if ((use & Wall) == 0 && ((use & Air) == 0 || ++loose > (leaves ? 2 : 1))) break;
                length++;
            }
            // Small steps in a slope stay open.
            if (length < 2 || length == 2 && !leaves && _dice.Next() < 0.6f) return;

            Shapes part = !HasSky(x, y, z) && y < _ground[BlockView.Column(x, z)] - 3 ? _caves : _surface;
            int light = Light(x, y, z);
            if (!part.Begin(light, 130, Green(x - Dx[side], z - Dz[side], 0.72f))) return;
            float cx = x + 0.5f - Dx[side] * 0.5f, cz = z + 0.5f - Dz[side] * 0.5f, near = _dice.Next(0.03f, 0.11f), far = _dice.Next(0.03f, 0.11f);
            bool blooms = _settings.Flowers && _dice.Next() < 0.35f;
            int look = _dice.Pick(2);
            for (int i = 0; i < length; i++)
            {
                bool end = i == length - 1;
                Plant plant = blooms ? (end ? Plant.FlowerVineEnd : Plant.FlowerVine) : Look(end ? Plant.VineEnd0 : Plant.Vine0, look);
                int below = end ? light : Light(x, y - i - 1, z);
                part.Vine(plant, cx, y - i, cz, Dx[side], Dz[side], near, far, i, light, below);
                light = below;
            }
        }

        bool HasSky(int x, int y, int z) { return y > _ground[BlockView.Column(x, z)]; }

        // ---- Caves ----

        void InCaves(int x, int z)
        {
            int column = BlockView.Column(x, z), at = column * Height, ground = _ground[column];
            for (int y = Math.Min(ground, Height - 1) - 1; y > 1; y--)
            {
                if (_types[at + y] != 0) continue;
                bool floor = (Uses[_types[at + y - 1]] & Cave) != 0, ceiling = (Uses[_types[at + y + 1]] & Cave) != 0;
                if (!floor && !ceiling || Wet(x, y, z) || NearPeople(x, y, z)) continue;
                Shapes part = y < ground - 3 ? _caves : _surface;
                if (floor) CaveFloor(part, x, y - 1, z);
                if (ceiling) CaveCeiling(part, x, y, z);
            }
        }

        void CaveFloor(Shapes part, int x, int y, int z)
        {
            if (Taken(x, y, z) || !Natural(x, y + 1, z)) return;
            int wx = _worldX + x, wz = _worldZ + z, wy = y + _view.BottomY, light = Light(x, y + 1, z);
            _dice.Seed(wx, wy, wz, FloorDice);
            // Ferns where daylight still falls in.
            if ((light & 15) > 6 && Chance(0.22f))
            {
                if (part.Begin(light, 80, Green(x, z, 1.05f)))
                    part.Fern(Plant.Fern, x + 0.5f, y + 1, z + 0.5f, _dice.Next(0.95f, 1.2f), _dice.Next(0.6f, 0.85f));
            }
            else if (Dice.Patches(wx + wy * 0.37f, wz - wy * 0.29f, 5, GlowPatch) > 0.64f && Chance(0.36f))
                Mushrooms(part, Plant.GlowMushroom, x, y, z, light, 0.24f, 0.55f);
            else if (Chance(0.045f)) Mushrooms(part, Plant.BrownMushroom, x, y, z, light, 0.16f, 0.3f);
            else if (Chance(0.07f)) Stones(part, x, y, z, light, Plain);
        }

        void CaveCeiling(Shapes part, int x, int y, int z)
        {
            _dice.Seed(_worldX + x, y + _view.BottomY, _worldZ + z, CeilingDice);
            if (!Chance(0.22f)) return;
            int free = 0;
            while (free < 5 && y - free >= 0 && IsAir(x, y - free, z) && !Wet(x, y - free, z)) free++;
            if (free < 4) return;
            bool roots = _dice.Next() < 0.45f || !_settings.Vines;
            float length = _dice.Next(1.1f, Math.Min(2.5f, free - 1.4f)), width = _dice.Next(0.8f, 1.05f);
            if (part.Begin(Light(x, y, z), 90, roots ? Plain * _dice.Next(0.85f, 1.1f) : Green(x, z, 1)))
                part.Hanging(roots ? Plant.Roots : Look(Plant.VineEnd0, _dice.Pick(2)), x + 0.5f, y + 1, z + 0.5f, width, length);
        }

        /// <summary>
        /// Tunnels that players dig are mostly two high and one wide. Caves are roomier, so plants wait for more room than that
        /// and do not shoot up behind the pickaxe.
        /// </summary>
        bool Natural(int x, int y, int z)
        {
            if (Free(x, y, z, 3) < 3) return false;
            int open = 0;
            for (int c = -1; c <= 1; c++)
                for (int a = -1; a <= 1; a++)
                    if (IsAir(x + a, y + 1, z + c)) open++;
            return open > 5;
        }

        // ---- Groups of small things ----

        void Mushrooms(Shapes part, Plant plant, int x, int y, int z, int light, float small, float big)
        {
            int count = 1 + _dice.Pick(3);
            float spin = _dice.Next(0, 6.28f), size = _dice.Next(small * 1.3f, big), cx = x + _dice.Next(0.35f, 0.65f), cz = z + _dice.Next(0.35f, 0.65f);
            for (int i = 0; i < count; i++)
            {
                if (!part.Begin(light, 120, Plain * _dice.Next(0.94f, 1.06f))) return;
                float s = i == 0 ? size : size * _dice.Next(0.45f, 0.75f), a = spin + i * 2.3f, away = i == 0 ? 0 : size * _dice.Next(0.5f, 0.8f);
                // The next cell may be lower or a wall.
                float px = MathHelper.Clamp(cx + (float)Math.Cos(a) * away, x + 0.08f, x + 0.92f), pz = MathHelper.Clamp(cz + (float)Math.Sin(a) * away, z + 0.08f, z + 0.92f);
                part.Mushroom(plant, px, y + 1, pz, s, plant == Plant.GlowMushroom ? 255 : 0);
            }
        }

        void Stones(Shapes part, int x, int y, int z, int light, Vector3 tint)
        {
            int count = 2 + _dice.Pick(3);
            float spin = _dice.Next(0, 6.28f);
            for (int i = 0; i < count; i++)
            {
                if (!part.Begin(light, 20, tint * _dice.Next(0.82f, 1.1f))) return;
                float size = i == 0 ? _dice.Next(0.09f, 0.17f) : _dice.Next(0.035f, 0.09f), a = spin + i * 2.1f, away = i == 0 ? 0 : _dice.Next(0.15f, 0.32f);
                part.Stone(x + 0.5f + (float)Math.Cos(a) * away, y + 1, z + 0.5f + (float)Math.Sin(a) * away, size);
            }
        }
    }
}
