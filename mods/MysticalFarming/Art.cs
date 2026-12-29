using System;
using System.Collections.Generic;
using CMZLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// Every texture of the mod, drawn in code with no external files: item icons (IconPainter), the soil and its
    /// glowing marks, and the leaves, bark and fruit that Plants wraps around its 3D shapes.
    /// The Draw* methods need no graphics device.
    /// </summary>
    public static class Art
    {
        public const int GroundSize = 256, SkinSize = 256;

        public static Texture2D[] TierEssence = new Texture2D[Farm.AllTiers];
        public static Texture2D SeedBase, Fertilizer, FertilizedEssence;
        public static Texture2D[] Accelerators = new Texture2D[Farm.AllTiers];   // by tier
        public static Texture2D[] Cans = new Texture2D[Farm.AllTiers], Scythes = new Texture2D[Farm.AllTiers];   // by tier
        public static Texture2D Shard;
        public static Texture2D SouliumDust, SouliumSeedBase, SouliumDagger, EmptyJar, CognizantDust, AwakenedDagger;
        public static Texture2D[] SoulJars = new Texture2D[4];       // by SoulKind
        public static Texture2D[][] AugmentIcons;                    // by kind, then level
        public static Texture2D[] Ingots = new Texture2D[Farm.AllTiers];         // by tier
        public static Texture2D[][] EssenceTools;                    // by kind, then tier
        public static Texture2D[][] Armor;                           // by tier, then piece
        public static Texture2D[] Seeds, CropEssence;                // by CropDef.Index

        /// <summary>Tilled soil from above, and the marks of each tier that lie on it, transparent in between.</summary>
        public static Texture2D Soil;
        public static Texture2D[] Farmland = new Texture2D[Farm.AllTiers];       // by tier
        public static Texture2D[] Marks = new Texture2D[Farm.AllTiers];
        /// <summary>Four pictures: leaf, stem, stone and crystal. See Plants for where each one is.</summary>
        public static Texture2D PlantSkin;

        static readonly List<Pictures.Job> Others = new List<Pictures.Job>();

        /// <summary>For the parts of the mod with their own pictures. Call it before Build. Paint runs on any thread, often not at all because the
        /// picture is still there from an earlier start (see Pictures), so it must do nothing else. It returns a square picture whose side is a
        /// power of two; keep gets the finished texture. From 64 on it is stored in a quarter of the memory, which changes the colors by about 1 in 100.</summary>
        public static void Paint(Func<Color[]> paint, Action<Texture2D> keep) { Others.Add(new Pictures.Job { Paint = paint, Keep = keep }); }

        /// <summary>The same for soft lights and smooth, plain areas that are drawn very large: every color stays exactly as painted.</summary>
        public static void PaintExact(Func<Color[]> paint, Action<Texture2D> keep) { Others.Add(new Pictures.Job { Paint = paint, Keep = keep, Exact = true }); }

        /// <summary>The same for an awakened item's icon: it gets sparks, and a band of light that runs over it (see Shimmer).</summary>
        public static void PaintShining(Func<Color[]> paint, Action<Texture2D> keep) { Others.Add(new Pictures.Job { Paint = paint, Keep = keep, Shines = true }); }

        public static void Build(GraphicsDevice device) { Pictures.Make(device, Jobs()); }

        /// <summary>Every picture of the mod: those here and those that the parts asked for.</summary>
        internal static List<Pictures.Job> Jobs()
        {
            Seeds = new Texture2D[Farm.CropSlots];
            CropEssence = new Texture2D[Farm.CropSlots];
            Armor = new Texture2D[Farm.BasicTiers][];
            AugmentIcons = new Texture2D[Augments.All.Length][];
            EssenceTools = new Texture2D[Farm.ToolKinds.Length][];
            for (int i = 0; i < EssenceTools.Length; i++) EssenceTools[i] = new Texture2D[Farm.AllTiers];

            List<Pictures.Job> jobs = new List<Pictures.Job>();
            Action<Func<Color[]>, Action<Texture2D>> add = delegate(Func<Color[]> p, Action<Texture2D> k) { jobs.Add(new Pictures.Job { Paint = p, Keep = k }); };
            Action<Func<Color[]>, Action<Texture2D>> shine = delegate(Func<Color[]> p, Action<Texture2D> k) { jobs.Add(new Pictures.Job { Paint = p, Keep = k, Shines = true }); };

            add(IconPainter.SeedBase, delegate(Texture2D t) { SeedBase = t; });
            add(IconPainter.Fertilizer, delegate(Texture2D t) { Fertilizer = t; });
            add(IconPainter.FertilizedEssence, delegate(Texture2D t) { FertilizedEssence = t; });
            add(IconPainter.ProsperityShard, delegate(Texture2D t) { Shard = t; });
            add(IconPainter.SouliumDust, delegate(Texture2D t) { SouliumDust = t; });
            add(IconPainter.SouliumSeedBase, delegate(Texture2D t) { SouliumSeedBase = t; });
            add(IconPainter.SouliumDagger, delegate(Texture2D t) { SouliumDagger = t; });
            add(delegate { return IconPainter.SoulJar(null); }, delegate(Texture2D t) { EmptyJar = t; });
            foreach (AugmentDef def in Augments.All)
            {
                Texture2D[] icons = AugmentIcons[(int)def.Kind] = new Texture2D[def.Levels];
                for (int i = 0; i < def.Levels; i++)
                {
                    AugmentDef d = def;
                    int n = i;
                    add(delegate { return IconPainter.Augment(d.Kind, Farm.TierColors[d.Tiers[n]], d.Levels == 1 ? 0 : n + 1); }, delegate(Texture2D t) { icons[n] = t; });
                }
            }
            Lazy<Color[]> soil = new Lazy<Color[]>(DrawSoil);       // painted once, on whichever thread gets there first
            add(delegate { return soil.Value; }, delegate(Texture2D t) { Soil = t; });
            jobs.Add(new Pictures.Job { Paint = DrawPlantSkin, Keep = delegate(Texture2D t) { PlantSkin = t; }, Exact = true });
            shine(IconPainter.CognizantDust, delegate(Texture2D t) { CognizantDust = t; });
            shine(IconPainter.AwakenedDagger, delegate(Texture2D t) { AwakenedDagger = t; });
            for (int i = 0; i < Farm.AllTiers; i++)
            {
                int tier = i;
                Action<Func<Color[]>, Action<Texture2D>> icon = tier == Farm.AwakenedTier ? shine : add;
                icon(delegate { return IconPainter.TierEssence(tier); }, delegate(Texture2D t) { TierEssence[tier] = t; });
                icon(delegate { return IconPainter.Accelerator(tier); }, delegate(Texture2D t) { Accelerators[tier] = t; });
                add(delegate { return DrawMarks(Farm.TierColors[tier]); }, delegate(Texture2D t) { Marks[tier] = t; });
                add(delegate { return DrawFarmland(soil.Value, Farm.TierColors[tier]); }, delegate(Texture2D t) { Farmland[tier] = t; });
                icon(delegate { return IconPainter.WateringCan(Farm.TierColors[tier]); }, delegate(Texture2D t) { Cans[tier] = t; });
                icon(delegate { return IconPainter.Scythe(Farm.TierColors[tier]); }, delegate(Texture2D t) { Scythes[tier] = t; });
                icon(delegate { return IconPainter.Ingot(Farm.TierColors[tier]); }, delegate(Texture2D t) { Ingots[tier] = t; });
                for (int j = 0; j < EssenceTools.Length; j++)
                {
                    int kind = j;
                    icon(delegate { return IconPainter.EssenceTool(kind, Farm.TierColors[tier]); }, delegate(Texture2D t) { EssenceTools[kind][tier] = t; });
                }
                if (tier >= Farm.BasicTiers) continue;      // that armor has pictures of its own
                Armor[tier] = new Texture2D[4];
                for (int j = 0; j < 4; j++)
                {
                    int piece = j;
                    add(delegate { return IconPainter.ArmorPiece(tier, piece); }, delegate(Texture2D t) { Armor[tier][piece] = t; });
                }
            }
            foreach (CropDef def in Farm.Crops)
            {
                CropDef c = def;
                if (c.Crux != 0)        // small, to save memory
                {
                    add(delegate { return IconPainter.Halve(IconPainter.Seeds(c), IconPainter.Size); }, delegate(Texture2D t) { Seeds[c.Index] = t; });
                    add(delegate { return IconPainter.Halve(IconPainter.BadgedEssence(c), IconPainter.Size); }, delegate(Texture2D t) { CropEssence[c.Index] = t; });
                    continue;
                }
                Action<Func<Color[]>, Action<Texture2D>> icon = c.Tier > Farm.BasicTiers ? shine : add;
                icon(delegate { return IconPainter.OfCrop(c, IconPainter.Seeds(c)); }, delegate(Texture2D t) { Seeds[c.Index] = t; });
                icon(delegate { return IconPainter.OfCrop(c, c.IsAmmo ? IconPainter.AmmoEssence(c.Color) : c.Index == Farm.DragonCrop ? IconPainter.DragonEssence() : IconPainter.HasBadge(c) ? IconPainter.BadgedEssence(c) : IconPainter.CropEssence(c.Color)); }, delegate(Texture2D t) { CropEssence[c.Index] = t; });
                if (c.Soul != null) add(delegate { return IconPainter.SoulJar(c.Color); }, delegate(Texture2D t) { SoulJars[(int)c.Soul.Value] = t; });
            }

            jobs.AddRange(Others);
            Others.Clear();
            return jobs;
        }

        // ---- ground ----

        /// <summary>How high the tilled soil is, 0 to 1. x and y are 0 to 1 across the block. Repeats without a seam.</summary>
        public static float SoilHeight(float x, float y)
        {
            float wave = y * 4 + 0.30f * (Noise.Fractal(x * 4, y * 4, 4, 100, 3) - 0.5f);
            float ridge = 0.5f - 0.5f * (float)Math.Cos(wave * 2 * Math.PI);
            return (float)Math.Pow(ridge, 0.7);
        }

        /// <summary>Furrows with clods and small stones.</summary>
        public static Color[] DrawSoil()
        {
            const int size = GroundSize;
            float[] h = new float[size * size];
            Vector3[] c = new Vector3[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size, y = (py + 0.5f) / size, ridge = SoilHeight(x, y);
                    float grain = Noise.Fractal(x * 20, y * 20, 20, 110, 5);
                    float edge, middle, id;
                    Noise.Cells(x * 13 + 0.6f * grain, y * 13, 13, 120, out edge, out middle, out id);
                    float clod = id > 0.35f ? (float)Math.Sqrt(Math.Max(0, 1 - middle * middle / 0.30f)) : 0;
                    float height = 0.075f * ridge + 0.030f * clod * (0.4f + 0.6f * id) + 0.035f * grain;
                    Vector3 k = Vector3.Lerp(new Vector3(0.20f, 0.12f, 0.075f), new Vector3(0.50f, 0.33f, 0.20f), 0.75f * ridge + 0.25f * clod) * (0.55f + 0.95f * grain);
                    if (id > 0.93f && middle < 0.30f) k = Vector3.Lerp(k, new Vector3(0.50f, 0.47f, 0.42f), 0.75f);
                    h[py * size + px] = height;
                    c[py * size + px] = k;
                }
            Vector3 sun = Vector3.Normalize(new Vector3(-0.5f, -0.6f, 0.75f));
            Color[] o = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    float dx = h[y * size + (x + size - 1) % size] - h[y * size + (x + 1) % size];
                    float dy = h[(y + size - 1) % size * size + x] - h[(y + 1) % size * size + x];
                    Vector3 n = Vector3.Normalize(new Vector3(dx * size / 2, dy * size / 2, 1));
                    o[i] = new Color(c[i] * (0.42f + 0.95f * Math.Max(0, Vector3.Dot(n, sun))));
                }
            return o;
        }

        /// <summary>The same soil, soaked with essence: colored in the furrows, and brighter on the crumbs.</summary>
        public static Color[] DrawFarmland(Color[] soil, Color tier)
        {
            Vector3 c = tier.ToVector3();
            bool awakened = tier == Farm.TierColors[Farm.AwakenedTier];
            Color[] o = new Color[soil.Length];
            for (int i = 0; i < o.Length; i++)
            {
                Vector3 k = soil[i].ToVector3();
                float light = (k.X + k.Y + k.Z) / 3;
                o[i] = new Color(Vector3.Lerp(k, c * (0.18f + 1.6f * light), 0.62f));
                if (!awakened) continue;
                // Darker, with veins of gold light between the clods and a few sparks.
                float x = (i % GroundSize + 0.5f) / GroundSize, y = (i / GroundSize + 0.5f) / GroundSize, bend = Noise.Fractal(x * 8, y * 8, 8, 201, 3), edge, middle, id;
                Noise.Cells(x * 5 + 0.7f * bend, y * 5 + 0.7f * bend, 5, 203, out edge, out middle, out id);
                float vein = (float)Math.Exp(-edge * edge * 420) + 0.30f * (float)Math.Exp(-edge * edge * 45);
                Noise.Cells(x * 16, y * 16, 16, 205, out edge, out middle, out id);
                if (id > 0.88f) vein += (float)Math.Exp(-middle * middle * 60);
                o[i] = new Color(Vector3.Lerp(o[i].ToVector3() * 0.72f, new Vector3(1.0f, 0.80f, 0.42f), Math.Min(1, vein)));
            }
            return o;
        }

        /// <summary>Glowing runes around the edge, where the plant does not hide them: a bracket in each corner and an
        /// arrow half way along each side, brightest along the middle of each line.</summary>
        public static Color[] DrawMarks(Color color)
        {
            const int size = GroundSize;
            Vector3 c = color.ToVector3();
            bool awakened = color == Farm.TierColors[Farm.AwakenedTier];
            Color[] o = new Color[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    // All eight parts are the same after folding, so only one is drawn.
                    float x = Math.Abs((px + 0.5f) / size - 0.5f), y = Math.Abs((py + 0.5f) / size - 0.5f);
                    if (x > y) { float t = x; x = y; y = t; }
                    // Now y is the way to the nearest side, x the way along it from the middle.
                    float bracket = Line(x, y, 0.26f, 0.43f, 0.43f, 0.43f);
                    float inner = Line(x, y, 0.33f, 0.37f, 0.37f, 0.37f);
                    float arrow = Line(x, y, 0f, 0.44f, 0.075f, 0.375f);
                    float d = Math.Min(Math.Min(bracket - 0.016f, inner - 0.007f), arrow - 0.016f);
                    if (awakened) d = Math.Min(d, Math.Abs(x - 0.165f) + Math.Abs(y - 0.43f) - 0.026f);     // and diamonds in between
                    if (d > 0.008f) continue;
                    float core = MathHelper.Clamp(-d / 0.014f, 0, 1);
                    o[py * size + px] = d > 0 ? new Color(c * 0.30f) : new Color(Vector3.Lerp(c * 0.85f, awakened ? new Vector3(1.0f, 0.86f, 0.45f) : Vector3.One, (awakened ? 0.95f : 0.70f) * core));
                }
            return o;
        }

        static float Line(float x, float y, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay, t = MathHelper.Clamp(((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy), 0, 1);
            return (float)Math.Sqrt((x - ax - vx * t) * (x - ax - vx * t) + (y - ay - vy * t) * (y - ay - vy * t));
        }

        // ---- plants ----

        /// <summary>Top left a leaf (tip at the top), top right a stem, bottom left stone, bottom right crystal.
        /// Stone and crystal are light gray, because each crop gives them its own color.</summary>
        public static Color[] DrawPlantSkin()
        {
            const int size = SkinSize, half = size / 2;
            Color[] o = new Color[size * size];
            for (int py = 0; py < half; py++)
                for (int px = 0; px < half; px++)
                {
                    float x = (px + 0.5f) / half, y = (py + 0.5f) / half;
                    float grain = Noise.Fractal(x * 16, y * 16, 16, 130, 4);

                    float side = Math.Abs(x - 0.5f) * 2, along = 1 - y;
                    float vein = along * 9 - side * 2.2f;
                    vein = Math.Abs(vein - (float)Math.Floor(vein) - 0.5f);
                    Vector3 leaf = Vector3.Lerp(new Vector3(0.26f, 0.50f, 0.16f), new Vector3(0.58f, 0.82f, 0.32f), MathHelper.Clamp(along * 0.7f + 0.3f * grain, 0, 1));
                    leaf *= 0.72f + 0.45f * grain + 0.25f * vein;
                    if (vein < 0.07f) leaf = Vector3.Lerp(leaf, new Vector3(0.80f, 0.92f, 0.55f), 0.55f);
                    if (side < 0.09f) leaf = Vector3.Lerp(leaf, new Vector3(0.85f, 0.95f, 0.62f), 0.75f);
                    if (side > 0.90f) leaf = Vector3.Lerp(leaf, new Vector3(0.55f, 0.45f, 0.18f), 0.4f);
                    o[py * size + px] = new Color(leaf);

                    float fiber = Noise.Fractal(x * 16, y * 2, 16, 140, 4);
                    o[py * size + px + half] = new Color(Vector3.Lerp(new Vector3(0.24f, 0.40f, 0.14f), new Vector3(0.62f, 0.78f, 0.38f), fiber) * (0.75f + 0.4f * grain));

                    float edge, middle, id;
                    Noise.Cells(x * 5 + grain, y * 5, 5, 150, out edge, out middle, out id);
                    float stone = 0.55f + 0.42f * grain + 0.10f * id;
                    if (edge < 0.06f) stone *= 0.72f;
                    o[(py + half) * size + px] = new Color(new Vector3(stone));

                    float cloud = Noise.Fractal(x * 4, y * 4, 4, 160, 4);
                    Noise.Cells(x * 3 + 0.8f * cloud, y * 3, 3, 170, out edge, out middle, out id);
                    float glass = 0.66f + 0.34f * cloud;
                    if (edge < 0.035f) glass = 1;
                    o[(py + half) * size + px + half] = new Color(new Vector3(glass));
                }
            return o;
        }
    }
}
