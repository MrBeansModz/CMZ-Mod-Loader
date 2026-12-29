using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CMZLoader
{
    /// <summary>What every item of a mod has, whichever class of the game it is based on.</summary>
    public interface ICustomItemClass
    {
        Texture2D Icon { get; }
    }

    /// <summary>A brand-new stackable item. The ID is saved. Get it from Api.Items.Number("name"), or use Api.Items.Add for everything.</summary>
    public class CustomItemClass : ModelInventoryItemClass, ICustomItemClass
    {
        public Texture2D Icon;
        Texture2D ICustomItemClass.Icon { get { return Icon; } }
        /// <summary>Left click while held. Return true to consume one. Null = the item is only a material.</summary>
        public Func<InGameHUD, bool> OnUse;
        /// <summary>A tool: using it does not use it up, and it goes on while the button is held (every 0.3 seconds).</summary>
        public bool Reusable;
        /// <summary>A tool that digs: it digs the same blocks as this tool of the game, and gets the same out of them.</summary>
        public InventoryItemIDs? DigsLike;
        /// <summary>How many times as fast as that tool.</summary>
        public float DigSpeed = 1;

        /// <summary>For a tool that is several in one: it digs each block like the fastest of these. Used instead of DigsLike.</summary>
        public InventoryItemIDs[] DigsLikeAny;
        /// <summary>If set, only blocks for which this is true are dug like the tools above. The others as with bare hands.</summary>
        public Predicate<BlockTypeEnum> DigsOnly;

        InventoryItem[] _standIns;
        internal InventoryItem[] StandIns
        {
            get
            {
                if (_standIns != null) return _standIns;
                InventoryItemIDs[] ids = DigsLikeAny ?? (DigsLike == null ? new InventoryItemIDs[0] : new[] { DigsLike.Value });
                return _standIns = Array.ConvertAll(ids, delegate(InventoryItemIDs id) { return InventoryItem.CreateItem(id, 1); });
            }
        }

        /// <summary>The game's tool that digs this block fastest, or null if no tool stands in for this item.</summary>
        internal InventoryItem StandInFor(BlockTypeEnum block)
        {
            InventoryItem[] all = StandIns;
            if (all.Length == 0 || DigsOnly != null && !DigsOnly(block)) return null;
            InventoryItem best = all[0];
            for (int i = 1; i < all.Length; i++)
                if (all[i].TimeToDig(block) < best.TimeToDig(block)) best = all[i];
            return best;
        }

        public CustomItemClass(int id, Model model, string name, string description, int maxStack, Color tint)
            : base((InventoryItemIDs)id, model, name, description, maxStack, TimeSpan.FromSeconds(0.3), tint, tint) { }

        /// <summary>A usable item aims at blocks. Melee items aim at enemies first.</summary>
        public override bool IsMeleeWeapon { get { return OnUse == null; } }

        /// <summary>Every way the game makes an item (crafting, splitting, dropping, loading) ends up here.</summary>
        public override InventoryItem CreateItem(int stackCount)
        {
            return new CustomItem(this, stackCount);
        }

        public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
        {
            // The game's icon sheet has no room for new IDs, and Icon is drawn instead,
            // so give the sheet an empty entity rather than rendering a model outside it.
            if (use == ItemUse.UI) return new Entity();
            return base.CreateEntity(use, attachedToLocalPlayer);
        }
    }

    /// <summary>
    /// A brand-new gun. The game treats it like its own guns: aiming, reloading, bullets, tracers and the ammo display.
    /// It starts empty, so that no way of making one makes bullets, and its rounds are saved with it (at most 8191).
    /// It wears out only if ItemSelfDamagePerUse is set, and starts as new after each loading.
    /// </summary>
    public class CustomGunClass : GunInventoryItemClass, ICustomItemClass
    {
        public Texture2D Icon;
        Texture2D ICustomItemClass.Icon { get { return Icon; } }

        public double SecondsBetweenShots { set { _coolDownTime = TimeSpan.FromSeconds(value); } }
        public PlayerMode Pose { set { _playerMode = value; } }

        /// <summary>The tint colors the game's gun model and the tracers.</summary>
        public CustomGunClass(int id, Model model, string name, string description, Color tint, float damage, InventoryItemIDs ammo, string shootSound, string reloadSound)
            : base((InventoryItemIDs)id, model, name, description, TimeSpan.FromSeconds(0.25), ToolMaterialTypes.Iron, damage, 0, InventoryItem.GetClass(ammo), shootSound, reloadSound)
        {
            ToolColor = tint;
            TracerColor = tint.ToVector4();
        }

        public override InventoryItem CreateItem(int stackCount) { return new CustomGun(this, stackCount); }

        public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
        {
            return use == ItemUse.UI ? new Entity() : base.CreateEntity(use, attachedToLocalPlayer);
        }
    }

    /// <summary>The same for a gun that fires five pellets. The game tells those by their class.</summary>
    public class CustomShotgunClass : PumpShotgunInventoryItemClass, ICustomItemClass
    {
        public Texture2D Icon;
        Texture2D ICustomItemClass.Icon { get { return Icon; } }

        public double SecondsBetweenShots { set { _coolDownTime = TimeSpan.FromSeconds(value); } }
        public PlayerMode Pose { set { _playerMode = value; } }

        /// <summary>Another gun model of the game. It needs a bone called BarrelTip.</summary>
        public Model GunModel { set { _model = value; } }

        /// <summary>It has the model and the sounds of the game's shotgun.</summary>
        public CustomShotgunClass(int id, string name, string description, Color tint, float damage, InventoryItemIDs ammo)
            : base((InventoryItemIDs)id, ToolMaterialTypes.Iron, name, description, damage, 0, InventoryItem.GetClass(ammo))
        {
            ToolColor = tint;
            TracerColor = tint.ToVector4();
        }

        public override InventoryItem CreateItem(int stackCount) { return new CustomGun(this, stackCount); }

        public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
        {
            return use == ItemUse.UI ? new Entity() : base.CreateEntity(use, attachedToLocalPlayer);
        }
    }

    /// <summary>A custom gun. It is saved in the 8 bytes of a normal item, like every custom item (see CustomItem).</summary>
    public class CustomGun : GunInventoryItem
    {
        internal CustomGun(GunInventoryItemClass c, int stackCount) : base(c, stackCount) { RoundsInClip = 0; }

        // The game's own guns save 12 bytes. That must not happen here, because the game reads 8 after the dirt placeholder.
        public override void Write(BinaryWriter writer)
        {
            CustomItem.WriteWithState(writer, (int)ItemClass.ID, StackCount, RoundsInClip);
        }

        public override bool InflictDamage() { return ItemClass.ItemSelfDamagePerUse > 0 && base.InflictDamage(); }

        /// <summary>A recipe that uses up a gun gives back the bullets in it. State is the guns that were there before.</summary>
        internal static void BeforeCraft(PlayerInventory __instance, out List<CustomGun> __state)
        {
            __state = null;
            try { __state = Loaded(__instance); }
            catch (Exception ex) { Log.Error("Looking for loaded guns failed", ex); }
        }

        internal static void AfterCraft(PlayerInventory __instance, List<CustomGun> __state)
        {
            if (__state == null || __state.Count == 0) return;
            try
            {
                List<CustomGun> kept = Loaded(__instance);
                foreach (CustomGun gun in __state)
                {
                    if (kept.Contains(gun) || gun.GunClass.AmmoType == null) continue;
                    int rounds = gun.RoundsInClip;
                    gun.RoundsInClip = 0;
                    // What does not fit into the inventory is dropped at the player's feet by the game.
                    for (int most = gun.GunClass.AmmoType.MaxStackCount; rounds > 0; rounds -= most)
                        __instance.AddInventoryItem(gun.GunClass.AmmoType.CreateItem(Math.Min(rounds, most)));
                }
            }
            catch (Exception ex) { Log.Error("Giving back the bullets of a used up gun failed", ex); }
        }

        static List<CustomGun> Loaded(PlayerInventory inventory)
        {
            List<CustomGun> guns = new List<CustomGun>();
            foreach (InventoryItem item in inventory.Inventory) Note(guns, item);
            foreach (InventoryItem item in inventory.TrayManager.Trays) Note(guns, item);
            return guns;
        }

        static void Note(List<CustomGun> guns, InventoryItem item)
        {
            CustomGun gun = item as CustomGun;
            if (gun != null && gun.RoundsInClip > 0) guns.Add(gun);
        }
    }

    /// <summary>
    /// A stack of a custom item. The unmodded game loses the whole inventory, or hides the whole world,
    /// when it reads an item ID it does not know. So a custom item is always written as an empty dirt
    /// stack, which the unmodded game reads as an empty slot, with the real ID and count packed into
    /// the four bytes of item health. The bytes used are exactly those of a normal item.
    ///
    /// Limit: if a world is saved by the unmodded game, the custom items in it are gone.
    /// </summary>
    class CustomItem : InventoryItem
    {
        const InventoryItemIDs Placeholder = InventoryItemIDs.DirtBlock;

        // Bits 28-31 = 2, 13-27 = ID - 1000, 0-12 = count. The marker keeps the float normal (never NaN or
        // denormal, so its bits survive copying) and far below any real health; full health has 3 up there.
        const int Marker = 2;
        internal const int MaxCount = 0x1FFF;
        // Bits 28-31 = 1: a single item, and 0-12 = its state (the rounds in a gun) instead of the count. Also a normal
        // float far below any real health. Loaders from before the guns see an empty slot.
        const int StateMarker = 1;

        /// <summary>The state of a gun whose mod is off. It is written back as it was.</summary>
        int _state;

        internal CustomItem(CustomItemClass c, int stackCount) : base(c, stackCount) { }

        public override bool IsValid() { return StackCount > 0; }

        internal static void WriteWithState(BinaryWriter writer, int id, int count, int state)
        {
            writer.Write((short)Placeholder);
            writer.Write((short)0);
            writer.Write(count <= 0 ? 0 : (StateMarker << 28) | ((id - CustomItems.MinId) << 13) | Math.Max(0, Math.Min(state, MaxCount)));
        }

        public override void Write(BinaryWriter writer)
        {
            if (ItemClass is MissingGunClass) { WriteWithState(writer, (int)ItemClass.ID, StackCount, _state); return; }
            int count = Math.Min(StackCount, MaxCount);
            int bits = count <= 0 ? 0 : (Marker << 28) | (((int)ItemClass.ID - CustomItems.MinId) << 13) | count;
            writer.Write((short)Placeholder);
            writer.Write((short)0);
            writer.Write(bits);
        }

        /// <summary>Turns a placeholder back into the item it stands for; returns anything else unchanged.</summary>
        internal static InventoryItem Decode(InventoryItem read)
        {
            if (read == null || read.StackCount != 0 || read.ItemClass.ID != Placeholder) return read;
            int bits = BitConverter.ToInt32(BitConverter.GetBytes(read.ItemHealthLevel), 0);
            int count = bits & MaxCount, marker = bits >> 28;
            if (marker != StateMarker && (marker != Marker || count == 0)) return read;

            int id = CustomItems.MinId + ((bits >> 13) & 0x7FFF);
            if (id > CustomItems.MaxId) return read;
            if (marker == Marker) return CustomItems.GetOrAddMissing(id, false).CreateItem(count);

            InventoryItem one = CustomItems.GetOrAddMissing(id, true).CreateItem(1);
            CustomGun gun = one as CustomGun;
            if (gun != null) gun.RoundsInClip = count;
            else if (one is CustomItem) ((CustomItem)one)._state = count;
            return one;
        }

        public override void ProcessInput(InGameHUD hud, CastleMinerZControllerMapping controller)
        {
            CustomItemClass c = (CustomItemClass)ItemClass;
            if (c.OnUse == null)
            {
                _spade = Array.Exists(c.StandIns, IsSpade);
                try { base.ProcessInput(hud, controller); }
                finally { _spade = false; }
                return;
            }

            hud.LocalPlayer.UsingTool = false;
            if (!(controller.Use.Pressed || c.Reusable && controller.Use.Held) || !CoolDownTimer.Expired) return;
            CoolDownTimer.Reset();
            try
            {
                if (!c.OnUse(hud)) return;
                if (!c.Reusable) hud.PlayerInventory.Consume(this, 1, false);
                hud.LocalPlayer.UsingTool = true;
            }
            catch (Exception ex)
            {
                Log.Error("Using " + c.Name + " failed", ex);
            }
        }

        public override TimeSpan TimeToDig(BlockTypeEnum block)
        {
            CustomItemClass c = (CustomItemClass)ItemClass;
            TimeSpan bare = base.TimeToDig(block);
            InventoryItem like = c.StandInFor(block);
            if (like == null) return bare;
            // Only what the tool is made for goes faster. Anything else takes as long as with bare hands.
            TimeSpan time = like.TimeToDig(block);
            return time < bare ? TimeSpan.FromSeconds(time.TotalSeconds / c.DigSpeed) : bare;
        }

        public override InventoryItem CreatesWhenDug(BlockTypeEnum block, IntVector3 location)
        {
            InventoryItem like = ((CustomItemClass)ItemClass).StandInFor(block);
            return like == null ? base.CreatesWhenDug(block, location) : like.CreatesWhenDug(block, location);
        }

        // The game lights TNT and C4 when they are hit with anything but its own spades.
        static bool _spade;
        static readonly Predicate<InventoryItem> IsSpade = delegate(InventoryItem i) { return i is SpadeInventoryItem; };
        internal static bool BeforeSetFuse() { return !_spade; }

        // The game's item table is only visible to subclasses of InventoryItem.
        internal static InventoryItemClass Find(int id)
        {
            InventoryItemClass c;
            return AllItems.TryGetValue((InventoryItemIDs)id, out c) ? c : null;
        }

        internal static ICollection<InventoryItemClass> All { get { return AllItems.Values; } }

        /// <summary>Saves load on worker threads, so swap in a new table instead of changing the one in use.</summary>
        internal static void Put(InventoryItemClass c)
        {
            Dictionary<InventoryItemIDs, InventoryItemClass> copy = new Dictionary<InventoryItemIDs, InventoryItemClass>(AllItems);
            copy[c.ID] = c;
            AllItems = copy;
        }
    }

    /// <summary>Stands in for an item whose mod is off or failed to load, so the item is kept and saved back intact.</summary>
    class MissingItemClass : CustomItemClass
    {
        internal MissingItemClass(int id, Model model)
            : base(id, model, NameOf(id), AboutOf(id), CustomItem.MaxCount, Color.Gray) { }

        static string NameOf(int id)
        {
            string shown, mod;
            return ItemNumbers.Describe(id, out shown, out mod) ? shown + " (mod is off)" : "Unknown item " + id;
        }

        static string AboutOf(int id)
        {
            string shown, mod;
            return ItemNumbers.Describe(id, out shown, out mod) ? "It comes from " + mod + ", which is not running. Keep it: it comes back with the mod."
                : "The mod this item comes from is not running. Keep it: it comes back with the mod.";
        }
    }

    /// <summary>The same for a gun: it does not stack, because each one has its own rounds.</summary>
    class MissingGunClass : MissingItemClass
    {
        internal MissingGunClass(int id, Model model) : base(id, model) { MaxStackCount = 1; }
    }

    public static class CustomItems
    {
        public const int MinId = 1000;
        public const int MaxId = 32767;   // item IDs are saved as 16-bit numbers

        static readonly object Gate = new object();
        static bool _ready;

        /// <summary>Called by a mod from Load().</summary>
        public static void Register(CustomItemClass item) { Add(item); }

        /// <summary>For guns.</summary>
        public static void Register(CustomGunClass gun) { Add(gun); }
        public static void Register(CustomShotgunClass gun) { Add(gun); }

        static readonly string[] Texts = { "_name", "_description" };

        /// <summary>The game stops with an error when it writes a name with a letter that its font does not have.</summary>
        static void MakeDrawable(InventoryItem.InventoryItemClass item)
        {
            CastleMinerZGame game = CastleMinerZGame.Instance;
            foreach (string field in Texts)
            {
                FieldInfo f = AccessTools.Field(typeof(InventoryItem.InventoryItemClass), field);
                f.SetValue(item, ModMessages.Printable((string)f.GetValue(item) ?? "", game == null ? null : game._smallFont));
            }
        }

        static void Add(InventoryItem.InventoryItemClass item)
        {
            if (item == null) throw new ArgumentNullException("item");
            if (!_ready) throw new InvalidOperationException("Custom items are off because the loader could not protect saves. See the start of the log.");
            int id = (int)item.ID;
            if (id < MinId || id > MaxId) throw new ArgumentException("The ID of " + item.Name + " is " + id + ". It must be " + MinId + "-" + MaxId + ".");
            if (item.MaxStackCount < 1 || item.MaxStackCount > CustomItem.MaxCount)
                throw new ArgumentException("The stack size of " + item.Name + " must be 1-" + CustomItem.MaxCount + ".");
            ModApi loading = ModApi.Loading;
            ModInfo mod = loading == null ? null : loading.Mod.Info;
            string owner = ItemNumbers.OwnerOf(id);
            if (owner != null && mod != null && !string.Equals(owner, mod.Id, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Item ID " + id + " (" + item.Name + ") belongs to the mod " + owner + ". Use Api.Items.Number(\"name\") to get a free one.");
            MakeDrawable(item);
            lock (Gate)
            {
                InventoryItem.InventoryItemClass other = CustomItem.Find(id);
                if (other != null && !(other is MissingItemClass))
                    throw new ArgumentException("Item ID " + id + " (" + item.Name + ") is already used by " + other.Name + ".");
                CustomItem.Put(item);
            }
            if (mod != null) ItemNumbers.Note(id, item.Name, mod);
        }

        /// <summary>
        /// Called once by the loader, before any mod loads. These patches use the loader's own Harmony ID,
        /// so a failing mod never removes them while its items are still in the player's inventory.
        /// </summary>
        internal static void InstallPatches()
        {
            Harmony harmony = new Harmony("cmzloader.core");
            try
            {
                MethodInfo create = AccessTools.Method(typeof(InventoryItem), "Create", new Type[] { typeof(BinaryReader) });
                MethodInfo draw = AccessTools.Method(typeof(InventoryItem.InventoryItemClass), "Draw2D",
                    new Type[] { typeof(SpriteBatch), typeof(Rectangle), typeof(Color) });
                if (create == null || draw == null) throw new MissingMethodException("This game version stores or draws items differently.");

                harmony.Patch(create, null, new HarmonyMethod(typeof(CustomItems), "AfterCreate"));
                harmony.Patch(draw, new HarmonyMethod(typeof(CustomItems), "BeforeDraw2D"));
                _ready = true;
                MethodInfo fuse = AccessTools.Method(typeof(InGameHUD), "SetFuseForExplosive");
                if (fuse != null) harmony.Patch(fuse, new HarmonyMethod(typeof(CustomItem), "BeforeSetFuse"));
                MethodInfo craft = AccessTools.Method(typeof(PlayerInventory), "Craft", new Type[] { typeof(Recipe) });
                if (craft != null) harmony.Patch(craft, new HarmonyMethod(typeof(CustomGun), "BeforeCraft"), new HarmonyMethod(typeof(CustomGun), "AfterCraft"));
            }
            catch (Exception ex)
            {
                Log.Error("Custom items are off for this session", ex);
                try { harmony.UnpatchAll(harmony.Id); }
                catch (Exception ex2) { Log.Error("Could not remove the loader's own patches", ex2); }
            }
        }

        /// <summary>The class of an item from a save file. The items of missing mods get a class that keeps them as they are.</summary>
        internal static InventoryItem.InventoryItemClass GetOrAddMissing(int id, bool gun)
        {
            InventoryItem.InventoryItemClass c = Known(id, gun);
            if (c != null) return c;
            lock (Gate)
            {
                c = Known(id, gun);
                if (c == null)
                {
                    CustomItemClass missing = gun ? new MissingGunClass(id, AnyModel()) : new MissingItemClass(id, AnyModel());
                    c = missing;
                    // An ID that is saved both as a gun and as something else means that a mod changed. Keep both as they are.
                    if (gun) Guns[id] = c;
                    if (CustomItem.Find(id) == null) CustomItem.Put(c);
                    Log.Warn("Found item " + id + ", which no running mod provides. It is kept as an unknown item.");
                }
                return c;
            }
        }

        static readonly System.Collections.Concurrent.ConcurrentDictionary<int, InventoryItem.InventoryItemClass> Guns =
            new System.Collections.Concurrent.ConcurrentDictionary<int, InventoryItem.InventoryItemClass>();

        static InventoryItem.InventoryItemClass Known(int id, bool gun)
        {
            InventoryItem.InventoryItemClass c = CustomItem.Find(id);
            if (!gun) return c is MissingGunClass ? null : c;
            if (c is MissingGunClass || c is CustomGunClass || c is CustomShotgunClass) return c;
            return Guns.TryGetValue(id, out c) ? c : null;
        }

        static Model AnyModel()
        {
            FieldInfo model = AccessTools.Field(typeof(ModelInventoryItemClass), "_model");
            ModelInventoryItemClass coal = CustomItem.Find((int)InventoryItemIDs.Coal) as ModelInventoryItemClass;
            return model == null || coal == null ? null : (Model)model.GetValue(coal);
        }

        static void AfterCreate(ref InventoryItem __result)
        {
            __result = CustomItem.Decode(__result);
        }

        static bool BeforeDraw2D(InventoryItem.InventoryItemClass __instance, SpriteBatch batch, Rectangle destRect, Color color)
        {
            ICustomItemClass c = __instance as ICustomItemClass;
            if (c == null) return true;
            Texture2D icon = c.Icon;
            if (icon != null && !icon.IsDisposed) { batch.Draw(icon, destRect, color); return false; }

            // No icon: borrow the game's coal icon, which is always in its icon sheet.
            InventoryItem.InventoryItemClass coal = CustomItem.Find((int)InventoryItemIDs.Coal);
            if (coal != null) coal.Draw2D(batch, destRect, color);
            return false;
        }
    }
}
