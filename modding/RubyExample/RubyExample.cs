using System;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework;

/// <summary>Every mod has one class that derives from Mod. The folder, this file and the dll can have any name you like.</summary>
public class RubyExample : Mod
{
    readonly Random _random = new Random();
    NumberSetting _chance;
    SwitchSetting _hints;

    /// <summary>Runs once, when the game has started. New items, recipes and settings go here.</summary>
    public override void Load()
    {
        // Settings. They appear in the Mods menu by themselves, and are kept in settings.txt in this folder.
        _chance = Api.Settings.Number("Ruby chance", 10, 0, 100, 5, "How many of 100 blocks of iron ore have a ruby in them.");
        _hints = Api.Settings.Switch("Hints", true, "Tells you how to find rubies when you enter a world.");

        // Items. "ruby" is the name that saved worlds know the item by, so never change it later.
        Api.Items.Add("ruby", new NewItem
        {
            Name = "Ruby",
            Description = "Sometimes hidden in iron ore.",
            Picture = "ruby.png",
            Color = Color.Crimson
        });
        Api.Items.Add("pickaxe", new NewItem
        {
            Name = "Ruby Pickaxe",
            Description = "Digs what a diamond pickaxe digs, but twice as fast.",
            Picture = "pickaxe.png",
            Color = Color.Crimson,
            Stack = 1,
            Damage = 1.5f,
            DigsLike = InventoryItemIDs.DiamondPickAxe,
            DigSpeed = 2
        });
        Api.Items.Add("heart", new NewItem
        {
            Name = "Ruby Heart",
            Description = "Use it to get all your health back.",
            Picture = "heart.png",
            Color = Color.Crimson,
            Stack = 16,
            OnUse = Heal
        });

        // Recipes. The tab and its groups appear in the crafting menu by themselves.
        Api.Crafting.Add("Rubies", "Tools", new Ingredient("pickaxe", 1), new Ingredient("ruby", 5), new Ingredient(InventoryItemIDs.Stick, 2));
        Api.Crafting.Add("Rubies", "Healing", new Ingredient("heart", 2), new Ingredient("ruby", 1), new Ingredient(InventoryItemIDs.Gold, 1));
        Api.Crafting.TabIcon("Rubies", "ruby");

        // Events. The loader calls these methods when something happens.
        Api.Events.BlockDug += OnBlockDug;
        Api.Events.WorldEntered += OnWorldEntered;
    }

    void OnBlockDug(BlockEvent e)
    {
        if (e.Block != BlockTypeEnum.IronOre || _random.Next(100) >= _chance) return;
        InGameHUD.Instance.PlayerInventory.AddInventoryItem(Api.Items.Find("ruby").CreateItem(1));
        Api.Messages.Show("You found a ruby!");
    }

    void OnWorldEntered()
    {
        if (_hints) Api.Messages.Show("Dig iron ore to find rubies.");
    }

    /// <summary>Left click with the heart in the hand. True uses up one of them.</summary>
    static bool Heal(InGameHUD hud)
    {
        if (hud.PlayerHealth >= 1) return false;
        hud.PlayerHealth = 1;
        return true;
    }
}
