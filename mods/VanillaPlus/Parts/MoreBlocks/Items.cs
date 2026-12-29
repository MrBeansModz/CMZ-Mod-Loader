using System;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Net.GamerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MoreBlocks
{
    /// <summary>What a block is made of: a look on a type of the game. Plain stone and wood only come as slabs and stairs.</summary>
    class Material
    {
        public int Number, Look;        // Number is part of the saved item ID: never change it
        public BlockTypeEnum Type;
        public string Name, Part, About;        // Part as in "Stone Brick Slab"

        public static readonly Material[] All =
        {
            new Material(Marks.Andesite, "Andesite", "A grey speckled stone."),
            new Material(Marks.Granite, "Granite", "A reddish speckled stone."),
            new Material(Marks.Diorite, "Diorite", "A white speckled stone."),
            new Material(Marks.Slate, "Slate", "A dark stone in thin layers."),
            new Material(Marks.Limestone, "Limestone", "A pale stone in thick layers."),
            new Material(Marks.Basalt, "Basalt", "A dark stone in columns."),
            new Material(Marks.Sandstone, "Sandstone", "Sand pressed into stone."),
            new Material(Marks.Gravel, "Gravel", "Loose pebbles. Digs like sand."),
            new Material(Marks.Cobblestone, "Cobblestone", "Rough round stones."),
            new Material(Marks.MossyCobblestone, "Mossy Cobblestone", "Old and overgrown."),
            new Material(Marks.StoneBricks, "Stone Bricks", "Cut stone for walls.", "Stone Brick"),
            new Material(Marks.MossyBricks, "Mossy Bricks", "Old and overgrown.", "Mossy Brick"),
            new Material(Marks.CrackedBricks, "Cracked Bricks", "Bricks that have seen better days.", "Cracked Brick"),
            new Material(Marks.Bone, "Bone", "Hard as stone."),
            new Material(0, "Stone", null),
            new Material(0, "Wood", null) { Number = 32, Type = BlockTypeEnum.Wood },
        };

        Material(int look, string name, string about, string part = null)
        {
            Number = Look = look;
            Type = Marks.BaseOf(look);
            Name = name;
            Part = part ?? name;
            About = about;
        }

        public InventoryItemIDs Id(int kind)
        {
            if (kind == BlockItemClass.Block && Look == 0) return Type == BlockTypeEnum.Wood ? InventoryItemIDs.WoodBlock : InventoryItemIDs.RockBlock;
            return (InventoryItemIDs)(BlockItemClass.FirstId + Number * 4 + kind);
        }

        public static Material Of(int look) { return Array.Find(All, delegate(Material m) { return m.Look == look; }); }

        public static Material Of(BlockTypeEnum type, int look)
        {
            return Array.Find(All, delegate(Material m) { return m.Look == look && m.Type == type; });
        }
    }

    class BlockItemClass : CustomItemClass
    {
        public const int FirstId = 2000, Block = 0, Slab = 1, StairsKind = 2;

        public readonly Material Material;
        public readonly int Kind;
        ShapeVertex[] _shape;
        VertexBuffer _corners;

        public BlockItemClass(Model model, Material material, int kind)
            : base((int)material.Id(kind), model, kind == Block ? material.Name : material.Part + (kind == Slab ? " Slab" : " Stairs"),
                kind == Block ? material.About : kind == Slab ? "Half a block. Place it on floors, ceilings or walls. Two make a full block."
                    : "They face you when you place them. Aim high for upside down.", 999, Color.Gray)
        {
            Material = material;
            Kind = kind;
            _coolDownTime = TimeSpan.FromSeconds(0.1);
            _playerMode = PlayerMode.Block;
            OnUse = Use;
        }

        /// <summary>The solid eighths in the hand and on the icon.</summary>
        public int Solid { get { return Shapes.Solid(Kind == Block ? Marks.Full : Kind == Slab ? Marks.SlabBottom : Marks.Stairs + 1); } }

        public VertexBuffer Corners(GraphicsDevice device)
        {
            if (_corners == null || _corners.IsDisposed)
            {
                int tile = Sheet.TileOf(Material.Type, Material.Look);
                if (_shape == null) _shape = ShapeMesh.Single(Solid, new int[] { tile, tile, tile, tile, tile, tile });
                _corners = new VertexBuffer(device, ShapeVertex.Declaration, _shape.Length, BufferUsage.WriteOnly);
                _corners.SetData(_shape);
            }
            return _corners;
        }

        public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
        {
            if (use == ItemUse.UI) return base.CreateEntity(use, attachedToLocalPlayer);
            SmallBlock block = new SmallBlock(this, use == ItemUse.Hand ? 0.1f : 0.2f, attachedToLocalPlayer);
            if (use == ItemUse.Hand)
            {
                // Where the game holds its own blocks.
                block.LocalRotation = new Quaternion(-0.02067951f, -0.007977718f, 0.03257636f, 0.9992235f);
                block.LocalPosition = new Vector3(0, 0.06533548f, 0);
            }
            return block;
        }

        // ---- placing ----

        /// <summary>Goes through the game's own building code as a plain stone, sand or wood, and brings the mark along.</summary>
        class Carrier : BlockInventoryItem
        {
            readonly int _mark;
            public bool Placed;

            public Carrier(BlockInventoryItemClass type, int mark) : base(type, 1) { _mark = mark; }

            public override void AlterBlock(Player player, IntVector3 addSpot, BlockFace inFace)
            {
                Placed = true;
                Saving.Place(addSpot, BlockTypeID, _mark);
                base.AlterBlock(player, addSpot, inFace);
            }
        }

        bool Use(InGameHUD hud)
        {
            ConstructionProbeClass probe = hud.ConstructionProbe;
            if (!probe._collides) return false;
            NetworkSession session = CastleMinerZGame.Instance.CurrentNetworkSession;
            if (session == null) return false;
            if (session.RemoteGamers.Count > 0)
            {
                Console.WriteLine("New blocks can only be placed while nobody else is in the world.");
                return false;
            }
            IntVector3 against = probe._worldIndex, target = BlockTerrain.Instance.GetNeighborIndex(against, probe._inFace);
            Vector3 hit = probe.GetIntersection();
            if (Kind == Slab && (Complete(hud, against, probe._inFace, hit) || Complete(hud, target, probe._inFace, hit))) return true;

            int shape = Kind == Block ? Marks.Full : Kind == Slab ? SlabShape(probe._inFace, hit.Y - against.Y) : StairsShape(probe._inFace, hit.Y - against.Y, hud.LocalPlayer.FPSCamera.LocalToWorld.Forward);
            BlockInventoryItemClass plain = (BlockInventoryItemClass)BlockInventoryItemClass.BlockClasses[Material.Type];
            Carrier carrier = new Carrier(plain, Marks.Make(Material.Look, shape));
            hud.Build(carrier, false);      // what it returns cannot tell a failure from the spot 0, 0, 0
            return carrier.Placed;
        }

        /// <param name="up">How high on the block's side the player aims, from 0 to 1.</param>
        public static int SlabShape(BlockFace face, float up)
        {
            if (face == BlockFace.POSY) return Marks.SlabBottom;
            if (face == BlockFace.NEGY) return Marks.SlabTop;
            if (up < 1 / 3f) return Marks.SlabBottom;
            return up > 2 / 3f ? Marks.SlabTop : Marks.SlabUpright + ((int)face + 2 & 3);      // flat against the wall
        }

        public static int StairsShape(BlockFace face, float up, Vector3 looking)
        {
            int side = Math.Abs(looking.X) > Math.Abs(looking.Z) ? looking.X > 0 ? 0 : 2 : looking.Z > 0 ? 3 : 1;      // the high half is behind
            bool upsideDown = face == BlockFace.NEGY || face != BlockFace.POSY && up > 0.5f;
            return (upsideDown ? Marks.StairsUpsideDown : Marks.Stairs) + side;
        }

        /// <summary>A second slab in the empty half of one of the same kind makes a full block.</summary>
        bool Complete(InGameHUD hud, IntVector3 at, BlockFace face, Vector3 hit)
        {
            int mark = Marks.Newest(at), shape = Marks.Shape(mark);
            if (shape < Marks.SlabBottom || shape >= Marks.Stairs || Marks.Look(mark) != Material.Look || InGameHUD.GetBlock(at) != Material.Type) return false;
            // The spot just in front of the face the player aims at must lie in the empty half.
            Vector3 spot = hit + IntVector3.ToVector3(BlockTerrain._faceNeighbors[(int)face]) * 0.05f - IntVector3.ToVector3(at);
            if (spot.X < 0 || spot.Y < 0 || spot.Z < 0 || spot.X >= 1 || spot.Y >= 1 || spot.Z >= 1) return false;
            if (ShapeMesh.Has(Shapes.Solid(shape), (int)(spot.X * 2), (int)(spot.Y * 2), (int)(spot.Z * 2))) return false;

            BoundingBox box = new BoundingBox(IntVector3.ToVector3(at) + new Vector3(0.01f), IntVector3.ToVector3(at) + new Vector3(0.99f)), body = hud.LocalPlayer.PlayerAABB;
            // Someone standing on the slab has their feet in the other half.
            body.Min += hud.LocalPlayer.WorldPosition + new Vector3(0, 0.05f, 0);
            body.Max += hud.LocalPlayer.WorldPosition;
            if (box.Intersects(body) || EnemyManager.Instance.TouchesZombies(box)) return false;
            LocalNetworkGamer me = (LocalNetworkGamer)hud.LocalPlayer.Gamer;
            DigMessage.Send(me, true, hit, hud.ConstructionProbe._inNormal, Material.Type);
            Saving.Place(at, Material.Type, Marks.Make(Material.Look, Marks.Full));
            AlterBlockMessage.Send(me, at, Material.Type);
            return true;
        }

        /// <summary>
        /// The empty half of a slab is not free space: building there would replace the slab. And the player can reach through it
        /// to a surface that has another block right in front of it, which the game would replace, because it never looks.
        /// </summary>
        [HarmonyPatch(typeof(InGameHUD), "Build")]
        static class BuildPatch
        {
            static bool Prefix(InGameHUD __instance, ref IntVector3 __result)
            {
                ConstructionProbeClass probe = __instance.ConstructionProbe;
                if (!probe._collides) return true;
                IntVector3 target = BlockTerrain.Instance.GetNeighborIndex(probe._worldIndex, probe._inFace);
                // This also catches a very fast second click, before the land has taken over the first block.
                if (!BlockType.GetType(InGameHUD.GetBlock(target)).CanBeTouched) return true;
                __result = IntVector3.Zero;
                return false;
            }
        }

        // ---- digging ----

        static void Swap(BlockTypeEnum block, IntVector3 location, ref InventoryItem result)
        {
            if (result == null || !Marks.Any && !Marks.AnyChanges || !Marks.CanCarry(block)) return;
            int mark = Marks.Newest(location), shape = Marks.Shape(mark);
            if (mark == 0) return;
            Material material = Material.Of(block, Marks.Look(mark));
            if (material != null) result = InventoryItem.CreateItem(material.Id(shape == Marks.Full ? Block : shape < Marks.Stairs ? Slab : StairsKind), 1);
        }

        [HarmonyPatch(typeof(InventoryItem), "CreatesWhenDug")]
        static class DigPatch
        {
            static void Postfix(BlockTypeEnum block, IntVector3 location, ref InventoryItem __result) { Swap(block, location, ref __result); }
        }

        [HarmonyPatch(typeof(PickInventoryItem), "CreatesWhenDug")]
        static class PickPatch
        {
            static void Postfix(BlockTypeEnum block, IntVector3 location, ref InventoryItem __result) { Swap(block, location, ref __result); }
        }
    }
}
