using System;
using System.IO;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CMZLoader
{
    /// <summary>What a new item is like. Only Name is needed.</summary>
    public sealed class NewItem
    {
        public string Name;
        /// <summary>One or two short sentences for the crafting screen.</summary>
        public string Description = "";
        /// <summary>A square .png in the mod's folder, such as "ruby.png". 64 or 128 pixels wide is best.</summary>
        public string Picture;
        /// <summary>A picture made by the mod itself, used instead of Picture.</summary>
        public Texture2D Icon;
        /// <summary>How many fit in one slot, up to 8191. Tools should have 1.</summary>
        public int Stack = 255;
        /// <summary>The color of the item in the hand and on the ground.</summary>
        public Color Color = Color.White;
        /// <summary>The shape of the item in the hand and on the ground. A lump of ore if it is not set.</summary>
        public Model Model;
        /// <summary>Left click while held. Return true to use up one. Leave it out for a material or a weapon.</summary>
        public Func<InGameHUD, bool> OnUse;
        /// <summary>Using it does not use it up, and it goes on while the button is held.</summary>
        public bool Reusable;
        /// <summary>It digs the same blocks as this tool of the game.</summary>
        public InventoryItemIDs? DigsLike;
        /// <summary>How many times as fast as that tool.</summary>
        public float DigSpeed = 1;
        /// <summary>The damage of a hit. The game's bare hands do 0.1.</summary>
        public float Damage = 0.1f;
    }

    /// <summary>
    /// Adds items by name. The loader gives each name a number for the save files and remembers it, so items of different mods
    /// never clash. Never rename an item or the mod's folder once people have it: they are what a save finds the item by.
    /// </summary>
    public sealed class ModItems
    {
        readonly ModApi _api;
        internal ModItems(ModApi api) { _api = api; }

        /// <summary>Adds an item. Call it from Load().</summary>
        /// <param name="id">A short name inside the mod, such as "ruby". Players do not see it.</param>
        public CustomItemClass Add(string id, NewItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.Name)) throw new ArgumentException("The item \"" + id + "\" needs a Name.");
            Model model = item.Model ?? OreModel();
            CustomItemClass made = new CustomItemClass(Number(id), model, item.Name, item.Description ?? "", item.Stack, item.Color);
            made.Icon = item.Icon ?? (item.Picture == null ? null : Picture(item.Picture));
            made.OnUse = item.OnUse;
            made.Reusable = item.Reusable;
            made.DigsLike = item.DigsLike;
            made.DigSpeed = item.DigSpeed;
            made.EnemyDamage = item.Damage;
            CustomItems.Register(made);
            return made;
        }

        /// <summary>
        /// The number of an item, for a class of your own: new CustomGunClass(Api.Items.Number("rifle"), ...), then CustomItems.Register.
        /// It is the same every time.
        /// </summary>
        public int Number(string id)
        {
            CheckId(id);
            return ItemNumbers.Of(_api.Mod.Info.Id + ":" + id);
        }

        /// <summary>
        /// An item by its name: "ruby" for one of this mod, "Gems:ruby" for one of the mod Gems. Null if there is none.
        /// Look for items of other mods in AfterLoad or later.
        /// </summary>
        public InventoryItem.InventoryItemClass Find(string name)
        {
            int number;
            if (!ItemNumbers.TryGet(_api.FullName(name), out number)) return null;
            InventoryItem.InventoryItemClass c = CustomItem.Find(number);
            return c is MissingItemClass ? null : c;
        }

        /// <summary>A .png from the mod's folder. If it cannot be read, the log says so and the item gets a plain icon.</summary>
        public Texture2D Picture(string file)
        {
            string path = Path.Combine(_api.Mod.Info.Folder, file);
            try
            {
                Texture2D t;
                using (FileStream s = File.OpenRead(path)) t = Texture2D.FromStream(CastleMinerZGame.Instance.GraphicsDevice, s);
                // The game draws with premultiplied colors, and a .png does not have them.
                Color[] c = new Color[t.Width * t.Height];
                t.GetData(c);
                for (int i = 0; i < c.Length; i++) c[i] = Color.FromNonPremultiplied(c[i].R, c[i].G, c[i].B, c[i].A);
                t.SetData(c);
                return t;
            }
            catch (Exception ex)
            {
                Log.Error("[" + _api.Mod.Info.Id + "] The picture " + path + " could not be read", ex);
                return null;
            }
        }

        static Model OreModel() { return CastleMinerZGame.Instance.Content.Load<Model>(@"Props\Items\Ore\Model"); }

        static void CheckId(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("An item needs a short name, such as \"ruby\".");
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_'))
                    throw new ArgumentException("The item name \"" + id + "\" may only have the letters a to z, digits and _. The Name that players see can have anything.");
        }
    }
}
