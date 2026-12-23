using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FortPlusTama;

/// <summary>玉を選ぶメニューを開くアイテム。選んだ玉を、そのままこのアイテムで置く。</summary>
public class DesignItem : ModItem
{
    public override string Texture => "FortPlusTama/Assets/UI/DesignItem";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        ItemID.Sets.LockOnIgnoresCollision[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = 34;
        Item.height = 40;
        Item.mana = 5;
        Item.useTime = Item.useAnimation = TamaItem.UseTime;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = true;
        Item.value = Item.buyPrice(silver: 10);
        Item.rare = ItemRarityID.Blue;
    }

    /// <summary>今クリックすると玉を置けるか。置けないときはマナを使わない。</summary>
    static bool Placing(Player player) => player.altFunctionUse != 2 && DesignMenu.Selected > 0 && Copy.Target(player) == null && Aim.Under(player, DesignMenu.Selected) == null && Unlock.Has(DesignMenu.Selected) && TamaItem.Free(TamaItem.Spot(player, DesignMenu.Selected));

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player) => player.whoAmI != Main.myPlayer || !DesignMenu.Busy;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.whoAmI == Main.myPlayer && !Placing(player))
            mult = 0;
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return true;
        if (player.altFunctionUse == 2)
        {
            var ball = Tama.Owned(player.whoAmI).Where(t => t is not HoneServant && Vector2.Distance(t.Projectile.Center, Main.MouseWorld) < 24)
                .MinBy(t => Vector2.Distance(t.Projectile.Center, Main.MouseWorld));
            if (ball == null)
                DesignMenu.Toggle();
            else
            {
                ball.Recall();
                Snd.Play("BUY");
            }
        }
        else if (Copy.Target(player) is { } from)
            Copy.Begin(from);
        else if (Aim.Under(player, DesignMenu.Selected) is { } placed)
        {
            Snd.Play("CLICK");
            Aim.Begin(placed);
        }
        else if (DesignMenu.Selected == 0 || !Unlock.Has(DesignMenu.Selected))
        {
            if (!DesignMenu.Open)
                DesignMenu.Toggle();
        }
        else if (Placing(player))
        {
            Snd.Play("BUY");
            Aim.Begin(TamaItem.Summon(player, player.GetSource_ItemUse(Item), TamaItem.Spot(player, DesignMenu.Selected), DesignMenu.Ball(DesignMenu.Selected).Type));
        }
        else
            Snd.Play("POI");
        return true;
    }

    public override void AddRecipes() => CreateRecipe().AddRecipeGroup(RecipeGroupID.Wood, 10).AddIngredient(ItemID.Gel, 5).Register();
}

/// <summary>原作の編集画面（要塞デザイン）の右側のメニュー。配置は原作のまま、使わないボタンの行だけ詰めている。寸法は書き出した絵と同じく、原作の2倍で書く。</summary>
public class DesignMenu : ModSystem
{
    const int W = 440, H = 861, TabX = 20, TabY = 148, CardX = 20, CardY = 618;

    public static bool Open;
    /// <summary>選んでいる玉の番号。0 なら選んでいない。</summary>
    public static int Selected;
    /// <summary>メニューの上にいるか、玉の向きを決めているか、コピーを持っているか、そのどれかで押したボタンがまだ離されていない。</summary>
    public static bool Busy => Open && over || held || Aim.Ball != null || Copy.Id > 0;

    static int tab, hover;
    static bool over, held, wasDown, wasRight, wasBusy;
    /// <summary>メニューを掴んで動かしている間の、左上からカーソルまでの距離。</summary>
    static Vector2? grab;
    static Dictionary<int, Tama> balls;
    static Dictionary<int, TamaItem> items;
    static readonly Dictionary<string, Asset<Texture2D>> tex = new();

    static List<int> prize = new();
    static int prizeTick;

    public static Tama Ball(int id) => balls[id];
    public static string NameOf(int id) => items[id].DisplayName.Value;

    public override void PostSetupContent()
    {
        balls = Mod.GetContent<Tama>().Where(t => t is not HoneServant).ToDictionary(t => t.Id);
        items = Mod.GetContent<TamaItem>().ToDictionary(t => t.BallId);
    }

    public override void Unload() => tex.Clear();

    public override void ClearWorld()
    {
        Open = held = over = false;
        Selected = tab = hover = prizeTick = 0;
        grab = null;
        Aim.Clear();
        Copy.Clear();
        prize.Clear();
    }

    public static void Toggle()
    {
        Open = !Open;
        Snd.Play("CLICK");
    }

    public static void ShowPrize(List<int> ids)
    {
        prize = ids;
        prizeTick = 1;
    }

    // ---- 位置 ----

    static float Scale => Math.Clamp(Main.screenHeight * 0.6f / (H / 2f), 0.8f, 1.4f) / 2;

    /// <summary>動かす前の位置（画面の右下）。</summary>
    static Vector2 Home => new(Main.screenWidth - W * Scale, Main.screenHeight - H * Scale - 8);

    /// <summary>左上の位置。動かしていなければ、持ち物を開いている間は装備欄に重ならないよう左へずらす。動かしたら、画面からはみ出さない範囲でその位置に出す。</summary>
    static Vector2 Corner
    {
        get
        {
            var move = Main.LocalPlayer.GetModPlayer<TamaPlayer>().MenuMove;
            return move == Vector2.Zero ? Home - new Vector2(Main.playerInventory ? 270 : 0, 0) : Inside(Home + move);
        }
    }

    static Vector2 Inside(Vector2 p) => new(Math.Clamp(p.X, 0, Math.Max(0, Main.screenWidth - W * Scale)), Math.Clamp(p.Y, 0, Math.Max(0, Main.screenHeight - H * Scale)));

    /// <summary>メニュー内の座標を画面の座標にする。</summary>
    public static Vector2 ToScreen(Vector2 p) => Corner + p * Scale;

    /// <summary>k 番目（0〜5）の玉のボタンの中心。</summary>
    public static Vector2 ButtonAt(int k) => new(TabX + 103 + k % 2 * 200, TabY + 113 + k / 2 * 120);
    /// <summary>n 番目（0〜9）のタブの中心。</summary>
    public static Vector2 TabAt(int n) => new(TabX + 43 + n % 5 * 80, TabY + (n < 5 ? 23 : 443));

    static bool In(Vector2 p, Vector2 center, int w, int h) => Math.Abs(p.X - center.X) <= w / 2 && Math.Abs(p.Y - center.Y) <= h / 2;

    // ---- 操作 ----

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.gameMenu)
            return;
        var pl = Main.LocalPlayer;
        if (pl.dead || pl.HeldItem.ModItem is not DesignItem)
            Open = false;
        if (pl.dead || pl.HeldItem.ModItem is not (DesignItem or TamaItem))
        {
            Aim.Finish();
            Copy.Clear();
        }
        bool down = Main.mouseLeft, right = Main.mouseRight;
        bool press = down && !wasDown, pressRight = right && !wasRight;
        bool release = !down && wasDown;
        (wasDown, wasRight) = (down, right);
        if (!down && !right)
            held = false;
        if (!down)
            Aim.Armed = true;
        if (!down || !Open)
            grab = null;
        if (grab is { } g)
            pl.GetModPlayer<TamaPlayer>().MenuMove = Inside(Main.MouseScreen - g) - Home;
        var p = (Main.MouseScreen - Corner) / Scale;
        over = Open && p.X >= 0 && p.Y >= 0 && p.X <= W && p.Y <= H;
        hover = 0;
        if (Copy.Id > 0)
        {
            if (pressRight || release && over) // 右クリックか、メニューの上で離したら、やめる
            {
                held = right;
                Copy.Cancel();
            }
            else if (release)
                Copy.Release = true;
        }
        else if (over)
        {
            for (int k = 0; k < 6; k++)
                if (In(p, ButtonAt(k), 160, 116))
                    hover = TamaData.Order[tab * 6 + k];
            if (press || pressRight)
                held = true;
            if (press)
                Click(p);
            else if (pressRight && (hover == 0 || !TamaItem.Recall(pl, Ball(hover).Type)))
                Toggle();
        }
        else if (Aim.Ball != null && (press || pressRight))
        {
            held = true;
            if (press)
                Aim.Click();
            else
                Aim.Cancel();
        }
        // カーソルがメニューから出たら、次の描画を待たずに解除する（直後のクリックが無視されるのを防ぐ）
        if (Busy)
            pl.mouseInterface = true;
        else if (wasBusy)
            pl.mouseInterface = false;
        wasBusy = Busy;
    }

    static void Click(Vector2 p)
    {
        for (int n = 0; n < 10; n++)
            if (In(p, TabAt(n), 78, 44))
            {
                tab = n;
                Snd.Play("CLICK");
                return;
            }
        if (hover == 0) // ボタンのない所を掴むと、メニューを動かせる
            grab = Main.MouseScreen - Corner;
        if (hover > 0 && Unlock.Has(hover))
        {
            Selected = hover;
            Snd.Play("CLICK");
        }
    }

    public override void PostUpdateEverything()
    {
        if (prizeTick > 0)
            prizeTick++;
    }

    // ---- 描画 ----

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i < 0)
            return;
        layers.Insert(i, new LegacyGameInterfaceLayer("FortPlusTama: Menu", () =>
        {
            DrawPrize();
            if (Open)
                DrawMenu();
            if (Busy)
                Main.LocalPlayer.mouseInterface = true;
            return true;
        }, InterfaceScaleType.UI));
        layers.Insert(0, new LegacyGameInterfaceLayer("FortPlusTama: Ghost", () =>
        {
            DrawGhost();
            return true;
        }, InterfaceScaleType.Game));
    }

    /// <summary>選んだ玉を、置く場所に半透明で出す（原作と同じ）。置けない場所では赤くする。向きを決めている間は、矢印を出す。</summary>
    static void DrawGhost()
    {
        var pl = Main.LocalPlayer;
        if (Aim.Ball is { } b)
        {
            var at = b.Projectile.Center - Main.screenPosition;
            float rot = MathHelper.ToRadians(b.Rot);
            if (b is SupportTama)
                Main.spriteBatch.Draw(Tex(b is Iyashi ? "AimHeal" : "AimRepair"), at + Util.Dir(b.Rot) * SupportTama.Reach, null, Color.White, Main.GameUpdateCount / 2 * MathHelper.Pi / 180, new Vector2(202), 0.5f, SpriteEffects.None, 0);
            Main.spriteBatch.Draw(Tex("AimArrow"), at, null, Color.White * 0.5f, rot, new Vector2(1.5f, 41.5f), 0.5f, SpriteEffects.None, 0);
            return;
        }
        if (Copy.Id > 0)
        {
            Draw(Copy.Spot(pl), Copy.Id, Copy.Rot);
            return;
        }
        if (Selected == 0 || Busy || pl.dead || pl.mouseInterface || pl.HeldItem.ModItem is not DesignItem || !Unlock.Has(Selected) || (Copy.Target(pl) ?? Aim.Under(pl, Selected)) != null)
            return;
        Draw(TamaItem.Spot(pl, Selected), Selected, 0);

        static void Draw(Vector2 pos, int id, float rot)
        {
            bool right = Tama.FacesRight(rot);
            Sprites.Unit(id).Draw(pos, 1, TamaData.IsWall(id) ? 0 : right ? rot : rot - 180, !right && !TamaData.IsWall(id), Vector2.One, (TamaItem.Free(pos) ? Color.White : new Color(255, 90, 90)) * 0.5f);
        }
    }

    static Texture2D Tex(string name)
    {
        if (!tex.TryGetValue(name, out var t))
            tex[name] = t = ModContent.Request<Texture2D>("FortPlusTama/Assets/UI/" + name, AssetRequestMode.ImmediateLoad);
        return t.Value;
    }

    static void Put(string name, Vector2 p, int w = 0, int h = 0, int cols = 1, int i = 0, Color? color = null, float zoom = 1)
    {
        var t = Tex(name);
        Rectangle src = w == 0 ? t.Bounds : new(i % cols * (w + 2), i / cols * (h + 2), w, h);
        Main.spriteBatch.Draw(t, ToScreen(p), src, color ?? Color.White, 0, Vector2.Zero, Scale * zoom, SpriteEffects.None, 0);
    }

    static void Dot(Vector2 p, float size, Color color) => Box(p, new Vector2(size), color);

    static void Box(Vector2 p, Vector2 size, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, ToScreen(p), new Rectangle(0, 0, 1, 1), color, 0, Vector2.Zero, size * Scale, SpriteEffects.None, 0);

    /// <summary>size は文字の高さ（メニュー内の座標）。</summary>
    static void Text(string s, Vector2 p, float size, Color color)
    {
        var f = FontAssets.MouseText.Value;
        Main.spriteBatch.DrawString(f, s, ToScreen(p), color, 0, Vector2.Zero, size / f.LineSpacing * Scale, SpriteEffects.None, 0);
    }

    /// <summary>幅に収まるよう、文字単位で折り返す（日本語は空白で区切られないため）。</summary>
    static string Wrap(string s, float width, float size)
    {
        var f = FontAssets.MouseText.Value;
        float k = size / f.LineSpacing;
        var all = new StringBuilder();
        string line = "";
        foreach (char c in s)
        {
            if (c == '\n' || f.MeasureString(line + c).X * k > width && c is not ('。' or '、' or '）'))
            {
                all.Append(line).Append('\n');
                line = "";
            }
            if (c != '\n')
                line += c;
        }
        return all.Append(line).ToString();
    }

    static void DrawMenu()
    {
        Main.spriteBatch.End();
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.UIScaleMatrix);
        var pl = Main.LocalPlayer;
        Put("Panel", default);
        int left = Math.Max(0, pl.maxTurrets * FortPlusTama.SlotUnit - FortPlusTama.UsedSlots(pl));
        // 原作の「¥0000」の所に、4桁目の右端をそろえて出す
        string num = Util.Slots(left);
        float x = 374 - num.Sum(c => c == '.' ? 12 : 27.2f);
        foreach (char c in num)
        {
            if (c == '.')
            {
                Dot(new(x + 1, 123), 10, Color.White);
                Dot(new(x + 3, 125), 6, Color.Blue);
                x += 12;
                continue;
            }
            Put("Digits", new(x, 100.5f), 38, 46, 11, c - '0', null, 0.7f);
            x += 27.2f;
        }
        Put("Tabs", new(TabX, TabY), 406, 466, 4, tab);
        for (int k = 0; k < 6; k++)
        {
            int n = tab * 6 + k, id = TamaData.Order[n];
            if (id == 0)
                continue;
            bool ok = Unlock.Has(id);
            var c = ButtonAt(k);
            Put("Button", c - new Vector2(80, 60), 160, 120, 3, !ok ? 0 : id == Selected ? 2 : id == hover ? 1 : 0);
            Put("Units", c - new Vector2(83, 63), 166, 126, 8, n, ok ? Color.White : Color.Black);
            if (!ok)
                Put("Locked", c - new Vector2(81, 60));
            Put("Outline", c - new Vector2(83, 63));
        }
        int show = hover > 0 ? hover : Selected;
        Put("Card", new(CardX, CardY));
        if (show > 0)
        {
            Put("CardTop", new(CardX + 10, CardY + 8), 386, 206, 8, Array.IndexOf(TamaData.Order, show));
            Text("枠", new(CardX + 15, CardY + 45), 30, Color.Blue);
            float px = CardX + 42;
            foreach (char c in Util.Slots(TamaConfig.I.UnitsOf(show)))
            {
                Put("Price", new(px, CardY + 42), 26, 32, 11, "0123456789.".IndexOf(c));
                px += c == '.' ? 12 : 24;
            }
            if (!Unlock.Has(show)) // 未解禁の間は、説明の代わりに条件を出す
            {
                Box(new(CardX + 12, CardY + 122), new(380, 90), Color.White);
                Text(Wrap(Unlock.Need(show), 372, 30), new(CardX + 18, CardY + 122), 30, Color.Red);
            }
        }
        Main.spriteBatch.End();
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.UIScaleMatrix);
    }

    /// <summary>解禁の知らせ（ETC_PRIZE）。原作と同じく上から降りてきて止まり、しばらくすると下へ去る。</summary>
    static void DrawPrize()
    {
        if (prizeTick == 0)
            return;
        const int stay = 300;
        float s = Scale, step = 40 * 2 * s / 2; // 原作は1コマ 40px。毎 tick ではその半分
        float stop = Main.screenHeight * 0.16f, y = Math.Min(stop, -216 * s + prizeTick * step);
        if (prizeTick > stay)
            y += (prizeTick - stay) * step;
        if (y > Main.screenHeight)
        {
            prizeTick = 0;
            return;
        }
        var at = new Vector2(Main.screenWidth / 2 - 363 * s, y);
        Main.spriteBatch.Draw(Tex("Prize"), at, null, Color.White, 0, Vector2.Zero, s, SpriteEffects.None, 0);
        int rows = prize.Count <= 6 ? 1 : prize.Count <= 16 ? 2 : 3, cols = (prize.Count + rows - 1) / rows;
        float gap = Math.Min(180, 660f / cols), z = Math.Min(1f / rows, gap / 130);
        for (int i = 0; i < prize.Count; i++)
        {
            int n = Array.IndexOf(TamaData.Order, prize[i]);
            var c = new Vector2(363 + (i % cols - (cols - 1) / 2f) * gap, 132 + (i / cols - (rows - 1) / 2f) * 130 / rows);
            Main.spriteBatch.Draw(Tex("Units"), at + c * s, new Rectangle(n % 8 * 168, n / 8 * 128, 166, 126), Color.White, 0, new Vector2(83, 63), s * z, SpriteEffects.None, 0);
        }
    }
}
