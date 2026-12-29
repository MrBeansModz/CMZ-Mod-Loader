using System;
using System.Collections.Generic;
using DNA.CastleMinerZ.Terrain;

namespace NewWorlds
{
    /// <summary>
    /// Draws the structures out of the game's own blocks, with the looks and shapes of the More Blocks mod. Part of the land's recipe: see the warning in DeepLand.
    /// </summary>
    static class Blueprints
    {
        const BlockTypeEnum Air = BlockTypeEnum.Empty, Rock = BlockTypeEnum.Rock, Wood = BlockTypeEnum.Wood, Log = BlockTypeEnum.Log,
            Lantern = BlockTypeEnum.Lantern, Leaves = BlockTypeEnum.Leaves;

        public static Plan Draw(Site site)
        {
            Plan plan = new Plan(site);
            Random random = new Random(site.Seed);
            switch (site.What)
            {
                case Structure.Ruins: Ruins(plan, site, random); break;
                case Structure.Tower: Tower(plan, site, random); break;
                case Structure.Dungeon: new Dungeon(plan, site, random).Draw(); break;
                default: new Dragon(plan, site, random).Draw(); break;
            }
            return plan.Finish();
        }

        /// <summary>Bricks, some of them old.</summary>
        public static int Bricks(Random random)
        {
            int n = random.Next(100);
            return Stone.Of(n < 9 ? Stone.CrackedBricks : n < 19 ? Stone.MossyBricks : Stone.Bricks);
        }

        /// <summary>The walls of an old hall, overgrown, with columns and an altar.</summary>
        static void Ruins(Plan p, Site s, Random random)
        {
            int y0 = s.Y;
            bool sandy = s.Area == DeepLand.Desert;
            BlockTypeEnum soil = sandy ? BlockTypeEnum.Sand : BlockTypeEnum.Grass;
            Func<int> cobble = () => Stone.Of(sandy ? Stone.Sandstone : random.Next(100) < 35 ? Stone.MossyCobble : Stone.Cobble);
            int smooth = sandy ? Stone.Limestone : Stone.Bricks;
            double a = random.NextDouble() * 6.28, b = random.NextDouble() * 6.28;
            for (int z = -12; z <= 12; z++)
                for (int x = -12; x <= 12; x++)
                {
                    p.Hold(x, y0, z);
                    for (int y = 1; y < 14; y++) p.Set(x, y0 + y, z, Air);
                    int ground = random.Next(10);
                    p.Set(x, y0, z, ground < 5 ? cobble() : ground < 6 ? Stone.Of(Stone.Gravel) : (int)soil);
                    bool alongX = Math.Abs(z) == 12, alongZ = Math.Abs(x) == 12;
                    if (!alongX && !alongZ) continue;
                    int tall = (int)(5.5 + Math.Sin(x * 0.7 + z * 0.5 + a) * 2.2 + Math.Sin(x * 0.23 - z * 0.41 + b) * 3) + random.Next(2);
                    tall = Math.Max(0, Math.Min(10, tall));
                    bool door = x == 0 || z == 0 || Math.Abs(x) == 1 && z == -12;
                    bool window = ((alongX ? x : z) + 12) % 6 == 3;
                    for (int y = 1; y <= tall; y++)
                        if (!(door && y < 5) && !(window && y >= 3 && y <= 5)) p.Set(x, y0 + y, z, cobble());
                    int crumbled = random.Next(100);
                    if (tall > 3 && !sandy && crumbled < 30) p.Set(x, y0 + tall + 1, z, Leaves);
                    else if (tall > 0 && crumbled < 65 && !(door && tall < 5) && !(window && tall >= 2 && tall < 5))
                        p.Set(x, y0 + tall + 1, z, Stone.Of(Rock, sandy ? Stone.Sandstone : Stone.Cobble, Stone.SlabBottom));
                }

            int[] columns = new int[6];
            for (int i = 0; i < 6; i++)
            {
                int x = i < 3 ? -7 : 7, z = (i % 3 - 1) * 6, tall = columns[i] = random.Next(2, 10);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        // A foot of steps, and a head of the same upside down. The corners form by themselves.
                        int side = dx != 0 ? Stone.StairsTo(-dx, 0) : Stone.StairsTo(0, -dz);
                        p.Set(x + dx, y0 + 1, z + dz, Stone.Of(Rock, smooth, side));
                        if (tall > 6) p.Set(x + dx, y0 + tall, z + dz, Stone.Of(Rock, smooth, side + 4));
                    }
                for (int y = 1; y <= tall; y++) p.Set(x, y0 + y, z, Stone.Of(smooth));
            }
            // A beam still lies on one of the columns, and another one has fallen.
            for (int i = 0; i < 6; i++) if (columns[0] > 6) p.Set(-6 + i, y0 + columns[0] + 1, -6, Stone.Of(smooth));
            for (int i = 0; i < 7; i++) p.Set(-3 + i, y0 + 1, 2 + i / 3, Stone.Of(smooth));

            for (int dx = -2; dx <= 2; dx++)
            {
                p.Set(dx, y0 + 1, 8, Stone.Of(smooth));
                p.Set(dx, y0 + 1, 7, Stone.Of(Rock, smooth, Stone.StairsTo(0, 1)));
            }
            p.Set(-2, y0 + 2, 8, Lantern);
            p.Set(2, y0 + 2, 8, Lantern);
            p.Set(0, y0 + 2, 8, BlockTypeEnum.LootBlock);
        }

        /// <summary>A round tower with a stair along the inside of its wall, up to the roof.</summary>
        static void Tower(Plan p, Site s, Random random)
        {
            const int Story = 9;
            const double Turn = 0.30;           // how far the stair turns with each step
            int y0 = s.Y, roof = Math.Min(3, (124 - 5 - y0) / Story) * Story;
            for (int z = -8; z <= 8; z++)
                for (int x = -8; x <= 8; x++)
                {
                    double r = Math.Sqrt(x * x + z * z), around = Math.Atan2(z, x);
                    if (r <= 8) p.Hold(x, y0, z);
                    // The layer of the lowest stair step here. The next one is a full turn higher.
                    double from = around - (Math.PI / 2 + 0.8);
                    while (from < 0) from += Math.PI * 2;
                    int step = r > 2.6 && r <= 5.25 ? 1 + (int)(from / Turn) : 1000;
                    int lap = (int)Math.Round(Math.PI * 2 / Turn);
                    // Upward is the way around the middle. Only a step that is higher than the one behind it is a stair.
                    int ux = Math.Abs(z) > Math.Abs(x) ? -Math.Sign(z) : 0, uz = ux == 0 ? Math.Sign(x) : 0;
                    double back = Math.Atan2(z - uz, x - ux) - (Math.PI / 2 + 0.8);
                    while (back < 0) back += Math.PI * 2;
                    double rb = Math.Sqrt((x - ux) * (x - ux) + (z - uz) * (z - uz));
                    int stair = Stone.Of(Wood, 0, rb > 2.6 && rb <= 5.25 && (1 + (int)(back / Turn)) % lap == (step - 1) % lap ? Stone.StairsTo(ux, uz) : 0);
                    for (int y = 0; y <= roof + 4 && y0 + y < 125; y++)
                    {
                        double wall = y == 0 || y >= roof ? 7.6 : y < 4 ? 6.4 + (3 - y) * 0.4 : 6.4;
                        if (r > wall) continue;
                        bool ring = r > wall - 1.15;
                        int block = (int)Air;
                        int below = y < step ? 1000 : (y - step) % lap;         // layers from the stair up to here
                        if (y == 0) block = Bricks(random);
                        else if (y > roof)
                        {
                            if (ring && (y <= roof + 1 || y <= roof + 3 && (int)((around + Math.PI) * 8 / Math.PI) % 2 == 0)) block = Bricks(random);
                            else if (ring && y == roof + 2) block = Stone.Of(Rock, Stone.Bricks, Stone.SlabBottom);
                        }
                        else if (y < roof && r > 5.25)
                        {
                            bool door = z > 0 && Math.Abs(x) <= 1 && y <= 4;
                            bool slit = (x == 0 || z == 0) && y % Story >= 5 && y % Story <= 7;
                            // One side of the top has fallen down.
                            bool broken = y < roof && y > roof - 6 && x > 2 && z > -1 && y > roof + 12 - x * 2 - z * 1.6;
                            if (!door && !slit && !broken) block = Bricks(random);
                        }
                        else if (below == 0) block = y == roof ? (int)Wood : stair;
                        else if (y % Story == 0 && below > 4) block = y == roof && r > 5.25 ? Bricks(random) : (int)Wood;
                        p.Set(x, y0 + y, z, block);
                    }
                }

            for (int story = 0; story < roof / Story; story++)
            {
                p.Set(0, y0 + story * Story + 1, 0, Log);
                p.Set(0, y0 + story * Story + 2, 0, Lantern);
            }
            if (roof >= 2 * Story) p.Set(-1, y0 + Story + 1, 0, s.Distance > 2600 ? BlockTypeEnum.AlienSpawnOff : BlockTypeEnum.EnemySpawnOff);
            for (int i = 0; i < 4; i++) p.Set(i == 0 ? 7 : i == 1 ? -7 : 0, y0 + roof + 2, i == 2 ? 7 : i == 3 ? -7 : 0, Lantern);
            p.Set(-2, y0 + 4, 7, Lantern);
            p.Set(2, y0 + 4, 7, Lantern);
            p.Set(0, y0 + roof + 1, 0, BlockTypeEnum.LuckyLootBlock);
            for (int i = 0; i < 22; i++)
            {
                double a = random.NextDouble() * 1.6, r = 9 + random.NextDouble() * 4;
                int x = (int)(r * Math.Cos(a)), z = (int)(r * Math.Sin(a));
                p.Hold(x, y0, z);
                p.Set(x, y0 + 1, z, Stone.Of(Rock, random.Next(3) == 0 ? Stone.MossyCobble : Stone.Cobble, random.Next(2) * Stone.SlabBottom));
            }
        }
    }

    /// <summary>Rooms and passages deep in the rock, under a small ruin with a spiral stair.</summary>
    class Dungeon
    {
        const BlockTypeEnum Air = BlockTypeEnum.Empty, Rock = BlockTypeEnum.Rock, Wood = BlockTypeEnum.Wood, Log = BlockTypeEnum.Log, Lantern = BlockTypeEnum.Lantern;
        const int Lowest = 31, Highest = 57;        // above hell, below the deepest lake
        const int Limit = 54;

        class Room { public int X, Z, Y, W, D, H; }        // middle, floor, half sizes, height
        class Way { public Room From, To; public bool AlongX; public int Side; }

        static readonly int[] RingX = { -1, 0, 1, 1, 1, 0, -1, -1 }, RingZ = { -1, -1, -1, 0, 1, 1, 1, 0 };

        readonly Plan _plan;
        readonly Site _site;
        readonly Random _random;
        readonly List<Room> _rooms = new List<Room>();
        readonly List<Way> _ways = new List<Way>();

        public Dungeon(Plan plan, Site site, Random random) { _plan = plan; _site = site; _random = random; }

        public void Draw()
        {
            _rooms.Add(new Room { X = 0, Z = 0, Y = 50, W = 5, D = 5, H = 6 });
            int count = 6 + _random.Next(3);
            for (int i = 0; i < 160 && _rooms.Count < count; i++) Add(5 + _random.Next(3), 5 + _random.Next(3), 5 + _random.Next(2));
            for (int i = 0, had = _rooms.Count; i < 300 && _rooms.Count == had; i++) Add(8, 8, 8);

            foreach (Room r in _rooms) Walls(r.X - r.W - 1, r.Y - 1, r.Z - r.D - 1, r.X + r.W + 1, r.Y + r.H, r.Z + r.D + 1);
            foreach (Way w in _ways) Passage(w, true);
            Shaft(true);
            foreach (Room r in _rooms) Box(r.X - r.W, r.Y, r.Z - r.D, r.X + r.W, r.Y + r.H - 1, r.Z + r.D, Air);
            foreach (Way w in _ways) Passage(w, false);
            for (int i = 0; i < _rooms.Count; i++) Furnish(_rooms[i], i);
            Shaft(false);
            Hut();
        }

        /// <summary>Tries to put a room beside one that is already there.</summary>
        void Add(int w, int d, int h)
        {
            // Mostly on from the newest room, so that the way is long.
            Room from = _rooms[_random.Next(3) == 0 ? _random.Next(_rooms.Count) : _rooms.Count - 1];
            int side = _random.Next(4), gap = 6 + _random.Next(6), shift = _random.Next(-3, 4), fall = _random.Next(-8, 3);
            bool alongX = side < 2;
            int sign = (side & 1) == 0 ? 1 : -1;
            Room r = new Room { W = w, D = d, H = h };
            r.X = from.X + (alongX ? sign * (from.W + gap + w + 1) : shift);
            r.Z = from.Z + (alongX ? shift : sign * (from.D + gap + d + 1));
            r.Y = Math.Max(Lowest, Math.Min(Highest - h, Math.Max(from.Y - gap, Math.Min(from.Y + gap, from.Y + fall))));
            if (Math.Abs(r.X) + w > Limit || Math.Abs(r.Z) + d > Limit) return;
            Way way = new Way { From = from, To = r, AlongX = alongX, Side = alongX ? r.Z : r.X };
            foreach (Room o in _rooms)
            {
                if (Math.Abs(o.X - r.X) < o.W + w + 3 && Math.Abs(o.Z - r.Z) < o.D + d + 3) return;
                if (o == from) continue;
                // Nor may the passage run into another room.
                int mx = alongX ? (from.X + r.X) / 2 : way.Side, mz = alongX ? way.Side : (from.Z + r.Z) / 2;
                int hw = alongX ? Math.Abs(from.X - r.X) / 2 : 2, hd = alongX ? 2 : Math.Abs(from.Z - r.Z) / 2;
                if (Math.Abs(o.X - mx) < o.W + hw + 3 && Math.Abs(o.Z - mz) < o.D + hd + 3) return;
            }
            foreach (Way o in _ways)
            {
                int ox0 = o.AlongX ? Math.Min(o.From.X, o.To.X) : o.Side - 2, ox1 = o.AlongX ? Math.Max(o.From.X, o.To.X) : o.Side + 2;
                int oz0 = o.AlongX ? o.Side - 2 : Math.Min(o.From.Z, o.To.Z), oz1 = o.AlongX ? o.Side + 2 : Math.Max(o.From.Z, o.To.Z);
                if (r.X + w + 2 >= ox0 && r.X - w - 2 <= ox1 && r.Z + d + 2 >= oz0 && r.Z - d - 2 <= oz1) return;
            }
            _rooms.Add(r);
            _ways.Add(way);
        }

        void Walls(int x0, int y0, int z0, int x1, int y1, int z1)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    for (int y = y0; y <= y1; y++) _plan.Set(x, y, z, Blueprints.Bricks(_random));
        }

        void Box(int x0, int y0, int z0, int x1, int y1, int z1, BlockTypeEnum block)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    for (int y = y0; y <= y1; y++) _plan.Set(x, y, z, block);
        }

        /// <summary>A passage three blocks wide. Where the rooms lie at different depths it is a stair.</summary>
        void Passage(Way w, bool walls)
        {
            int a = w.AlongX ? w.From.X : w.From.Z, b = w.AlongX ? w.To.X : w.To.Z, sign = b > a ? 1 : -1;
            int start = a + sign * ((w.AlongX ? w.From.W : w.From.D) + 1), end = b - sign * ((w.AlongX ? w.To.W : w.To.D) + 1);
            int steps = Math.Abs(end - start) + 1;
            for (int i = 0; i < steps; i++)
            {
                int along = start + sign * i, y = Depth(w, i, steps), up = w.To.Y > w.From.Y ? sign : -sign;
                bool stair = y > Depth(w, w.To.Y > w.From.Y ? i - 1 : i + 1, steps);
                int floor = Stone.Of(Rock, Stone.Bricks, !stair ? 0 : w.AlongX ? Stone.StairsTo(up, 0) : Stone.StairsTo(0, up));
                int wide = walls ? 2 : 1;
                for (int side = -wide; side <= wide; side++)
                {
                    int x = w.AlongX ? along : w.Side + side, z = w.AlongX ? w.Side + side : along;
                    if (walls) Walls(x, y - 2, z, x, y + 5, z);
                    else
                    {
                        Box(x, y, z, x, y + 3, z, Air);
                        _plan.Set(x, y - 1, z, floor);
                    }
                }
                if (!walls && i == steps / 2) _plan.Set(w.AlongX ? along : w.Side, y + 4, w.AlongX ? w.Side : along, Lantern);
            }
        }

        /// <summary>The height of a passage after some steps. Step -1 is in the first room and the last one in the other.</summary>
        static int Depth(Way w, int i, int steps) { return (int)Math.Round(w.From.Y + (w.To.Y - w.From.Y) * (i + 1.0) / (steps + 1)); }

        void Furnish(Room r, int index)
        {
            bool last = index == _rooms.Count - 1;
            for (int side = 0; side < 4; side++)
            {
                int x = r.X + (side < 2 ? r.W : -r.W), z = r.Z + ((side & 1) == 0 ? r.D : -r.D);
                for (int y = 0; y < r.H; y++) _plan.Set(x, r.Y + y, z, y == 2 ? Lantern : Log);
            }
            for (int x = -r.W; x <= r.W; x++)
                for (int z = -r.D; z <= r.D; z++)
                    {
                        int old = _random.Next(100);
                        if (old < 16) _plan.Set(r.X + x, r.Y - 1, r.Z + z, Stone.Of(old < 6 ? Stone.Gravel : Stone.Cobble));
                        else if (last) _plan.Set(r.X + x, r.Y - 1, r.Z + z, Stone.Of(Stone.Slate));
                    }
            if (index == 0) return;

            BlockTypeEnum guard = _site.Distance > 2600 ? BlockTypeEnum.AlienSpawnOff : BlockTypeEnum.EnemySpawnOff;
            if (!last)
            {
                if (_random.Next(4) != 0) _plan.Set(r.X, r.Y, r.Z, guard);
                if (_random.Next(2) == 0) _plan.Set(r.X + r.W - 1, r.Y, r.Z - r.D, BlockTypeEnum.LootBlock);
                return;
            }
            // The last room: two pools of lava, and the treasure behind the guardian.
            for (int side = -1; side <= 1; side += 2)
                if (r.W >= 7)
                    Box(r.X + side * 5 - 1, r.Y - 1, r.Z - r.D + 2, r.X + side * 5 + 1, r.Y - 1, r.Z + r.D - 2, BlockTypeEnum.SurfaceLava);
            Box(r.X - 1, r.Y, r.Z - 1, r.X + 1, r.Y, r.Z + 1, BlockTypeEnum.BloodStone);
            _plan.Set(r.X, r.Y + 1, r.Z, _site.Distance > 2600 ? guard : BlockTypeEnum.EnemySpawnRareOff);
            _plan.Set(r.X - 2, r.Y, r.Z - r.D, BlockTypeEnum.LuckyLootBlock);
            _plan.Set(r.X + 2, r.Y, r.Z - r.D, BlockTypeEnum.LuckyLootBlock);
        }

        void Shaft(bool walls)
        {
            Room r = _rooms[0];
            if (walls) { Walls(-2, r.Y + r.H, -2, 2, _site.Y, 2); return; }
            Box(-1, r.Y, -1, 1, _site.Y + 5, 1, Air);
            for (int y = r.Y; y <= _site.Y; y++)
            {
                _plan.Set(0, y, 0, (_site.Y - y) % 6 == 3 ? Lantern : Log);
                int step = (_site.Y - y) % 8;
                int below = (step + 1) % 8;
                _plan.Set(RingX[step], y, RingZ[step], Stone.Of(Wood, 0, y == _site.Y ? 0 : Stone.StairsTo(RingX[step] - RingX[below], RingZ[step] - RingZ[below])));
            }
        }

        /// <summary>What is left of the house over the entrance.</summary>
        void Hut()
        {
            int y0 = _site.Y;
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                {
                    if (Math.Abs(x) <= 1 && Math.Abs(z) <= 1) continue;
                    _plan.Hold(x, y0, z);
                    Box(x, y0 + 1, z, x, y0 + 6, z, Air);
                    _plan.Set(x, y0, z, Stone.Of(_random.Next(3) == 0 ? Stone.MossyCobble : Stone.Cobble));
                    bool corner = Math.Abs(x) == 4 && Math.Abs(z) == 4, wall = Math.Abs(x) == 4 || Math.Abs(z) == 4;
                    if (!wall || Math.Abs(x) <= 1 || !corner && Math.Abs(z) <= 1) continue;
                    int tall = corner ? 5 : 1 + _random.Next(4);
                    for (int y = 1; y <= tall; y++) _plan.Set(x, y0 + y, z, Blueprints.Bricks(_random));
                    if (!corner) _plan.Set(x, y0 + tall + 1, z, Stone.Of(Rock, Stone.Bricks, Stone.SlabBottom));
                    if (corner) _plan.Set(x, y0 + 4, z, Lantern);
                }
        }
    }

    /// <summary>The bones of a giant dragon, about 75 blocks long, with its head raised.</summary>
    class Dragon
    {
        const int Air = (int)BlockTypeEnum.Empty;
        static readonly int Bone = Stone.Of(Stone.Bone);

        readonly Plan _plan;
        readonly int _turn;
        readonly double _y;

        struct Point
        {
            public double X, Y, Z;
            public Point(double x, double y, double z) { X = x; Y = y; Z = z; }
        }

        public Dragon(Plan plan, Site site, Random random)
        {
            _plan = plan;
            _y = site.Y;
            _turn = random.Next(4);
        }

        /// <summary>The dragon is drawn looking along x, and turned by quarters.</summary>
        void Set(int x, int y, int z, int block)
        {
            if (_turn == 0) _plan.Set(x, y, z, block);
            else if (_turn == 1) _plan.Set(-z, y, x, block);
            else if (_turn == 2) _plan.Set(-x, y, -z, block);
            else _plan.Set(z, y, -x, block);
        }

        void Ball(double x, double y, double z, double r)
        {
            for (int i = (int)Math.Floor(x - r); i <= x + r; i++)
                for (int j = (int)Math.Floor(y - r); j <= y + r; j++)
                    for (int k = (int)Math.Floor(z - r); k <= z + r; k++)
                    {
                        double dx = i + 0.5 - x, dy = j + 0.5 - y, dz = k + 0.5 - z;
                        if (dx * dx + dy * dy + dz * dz <= r * r) Set(i, j, k, Bone);
                    }
        }

        void Line(Point a, Point b, double from, double to)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
            int n = (int)(Math.Sqrt(dx * dx + dy * dy + dz * dz) * 1.6) + 1;
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n;
                // At least one block at every step, or thin bones would have gaps.
                Ball(a.X + dx * t, a.Y + dy * t, a.Z + dz * t, from + (to - from) * t);
                Set((int)Math.Floor(a.X + dx * t), (int)Math.Floor(a.Y + dy * t), (int)Math.Floor(a.Z + dz * t), Bone);
            }
        }

        public void Draw()
        {
            const int N = 150;
            double h = _y;
            Point[] spine = new Point[N + 1];
            for (int i = 0; i <= N; i++)
            {
                double s = (double)i / N, y;
                if (s < 0.38) y = h + 1 + Math.Pow(s / 0.38, 1.6) * 9;
                else if (s < 0.7) y = h + 10 + Math.Sin((s - 0.38) / 0.32 * Math.PI) * 3;
                else y = h + 10 + Math.Pow((s - 0.7) / 0.3, 1.3) * 9;
                spine[i] = new Point(-42 + s * 66, y, 11 * Math.Sin(s * 5.2 - 0.6));
                Ball(spine[i].X, y, spine[i].Z, 0.75 + 1.1 * Math.Pow(Math.Max(0, Math.Sin(Math.Min(1, s * 1.15) * Math.PI)), 0.8));
                Set((int)Math.Floor(spine[i].X), (int)Math.Floor(y), (int)Math.Floor(spine[i].Z), Bone);
            }
            for (int i = 6; i < N; i += 6)
            {
                Point p = spine[i];
                Line(new Point(p.X, p.Y + 1, p.Z), new Point(p.X - 1, p.Y + 2.2 + 2 * Math.Sin(i * Math.PI / N), p.Z), 0.6, 0.5);
            }
            Ribs(spine);
            Wings(spine[98]);
            Legs(spine[62], 9);
            Legs(spine[100], 8);
            Skull(spine[N]);
            for (int i = 0; i < 3; i++) Set((int)spine[82].X + (i == 1 ? 1 : 0), (int)h + 1, (int)spine[82].Z + (i == 2 ? 1 : 0), (int)BlockTypeEnum.LuckyLootBlock);
        }

        void Ribs(Point[] spine)
        {
            for (int i = 58; i < 106; i += 7)
            {
                Point p = spine[i];
                double dx = spine[i + 1].X - p.X, dz = spine[i + 1].Z - p.Z, length = Math.Sqrt(dx * dx + dz * dz);
                double wide = 5 + 4.2 * Math.Sin(Math.Max(0, Math.Min(1, (i / 150.0 - 0.38) / 0.33)) * Math.PI);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (i == 79 && side == 1) continue;         // one is missing
                    Point last = p;
                    for (int k = 1; k <= 12; k++)
                    {
                        double a = k / 12.0 * 2.5, out1 = wide * Math.Sin(a) * side;
                        Point next = new Point(p.X - dz / length * out1, p.Y - (1 - Math.Cos(a)) * wide * 0.72, p.Z + dx / length * out1);
                        Line(last, next, 0.72, 0.6);
                        last = next;
                    }
                }
            }
        }

        void Wings(Point p)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                // One wing still stands, the other one has come down.
                Point elbow = new Point(p.X - 6, p.Y + (side < 0 ? 13 : 5), p.Z + side * 13);
                Point wrist = new Point(p.X + 3, side < 0 ? p.Y + 17 : _y + 3, p.Z + side * 25);
                Line(p, elbow, 1.5, 1.1);
                Line(elbow, wrist, 1.1, 0.9);
                for (int k = 0; k < 3; k++)
                {
                    double dx = k == 0 ? -4 : k == 1 ? -14 : -22, dz = k == 0 ? 12 : k == 1 ? 9 : 4.5;
                    Point tip = new Point(wrist.X + dx, _y + 1, wrist.Z + side * dz);
                    Point middle = new Point((wrist.X + tip.X) / 2, Math.Max(_y + 2, (wrist.Y + tip.Y) / 2 + 3), (wrist.Z + tip.Z) / 2);
                    Line(wrist, middle, 0.8, 0.65);
                    Line(middle, tip, 0.65, 0.5);
                }
            }
        }

        void Legs(Point p, int wide)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Point knee = new Point(p.X + 4, _y + 6, p.Z + side * wide), foot = new Point(p.X - 1, _y + 1, p.Z + side * (wide + 3));
                Line(new Point(p.X, p.Y - 1, p.Z), knee, 1.3, 1);
                Line(knee, foot, 1, 0.8);
                for (int claw = -2; claw <= 2; claw += 2) Line(foot, new Point(foot.X + 4, _y + 1, foot.Z + claw), 0.6, 0.5);
            }
        }

        void Skull(Point neck)
        {
            double x = neck.X + 5, y = neck.Y + 1, z = neck.Z + 1;
            for (int i = -4; i < 12; i++)
            {
                double wide = i < 3 ? 3.6 : 3.6 - (i - 3) * 0.2, tall = i < 2 ? 3.2 : 3.2 - (i - 2) * 0.2;
                for (double k = -wide; k <= wide; k += 0.5)
                    for (double j = 0; j < tall; j += 0.5) Bit(x + i, y + j, z + k, Bone);
                if (i < 0 || i > 10) continue;
                for (int side = -1; side <= 1; side += 2)       // the open jaw, with teeth above it
                {
                    double k = side * (wide - 0.4);
                    Bit(x + i, y - 2 - i * 0.28, z + k, Bone);
                    Bit(x + i, y - 3 - i * 0.28, z + k, Bone);
                    if (i % 2 == 0) Bit(x + i, y - 1, z + k, Bone);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 1; i < 3; i++)
                    for (int j = 1; j < 3; j++)
                    {
                        Bit(x + i, y + j, z + side * 3.4, Air);
                        Bit(x + i, y + j, z + side * 2.6, Air);
                    }
                Line(new Point(x - 3, y + 3, z + side * 2.4), new Point(x - 11, y + 7, z + side * 5), 1.2, 0.55);
                Bit(x + 10, y + 1, z + side * 0.9, Air);
            }
        }

        void Bit(double x, double y, double z, int block) { Set((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z), block); }
    }
}
