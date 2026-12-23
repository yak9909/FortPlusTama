using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FortPlusTama;

public abstract class TamaItem : ModItem
{
    public const string EvilBars = "FortPlusTama:EvilBar";
    /// <summary>設置の待ち時間をなくすため、1クリックを読み取れる最短にする。</summary>
    public const int UseTime = 2;
    public abstract int BallId { get; }

    /// <summary>カーソルの位置。手が届く範囲（画面内）に収める。</summary>
    public static Vector2 Spot(Player player, int id)
    {
        var pos = Main.MouseWorld;
        player.LimitPointToPlayerReachableArea(ref pos);
        return TamaData.IsWall(id) ? Wall.Snap(pos) : Wall.Lift(pos);
    }

    /// <summary>地形に重ならないか。玉や要塞壁どうしは、原作と同じく重ねて置ける。</summary>
    public static bool Free(Vector2 pos) => !Collision.SolidCollision(pos - new Vector2(15), 30, 30);

    /// <summary>この種類の玉をすべて片付ける。片付けたら原作の売却と同じ音を鳴らす。</summary>
    public static bool Recall(Player player, int type)
    {
        bool any = false;
        foreach (var t in Tama.Owned(player.whoAmI))
            if (t.Type == type)
            {
                t.Recall();
                any = true;
            }
        if (any)
            Snd.Play("BUY");
        return any;
    }

    /// <summary>玉の説明に添える、枠数と贄玉の代償（設定で変わる）。</summary>
    public static string Notes(int id)
    {
        var c = TamaConfig.I;
        int units = c.UnitsOf(id);
        string s = units == 0 ? Language.GetTextValue("Mods.FortPlusTama.Common.SlotFree") : Language.GetTextValue("Mods.FortPlusTama.Common.SlotCost", Util.Slots(units), FortPlusTama.SlotUnit / units);
        if (id == 41 && c.NieOn)
            s += "\n" + Language.GetTextValue("Mods.FortPlusTama.Common.NieCost", c.NieMinutes, Util.Slots(c.NieUnits));
        return s;
    }

    /// <summary>玉を出し、枠を超えた分を片付ける。rot を省くと、プレイヤーの向き。</summary>
    public static Tama Summon(Player player, IEntitySource source, Vector2 pos, int type, float? rot = null)
    {
        var d = ((Tama)ContentSamples.ProjectilesByType[type].ModProjectile).D;
        int dmg = (int)player.GetTotalDamage(DamageClass.Summon).ApplyTo(d.Damage);
        var p = Projectile.NewProjectileDirect(source, pos, Vector2.Zero, type, dmg, d.Knockback, player.whoAmI, 0, rot ?? (player.direction > 0 ? 0 : 180));
        p.originalDamage = d.Damage;
        var t = (Tama)p.ModProjectile;
        t.Rot = p.ai[1];
        player.UpdateMaxTurrets();
        return t;
    }
}

public abstract class TamaItem<T> : TamaItem where T : Tama
{
    static T Ball => ModContent.GetInstance<T>();
    static TamaData D => Ball.D;
    public override int BallId => Ball.Id;

    public override string Texture => Ball.Texture;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        ItemID.Sets.LockOnIgnoresCollision[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.damage = D.Damage;
        Item.knockBack = D.Knockback;
        Item.DamageType = DamageClass.Summon;
        Item.sentry = true;
        Item.noMelee = true;
        Item.mana = 5;
        Item.useTime = Item.useAnimation = UseTime;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.shoot = ModContent.ProjectileType<T>();
        Item.shootSpeed = 1;
        Item.value = Item.buyPrice(silver: D.Cost);
        Item.rare = D.Tech switch { <= 2 => ItemRarityID.Blue, <= 5 => ItemRarityID.Green, <= 7 => ItemRarityID.Orange, <= 11 => ItemRarityID.Pink, <= 13 => ItemRarityID.Lime, _ => ItemRarityID.Red };
    }

    public override bool AltFunctionUse(Player player) => true;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2 || player.whoAmI == Main.myPlayer && (Copy.Target(player) ?? Aim.Under(player, BallId)) != null)
            mult = 0;
    }

    public override bool CanUseItem(Player player) =>
        player.whoAmI != Main.myPlayer ||
        !DesignMenu.Busy && (player.altFunctionUse == 2 || (Copy.Target(player) ?? Aim.Under(player, BallId)) != null || Unlock.Has(BallId) && Free(Spot(player, BallId)));

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            Recall(player, Item.shoot);
            return false;
        }
        if (Copy.Target(player) is { } from)
        {
            Copy.Begin(from);
            return false;
        }
        if (Aim.Under(player, BallId) is { } placed)
        {
            Snd.Play("CLICK");
            Aim.Begin(placed);
            return false;
        }
        var pos = Spot(player, BallId);
        Snd.Play("BUY", pos);
        Aim.Begin(Summon(player, source, pos, type));
        return false;
    }

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> lines)
    {
        lines.Add(new TooltipLine(Mod, "TamaSlot", Notes(BallId)));
        if (!TamaData.IsWall(BallId))
            lines.Add(new TooltipLine(Mod, "TamaAim", Mod.GetLocalization("Common.Aim").Value));
        lines.Add(new TooltipLine(Mod, "TamaCopy", Mod.GetLocalization("Common.Copy").Value));
        lines.Add(new TooltipLine(Mod, "TamaRecall", Mod.GetLocalization("Common.Recall").Value));
        if (!Unlock.Has(BallId))
            lines.Add(new TooltipLine(Mod, "TamaLocked", Unlock.Need(BallId)) { OverrideColor = Color.OrangeRed });
    }

    public override void AddRecipes()
    {
        int n = D.Cost / 20 + 1;
        var r = CreateRecipe().AddIngredient(ItemID.Gel, 5 + D.Cost / 10);
        switch (D.Tech)
        {
            case 0: r.AddRecipeGroup(RecipeGroupID.Wood, n * 3).AddTile(TileID.WorkBenches); break;
            case <= 2: r.AddRecipeGroup(RecipeGroupID.IronBar, n).AddTile(TileID.Anvils); break;
            case <= 5: r.AddRecipeGroup(EvilBars, n).AddTile(TileID.Anvils); break;
            case <= 7: r.AddIngredient(ItemID.HellstoneBar, n).AddTile(TileID.Anvils); break;
            case <= 11: r.AddIngredient(ItemID.HallowedBar, n).AddTile(TileID.MythrilAnvil); break;
            case <= 13: r.AddIngredient(ItemID.ChlorophyteBar, n).AddTile(TileID.MythrilAnvil); break;
            case 14: r.AddIngredient(ItemID.Ectoplasm, n).AddTile(TileID.MythrilAnvil); break;
            default: r.AddIngredient(ItemID.LunarBar, n).AddTile(TileID.LunarCraftingStation); break;
        }
        int id = BallId;
        r.AddCondition(Mod.GetLocalization("Common.NeedUnlock"), () => Unlock.Has(id));
        r.Register();
    }
}

public class TamaRecipes : ModSystem
{
    public override void AddRecipeGroups() =>
        RecipeGroup.RegisterGroup(TamaItem.EvilBars, new RecipeGroup(() => Language.GetTextValue("LegacyMisc.37") + " " + Mod.GetLocalization("Common.EvilBar").Value, ItemID.DemoniteBar, ItemID.CrimtaneBar));
}
