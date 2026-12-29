using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MoreBlocks
{
    public class MoreBlocksMod : Mod
    {
        readonly List<BlockItemClass> _items = new List<BlockItemClass>();
        Task<StoneArt.Picture[]> _pictures;
        bool _ready;

        public override void Load()
        {
            if (BlockTerrain.Instance == null) throw new InvalidOperationException("The game's block textures are not loaded.");
            Sheet.Size(BlockTerrain.Instance);      // throws if the sheets are not as expected
            ShapeRenderer.Start(Game.GraphicsDevice, BlockTerrain.Instance);
            _pictures = Task.Factory.StartNew<StoneArt.Picture[]>(StoneArt.MakeAll);

            Model model = Game.Content.Load<Model>(@"Props\Items\Ore\Model");
            foreach (Material material in Material.All)
                for (int kind = material.Look == 0 ? BlockItemClass.Slab : BlockItemClass.Block; kind <= BlockItemClass.StairsKind; kind++)
                {
                    BlockItemClass item = new BlockItemClass(model, material, kind);
                    CustomItems.Register(item);
                    _items.Add(item);
                }
            // Switched off, it still runs for the worlds that have these blocks, but nobody can make new ones.
            if (Info.Enabled) AddRecipes();
            BlockLooks.Handler = Saving.FromBuilder;
            BlockLooks.Reader = Marks.Newest;
        }

        /// <summary>The first call comes when all mods are loaded, so Realistic Blocks has repainted its share by now.</summary>
        public override void Update(GameTime time)
        {
            if (_ready) return;
            _ready = true;
            Stopwatch watch = Stopwatch.StartNew();
            BlockTerrain terrain = BlockTerrain.Instance;
            Sheet.Write(Game.GraphicsDevice, terrain, _pictures.Result);
            ShapeMesh.Start();
            AirDistance.Join(Harmony);

            Color[][] pictures = new Color[_items.Count][], icons = new Color[_items.Count][];
            for (int i = 0; i < pictures.Length; i++)
                pictures[i] = _items[i].Material.Look > 0 ? _pictures.Result[_items[i].Material.Look].Color : Sheet.Read(terrain, Sheet.TileOf(_items[i].Material.Type, 0));
            Parallel.For(0, icons.Length, delegate(int i) { icons[i] = Icons.Draw(_items[i].Solid, pictures[i]); });
            for (int i = 0; i < icons.Length; i++)
            {
                Texture2D icon = new Texture2D(Game.GraphicsDevice, Icons.Size, Icons.Size);
                icon.SetData(icons[i]);
                _items[i].Icon = icon;
            }
            _pictures = null;
            LogInfo(_items.Count + " new blocks ready after " + watch.ElapsedMilliseconds + " ms" + (Sheet.Heights == null ? "" : ", with the depth of Realistic Blocks"));
        }

        void AddRecipes()
        {
            const InventoryItemIDs rock = InventoryItemIDs.RockBlock, sand = InventoryItemIDs.SandBlock;
            foreach (int look in new int[] { Marks.Andesite, Marks.Granite, Marks.Diorite, Marks.Slate, Marks.Basalt, Marks.Cobblestone, Marks.StoneBricks })
                Full(look, new Ingredient(rock, 4));
            Full(Marks.Limestone, new Ingredient(rock, 3), new Ingredient(sand, 1));
            Full(Marks.Sandstone, new Ingredient(sand, 4));
            Full(Marks.Gravel, new Ingredient(rock, 2), new Ingredient(sand, 2));
            Full(Marks.MossyCobblestone, new Ingredient(Id(Marks.Cobblestone), 4), new Ingredient(InventoryItemIDs.DirtBlock, 1));
            Full(Marks.MossyBricks, new Ingredient(Id(Marks.StoneBricks), 4), new Ingredient(InventoryItemIDs.DirtBlock, 1));
            Full(Marks.CrackedBricks, new Ingredient(Id(Marks.StoneBricks), 4));
            Full(Marks.Bone, new Ingredient(Id(Marks.Limestone), 4));
            foreach (Material m in Material.All)
            {
                Add("Slabs", m.Id(BlockItemClass.Slab), 2, new Ingredient(m.Id(BlockItemClass.Block), 1));
                Add("Stairs", m.Id(BlockItemClass.StairsKind), 4, new Ingredient(m.Id(BlockItemClass.Block), 3));
            }
        }

        static InventoryItemIDs Id(int look) { return Material.Of(look).Id(BlockItemClass.Block); }

        void Full(int look, params Ingredient[] cost) { Add("Blocks", Id(look), 4, cost); }

        void Add(string group, InventoryItemIDs result, int count, params Ingredient[] cost)
        {
            AddRecipe(Recipe.RecipeTypes.OtherStructure, result, count, cost);
            CraftingTabs.Add("Blocks", group, Recipe.CookBook[Recipe.CookBook.Count - 1]);
        }
    }
}
