using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace FortPlusTama;

/// <summary>自動テスト。平らなワールドを作り、玉を1種類ずつ置いて結果を記録する。配布する MOD には入れない。</summary>
public class SelfTest : ModSystem
{
    static string Out => Environment.GetEnvironmentVariable("TAMA_TEST_OUT");
    static readonly List<string> log = new();
    static int menuWait, state, wait, idx = -1, t;
    static List<int> types;
    static NPC dummy;
    static int shotCount;
    static readonly HashSet<string> seen = new();
    static bool snap;
    static int shotAt = 99999;
    static Vector2 spot;
    const int Dur = 1500, Speed = 12;

    static void Log(string s) { log.Add(s); File.WriteAllLines(Out + "/result.txt", log); }

    static readonly HashSet<int> Only = (Environment.GetEnvironmentVariable("TAMA_IDS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
    static bool ready;
    public override void PostAddRecipes() => ready = true;

    public override void Load()
    {
        if (Out == null) return;
        Main.OnTickForThirdPartySoftwareOnly += Tick;
        On_Main.DoUpdate += (On_Main.orig_DoUpdate o, Main self, ref GameTime g) =>
        {
            // 撮影が済むまで更新を進めない（フレームスキップで場面がずれるのを防ぐ）
            if (snap) return;
            // 画面が裏に回っても一時停止させない
            if (!self.IsActive) SetActive.Invoke(self, new object[] { true });
            o(self, ref g);
            if (state == 3 && !Main.gameMenu) for (int i = 1; i < (Menu ? fast : Slow && t > shotAt - 4 ? 1 : Speed) && !snap; i++) o(self, ref g);
        };
        // メニューの試験中は実際のマウスを読まない（PC を触ると、その位置が試験の操作に混ざるため）
        Terraria.GameInput.On_PlayerInput.MouseInput += o => { if (Menu && state == 3) Terraria.GameInput.PlayerInput.ScrollWheelDelta = 0; else o(); };
        On_Player.ItemCheck +=(o, self) => { if (lmb || rmb) CheckMouse("Item"); o(self); };
        On_Main.DoDraw += (o, self, g) =>
        {
            o(self, g);
            if (snap) { snap = false; Save(); }
        };
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double w)
    {
        if (Out == null) return;
        var reset = tasks[0];
        tasks.Clear();
        tasks.Add(reset);
        tasks.Add(new PassLegacy("Flat", (p, c) =>
        {
            Main.spawnTileX = Main.maxTilesX / 2; Main.spawnTileY = 300;
            Main.worldSurface = 400; Main.rockLayer = 600;
            for (int x = 0; x < Main.maxTilesX; x++)
                for (int y = 300; y < 330; y++) { var q = Main.tile[x, y]; q.HasTile = true; q.TileType = TileID.Stone; }
        }));
    }

    // ---- メニューの試験（TAMA_MENU=1）。マウスの入力を差し込み、本物の操作と同じ経路を通す ----
    static readonly bool Shots = Environment.GetEnvironmentVariable("TAMA_MENU") == "3", Walls = Environment.GetEnvironmentVariable("TAMA_MENU") == "2", Menu = Walls || Shots || Environment.GetEnvironmentVariable("TAMA_MENU") == "1";
    static int fast = 1;
    static bool down;
    static IEnumerator<int> script;
    static int pause;
    static string snapName;
    static Vector2? mouse;
    static bool lmb, rmb, shift, ctrl;
    static readonly List<string> sounds = new();

    public override void PostUpdateInput()
    {
        if (!Menu || mouse == null) return;
        Terraria.GameInput.PlayerInput.MouseX = Main.mouseX = (int)mouse.Value.X;
        Terraria.GameInput.PlayerInput.MouseY = Main.mouseY = (int)mouse.Value.Y;
        Main.mouseLeft = lmb; Main.mouseRight = rmb;
        if (down) Terraria.GameInput.PlayerInput.Triggers.Current.Down = true;
        Terraria.GameInput.PlayerInput.Triggers.Current.MouseLeft = lmb;
        Terraria.GameInput.PlayerInput.Triggers.Current.MouseRight = rmb;
    }

    /// <summary>差し込んだカーソルの位置が、使われる時点でずれていたら記録する（実際のマウスの混入を見分ける）。</summary>
    static void CheckMouse(string where)
    {
        if (!Menu || mouse == null || state != 3 || Vector2.Distance(Main.MouseScreen, mouse.Value) < 2) return;
        var real = Microsoft.Xna.Framework.Input.Mouse.GetState();
        Log($"  カーソルのずれ {where} t={t} 差し込み={mouse.Value} 使用時={Main.MouseScreen} 実マウス={real.X},{real.Y} 押下={lmb}/{rmb}");
    }

    public override void UpdateUI(GameTime gameTime) { if (lmb || rmb) CheckMouse("UI"); }

    public override void PreUpdatePlayers()
    {
        if (ctrl) Main.keyState = new Microsoft.Xna.Framework.Input.KeyboardState(Microsoft.Xna.Framework.Input.Keys.LeftControl);
        if (shift) Main.keyState = new Microsoft.Xna.Framework.Input.KeyboardState(Microsoft.Xna.Framework.Input.Keys.LeftShift);
    }

    static string Sounds() { var s = string.Join(",", sounds); sounds.Clear(); return "[" + s + "]"; }
    static void Check(string what, bool ok, string detail = "") => Log((ok ? "OK " : "NG ") + what + " " + detail);

    static IEnumerable<int> Click(Vector2 p, bool right = false)
    {
        mouse = p; yield return 3;
        if (right) rmb = true; else lmb = true;
        yield return 4;
        lmb = rmb = false; yield return 25;
    }

    static IEnumerable<int> Shot(string name) { yield return 3; snapName = name; snap = true; yield return 2; }

    static IEnumerable<int> Script()
    {
        var pl = Main.LocalPlayer; var c = TamaConfig.I; var src = new EntitySource_Misc("test");
        int Balls() => Tama.Owned(pl.whoAmI).Count();
        int Open() => TamaData.All.Count(Unlock.Has);
        Snd.Listener = sounds.Add;
        yield return 60;
        spot = pl.Center + new Vector2(160, 0); ClearAll();
        var font = Terraria.GameContent.FontAssets.MouseText.Value;
        var bad = Terraria.Localization.Language.FindAll((k, v) => k.StartsWith("Mods.FortPlusTama")).SelectMany(x => x.Value).Where(x => x >= ' ' && !font.IsCharacterSupported(x)).Distinct();
        Log("ゲームの文字にない字: [" + string.Concat(bad) + "]");
        pl.inventory[0] = new Item(ModContent.ItemType<DesignItem>()); pl.selectedItem = 0;
        Vector2 S(Vector2 w) => w - Main.screenPosition;
        Check("最初に使えるのは玉9種と壁3種", Open() == 12, Open().ToString());
        foreach (var w in Click(S(spot))) yield return w;
        Check("左クリックで開く", DesignMenu.Open && Balls() == 0, Sounds());
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(2)))) yield return w;
        Check("タブの音", sounds.SequenceEqual(new[] { "CLICK" }), Sounds());
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.ButtonAt(1)))) yield return w;
        Check("未解禁は選べない", DesignMenu.Selected == 0 && sounds.Count == 0, Sounds());
        foreach (var w in Shot("menu_locked")) yield return w;
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(8)))) yield return w;
        Check("壁のタブも開ける", sounds.SequenceEqual(new[] { "CLICK" }), Sounds());
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(1)))) yield return w;
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.ButtonAt(0)))) yield return w;
        Check("弓玉を選ぶ（置かれない）", DesignMenu.Selected == 1 && Balls() == 0 && DesignMenu.Open, Sounds());
        pl.statMana = 20; int mana = pl.statMana;
        mouse = S(spot); yield return 3;
        Log($"  置く前: マナ消費={pl.GetManaCost(pl.HeldItem)} 使える={pl.HeldItem.ModItem.CanUseItem(pl)} itemAnimation={pl.itemAnimation} mouseInterface={pl.mouseInterface} 置ける={TamaItem.Free(TamaItem.Spot(pl, 1))} Busy={DesignMenu.Busy} regen={pl.manaRegenDelay}");
        foreach (var w in Click(S(spot))) yield return w;
        Check("選んだ玉を置く", Balls() == 1 && Tama.Owned(pl.whoAmI).First() is Yumi && pl.statMana < mana, $"{Sounds()} マナ={mana}→{pl.statMana}");
        var first = Aim.Ball;
        Check("置いた直後は向きを決める", first != null && first.Aiming);
        foreach (var w in Click(S(first.Projectile.Center + new Vector2(12, 0)))) yield return w;
        Check("玉に近いクリックでは決まらない", Aim.Ball == first && Balls() == 1, Sounds());
        mouse = S(first.Projectile.Center + new Vector2(100, -60)); shift = true; yield return 4;
        Check("Shiftで45度刻み・持ち替えない", first.Rot == 315 && pl.selectedItem == 0, first.Rot.ToString()); shift = false; yield return 3;
        Check("マウスのほうを向く", Math.Abs(Util.Diff(first.Rot, -31)) <= 1 && first.Cnt == 0, $"{first.Rot} Cnt={first.Cnt}");
        foreach (var w in Shot("aim")) yield return w;
        pl.statMana = 0;
        foreach (var w in Click(S(first.Projectile.Center + new Vector2(60, 60)))) yield return w;
        Check("マナ0・地面の上でも決定", Aim.Ball == null && !first.Aiming && Math.Abs(Util.Diff(first.Rot, 45)) <= 1 && Balls() == 1, $"{Sounds()} {first.Rot}");
        mouse = S(first.Projectile.Center + new Vector2(-100, 0)); yield return 30;
        Check("決定後は向きが変わらない・撃つ準備が進む", Math.Abs(Util.Diff(first.Rot, 45)) <= 1 && first.Cnt > 0, $"{first.Rot} Cnt={first.Cnt}");
        foreach (var w in Click(S(first.Projectile.Center))) yield return w;
        Check("置いた玉のクリックで決め直す", Aim.Ball == first && Balls() == 1, Sounds());
        foreach (var w in Click(S(first.Projectile.Center + new Vector2(90, 0)))) yield return w;
        Check("決め直した向き", Aim.Ball == null && Math.Abs(Util.Diff(first.Rot, 0)) <= 1, $"{Sounds()} {first.Rot}");
        pl.statMana = 20;
        // 待たずに、置く→決定→置く→決定
        var q0 = first.Projectile.Center;
        foreach (float dx in new[] { 60f, 100f })
        {
            mouse = S(q0 + new Vector2(dx, -20)); yield return 1; lmb = true; yield return 1; lmb = false; yield return 1;
            mouse = S(q0 + new Vector2(dx, -90)); yield return 1; lmb = true; yield return 1; lmb = false; yield return 1;
        }
        yield return 3;
        Check("待ち時間なしで続けて置ける", Balls() == 3 && Aim.Ball == null, $"{Balls()}体 {Sounds()}");
        foreach (var w in Click(S(q0 + new Vector2(140, -20)))) yield return w;
        foreach (var w in Click(S(q0 + new Vector2(140, -100)), true)) yield return w;
        Check("向き決め中の右クリックで取り消し", Balls() == 3 && Aim.Ball == null && DesignMenu.Open, Sounds());
        foreach (var w in Click(S(q0 + new Vector2(140, -20)))) yield return w;
        Aim.Ball?.Die(); yield return 3;
        Check("向き決め中に倒されても続けられる", Aim.Ball == null && !DesignMenu.Busy, Sounds());
        foreach (var b in Tama.Owned(pl.whoAmI).ToList()) if (b != first) b.Recall();
        mouse = S(spot + new Vector2(80, 0));
        foreach (var w in Shot("menu_open")) yield return w;
        sounds.Clear();
        pl.statMana = mana = pl.statManaMax2;
        foreach (var w in Click(S(spot + new Vector2(0, 80)))) yield return w;
        Check("地面の中には置けない", Balls() == 1 && pl.statMana == mana, Sounds());
        foreach (var w in Shot("menu_blocked")) yield return w;
        foreach (var w in Click(S(Tama.Owned(pl.whoAmI).FirstOrDefault()?.Projectile.Center ?? spot), true)) yield return w;
        Check("右クリックで玉を片付ける", Balls() == 0 && DesignMenu.Open, Sounds());
        foreach (var w in Click(S(spot), true)) yield return w;
        Check("右クリックで閉じる", !DesignMenu.Open, Sounds());
        foreach (var w in Click(S(spot), true)) yield return w;
        Check("右クリックで開く", DesignMenu.Open, Sounds());
        for (int i = 0; i < 3; i++) TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Yumi>());
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.ButtonAt(0)), true)) yield return w;
        Check("ボタンの右クリックで同じ種類を片付ける", Balls() == 0 && DesignMenu.Open, Sounds());

        // マナが少ないときも、足りていれば必ず置ける
        for (int k = 0; k < 6; k++)
        {
            int had = pl.statMana = k == 5 ? 0 : 5 + k; ClearAll();
            mouse = S(spot); yield return 3; int m2 = pl.statMana; lmb = true; string tr = "";
            for (int q = 0; q < 6; q++) { yield return 1; tr += $" {pl.statMana}/{pl.itemAnimation}/{Balls()}"; }
            lmb = false; yield return 25;
            Check($"マナ{had}で置く", Balls() == (k == 5 ? 0 : 1), $"{Sounds()} 押す前={m2} 経過(マナ/動作/玉)={tr}");
        }
        ClearAll(); pl.statMana = 20;

        // 個別のアイテムも解禁に従う
        var retsu = new Item(ModContent.ItemType<RetsuItem>()); var yumi = new Item(ModContent.ItemType<YumiItem>());
        mouse = S(spot); yield return 3;
        Check("未解禁の個別アイテムは使えない", !retsu.ModItem.CanUseItem(pl) && yumi.ModItem.CanUseItem(pl));
        int Craft() => Main.recipe.Take(Recipe.numRecipes).Count(x => x.createItem.ModItem is TamaItem && x.Conditions.All(y => y.IsMet()));
        Check("作れるレシピも解禁に従う", Craft() == 12, Craft().ToString());
        yumi.ModItem.Shoot(pl, null, default, default, yumi.shoot, 0, 0);
        Check("個別アイテムの配置音", Balls() == 1 && Aim.Ball != null, Sounds());
        Aim.Finish(); ClearAll();

        // 0 枠
        c.BallSlots = 0; pl.maxTurrets = 1;
        for (int i = 0; i < 30; i++) TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Yumi>());
        for (int i = 0; i < 2; i++) { Projectile.NewProjectile(src, spot, Vector2.Zero, ProjectileID.FrostHydra, 1, 0, pl.whoAmI); pl.UpdateMaxTurrets(); }
        Check("0枠なら何体でも置け、通常の Sentry の上限にも巻き込まれない", Balls() == 30 && Main.projectile.Count(p => p.active && p.type == ProjectileID.FrostHydra) == 1, $"玉={Balls()}");
        var tips = new List<TooltipLine>(); yumi.ModItem.ModifyTooltips(tips); string tip0 = tips[0].Text;
        Check("0枠の説明", tip0.Contains("使いません"), tip0);
        c.BallSlots = 0.1f; c.NieSlots = 0; pl.GetModPlayer<TamaPlayer>().Fallen(ModContent.ProjectileType<Nie>());
        Check("贄玉の枠が0ならデバフなし", !pl.HasBuff<NieDebuff>()); c.NieSlots = 0.1f; ClearAll();

        // 敵がいなくても撃ち続ける。采玉は敵がいないと動かさない。狙玉は敵のほうへ少しずつ向く
        c.UnlockByBoss = false;
        var arrow = TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Yumi>(), 0);
        TamaItem.Summon(pl, src, spot + new Vector2(60, 0), ModContent.ProjectileType<Sai>(), 0);
        yield return 20; float x0 = arrow.Projectile.Center.X; int arrows = 0; var ids = new HashSet<object>();
        for (int i = 0; i < 440; i++) { foreach (var p in Main.projectile) if (p.active && p.ModProjectile is Arrow) ids.Add(p.ModProjectile); foreach (var e in Main.npc) e.active = false; yield return 1; }
        arrows = ids.Count;
        Check("敵がいなくても撃ち続ける", arrows >= 5, $"{arrows}本");
        Check("敵がいないとき采玉は味方を動かさない", Math.Abs(arrow.Projectile.Center.X - x0) < 2);
        ClearAll();
        var foe = Dummy(spot + new Vector2(200, 0)); foe.noGravity = true;
        var sniper = TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Nerai>(), 270);
        var fixedBall = TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Gun>(), 270);
        yield return 61;
        Check("狙玉だけが敵のほうへ1コマ1度ずつ向く", sniper.Rot is > 295 and < 303 && fixedBall.Rot == 270, $"{sniper.Rot} / {fixedBall.Rot}");
        ClearAll(); c.UnlockByBoss = true; sounds.Clear();

        // ボスの討伐
        foreach (int again in new[] { 0, 1 })
        {
            int n = NPC.NewNPC(src, (int)spot.X + 300, (int)spot.Y - 50, NPCID.KingSlime);
            yield return 2;
            Main.npc[n].StrikeInstantKill();
            yield return 12;
            Check($"キングスライム{again + 1}回目の後", Open() == 15 && Unlock.Bosses == 1, $"使える玉={Open()} 段階={Unlock.Bosses} {Sounds()}");
            if (again == 0) { yield return 60; foreach (var w in Shot("prize")) yield return w; }
        }
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(2)))) yield return w;
        foreach (var w in Shot("menu_stage1")) yield return w;
        c.StagesPerBoss = 3; Check("1体で3段階", Open() == TamaData.All.Count(i => TamaData.Get(i).Tech <= 3), Open().ToString()); c.StagesPerBoss = 1;
        c.StartStage = 5; Check("最初から5段階", Open() == TamaData.All.Count(i => TamaData.Get(i).Tech <= 6), Open().ToString()); c.StartStage = 0;
        c.UnlockByBoss = false; sounds.Clear(); yield return 5;
        Check("解禁の設定オフ", Open() == 56 && sounds.Count == 0, Open().ToString()); c.UnlockByBoss = true;
        NPC.downedBoss1 = NPC.downedBoss2 = NPC.downedBoss3 = NPC.downedQueenBee = NPC.downedDeerclops = NPC.downedQueenSlime = NPC.downedMechBoss1 = NPC.downedMechBoss2 = NPC.downedMechBoss3 = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedFishron = NPC.downedEmpressOfLight = NPC.downedAncientCultist = true;
        yield return 90;
        Check("15体で全種", Open() == 56, $"{Unlock.Bosses}体 {Open()}種 {Sounds()}");
        foreach (var w in Shot("prize_many")) yield return w;
        yield return 400;

        // 枠と贄玉の設定
        ClearAll(); pl.maxTurrets = 1;
        c.BallSlots = 0.25f; for (int i = 0; i < 6; i++) TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Yumi>());
        Check("枠0.25なら4体", Balls() == 4, Balls().ToString());
        ClearAll(); c.BallSlots = 0.1f; c.NieSlots = 0.5f; c.NieMinutes = 1;
        var mp = pl.GetModPlayer<TamaPlayer>(); int buff = ModContent.BuffType<NieDebuff>();
        mp.Fallen(ModContent.ProjectileType<Nie>());
        for (int i = 0; i < 11; i++) TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Yumi>());
        Check("贄玉の枠0.5と1分", Balls() == 5 && pl.buffTime[pl.FindBuffIndex(buff)] == 3600, $"弓玉={Balls()}");
        c.NieDebuffOn = false; for (int i = 0; i < 11; i++) TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Yumi>());
        yield return 3; mp.Fallen(ModContent.ProjectileType<Nie>());
        Check("贄玉のデバフをオフ", Balls() == 10 && !pl.HasBuff(buff), $"弓玉={Balls()}");
        c.NieDebuffOn = true; c.NieSlots = 0.1f; c.NieMinutes = 10; ClearAll();

        for (int n = 3; n < 10; n++)
        {
            foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(n)))) yield return w;
            mouse = DesignMenu.ToScreen(DesignMenu.ButtonAt(n == 7 ? 4 : n >= 8 ? n - 7 : n - 3)); yield return 3;
            foreach (var w in Shot("tab" + (n + 1))) yield return w;
        }
        Main.playerInventory = true; foreach (var w in Shot("menu_inventory")) yield return w; Main.playerInventory = false;
        Main.SetResolution(1024, 768); yield return 20;
        foreach (var w in Shot("menu_small")) yield return w;
        pl.selectedItem = 1; yield return 3;
        Check("持ち替えると閉じる", !DesignMenu.Open);
        Log("DONE");
    }

    // ---- 要塞壁の試験（TAMA_MENU=2） ----
    static IEnumerable<int> WallScript()
    {
        var pl = Main.LocalPlayer; var c = TamaConfig.I; var src = new EntitySource_Misc("test");
        Snd.Listener = sounds.Add; c.UnlockByBoss = false; pl.maxTurrets = 20;
        yield return 60; ClearAll();
        spot = Wall.Snap(pl.Center + new Vector2(160, 0)); spot.Y = 300 * 16 - 16; float home = pl.position.X;
        Vector2 S(Vector2 w) => w - Main.screenPosition;
        Tama Put<T>(Vector2 at, float rot = 0) where T : Tama => TamaItem.Summon(pl, src, at, ModContent.ProjectileType<T>(), rot);
        int Count<T>() => Tama.Owned(pl.whoAmI).Count(x => x is T);
        Projectile Shoot(Vector2 at, float vx) { var s = Projectile.NewProjectileDirect(src, at, new Vector2(vx, 0), ProjectileID.WoodenArrowHostile, 20, 0, Main.myPlayer); s.hostile = true; s.friendly = false; s.aiStyle = 0; return s; }
        pl.inventory[0] = new Item(ModContent.ItemType<DesignItem>()); pl.selectedItem = 0; pl.statMana = 20;

        // メニューから置く
        foreach (var w in Click(S(spot))) yield return w;
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(8)))) yield return w;
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.ButtonAt(5)))) yield return w;
        Check("空きのボタンは選べない", DesignMenu.Selected == 0);
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.ButtonAt(0)))) yield return w;
        sounds.Clear();
        foreach (var w in Click(S(spot + new Vector2(5, -5)))) yield return w;
        var wood = Tama.Owned(pl.whoAmI).OfType<WoodWall>().FirstOrDefault();
        Check("木の要塞壁を置く。向き決めはなく、格子に合う", wood != null && Aim.Ball == null && wood.Projectile.Center == spot, $"{Sounds()} {wood?.Projectile.Center} {spot}");
        foreach (var w in Click(S(spot + new Vector2(5, -5)))) yield return w;
        Check("同じ場所にも重ねて置ける", Count<Wall>() == 2 && wood.Projectile.Center == spot, Sounds());
        Tama.Owned(pl.whoAmI).Last(x => x is Wall).Recall(); yield return 2;
        foreach (var w in Click(S(spot + new Vector2(32, 0)))) yield return w;
        foreach (var w in Click(S(spot + new Vector2(32, -32)))) yield return w;
        Check("隣と上に並べられる", Count<Wall>() == 3, Sounds());
        foreach (var w in Shot("wall_place")) yield return w;
        foreach (var w in Click(S(spot + new Vector2(32, -32)), true)) yield return w;
        Check("右クリックで壁を片付ける", Count<Wall>() == 2, Sounds());
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(9)))) yield return w;
        mouse = DesignMenu.ToScreen(DesignMenu.ButtonAt(3)); foreach (var w in Shot("tab10")) yield return w;
        mouse = S(spot + new Vector2(0, -200)); yield return 3;

        // 重ね置きとコピー
        ClearAll(); yield return 2; pl.statMana = 20; DesignMenu.Selected = 25;
        var under = Put<Gun>(spot, 200); yield return 20;
        foreach (var w in Click(S(under.Projectile.Center))) yield return w;
        Check("玉に重ねて壁を置くと、玉が上に乗る", Count<Wall>() == 1 && Aim.Ball == null && Math.Abs(under.Projectile.Bottom.Y - (spot.Y - 16)) < 0.6f, $"{under.Projectile.Bottom.Y - (spot.Y - 16)}");
        DesignMenu.Selected = 1; under.Recall(); yield return 3;
        foreach (var w in Click(S(spot + new Vector2(2, 2)))) yield return w;
        Check("壁の中に置いた玉は、壁の上に乗る", Aim.Ball is Yumi y0 && Math.Abs(y0.Projectile.Bottom.Y - (spot.Y - 16)) < 0.6f, $"{(Aim.Ball?.Projectile.Bottom.Y ?? 0) - (spot.Y - 16)}");
        foreach (var w in Click(S(spot + new Vector2(-60, -76)))) yield return w;
        var from = Tama.Owned(pl.whoAmI).First(x => x is Yumi); float rot0 = from.Rot; pl.statMana = 20; sounds.Clear(); bool sm = Main.SmartCursorWanted_Mouse;
        IEnumerable<int> Drag(Vector2 a, Vector2 b) { mouse = a; yield return 3; lmb = true; yield return 4; mouse = b; yield return 6; lmb = false; yield return 6; }
        ctrl = true; yield return 2;
        mouse = S(from.Projectile.Center); yield return 3; lmb = true; yield return 4; mouse = S(spot + new Vector2(90, -20)); yield return 4;
        bool none = Count<Yumi>() == 1 && Copy.Id == 1; foreach (var w in Shot("copy")) yield return w; lmb = false; yield return 6;
        var made = Tama.Owned(pl.whoAmI).Last(x => x is Yumi);
        Check("Ctrlで掴んだ玉を、離した所に同じ向きでコピー", none && Count<Yumi>() == 2 && Copy.Id == 0 && !made.Aiming && made.Rot == rot0 && Math.Abs(made.Projectile.Center.X - spot.X - 90) < 2 && pl.statMana < 20, $"{made.Rot}={rot0} マナ={pl.statMana} {Sounds()}");
        foreach (var w in Drag(S(spot + new Vector2(0, 8)), S(spot + new Vector2(200, -48)))) yield return w;
        Check("壁のコピー", Count<WoodWall>() == 2 && Tama.Owned(pl.whoAmI).Any(x => x is Wall && x.Projectile.Center == Wall.Snap(spot + new Vector2(200, -48))), Sounds());
        foreach (var w in Click(S(spot + new Vector2(0, 8)))) yield return w;
        ctrl = false;
        Check("掴んですぐ離しても、その場に置く", Copy.Id == 0 && Count<WoodWall>() == 3 && Tama.Owned(pl.whoAmI).Count(x => x is Wall && x.Projectile.Center == spot) == 2, Sounds());
        ctrl = true; mouse = S(spot + new Vector2(0, 8)); yield return 3; lmb = true; yield return 4; mouse = S(spot + new Vector2(60, -80)); yield return 3; rmb = true; yield return 4; lmb = rmb = false; yield return 6; ctrl = false;
        Check("コピーは右クリックでやめられる", Copy.Id == 0 && Count<WoodWall>() == 3 && DesignMenu.Open, Sounds());
        ctrl = true; yield return 2; foreach (var w in Drag(S(spot + new Vector2(0, 8)), S(spot + new Vector2(64, 64)))) yield return w; ctrl = false;
        Check("少し埋まる所で離すと、地面の上に置く", Copy.Id == 0 && Count<WoodWall>() == 4 && Tama.Owned(pl.whoAmI).Any(x => x is Wall && x.Projectile.Center == spot + new Vector2(64, 0)) && Main.SmartCursorWanted_Mouse == sm, Sounds());

        pl.statMana = 3; ctrl = true; yield return 2; foreach (var w in Drag(S(spot + new Vector2(0, 8)), S(spot + new Vector2(64, -64)))) yield return w; ctrl = false;
        Check("マナが足りなければ掴めない", Copy.Id == 0 && Count<WoodWall>() == 4, Sounds()); pl.statMana = 20;

        // 重なり順。番号の若い空きに入っても、後に置いた玉が手前
        ClearAll(); yield return 2; DesignMenu.Selected = 1; mouse = S(spot + new Vector2(0, -200));
        var o1 = Put<Yumi>(spot); var o2 = Put<Gun>(spot + new Vector2(10, 0)); var o3 = Put<Ken>(spot + new Vector2(20, 0)); Put<IronWall>(spot + new Vector2(100, 0)); yield return 3;
        o1.Recall(); yield return 2; var o4 = Put<Nagi>(spot + new Vector2(30, 0)); var o5 = Put<StoneWall>(spot + new Vector2(16, -32)); yield return 3;
        Log($"  番号: 銃={o2.Projectile.whoAmI} 剣={o3.Projectile.whoAmI} 薙={o4.Projectile.whoAmI} 石壁={o5.Projectile.whoAmI}");
        Tama.DrawLog = new(); foreach (var w in Shot("order")) yield return w; string seq = string.Join(",", Tama.DrawLog.Take(5)); Tama.DrawLog = null;
        Check("壁→玉の順で、後に置いたものほど手前", o4.Projectile.whoAmI < o2.Projectile.whoAmI && seq == "IronWall,StoneWall,Gun,Ken,Nagi", seq);

        // メニューの移動
        var home0 = DesignMenu.ToScreen(Vector2.Zero); var head = new Vector2(220, 40);
        foreach (var w in Drag(home0 + new Vector2(110, 20), home0 + new Vector2(110 - 500, 20 - 150))) yield return w;
        var moved = DesignMenu.ToScreen(Vector2.Zero);
        Check("メニューを掴んで動かす", Vector2.Distance(moved, home0 - new Vector2(500, 150)) < 3, $"{home0}→{moved} {Sounds()}");
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.TabAt(1)))) yield return w;
        foreach (var w in Click(DesignMenu.ToScreen(DesignMenu.ButtonAt(1)))) yield return w;
        Check("動かした先でもボタンが使える", DesignMenu.Selected == 7 && DesignMenu.ToScreen(Vector2.Zero) == moved, DesignMenu.Selected.ToString());
        foreach (var w in Shot("menu_moved")) yield return w;
        var tag = new Terraria.ModLoader.IO.TagCompound(); var tp = pl.GetModPlayer<TamaPlayer>(); tp.SaveData(tag); var keep = tp.MenuMove; tp.MenuMove = default; tp.LoadData(tag);
        Check("位置が保存される", tp.MenuMove == keep && keep != default, keep.ToString());
        foreach (var w in Drag(moved + new Vector2(110, 20), new Vector2(3, 3))) yield return w;
        Check("画面の外へは出ない", DesignMenu.ToScreen(Vector2.Zero) == Vector2.Zero, DesignMenu.ToScreen(Vector2.Zero).ToString());
        tp.MenuMove = default; ClearAll(); mouse = S(spot + new Vector2(0, -200)); yield return 3;
        Put<WoodWall>(spot); Put<WoodWall>(spot + new Vector2(32, 0)); yield return 2;

        // 足場
        var ball = Put<Gun>(spot - new Vector2(0, 80)); yield return 60;
        Check("玉が壁の上に乗る", Math.Abs(ball.Projectile.Bottom.Y - (spot.Y - 16)) < 0.6f && ball.Resting, $"{ball.Projectile.Bottom.Y - (spot.Y - 16)}");
        pl.Center = spot + new Vector2(24, -90); pl.velocity = Vector2.Zero; yield return 60;
        Check("プレイヤーが壁の上に立つ", Math.Abs(pl.Bottom.Y - (spot.Y - 16)) < 0.6f && pl.velocity.Y == 0, $"{pl.Bottom.Y - (spot.Y - 16)} {pl.velocity.Y}");
        foreach (var w in Shot("wall_stand")) yield return w;
        down = true; yield return 25; down = false;
        Check("下を押すと降りる", pl.Bottom.Y > spot.Y + 10, $"{pl.Bottom.Y - (spot.Y - 16)}");
        pl.velocity.Y = -9; yield return 2; float hi0 = 1e9f; for (int i = 0; i < 90; i++) { hi0 = Math.Min(hi0, pl.Bottom.Y); yield return 1; }
        Check("下から跳ぶと通り抜けて上に乗る", hi0 < spot.Y - 20 && Math.Abs(pl.Bottom.Y - (spot.Y - 16)) < 0.6f, $"最高={hi0 - spot.Y} 今={pl.Bottom.Y - (spot.Y - 16)}");
        pl.position.X = home; yield return 3;

        // 防御
        ClearAll(); yield return 2; sounds.Clear();
        wood = (WoodWall)Put<WoodWall>(spot); yield return 3; int hp = wood.Hp;
        var s1 = Shoot(spot + new Vector2(150, 0), -8); yield return 30;
        Check("敵弾を止めて耐久が減る", !s1.active && wood.Hp == hp - 1, $"{hp}→{wood.Hp} {Sounds()}");
        var foe = Dummy(spot + new Vector2(120, 0)); foe.position.Y = spot.Y + 16 - foe.height; Put<Gun>(spot - new Vector2(60, 0)); yield return 150;
        Check("味方の弾は通り抜ける", foe.life < foe.lifeMax, $"{foe.lifeMax - foe.life}");
        ClearAll(); yield return 2;
        for (int i = 0; i < 6; i++) Put<StoneWall>(spot - new Vector2(0, 32 * i));
        yield return 3;
        var z = Main.npc[NPC.NewNPC(src, (int)spot.X + 120, (int)spot.Y + 16, NPCID.Zombie)]; z.life = z.lifeMax = 100000; float minX = 1e9f;
        z.aiStyle = -1; for (int i = 0; i < 200; i++) { z.velocity.X = -1.5f; minX = Math.Min(minX, z.position.X); yield return 1; }
        int hurt2 = Tama.Owned(pl.whoAmI).Sum(x => x.D.Hp - x.Hp);
        Check("敵は横から通り抜け、触れた壁を傷つける", minX < spot.X - 40 && hurt2 > 0, $"最も左={minX - spot.X - 16:0.0} 傷={hurt2}");
        foreach (var w in Shot("wall_zombie")) yield return w;
        ClearAll(); yield return 2;
        Put<StoneWall>(spot - new Vector2(0, 64)); yield return 2;
        z = Main.npc[NPC.NewNPC(src, (int)spot.X, (int)spot.Y - 100, NPCID.BlueSlime)]; z.damage = 0; z.aiStyle = -1; pl.position.Y -= 160; pl.velocity.Y = 0; yield return 15; float zb = 0;
        for (int i = 0; i < 25; i++) { pl.position.Y = spot.Y - 300; pl.velocity.Y = 0; z.target = pl.whoAmI; yield return 1; }
        zb = z.Bottom.Y - (spot.Y - 80);
        for (int i = 0; i < 60; i++) { z.target = pl.whoAmI; pl.Bottom = new Vector2(home + 10, spot.Y + 16); yield return 1; }
        Check("敵は上に乗り、相手が下なら降りる", Math.Abs(zb) < 1 && z.Bottom.Y > spot.Y, $"乗ったとき={zb:0.0} 後={z.Bottom.Y - spot.Y:0.0}");
        ClearAll(); yield return 2;
        wood = (WoodWall)Put<WoodWall>(spot); yield return 3; wood.Hp = 3; yield return 3; int crack = wood.Frame;
        Put<Tsukuroi>(spot - new Vector2(120, 0)); fast = 4; yield return 330; fast = 1;
        Check("ひび割れて、繕玉で直る", crack == 5 && wood.Hp >= 8, $"コマ={crack} 耐久=3→{wood.Hp}");
        var dead = pl.GetModPlayer<TamaPlayer>().Dead; dead.Clear(); wood.Hp = 1; sounds.Clear();
        Shoot(spot + new Vector2(100, 0), -8); yield return 13; foreach (var w in Shot("wall_break")) yield return w; yield return 12;
        Check("壊れる。聖玉の復活の対象にはならない", !wood.Projectile.active && dead.Count == 0, Sounds());

        // スイング・ターゲッティング
        ClearAll(); yield return 2;
        foreach (bool wide in new[] { true, false })
        {
            if (wide) Put<SwingWide>(spot); else Put<SwingNarrow>(spot);
            yield return 17; ball = Put<Yumi>(spot - new Vector2(0, 31), 300); yield return 10;
            float lo = 999, hi = -999; for (int i = 0; i < 330; i++) { float d = Util.Diff(300, ball.Rot); lo = Math.Min(lo, d); hi = Math.Max(hi, d); yield return 1; }
            Check(wide ? "スイング広は±40度" : "スイング狭は±16度", lo == (wide ? -40 : -16) && hi == -lo, $"{lo}〜{hi}");
            ClearAll(); yield return 2;
        }
        foe = Dummy(spot + new Vector2(200, 0)); foe.noGravity = true;
        Put<TargetWall>(spot); ball = Put<Gun>(spot - new Vector2(0, 31), 270); var plain = Put<Gun>(spot - new Vector2(60, 0), 270); yield return 61;
        Check("ターゲッティングの上の玉だけが敵へ1コマ1度ずつ向く", ball.Rot is > 295 and < 303 && plain.Rot == 270, $"{ball.Rot} / {plain.Rot}");
        ClearAll(); yield return 2;

        // エレベータ。2周目は天井をつける
        foreach (bool roof in new[] { false, true })
        {
            var up = Put<Elevator>(spot); yield return 3; ball = Put<Gun>(spot - new Vector2(8, 34));
            pl.Center = spot + new Vector2(10, -50); pl.velocity = Vector2.Zero;
            int ty = (int)(spot.Y / 16) - 9, tx = (int)(spot.X / 16);
            if (roof) for (int x = tx - 3; x < tx + 4; x++) { var q = Main.tile[x, ty]; q.HasTile = true; q.TileType = TileID.Stone; }
            yield return 40;
            float top = 1e9f, low = 0, gapB = 0, gapP = 0; fast = 4; bool rode = true;
            for (int i = 0; i < 860; i++)
            {
                float y = up.Projectile.Center.Y; top = Math.Min(top, y); low = Math.Max(low, y);
                gapB = Math.Max(gapB, Math.Abs(ball.Projectile.Bottom.Y - (y - 16))); gapP = Math.Max(gapP, Math.Abs(pl.Bottom.Y - (y - 16))); rode &= pl.velocity.Y == 0;
                if (i == 200 && !roof) { fast = 1; foreach (var w in Shot("elevator")) yield return w; fast = 4; }
                yield return 1;
            }
            fast = 1; float rise = spot.Y - top;
            Check(roof ? "天井の手前で折り返す" : "エレベータは12ブロック往復する", (roof ? rise is > 40 and < 100 : Math.Abs(rise - 192) < 2) && Math.Abs(low - spot.Y) < 2, $"上={rise} 下={low - spot.Y}");
            Check("玉とプレイヤーが乗ったまま動く", gapB < 2 && gapP < 2 && rode, $"玉のずれ={gapB:0.00} プレイヤーのずれ={gapP:0.00}");
            if (roof) for (int x = tx - 3; x < tx + 4; x++) Main.tile[x, ty].ClearEverything();
            ClearAll(); pl.position.X = home; yield return 3;
        }

        // 枠
        pl.maxTurrets = 1; c.WallSlots = 0.05f;
        for (int i = 0; i < 22; i++) Put<WoodWall>(spot + new Vector2(32 * (i % 11), -32 * (i / 11)));
        Check("壁は1枠に20個", Count<Wall>() == 20, Count<Wall>().ToString());
        ClearAll(); Log("DONE");
    }

    // ---- 弾・車両・生き物の消え方の試験（TAMA_MENU=3） ----
    static IEnumerable<int> ShotScript()
    {
        var pl = Main.LocalPlayer; var src = new EntitySource_Misc("test"); Snd.Listener = sounds.Add;
        yield return 60; ClearAll(); spot = pl.Center + new Vector2(160, 0);
        int gx = (int)(spot.X / 16), gy = 299; Vector2 home = pl.position;
        Projectile New<T>(Vector2 at, Vector2 v, float a0 = 0) where T : ModProjectile => Projectile.NewProjectileDirect(src, at, v, ModContent.ProjectileType<T>(), 5, 0, pl.whoAmI, a0);
        void Tile(int x, int y, bool on) { var q = Main.tile[x, y]; q.HasTile = on; q.TileType = TileID.Stone; }
        bool Any<T>() => Main.projectile.Any(p => p.active && p.ModProjectile is T);
        // gx+12 に1段、gx+20 から2段の段差
        foreach (int side in new[] { 1, -1 })
            foreach (bool truck in new[] { false, true })
            {
                for (int x = 12; x < 40; x++) { Tile(gx + side * x, gy, true); if (x >= 20) { Tile(gx + side * x, gy - 1, true); Tile(gx + side * x, gy - 2, true); } }
                sounds.Clear(); var at = new Vector2(gx * 16 + 8, gy * 16 - 20); float a = side > 0 ? 0 : 180;
                var car = truck ? New<Truck>(at, new Vector2(side, 0), a) : New<Tank>(at, new Vector2(side, 0), a);
                float far = 0; int life = 0; fast = 2;
                for (; life < 600 && car.active; life++) { far = Math.Max(far, (car.Center.X - at.X) * side); yield return 1; }
                fast = 1; yield return 2;
                Check($"{(truck ? "ミサイル車" : "戦車")}（{(side > 0 ? "右" : "左")}）は1段を上り、2段で壊れて爆発", !car.active && far is > 270 and < 325 && Any<Explosion>(), $"進んだ距離={far:0} {life}tick {Sounds()}");
                for (int x = 12; x < 40; x++) { Tile(gx + side * x, gy, false); Tile(gx + side * x, gy - 1, false); Tile(gx + side * x, gy - 2, false); }
                ClearAll(); yield return 2;
            }

        // 寿命
        foreach (var (name, sec, boom, p) in new (string, float, bool, Func<Projectile>)[] {
            ("矢", 20, false, () => New<Arrow>(spot, Vector2.One)), ("銃弾", 20, false, () => New<Bullet>(spot, Vector2.One)), ("ロケット弾", 20, false, () => New<Bazooka>(spot, Vector2.One)), ("核", 20, false, () => New<Nuke>(spot, Vector2.One)),
            ("誘導ミサイル", 200 / 30f, true, () => New<HomingMissile>(spot, Vector2.One)), ("梱玉の小型ミサイル", 200 / 30f, true, () => New<ContainerMissile>(spot, Vector2.One)) })
        {
            var q = p(); int left = q.timeLeft; q.timeLeft = 1; yield return 3;
            Check($"{name}は{sec:0.0}秒で{(boom ? "爆発する" : "静かに消える")}", left == (int)MathF.Round(sec * 60) && !q.active && Any<Explosion>() == boom, left.ToString()); ClearAll();
        }

        // 追いかける生き物は、壁に押しつけられ続けると消える。壁がなければ消えない
        for (int y = 0; y < 14; y++) Tile(gx + 8, gy - y, true);
        for (int x = 0; x < 9; x++) Tile(gx + x, gy - 14, true);
        var foe = Dummy(new Vector2((gx + 30) * 16, gy * 16 - 60)); foe.noGravity = true;
        var pet = New<Yowai>(new Vector2(gx * 16, gy * 16 - 60), new Vector2(1.5f, 0)); int n = 0; float px = 0;
        for (; n < 900 && pet.active; n++) { px = pet.Center.X; yield return 1; }
        Check("壁にぶつかり続けた生き物は消える", !pet.active && n is > 200 and < 700 && px > (gx + 6) * 16, $"{n}tick {Sounds()}");
        for (int y = 0; y < 14; y++) Tile(gx + 8, gy - y, false);
        for (int x = 0; x < 9; x++) Tile(gx + x, gy - 14, false);
        ClearAll(); yield return 2; foe = Dummy(new Vector2((gx + 30) * 16, gy * 16 - 200)); foe.noGravity = true; foe.dontTakeDamage = false;
        pet = New<Yowai>(new Vector2(gx * 16, gy * 16 - 200), new Vector2(1.5f, 0)); yield return 240;
        Check("壁がなければ追いかけ続ける", pet.active && pet.Center.X > gx * 16 + 200, $"{pet.Center.X - gx * 16}");
        ClearAll(); yield return 2;

        // 生き物は画面内では消えず、画面外に出て20秒で消える
        pet = New<Katai>(new Vector2(gx * 16, gy * 16 - 200), Vector2.Zero); fast = 8; yield return 2400;
        Check("画面の中では消えない（40秒）", pet.active);
        for (n = 0; n < 1500 && pet.active; n++) { pl.position = home + new Vector2(5000, 0); pl.velocity = Vector2.Zero; yield return 1; }
        fast = 1; Check("画面外に出て20秒で消える", !pet.active && n is > 1190 and < 1215, $"{n}tick");
        pl.position = home; ClearAll(); yield return 5;

        // 変玉1体が出しておく数
        var hen = TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Hen>(), 180); yield return 3;
        for (int i = 0; i < 20; i++) New<Katai>(spot - new Vector2(40 * i, 200), Vector2.Zero, hen.Projectile.identity);
        yield return 260; int pets = Main.projectile.Count(p => p.active && p.ModProjectile is Creature);
        Check("変玉1体の生き物は20匹まで", pets == 20, pets.ToString());
        ClearAll(); Log("DONE");
    }

    static readonly bool Slow = Environment.GetEnvironmentVariable("TAMA_SLOW") == "1";
    static readonly System.Reflection.MethodInfo SetActive = typeof(Game).GetProperty("IsActive").GetSetMethod(true);
    static uint lastUpdate;
    static readonly bool Left = Environment.GetEnvironmentVariable("TAMA_LEFT") == "1";
    static readonly HashSet<int> known = new();
    static readonly HashSet<string> deg = new();
    static int healed;
    static float dummyX;
    static Tama hurt;
    static int beat;
    static void Tick()
    {
        Main.soundVolume = 0; Main.musicVolume = 0; Main.ambientVolume = 0;
        // 外の見張り役（run.sh）に、今どの画面・どの玉かを知らせる
        if (++beat % 20 == 0)
            File.WriteAllText(Out + "/heartbeat.txt", $"state={state} menuMode={Main.menuMode} inMenu={Main.gameMenu} ball={(types != null && idx >= 0 && idx < types.Count ? ContentSamples.ProjectilesByType[types[idx]].ModProjectile.Name : "-")} t={t} beat={beat}");
        try { Step(); }
        catch (Exception e) { Log("EXCEPTION " + e); state = 9; Main.instance.Exit(); }
    }

    static void Step()
    {
        if (!ready) return;
        // 初回起動の言語選択や案内の画面は飛ばす
        if (state == 0 && Main.gameMenu && Main.menuMode != 0 && ++menuWait > (Main.menuMode is 1212 or 1213 ? 30 : 600))
        {
            Log("skip menu " + Main.menuMode);
            menuWait = 0;
            Main.menuMode = 0;
        }
        if (state == 0 && Main.gameMenu && Main.menuMode == 0 && ++wait > 60)
        {
            state = 1;
            var p = new Player { name = "TamaTest" };
            var made = PlayerFileData.CreateAndSave(p);
            Player.LoadPlayer(made.Path, false).SetAsActive(); // 保存し直して読まないと、旅モード用の欄が空で落ちる
            Main.maxTilesX = 4200; Main.maxTilesY = 1200;
            Main.worldName = "TamaTest";
            Main.ActiveWorldFileData = WorldFile.CreateMetadata("TamaTest", false, 0);
            Main.ActiveWorldFileData.SetSeed("1");
            WorldGen.setWorldSize();
            WorldGen.CreateNewWorld().ContinueWith(_ => { Log("world ok"); state = 2; });
        }
        else if (state == 2) { state = 3; wait = 0; WorldGen.playWorld(); }
        else if (state == 3 && !Main.gameMenu && Main.GameUpdateCount != lastUpdate)
        {
            lastUpdate = Main.GameUpdateCount; // 一時停止中は数えない
            if (Menu)
            {
                script ??= (Shots ? ShotScript() : Walls ? WallScript() : Script()).GetEnumerator();
                Main.LocalPlayer.statLife = 100; Main.LocalPlayer.immune = true; Main.LocalPlayer.immuneTime = 10;
                Main.dayTime = true; Main.time = 27000; Main.GameZoomTarget = 1;
                t++;
                if (--pause > 0) return;
                if (script.MoveNext()) pause = script.Current; else { state = 9; Main.instance.Exit(); }
                return;
            }
            World();
        }
    }

    static void ClearAll()
    {
        foreach (var p in Main.projectile) p.active = false;
        foreach (var n in Main.npc) n.active = false;
        Fx.Clear();
    }

    static NPC Dummy(Vector2 pos)
    {
        int i = NPC.NewNPC(new EntitySource_Misc("test"), (int)pos.X, (int)pos.Y, NPCID.Zombie);
        var n = Main.npc[i];
        n.aiStyle = -1; n.lifeMax = n.life = 10000000; n.damage = 0; n.knockBackResist = 0; n.defense = 0; n.velocity = Vector2.Zero;
        return n;
    }

    static void World()
    {
        var pl = Main.LocalPlayer;
        if (idx >= 0 && pl.statLife >= 85) healed += pl.statLife - 80;
        if (idx >= 0 && t == 5 && ContentSamples.ProjectilesByType[types[idx]].ModProjectile is Iyashi) { hurt = Tama.Owned(pl.whoAmI).OfType<Nie>().First(); hurt.Hp = 10; }
        pl.statLife = 80; pl.immune = true; pl.immuneTime = 10; Main.mapFullscreen = false; pl.noKnockback = true;
        Main.dayTime = true; Main.time = 27000;
        Main.GameZoomTarget = 1; Main.mapStyle = 0;
        foreach (var n in Main.ActiveNPCs) if (n != dummy && !n.friendly && n.type != NPCID.Zombie) n.active = false;
        if (idx < 0)
        {
            if (++wait < 60) return;
            spot = pl.Center + new Vector2(160, 0);
            SlotTests(pl);
            types = ModContent.GetContent<Tama>().Where(x => x is not HoneServant).Where(x => Only.Count == 0 || Only.Contains(x.Id)).OrderBy(x => x.Id).Select(x => x.Type).ToList();
            Log("types " + types.Count);
            Next(pl);
            return;
        }
        t++;
        var ball = Tama.Owned(pl.whoAmI).FirstOrDefault(b => b.Type == types[idx]);
        foreach (var p in Main.ActiveProjectiles)
            if (p.friendly && p.ModProjectile is Shot && known.Add(p.identity)) { seen.Add(p.ModProjectile.Name); if (p.velocity != Vector2.Zero && p.ModProjectile is not Spark) deg.Add(p.ModProjectile.Name + ":" + MathF.Round(Util.Deg(p.velocity))); }
        // 敵弾を右から定期的に飛ばす
        int now = ((Tama)ContentSamples.ProjectilesByType[types[idx]].ModProjectile).Id;
        if (t % 200 == 199 && now is 3 or 4 or 19 or 36 or 38 or 40 or 42 or 44 or 48 or 54 && t % 200 == 199)
        {
            var s = Projectile.NewProjectileDirect(new EntitySource_Misc("test"), spot + new Vector2(260, -10), new Vector2(-5, 0), ProjectileID.WoodenArrowHostile, 20, 0, Main.myPlayer);
            s.hostile = true; s.friendly = false; s.aiStyle = 0;
            shotCount++;
        }
        int id = ((Tama)ContentSamples.ProjectilesByType[types[idx]].ModProjectile).Id;
        int at = Math.Max(TamaData.Get(id).Speed, 40) * 2 + (id is 20 or 21 or 43 or 46 or 49 ? 160 : id == 52 ? 330 : id is 51 ? 90 : id == 12 ? 40 : 24);
        shotAt = at - 24;
        if (Slow ? t >= shotAt && t < shotAt + 60 && t % 4 == 0 : t == at) snap = true;
        if (t >= Math.Min(Dur, at * 2 + 300))
        {
            int dealt = 10000000 - dummy.life;
            string hp = ball == null ? "倒れた" : $"{ball.Hp}/{ball.D.Hp}";
            int left = Tama.Owned(pl.whoAmI).Count();
            Log($"{id:00} {ContentSamples.ProjectilesByType[types[idx]].Name} dmg={dealt} dps={dealt * 60f / t:0} hp={hp} balls={left} shots=[{string.Join(",", seen)}]" + (healed > 0 ? $" プレイヤー回復={healed}" : "") + (hurt != null ? $" 傷ついた玉のHP=10→{hurt.Hp}" : "") + (id == 47 ? $" 剣玉の移動={Tama.Owned(pl.whoAmI).First(b => b is Ken).Projectile.Center.X - spot.X + 60:0}px" : "") + (id == 39 ? $" 敵の移動={dummy.position.X - dummyX:0}px" : "") + (id is 20 or 21 or 23 or 43 or 46 or 52 ? $" 角度=[{string.Join(",", deg)}]" : ""));
            Next(pl);
        }
    }

    static void Next(Player pl)
    {
        if (++idx >= types.Count)
        {
            Log("DONE"); state = 9; Main.instance.Exit(); return;
        }
        ClearAll(); seen.Clear(); known.Clear(); deg.Clear(); healed = 0; hurt = null; pl.GetModPlayer<TamaPlayer>().NieDebts.Clear(); pl.ClearBuff(ModContent.BuffType<NieDebuff>()); t = 0; shotCount = 0;
        pl.maxTurrets = 1; pl.ClearBuff(BuffID.Ironskin); pl.Center = spot - new Vector2(100, 0);
        var ex = ((Tama)ContentSamples.ProjectilesByType[types[idx]].ModProjectile);
        bool melee = ex is MeleeTama;
        dummy = Dummy(spot + new Vector2((melee ? 45 : ex.Id == 13 ? 140 : 210) * (Left ? -1 : 1), 15));
        dummy.position.Y = spot.Y + 21 - dummy.height;
        if (ex is Push) dummy.knockBackResist = 1;
        dummyX = dummy.position.X;
        TamaItem.Summon(pl, new EntitySource_Misc("test"), spot, types[idx], Toward(ex.Id, dummy.Center - spot));
        if (ex is Kai) TamaItem.Summon(pl, new EntitySource_Misc("test"), spot + new Vector2(300, 0), types[idx], 180);
        if (ex is Sei) { pl.GetModPlayer<TamaPlayer>().Dead.Clear(); pl.GetModPlayer<TamaPlayer>().Fallen(ModContent.ProjectileType<Yumi>()); }
        if (ex is Iyashi) TamaItem.Summon(pl, new EntitySource_Misc("test"), spot + new Vector2(Left ? -100 : 100, 0), ModContent.ProjectileType<Nie>());
        if (ex is Sai) TamaItem.Summon(pl, new EntitySource_Misc("test"), spot + new Vector2(-60, 0), ModContent.ProjectileType<Ken>());
    }

    /// <summary>的に当たる角度。放物線の弾を撃つ玉は、初速と重力から計算する。</summary>
    static float Toward(int id, Vector2 d)
    {
        (float v, float g) = id switch { 1 or 12 => (15, 0.32f), 5 or 33 => (10, 0.32f), 7 => (25, 0.32f), 9 => (10, 0.08f), 45 => (20, 0.32f), _ => (0, 0) };
        if (id == 9) d.Y += 38;
        return v == 0 || Math.Abs(d.X) < 8 ? id == 46 && HeliUp ? 315 : Left ? 180 : 0 : Arc(d, v, g);
    }

    static readonly bool HeliUp = Environment.GetEnvironmentVariable("TAMA_UP") == "1";

    static float Arc(Vector2 d, float v, float g)
    {
        float x = Math.Abs(d.X), y = -d.Y;
        double disc = Math.Pow(v, 4) - g * (g * x * x + 2 * y * v * v);
        double a = disc < 0 ? 45 : Math.Atan((v * v - Math.Sqrt(disc)) / (g * x)) * 180 / Math.PI;
        return Util.Norm((float)(d.X > 0 ? -a : 180 + a));
    }

    static void SlotTests(Player pl)
    {
        var src = new EntitySource_Misc("test");
        int yumi = ModContent.ProjectileType<Yumi>();
        int Count() => Main.projectile.Count(p => p.active && p.type == yumi);
        ClearAll(); pl.maxTurrets = 1;
        int first = -1;
        for (int i = 0; i < 11; i++)
        {
            TamaItem.Summon(pl, src, spot, yumi);
            foreach (var p in Main.ActiveProjectiles) if (p.type == yumi && p.timeLeft == Projectile.SentryLifeTime) p.timeLeft -= 100 - i;
            if (i == 0) first = Main.projectile.First(p => p.active && p.type == yumi).identity;
            if (i == 9) Log("10体目まで: " + Count());
        }
        Log($"11体目を置いた後: {Count()} 最古が残っている={Main.projectile.Any(p => p.active && p.type == yumi && p.identity == first)}");
        ClearAll();
        for (int i = 0; i < 3; i++) TamaItem.Summon(pl, src, spot, yumi);
        foreach (var p in Main.ActiveProjectiles) p.timeLeft -= 50;
        Projectile.NewProjectile(src, spot, Vector2.Zero, ProjectileID.FrostHydra, 1, 0, pl.whoAmI); pl.UpdateMaxTurrets();
        Log($"上限1で玉3体の後に通常Sentry: 玉={Count()} 通常={pl.ownedProjectileCounts.Length > 0 && Main.projectile.Any(p => p.active && p.type == ProjectileID.FrostHydra)}");
        pl.maxTurrets = 2;
        for (int i = 0; i < 10; i++) TamaItem.Summon(pl, src, spot, yumi);
        Log($"上限2で通常1体と玉10体: 玉={Count()} 通常={Main.projectile.Any(p => p.active && p.type == ProjectileID.FrostHydra)}");
        ClearAll();
        // 贄玉
        TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Nie>());
        pl.immune = false; pl.immuneTime = 0; pl.statLife = 80;
        pl.Hurt(PlayerDeathReason.LegacyEmpty(), 500, 1);
        Log($"贄玉で致命傷を防ぐ: HP={pl.statLife} 贄玉の残り={Tama.Owned(pl.whoAmI).Count()}");
        var mp = pl.GetModPlayer<TamaPlayer>();
        int bi = pl.FindBuffIndex(ModContent.BuffType<NieDebuff>());
        Log($"デバフ: 付いた={bi >= 0} 残り秒={(bi >= 0 ? pl.buffTime[bi] / 60 : 0)} 使用枠={FortPlusTama.UsedSlots(pl)}");
        Log($"2度目は防がない: {!mp.ConsumableDodge(new Player.HurtInfo { Damage = 500 })}");
        pl.maxTurrets = 1;
        for (int i = 0; i < 11; i++) TamaItem.Summon(pl, src, spot, yumi);
        Log($"デバフ中に弓玉11体: {Count()}（9が正しい）");
        mp.NieDebts[0] = 1; pl.buffTime[bi] = 1; pl.UpdateBuffs(pl.whoAmI);
        TamaItem.Summon(pl, src, spot, yumi);
        Log($"デバフが切れた後: デバフ={pl.HasBuff<NieDebuff>()} 弓玉={Count()}（10が正しい）");
        ClearAll();
        var nie = new Item(ModContent.ItemType<NieItem>());
        TamaItem.Summon(pl, src, spot, ModContent.ProjectileType<Nie>());
        pl.altFunctionUse = 2; nie.ModItem.Shoot(pl, null, default, default, 0, 0, 0); pl.altFunctionUse = 0;
        Log($"右クリックで片付け: 贄玉={Tama.Owned(pl.whoAmI).Count()} デバフ={pl.HasBuff<NieDebuff>()}");
        ClearAll();
        mp.Fallen(ModContent.ProjectileType<Nie>());
        string before = $"デバフ={pl.HasBuff<NieDebuff>()} 使用枠={FortPlusTama.UsedSlots(pl)}";
        pl.KillMe(PlayerDeathReason.LegacyEmpty(), 9999, 1);
        bool died = pl.dead;
        pl.UpdateDead();
        Log($"プレイヤーの死亡: 前[{before}] 死亡={died} 後[デバフ={pl.HasBuff<NieDebuff>()} 使用枠={FortPlusTama.UsedSlots(pl)}]");
        pl.respawnTimer = 0; pl.Spawn(PlayerSpawnContext.ReviveFromDeath);
        ClearAll();
        var r = Main.recipe.Take(Recipe.numRecipes).Count(x => x.createItem.ModItem is TamaItem);
        Log("レシピ数: " + r);
    }

    static void Save()
    {
        var gd = Main.instance.GraphicsDevice;
        int w = gd.PresentationParameters.BackBufferWidth, h = gd.PresentationParameters.BackBufferHeight;
        var c = Vector2.Transform(spot - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        var r = new Rectangle(Math.Clamp((int)c.X - 140, 0, w - 440), Math.Clamp((int)c.Y - 200, 0, h - 260), 440, 260);
        if (Menu) r = new Rectangle(0, 0, w, h);
        var data = new Color[r.Width * r.Height];
        gd.GetBackBufferData(r, data, 0, data.Length);
        for (int i = 0; i < data.Length; i++) data[i].A = 255;
        using var tex = new Texture2D(gd, r.Width, r.Height);
        tex.SetData(data);
        using var f = File.Create(Menu ? $"{Out}/{snapName}.png" : $"{Out}/{((Tama)ContentSamples.ProjectilesByType[types[idx]].ModProjectile).Id:00}{(Slow ? $"_{t:0000}" : "")}.png");
        tex.SaveAsPng(f, r.Width, r.Height);
    }
}
