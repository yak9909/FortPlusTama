using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.ModLoader.IO;

namespace FortPlusTama;

public class FortPlusTama : Mod
{
    /// <summary>枠は整数で数える。Sentry 1枠が 100。玉は設定の枠数（標準は 0.1 枠 = 10）。</summary>
    public const int SlotUnit = 100;

    public override void Load()
    {
        On_Player.UpdateMaxTurrets += UpdateMaxTurrets;
        On_Main.DrawProjectiles += (orig, self) => { Tama.DrawAll(); orig(self); };
        On_Main.DrawDust += (orig, self) => { orig(self); Fx.Draw(); };
    }

    public static int SlotCost(Projectile p) => p.ModProjectile switch { Wall => TamaConfig.I.WallUnits, Tama => TamaConfig.I.BallUnits, _ => SlotUnit };

    public static int UsedSlots(Player player) =>
        Main.projectile.Where(p => p.active && p.owner == player.whoAmI && p.WipableTurret).Sum(SlotCost) + player.GetModPlayer<TamaPlayer>().DebtUnits;

    static void UpdateMaxTurrets(On_Player.orig_UpdateMaxTurrets orig, Player self)
    {
        if (Main.myPlayer != self.whoAmI)
            return;
        // 枠を使わない玉（設定で 0 枠）は、片付けても枠が空かないので対象にしない
        var list = Main.projectile.Where(p => p.active && p.WipableTurret && SlotCost(p) > 0).OrderBy(p => p.timeLeft).ToList();
        int used = list.Sum(SlotCost) + self.GetModPlayer<TamaPlayer>().DebtUnits;
        // 古いもの（残り時間が短いもの）から消す
        foreach (var p in list)
        {
            if (used <= self.maxTurrets * SlotUnit)
                break;
            used -= SlotCost(p);
            p.Kill();
        }
    }
}

public class TamaConfig : ModConfig
{
    public static TamaConfig I => ModContent.GetInstance<TamaConfig>();
    public override ConfigScope Mode => ConfigScope.ServerSide;

    [Header("Slots")]
    [DefaultValue(0.1f)][Range(0f, 2f)][Increment(0.01f)] public float BallSlots;
    [DefaultValue(0.05f)][Range(0f, 2f)][Increment(0.01f)] public float WallSlots;

    [Header("Nie")]
    [DefaultValue(true)] public bool NieDebuffOn;
    [DefaultValue(10)][Range(1, 60)] public int NieMinutes;
    [DefaultValue(0.1f)][Range(0f, 2f)][Increment(0.01f)] public float NieSlots;

    [Header("Unlock")]
    [DefaultValue(true)] public bool UnlockByBoss;
    [DefaultValue(1)][Range(1, 15)] public int StagesPerBoss;
    [DefaultValue(0)][Range(0, 15)] public int StartStage;

    /// <summary>玉1体が使う枠。小数の誤差で上限がずれないよう整数にする。</summary>
    public int BallUnits => ToUnits(BallSlots);
    public int WallUnits => ToUnits(WallSlots);
    public int UnitsOf(int id) => TamaData.IsWall(id) ? WallUnits : BallUnits;
    public int NieUnits => ToUnits(NieSlots);
    /// <summary>贄玉のデバフが付くか。取る枠が 0 なら、オフと同じ。</summary>
    public bool NieOn => NieDebuffOn && NieUnits > 0;
    static int ToUnits(float slots) => Math.Max(0, (int)MathF.Round(slots * FortPlusTama.SlotUnit));

    [Header("Battle")]
    [DefaultValue(true)] public bool BallsTakeDamage;
    [DefaultValue(1f)][Range(0.1f, 5f)][Increment(0.1f)] public float DamageMultiplier;
}

public class TamaClientConfig : ModConfig
{
    public static TamaClientConfig I => ModContent.GetInstance<TamaClientConfig>();
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Header("Sound")]
    [DefaultValue(0.5f)][Range(0f, 1f)] public float Volume;
}

/// <summary>1コマ単位で動く原作のスプライト。コマ番号は原作と同じ 1 始まり。</summary>
public class Spr
{
    public string Name;
    public int W, H, Pad, Cols;
    public Vector2 Origin;
    public float Zoom;
    public int[] Map;
    public Dictionary<string, int> Labels;
    public Dictionary<int, int> Goto;
    Asset<Texture2D> tex;
    public Asset<Texture2D> Tex => tex ??= ModContent.Request<Texture2D>("FortPlusTama/Assets/Sprites/" + Name, AssetRequestMode.ImmediateLoad);
    public int Count => Map.Length;

    /// <summary>次のコマへ。原作のフレームスクリプト（gotoAndPlay）もここで解決する。</summary>
    public int Next(int f) => Resolve(Math.Min(f + 1, Count));

    public int Resolve(int f)
    {
        for (int i = 0; i < 4 && Goto.TryGetValue(f, out int g); i++)
            f = g;
        return f;
    }

    public int Label(string l) => Labels.TryGetValue(l, out int f) ? f : 1;

    public void Draw(Vector2 world, int frame, float deg, bool flip, Vector2 scale, Color color)
    {
        int i = Map[Math.Clamp(frame, 1, Count) - 1];
        var src = new Rectangle(i % Cols * (W + Pad), i / Cols * (H + Pad), W, H);
        var o = flip ? new Vector2(W - Origin.X, Origin.Y) : Origin;
        Main.EntitySpriteDraw(Tex.Value, world - Main.screenPosition, src, color, MathHelper.ToRadians(deg), o,
            scale / Zoom, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
    }
}

public static partial class Sprites
{
    static readonly Dictionary<string, Spr> all = new();
    static readonly Dictionary<int, Spr> units = new();

    // コンテンツの登録中にも参照されるので、最初に使われた時点で表を作る
    static Sprites() => Fill();

    public static Spr Get(string name) => all[name];
    public static Spr Unit(int id) => units[id];

    static void Add(string name, int w, int h, int pad, int cols, float ox, float oy, float zoom, int[] map,
        Dictionary<string, int> labels, Dictionary<int, int> go)
    {
        var s = new Spr { Name = name, W = w, H = h, Pad = pad, Cols = cols, Origin = new(ox, oy), Zoom = zoom, Map = map, Labels = labels, Goto = go };
        all[name] = s;
        if (name.StartsWith("UNIT"))
            units[int.Parse(name.Substring(4, 2))] = s;
    }
}

public static class Snd
{
    static readonly Dictionary<string, SoundStyle> cache = new();

    /// <summary>自動テストで、鳴らした音の名前を確かめるための記録。</summary>
    public static Action<string> Listener;

    /// <summary>pos を省くと、場所のない操作音として鳴らす。</summary>
    public static void Play(string name, Vector2? pos = null)
    {
        Listener?.Invoke(name);
        if (Main.dedServ)
            return;
        if (!ModContent.HasAsset("FortPlusTama/Assets/Sounds/" + name))
            return;
        if (!cache.TryGetValue(name, out var s))
            cache[name] = s = new SoundStyle("FortPlusTama/Assets/Sounds/" + name) { MaxInstances = 2, SoundLimitBehavior = SoundLimitBehavior.IgnoreNew };
        SoundEngine.PlaySound(s with { Volume = TamaClientConfig.I.Volume }, pos);
    }
}

/// <summary>見た目だけの演出。発射体の上限（1000）を使わないように自前で管理する。</summary>
public class Fx
{
    static readonly List<Fx> list = new();
    const int Max = 1500;

    Spr spr;
    Vector2 pos, vel, scale, end;
    float rot, spin, grav, alpha = 1, fade, width;
    int frame, life;
    bool flip, hold;
    Color color = Color.White;

    static void Push(Fx f)
    {
        if (!Main.dedServ && list.Count < Max)
            list.Add(f);
    }

    /// <summary>スプライトを最後のコマまで再生する。frames を渡すとその長さで消す。</summary>
    public static void Sprite(string name, Vector2 pos, float scale = 1, float rot = 0, Vector2 vel = default, float spin = 0, float fade = 0, int frames = 0)
    {
        var s = Sprites.Get(name);
        Push(new Fx { spr = s, pos = pos, scale = new(scale), rot = rot, vel = vel, spin = spin, fade = fade, frame = 1, life = frames > 0 ? frames : s.Count });
    }

    /// <summary>壊れた要塞壁の破片。from コマ目から最後まで再生する。</summary>
    public static void Break(string name, Vector2 pos, int from)
    {
        var s = Sprites.Get(name);
        Push(new Fx { spr = s, pos = pos, scale = Vector2.One, frame = from, life = s.Count - from + 1 });
    }

    /// <summary>倒された玉が飛んでいく演出（ETC02_UNITDOWN）。</summary>
    public static void Down(int id, Vector2 pos, float rot)
    {
        bool right = Tama.FacesRight(rot);
        float vx = -(Main.rand.NextFloat() * 10 + 3);
        Push(new Fx
        {
            spr = Sprites.Get("ETC02_UNITDOWN"), pos = pos, scale = Vector2.One, frame = id, hold = true, life = 70, grav = 1,
            rot = right ? rot : rot - 180, flip = !right, vel = new(right ? vx : -vx, -(Main.rand.NextFloat() * 8 + 3)), spin = right ? -4 : 4
        });
    }

    public static void Line(Vector2 a, Vector2 b, float width, Color color, int frames = 4) =>
        Push(new Fx { pos = a, end = b, width = width, color = color, life = frames, fade = 1f / frames });

    public static void Update()
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var f = list[i];
            f.pos += f.vel;
            f.vel.Y += f.grav;
            f.rot += f.spin;
            f.alpha -= f.fade;
            if (!f.hold)
                f.frame++;
            if (--f.life <= 0 || f.alpha <= 0)
                list.RemoveAt(i);
        }
    }

    public static void Clear() => list.Clear();

    public static void Draw()
    {
        if (list.Count == 0)
            return;
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        foreach (var f in list)
        {
            if (f.spr != null)
                f.spr.Draw(f.pos, f.frame, f.rot, f.flip, f.scale, Color.White * f.alpha);
            else
                DrawLine(f.pos, f.end, f.width, f.color * f.alpha);
        }
        Main.spriteBatch.End();
    }

    public static void DrawLine(Vector2 a, Vector2 b, float width, Color color)
    {
        var d = b - a;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1), color, d.ToRotation(),
            new Vector2(0, 0.5f), new Vector2(d.Length(), width), SpriteEffects.None);
    }
}

public class TamaSystem : ModSystem
{
    int tick;

    public override void PostUpdateProjectiles()
    {
        if (!Main.dedServ && ++tick % 2 == 0)
            Fx.Update();
    }

    public override void OnWorldUnload() => Fx.Clear();
}

public class TamaPlayer : ModPlayer
{
    /// <summary>HP がなくなって倒された玉の種類。聖玉が新しいものから復活させる。</summary>
    public readonly List<int> Dead = new();

    /// <summary>倒された贄玉が取り続けている枠。1体ごとの残り tick。デバフ NieDebuff が付いている間だけ有効。</summary>
    public readonly List<int> NieDebts = new();

    public int DebtUnits => TamaConfig.I.NieOn ? NieDebts.Count * TamaConfig.I.NieUnits : 0;

    public void Fallen(int type)
    {
        if (type == ModContent.ProjectileType<Nie>() && TamaConfig.I.NieOn)
        {
            NieDebts.Add(NieDebuff.Time);
            Player.AddBuff(ModContent.BuffType<NieDebuff>(), NieDebuff.Time);
        }
        Dead.Add(type);
        if (Dead.Count > 20)
            Dead.RemoveAt(0);
    }

    /// <summary>向きを決めている間の Shift は 45 度刻みに使うので、自動選択（道具の持ち替え）を止める。</summary>
    public override void SetControls()
    {
        if (Aim.Ball != null)
            Player.controlTorch = false;
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI == Main.myPlayer)
        {
            Aim.Follow();
            Copy.Update(Player);
        }
    }

    public override void OnEnterWorld()
    {
        Dead.Clear();
        Unlock.Remember();
    }

    public override void PostUpdateBuffs()
    {
        if (!TamaConfig.I.NieOn)
            Player.ClearBuff(ModContent.BuffType<NieDebuff>());
        if (NieDebts.Count > 0 && !Player.HasBuff<NieDebuff>())
            NieDebts.Clear();
    }

    /// <summary>プレイヤーが倒れたら、贄玉が取っていた枠を返す（デバフ自体はゲームが消す）。</summary>
    public override void UpdateDead() => NieDebts.Clear();

    /// <summary>要塞デザインのメニューを、最初の位置から動かした量。</summary>
    public Vector2 MenuMove;

    public override void SaveData(TagCompound tag)
    {
        tag["nieDebts"] = NieDebts.ToList();
        tag["menuMove"] = MenuMove;
    }

    public override void LoadData(TagCompound tag)
    {
        NieDebts.Clear();
        NieDebts.AddRange(tag.GetList<int>("nieDebts"));
        MenuMove = tag.Get<Vector2>("menuMove");
    }

    /// <summary>贄玉: 致命傷か大ダメージを1回だけ肩代わりする。</summary>
    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        if (info.Damage < Player.statLife && info.Damage < Player.statLifeMax2 * 0.3f)
            return false;
        foreach (var t in Tama.Owned(Player.whoAmI))
        {
            if (t is not Nie)
                continue;
            t.Die();
            Player.SetImmuneTimeForAllTypes(Player.longInvince ? 120 : 80);
            return true;
        }
        return false;
    }
}

/// <summary>倒された贄玉が、しばらく Sentry 枠を取り続ける。時間と1体あたりの枠は設定で決める（標準は10分、0.1枠）。</summary>
public class NieDebuff : ModBuff
{
    public static int Time => 60 * 60 * TamaConfig.I.NieMinutes;
    public override string Texture => "FortPlusTama/Assets/Buffs/NieDebuff";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        var debts = player.GetModPlayer<TamaPlayer>().NieDebts;
        for (int i = debts.Count - 1; i >= 0; i--)
            if (--debts[i] <= 0)
                debts.RemoveAt(i);
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare) =>
        tip = Description.Format(Util.Slots(Main.LocalPlayer.GetModPlayer<TamaPlayer>().DebtUnits));
}

public static class Util
{
    /// <summary>枠を「0.1」のような表示にする。</summary>
    public static string Slots(int units) => (units / (float)FortPlusTama.SlotUnit).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    public static Vector2 Dir(float deg) => MathHelper.ToRadians(deg).ToRotationVector2();
    public static float Deg(Vector2 v) => MathHelper.ToDegrees(v.ToRotation());

    public static float Norm(float a)
    {
        a %= 360;
        return a < 0 ? a + 360 : a;
    }

    /// <summary>-180〜180 の角度差。</summary>
    public static float Diff(float from, float to)
    {
        float d = Norm(to - from);
        return d > 180 ? d - 360 : d;
    }

    public static float DistTo(Vector2 p, Rectangle r) => Vector2.Distance(p, p.Clamp(r.TopLeft(), r.BottomRight()));

    static Vector2 Clamp(this Vector2 v, Vector2 a, Vector2 b) => Vector2.Clamp(v, a, b);

    public static NPC FindNPC(Vector2 pos, float range, bool sight, Player prefer = null)
    {
        bool Ok(NPC n, float r) => n.CanBeChasedBy() && DistTo(pos, n.Hitbox) <= r &&
            (!sight || Collision.CanHitLine(pos - new Vector2(4), 8, 8, n.position, n.width, n.height));
        if (prefer != null && prefer.HasMinionAttackTargetNPC && Ok(Main.npc[prefer.MinionAttackTargetNPC], range))
            return Main.npc[prefer.MinionAttackTargetNPC];
        NPC best = null;
        float bd = float.MaxValue;
        foreach (var n in Main.ActiveNPCs)
        {
            float d = DistTo(pos, n.Hitbox);
            if (d < bd && Ok(n, range))
                (best, bd) = (n, d);
        }
        return best;
    }

    /// <summary>防げる敵弾か。レーザーや動かない攻撃は対象外。</summary>
    public static bool Blockable(Projectile p) =>
        p.active && p.hostile && !p.friendly && p.damage > 0 && p.aiStyle != ProjAIStyleID.ThickLaser &&
        p.velocity.LengthSquared() > 0.1f && Math.Max(p.width, p.height) <= 80 && (p.ModProjectile == null || p.ModProjectile.ShouldUpdatePosition());

    public static Projectile FindShot(Vector2 pos, float range, float deg = 0, float spread = 180)
    {
        Projectile best = null;
        foreach (var p in Main.ActiveProjectiles)
        {
            float d = Vector2.Distance(pos, p.Center);
            if (d <= range && Blockable(p) && Math.Abs(Diff(deg, Deg(p.Center - pos))) <= spread)
                (best, range) = (p, d);
        }
        return best;
    }

    /// <summary>敵弾を消せるのは持ち主の側だけ（マルチプレイではサーバー）。</summary>
    public static void KillShot(Projectile p)
    {
        if (p.owner == Main.myPlayer)
            p.Kill();
    }

    public static bool Solid(Vector2 p)
    {
        var t = p.ToTileCoordinates();
        return !WorldGen.InWorld(t.X, t.Y, 2) || WorldGen.SolidTile(t.X, t.Y);
    }

    /// <summary>まっすぐ進めて、地形（npc が true なら敵も）に当たる位置を返す。</summary>
    public static Vector2 Ray(Vector2 p, float deg, float max, bool npc, out bool hit)
    {
        var step = Dir(deg) * 10;
        hit = true;
        for (float d = 0; d < max; d += 10)
        {
            if (Solid(p))
                return p;
            if (npc)
                foreach (var n in Main.ActiveNPCs)
                    if (n.CanBeChasedBy() && n.Hitbox.Contains(p.ToPoint()))
                        return p;
            p += step;
        }
        hit = false;
        return p;
    }
}
