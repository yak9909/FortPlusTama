using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FortPlusTama;

// 数値のコメントなしの定数は、すべて原作の ATK*.as にある値（px / 原作1コマ、原作コマ数）。

public abstract class Shot : ModProjectile
{
    protected virtual string Sprite => null;
    protected virtual float Grav => 0;
    protected virtual int Size => 14;
    protected virtual int Hp => 1;
    protected virtual bool Tiles => true;
    /// <summary>消えるまでの原作コマ数。原作に寿命がある弾は原作の値、「画面外に出たら消える」だけの弾は20秒（600コマ）。</summary>
    protected virtual int Life => 600;
    protected virtual bool FaceVelocity => true;
    protected virtual float Spin => 0;
    /// <summary>横に進んだ距離に比例する回転（度 / px）。</summary>
    protected virtual float Roll => 0;
    /// <summary>敵弾とぶつかると互いに消えるか。</summary>
    protected virtual bool Clashes => true;
    /// <summary>0 より大きければ、消えるときにこの倍率で爆発する。</summary>
    protected virtual float Boom => 0;
    /// <summary>時間切れでも爆発するか。原作で画面外に出て消えるものは、何も起こさずに消す。</summary>
    protected virtual bool TimeoutBoom => false;
    /// <summary>同じ敵に再び当たるまでの tick。-1 なら一度だけ。</summary>
    protected virtual int HitCooldown => -1;
    protected virtual int Fluff => 300;

    protected int Cnt, Frame = 1;
    protected float Rot;
    protected bool Flip;
    protected Spr S => Sprites.Get(Sprite);
    protected bool Mine => Main.myPlayer == Projectile.owner;
    protected Player Owner => Main.player[Projectile.owner];
    bool init;
    int tick;

    public override string Texture => "FortPlusTama/Assets/Sprites/" + (Sprite ?? "ATK02_GUN");

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.SentryShot[Type] = true;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = Fluff;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = Size;
        Projectile.friendly = true;
        Projectile.penetrate = Hp;
        Projectile.tileCollide = Tiles;
        Projectile.timeLeft = Life * 2;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = HitCooldown;
    }

    public override void AI()
    {
        if (!init)
        {
            init = true;
            Rot = Util.Deg(Projectile.velocity);
            Setup();
        }
        Projectile.velocity.Y += Grav / 4;
        if (FaceVelocity && Projectile.velocity != Vector2.Zero)
            Rot = Util.Deg(Projectile.velocity);
        if (tick++ % 2 == 0)
        {
            Cnt++;
            Rot += Roll * Projectile.velocity.X * 2;
            Rot += Spin * Math.Sign(Projectile.velocity.X == 0 ? 1 : Projectile.velocity.X);
            if (Sprite != null)
                Frame = S.Next(Frame);
            Step();
            if (Projectile.active && Clashes && CanDamage() != false)
                Clash();
        }
    }

    /// <summary>原作では、弾どうしがぶつかると両方が削れる。</summary>
    void Clash()
    {
        foreach (var p in Main.ActiveProjectiles)
        {
            if (!Util.Blockable(p) || !(Colliding(Projectile.Hitbox, p.Hitbox) ?? Projectile.Hitbox.Intersects(p.Hitbox)))
                continue;
            Util.KillShot(p);
            OnClash();
            if (Projectile.penetrate <= 0 || !Mine)
                continue;
            Projectile.netUpdate = true;
            if (--Projectile.penetrate <= 0)
            {
                Projectile.Kill();
                return;
            }
        }
    }

    protected virtual void OnClash() { }
    protected virtual void Setup() { }
    protected virtual void Step() { }

    protected void Sound(string n) => Snd.Play(n, Projectile.Center);

    protected Projectile Spawn<T>(Vector2 pos, float deg, float speed, float mul = 1, float a0 = 0, float a1 = 0, float a2 = 0) where T : ModProjectile =>
        Mine ? Projectile.NewProjectileDirect(Projectile.GetSource_FromAI(), pos, Util.Dir(deg) * speed / 2, ModContent.ProjectileType<T>(),
            Math.Max(1, (int)(Projectile.damage * mul)), Projectile.knockBack, Projectile.owner, a0, a1, a2) : null;

    /// <summary>原作の弾は1コマ分進んだ位置に現れる。壁の中になるときは進めない。</summary>
    protected Vector2 Ahead(float deg, float dist)
    {
        var p = Projectile.Center + Util.Dir(deg) * dist;
        return Util.Solid(p) ? Projectile.Center : p;
    }

    protected void Explode(float scale, int style = 0, float mul = 1) => Spawn<Explosion>(Projectile.Center, 0, 0, mul, scale, style);

    /// <summary>爆発する弾は、直撃より爆風が主なので直撃を弱める。</summary>
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers m)
    {
        if (Boom > 0)
            m.SourceDamage *= 0.3f;
    }

    public override void OnKill(int timeLeft)
    {
        if (Boom > 0)
        {
            if (timeLeft > 0 || TimeoutBoom)
                Explode(Boom);
        }
        else if (timeLeft > 0 || TimeoutBoom)
            Fx.Sprite("ETC03_KUDAKE", Projectile.Center, rot: Main.rand.NextFloat(360));
    }

    public override bool PreDraw(ref Color light)
    {
        if (Sprite != null)
            S.Draw(Projectile.Center, Frame, Rot, Flip, new Vector2(Projectile.scale), Color.Lerp(light, Color.White, 0.6f));
        return false;
    }

    protected static bool LineHit(Rectangle box, Vector2 a, Vector2 b, float width)
    {
        float _ = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), a, b, width, ref _);
    }
}

// ───────── 共通の当たり判定 ─────────

/// <summary>ai[0]=倍率（半径 60px × 倍率）, ai[1]=種類 0:赤い爆発 1:核 2:射玉の着弾 3:星形</summary>
public class Explosion : Shot
{
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 9;
    protected override bool FaceVelocity => false;
    protected override bool Clashes => Projectile.ai[1] != 1; // 核玉の爆風は敵弾を消さない
    protected override int Fluff => 1000;
    float Radius => Projectile.ai[1] == 2 ? 32 : 60 * Projectile.ai[0];

    protected override void Setup()
    {
        float s = Projectile.ai[0];
        switch ((int)Projectile.ai[1])
        {
            case 1: Sound("KAKU2"); break;
            case 2: Fx.Sprite("ETC50_SHA_BOMB", Projectile.Center); break;
            default:
                Fx.Sprite("ETC20_BOMB_BOMB", Projectile.Center, s);
                if (s > 0.3f)
                    Sound("BOMB");
                break;
        }
    }

    public override bool? CanDamage() => Cnt <= 3 ? null : false;
    public override bool? Colliding(Rectangle a, Rectangle b) => Util.DistTo(Projectile.Center, b) <= Radius;
    public override void ModifyHitNPC(NPC t, ref NPC.HitModifiers m) => m.HitDirectionOverride = t.Center.X >= Projectile.Center.X ? 1 : -1;
    public override void OnKill(int timeLeft) { }

    public override bool PreDraw(ref Color light)
    {
        if (Projectile.ai[1] == 1)
        {
            // 核玉は原作では白く塗った爆発。まぶしすぎないように薄くする
            var s = Sprites.Get("ETC20_BOMB_BOMB");
            if (Cnt <= s.Count)
                s.Draw(Projectile.Center, Cnt, 0, false, new Vector2(Projectile.ai[0]), new Color(255, 200, 160, 0) * 0.8f);
        }
        return false;
    }
}

/// <summary>近接攻撃。ai[0]=玉の identity, ai[1]=角度, ai[2]=玉の番号</summary>
public class Melee : Shot
{
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 5;
    protected override bool FaceVelocity => false;
    // 騎玉と、闇玉の骨玉は対象外
    protected override bool Clashes => Projectile.ai[2] != 48 && Tama.Find(Projectile.owner, Projectile.ai[0]) is not HoneServant;

    protected override void Setup()
    {
        if (Projectile.ai[2] == 10)
        {
            Projectile.timeLeft = 20;
            Projectile.localNPCHitCooldown = 10;
        }
    }

    protected override void Step()
    {
        if (Tama.Find(Projectile.owner, Projectile.ai[0]) is { } t)
            Projectile.Center = t.Projectile.Center;
    }

    public override bool? Colliding(Rectangle a, Rectangle b)
    {
        var c = Projectile.Center;
        float rot = Projectile.ai[1];
        bool Fan(float r) => Util.DistTo(c, b) <= r && (b.Intersects(Projectile.Hitbox) || Math.Abs(Util.Diff(rot, Util.Deg(b.Center.ToVector2() - c))) < 105);
        return (int)Projectile.ai[2] switch
        {
            3 => Fan(66),
            31 => Fan(40),
            48 => Fan(78),
            8 => LineHit(b, c, c + Util.Dir(rot) * 156, 32),
            _ => Util.DistTo(c + Util.Dir(rot) * 18, b) <= 63,
        };
    }

    public override void ModifyHitNPC(NPC t, ref NPC.HitModifiers m) => m.HitDirectionOverride = t.Center.X >= Projectile.Center.X ? 1 : -1;
    public override void OnKill(int timeLeft) { }
}

/// <summary>癒玉・繕玉の効果範囲（半径100）。ai[0]=1 なら繕玉</summary>
public class HealZone : Shot
{
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 3;
    protected override bool FaceVelocity => false;
    public override bool? CanDamage() => false;

    protected override void Setup()
    {
        bool repair = Projectile.ai[0] == 1;
        for (int i = 0; i < 32; i++)
            Fx.Sprite(repair ? "ETC18_REPAIR" : "ETC15_HEAL", Projectile.Center + Util.Dir(Main.rand.NextFloat(360)) * Main.rand.NextFloat(100), rot: Main.rand.NextFloat(360));

        var me = Main.LocalPlayer;
        if (repair && !Main.dedServ && !me.dead && !me.hostile | me.team == Owner.team && Util.DistTo(Projectile.Center, me.Hitbox) <= 100)
        {
            if (me.statLife < me.statLifeMax2)
            {
                me.Heal(5);
                Fx.Sprite("ETC17_REPAIR_ICON", me.Center, vel: new(0, -2), frames: 12);
            }
        }
        foreach (var p in Main.ActiveProjectiles)
        {
            if (Vector2.Distance(p.Center, Projectile.Center) > 115)
                continue;
            if (!repair && p.ModProjectile is Tama t and not Wall)
                t.Heal(3);
            else if (repair && p.ModProjectile is Barrier b)
                b.Repair();
            else if (repair && p.ModProjectile is Wall w)
                w.Repair();
        }
    }

    public override void OnKill(int timeLeft) { }
}

// ───────── まっすぐ・放物線の弾 ─────────

public class Arrow : Shot
{
    protected override string Sprite => "ATK01_YUMI";
    protected override float Grav => 0.32f;
}

public class HeavyArrow : Arrow
{
    protected override string Sprite => "ATK07_YUMI2";
}

public class Bullet : Shot
{
    protected override string Sprite => "ATK02_GUN";
}

public class MinigunBullet : Bullet
{
    protected override string Sprite => "ATK22_MINIGUN";
}

public class Pellet : Shot
{
    protected override string Sprite => "ATK13_SHOTGUN";
    protected override bool TimeoutBoom => true;
    protected override int Life => 7;
}

public class Bolt : Shot
{
    protected override string Sprite => "ATK23_KAMINARI_TAMA";
}

public class Bomb : Shot
{
    protected override string Sprite => "ATK03_BOMB";
    protected override float Grav => 0.32f;
    protected override float Boom => 1;
    protected override bool FaceVelocity => false;
    protected override float Roll => 1;
    protected override void Setup() => Rot += 180;
}

public class PlaneBomb : Shot
{
    protected override string Sprite => "ATK20_TOBI_BOMB";
    protected override float Grav => 0.32f;
    protected override float Boom => 0.5f;
    protected override bool FaceVelocity => false;
    protected override void Setup() => Rot = 0;
}

/// <summary>敵なら3体まで貫き、地形なら即爆発する（砲玉）。</summary>
public class CannonBall : Shot
{
    protected override string Sprite => "ATK09_CANNON";
    protected override float Grav => 0.08f;
    protected override int Hp => 3;
    protected override int HitCooldown => 2; // 原作は触れている間、毎コマ当たる
    protected override float Boom => 1.2f;
}

public class TankShell : Shot
{
    protected override string Sprite => "ATK21_SEN_TAMA";
    protected override float Grav => 0.32f;
    protected override int Hp => 3;
    protected override int HitCooldown => 2;
    protected override float Boom => 0.5f;
}

/// <summary>壁で4回まで跳ね返る（跳玉）。</summary>
public class Bouncer : Shot
{
    protected override string Sprite => "ATK11_HANE";
    protected override int Size => 12;

    public override void OnKill(int timeLeft)
    {
        if (Projectile.ai[0] <= 4)
            base.OnKill(timeLeft);
    }

    public override bool OnTileCollide(Vector2 old)
    {
        if (++Projectile.ai[0] > 4)
            return true;
        if (Projectile.velocity.X != old.X)
            Projectile.velocity.X = -old.X;
        if (Projectile.velocity.Y != old.Y)
            Projectile.velocity.Y = -old.Y;
        return false;
    }
}

/// <summary>落ち始めるか敵に当たると、7発の銃弾に分かれる。地面では分かれずに消える（裂玉）。</summary>
public class Splitter : Shot
{
    protected override string Sprite => "ATK12_RETSU";
    protected override float Grav => 0.32f;
    protected override bool FaceVelocity => false;
    protected override float Roll => 4;
    bool ground;

    protected override void Setup() => Rot += 180;

    public override bool OnTileCollide(Vector2 old) => ground = true;

    protected override void Step()
    {
        if (Projectile.velocity.Y * 2 > 7)
            Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (ground || timeLeft <= 0)
            return;
        Sound("RETSU");
        float deg = Util.Deg(Projectile.velocity) - 30;
        for (int i = 0; i < 7; i++)
            Spawn<Bullet>(Ahead(deg + 10 * i, 20), deg + 10 * i, 20);
    }
}

/// <summary>地面で弾む大きな玉。3体に当たるか5回弾むと消える（弾玉）。</summary>
public class BigBall : Shot
{
    protected override string Sprite => "ATK33_TON";
    protected override float Grav => 0.32f;
    protected override int Size => 32;
    protected override int Hp => 3;
    protected override int HitCooldown => 2;
    protected override bool FaceVelocity => false;
    protected override float Roll => 1;

    protected override void Setup()
    {
        if (!Tama.FacesRight(Util.Norm(Rot)))
            Rot -= 180;
    }

    public override void OnHitNPC(NPC t, NPC.HitInfo hit, int dmg) => Sound("POI");

    public override bool OnTileCollide(Vector2 old)
    {
        if (++Projectile.ai[0] >= 5)
            return true;
        if (Projectile.velocity.X != old.X)
            Projectile.velocity.X = -old.X;
        if (Projectile.velocity.Y != old.Y)
            Projectile.velocity.Y = -old.Y;
        Sound("BOUND2");
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.ai[0] >= 5)
            Sound("POI");
        Fx.Sprite("ETC03_KUDAKE", Projectile.Center, 2);
    }
}

/// <summary>画面端から出ると反対側から1度だけ戻る（忍玉）。ai[1]=発射地点のX</summary>
public class Shuriken : Shot
{
    const float Edge = 900;
    protected override string Sprite => "ATK35_NIN";
    protected override bool Clashes => false;
    protected override int Size => 20;
    protected override bool FaceVelocity => false;
    protected override float Spin => 12;

    protected override void Step()
    {
        float dx = Projectile.Center.X - Projectile.ai[1];
        if (Math.Abs(dx) > Edge && Math.Sign(dx) == Math.Sign(Projectile.velocity.X))
        {
            if (Projectile.ai[0]++ > 0)
            {
                Projectile.Kill();
                return;
            }
            Projectile.position.X -= Math.Sign(dx) * Edge * 2;
            Projectile.tileCollide = false;
        }
        else if (Projectile.ai[0] > 0 && Math.Abs(dx) < 40)
            Projectile.tileCollide = true;
    }
}

/// <summary>敵も壁も貫くが、敵弾に当たると砕ける（貫玉）。</summary>
public class Piercer : Shot
{
    protected override string Sprite => "ATK53_KAN";
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Size => 20;
    protected override bool Clashes => false;

    protected override void Step()
    {
        foreach (var p in Main.ActiveProjectiles)
            if (Util.Blockable(p) && p.Hitbox.Intersects(Projectile.Hitbox))
            {
                Util.KillShot(p);
                Fx.Sprite("ETC53_KAN_KUDAKE", Projectile.Center);
                Projectile.Kill();
                return;
            }
        var back = -Projectile.velocity * 0.2f;
        Fx.Sprite("ETC53_KAN_EFFECT", Projectile.Center + Main.rand.NextVector2Square(-6, 7), 2, vel: back * Main.rand.NextFloat(2));
    }

    public override void OnHitNPC(NPC t, NPC.HitInfo hit, int dmg)
    {
        Sound("METAL2");
        Fx.Sprite("ETC53_KAN_EFFECT2", Projectile.Center, rot: Rot);
    }

    public override void OnKill(int timeLeft) { }
}

/// <summary>音波で敵を押し戻す（押玉）。</summary>
public class PushWave : Shot
{
    protected override string Sprite => "ATK39_PUSH";
    protected override int Size => 24;

    public override void OnHitNPC(NPC t, NPC.HitInfo hit, int dmg)
    {
        Sound("ONPA2");
        Fx.Sprite("ETC39_PUSH_HIT", Projectile.Center);
        // 原作は、30px以内の敵を一瞬で40px押し戻す。マルチプレイでは敵の位置をサーバーが持つので、通常のノックバックに任せる
        if (Main.netMode != NetmodeID.SinglePlayer)
            return;
        var push = Vector2.Normalize(Projectile.velocity) * 40;
        foreach (var n in Main.ActiveNPCs)
            if (n.CanBeChasedBy() && n.knockBackResist > 0 && Util.DistTo(Projectile.Center, n.Hitbox) <= 15)
                n.position += n.noTileCollide ? push : Collision.TileCollision(n.position, push, n.width, n.height, true, true);
    }

    public override void ModifyHitNPC(NPC t, ref NPC.HitModifiers m)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            m.DisableKnockback();
    }
}

public class Firework : Shot
{
    protected override string Sprite => "ATK37_HANABI";
    protected override int Life => 60;

    protected override void Step() => Fx.Sprite("ETC37_FIRE_EFFECT", Projectile.Center + Main.rand.NextVector2Square(-3, 4), 3);

    public override void OnKill(int timeLeft)
    {
        Sound("HANABI");
        Fx.Sprite("ETC37_HINOKO_EFFECT", Projectile.Center);
        for (int i = 0; i < 20; i++)
            Spawn<Spark>(Ahead(Rot + 18 * i, 14), Rot + 18 * i, 30);
    }
}

public class Spark : Shot
{
    protected override string Sprite => "ATK37_HINOKO";
    protected override int Life => 20;
    protected override bool FaceVelocity => false;

    protected override void Step()
    {
        Rot += 18;
        Projectile.velocity *= 0.8f;
        if (Cnt % 4 == 1)
            Fx.Sprite("ETC37_HINOKO_EFFECT", Projectile.Center + Main.rand.NextVector2Square(-3, 4), spin: 18);
    }

    public override void OnKill(int timeLeft) { }
}

/// <summary>反玉が打ち返した敵弾。ai[0]=元の弾の種類, ai[1]=絵の向きのずれ</summary>
public class Reflected : Shot
{
    protected override int Size => 18;
    protected override bool Clashes => false;

    public override bool PreDraw(ref Color light)
    {
        int type = (int)Projectile.ai[0];
        Main.instance.LoadProjectile(type);
        var tex = TextureAssets.Projectile[type].Value;
        var src = tex.Frame(1, Main.projFrames[type]);
        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, src, Color.White, Projectile.velocity.ToRotation() + Projectile.ai[1], src.Size() / 2, 1, 0);
        return false;
    }
}

// ───────── ロケット・ミサイル ─────────

public abstract class Rocket : Shot
{
    protected virtual float Speed0 => 5;
    protected virtual float SpeedMax => 25;
    protected virtual float Accel => 1;
    /// <summary>0 なら直進。値が小さいほど急に曲がる。</summary>
    protected virtual float Homing => 0;
    protected virtual Color Trail => new(51, 102, 204);
    protected virtual bool Smoke => false;
    protected override bool FaceVelocity => false;
    protected float Speed;

    protected override void Setup() => Speed = Speed0;

    protected virtual NPC Target() => Util.FindNPC(Projectile.Center, 1200, false, Owner);

    protected override void Step()
    {
        Speed = Math.Min(Speed + Accel, SpeedMax);
        if (Homing > 0 && Speed > SpeedMax - 1 && Target() is { } t)
            Rot += Util.Diff(Rot, Util.Deg(t.Center - Projectile.Center)) / Homing;
        Projectile.velocity = Util.Dir(Rot) * Speed / 2;
        if (Smoke)
            Fx.Sprite("ETC32_GEKI", Projectile.Center);
        else
            Fx.Line(Projectile.Center - Projectile.velocity * 2, Projectile.Center, 3, Trail, 8);
    }
}

public class Bazooka : Rocket
{
    protected override string Sprite => "ATK32_GEKI";
    protected override float Boom => 1;
    protected override bool Smoke => true;
}

public class HomingMissile : Rocket
{
    protected override string Sprite => "ATK16_MISSILE";
    protected override float Boom => 1;
    protected override float Speed0 => 4;
    protected override float SpeedMax => 15;
    protected override float Accel => 0.3f;
    protected override bool TimeoutBoom => true;
    protected override int Life => 200;
    protected override float Homing => 8;
}

public class TruckMissile : Rocket
{
    protected override string Sprite => "ATK43_TUI_MISSILE";
    protected override float Boom => 0.5f;
    protected override float Speed0 => 15;
    protected override float SpeedMax => 20;
    protected override Color Trail => Color.Red;
}

/// <summary>ai[0]=狙う敵の番号 + 1</summary>
public class ContainerMissile : Rocket
{
    protected override string Sprite => "ATK52_CON_MISSILE";
    protected override float Boom => 0.5f;
    protected override float Speed0 => 12;
    protected override float SpeedMax => 15;
    protected override float Accel => 0.3f;
    protected override bool TimeoutBoom => true;
    protected override int Life => 200;
    protected override float Homing => 4;
    protected override Color Trail => Color.Red;

    protected override NPC Target()
    {
        int i = (int)Projectile.ai[0] - 1;
        return i >= 0 && i < Main.maxNPCs && Main.npc[i].CanBeChasedBy() ? Main.npc[i] : base.Target();
    }
}

/// <summary>150コマ飛んだあと、上下に4発ずつミサイルを放って自爆する（梱玉）。</summary>
public class Container : Rocket
{
    protected override string Sprite => "ATK52_CON";
    protected override int Hp => 5;
    protected override int Size => 20;
    protected override float Boom => 1;
    protected override float Speed0 => 1;
    protected override float SpeedMax => 5;
    protected override float Accel => 0.1f;
    protected override int HitCooldown => 2;
    protected override Color Trail => Color.Transparent;
    int next;

    protected override void Step()
    {
        base.Step();
        if (Cnt < 150 || Cnt % 2 != 0)
            return;
        Sound("BAZOOKA");
        Spawn<ContainerMissile>(Projectile.Center, Rot - 90, 12, 1, NextTarget());
        Spawn<ContainerMissile>(Projectile.Center, Rot + 90, 12, 1, NextTarget());
        if (Cnt >= 156)
            Projectile.Kill();
    }

    int NextTarget()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            next = (next + 1) % Main.maxNPCs;
            var n = Main.npc[next];
            if (n.CanBeChasedBy() && n.Distance(Projectile.Center) < 1200)
                return next + 1;
        }
        return 0;
    }
}

/// <summary>ゆっくり進み、敵か地形に当たると半径480pxの大爆発（核玉）。</summary>
public class Nuke : Rocket
{
    protected override string Sprite => "ATK49_KAKU";
    protected override bool Clashes => false;
    protected override int Size => 24;
    protected override float Speed0 => 1;
    protected override float SpeedMax => 3;
    protected override float Accel => 0.01f;
    protected override Color Trail => Color.Transparent;

    protected override void Setup()
    {
        base.Setup();
        Flip = !Tama.FacesRight(Util.Norm(Rot));
    }

    public override void ModifyHitNPC(NPC t, ref NPC.HitModifiers m) => m.SourceDamage *= 0.1f;

    public override void OnKill(int timeLeft)
    {
        if (timeLeft > 0)
            Explode(8, 1);
    }

    public override bool PreDraw(ref Color light)
    {
        S.Draw(Projectile.Center, Frame, Flip ? Rot - 180 : Rot, Flip, Vector2.One, Color.Lerp(light, Color.White, 0.6f));
        return false;
    }
}

// ───────── 光線 ─────────

/// <summary>玉につながった光線。ai[0]=玉の identity</summary>
public class MagicBeam : Shot
{
    protected override string Sprite => "ATK04_MAGIC";
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 40;
    protected override int HitCooldown => 12;
    protected override bool FaceVelocity => false;
    protected override int Fluff => 2000;
    Vector2 from;

    protected override void Step() => Follow();
    protected override void Setup() => Follow();

    void Follow()
    {
        var t = Tama.Find(Projectile.owner, Projectile.ai[0]);
        if (t == null || t.Frame < 4 || t.Frame > 8)
        {
            Projectile.Kill();
            return;
        }
        from = t.At(38);
        Projectile.Center = Util.Ray(from, t.Rot, 1200, false, out _);
    }

    public override bool? Colliding(Rectangle a, Rectangle b) => LineHit(b, from, Projectile.Center, 20) || Util.DistTo(Projectile.Center, b) < 15;
    public override void OnKill(int timeLeft) { }

    public override bool PreDraw(ref Color light)
    {
        Fx.DrawLine(from, Projectile.Center, 20, Color.Yellow);
        S.Draw(Projectile.Center, Frame, 0, false, Vector2.One, Color.White);
        return false;
    }
}

/// <summary>赤い照準で30コマ狙い、その地点へ衛星砲を落とす（星玉）。ai[0]=玉の identity</summary>
public class StarAim : Shot
{
    protected override string Sprite => "ATK51_STAR";
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 31;
    protected override bool FaceVelocity => false;
    protected override int Fluff => 2000;
    Vector2 from;
    bool hit;

    public override bool? CanDamage() => false;

    protected override void Step()
    {
        var t = Tama.Find(Projectile.owner, Projectile.ai[0]);
        if (t == null || t.Frame < 4 || t.Frame > 8)
        {
            Projectile.Kill();
            return;
        }
        from = t.At(28);
        Projectile.Center = Util.Ray(from, t.Rot, 1200, true, out hit);
        if (Cnt == 30 && hit)
        {
            Sound("STAR2");
            Spawn<StarBeam>(Projectile.Center, 0, 0);
        }
    }

    public override void OnKill(int timeLeft) { }

    public override bool PreDraw(ref Color light)
    {
        if (from == default)
            return false;
        Fx.DrawLine(from, Projectile.Center, 2, Color.Red);
        if (hit)
            S.Draw(Projectile.Center, Cnt, 0, false, Vector2.One, Color.White);
        return false;
    }
}

public class StarBeam : Shot
{
    protected override string Sprite => "ATK51_STAR2";
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 45;
    protected override int HitCooldown => 12;
    protected override bool FaceVelocity => false;
    protected override int Fluff => 2000;
    Vector2 Top => Projectile.Center - new Vector2(0, 1000);

    public override bool? Colliding(Rectangle a, Rectangle b) => LineHit(b, Top, Projectile.Center, 25) || Util.DistTo(Projectile.Center, b) < 25;
    public override void OnKill(int timeLeft) { }

    public override bool PreDraw(ref Color light)
    {
        Fx.DrawLine(Top, Projectile.Center, 25, new Color(51, 102, 255));
        S.Draw(Projectile.Center, Frame, 0, false, Vector2.One, Color.White);
        return false;
    }
}

/// <summary>敵弾を追って次々に消し、敵か地形で終わる（査玉）。</summary>
public class SearchLaser : Shot
{
    protected override string Sprite => "ATK54_SEARCH";
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 40;
    protected override bool FaceVelocity => false;
    public override bool ShouldUpdatePosition() => false;

    protected override void Step()
    {
        for (int i = 0; i < 5; i++)
        {
            var pos = Projectile.Center;
            if (Util.FindShot(pos, 1000, Rot, 45) is { } p)
            {
                Rot = Util.Deg(p.Center - pos);
                if (Vector2.Distance(pos, p.Center) <= 30)
                    Util.KillShot(p);
            }
            else if (Util.FindNPC(pos, 1000, false, Owner) is { } n && Math.Abs(Util.Diff(Rot, Util.Deg(n.Center - pos))) <= 45)
                Rot = Util.Deg(n.Center - pos);
            var next = pos + Util.Dir(Rot) * 15;
            Fx.Line(pos, next, 10, Color.Red, 10);
            Projectile.Center = next;
            Util.Ray(next, Rot, 10, true, out bool hit);
            if (hit)
            {
                Explode(0.3f);
                Projectile.Kill();
                return;
            }
        }
    }

    public override bool? CanDamage() => false;
    public override void OnKill(int timeLeft) { }
}

/// <summary>界玉どうしを結ぶ結界。ai[0]=自分, ai[1]=次の界玉の identity</summary>
public class Kekkai : Shot
{
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 5;
    protected override int HitCooldown => 20;
    protected override bool FaceVelocity => false;
    protected override bool Clashes => false;
    protected override int Fluff => 2000;
    Vector2 from, to;

    public override void AI()
    {
        base.AI();
        var a = Tama.Find(Projectile.owner, Projectile.ai[0]) as Kai;
        var b = Tama.Find(Projectile.owner, Projectile.ai[1]) as Kai;
        if (a == null || b == null || !a.Ready || !b.Ready)
        {
            Projectile.Kill();
            return;
        }
        from = a.At(33);
        to = b.At(33);
        Projectile.Center = (from + to) / 2;
        if (a.Next() == b)
            Projectile.timeLeft = 5;
    }

    public override bool? Colliding(Rectangle a, Rectangle b) => LineHit(b, from, to, 30);
    public override void OnKill(int timeLeft) { }

    public override bool PreDraw(ref Color light)
    {
        int c = Cnt % 6;
        Fx.DrawLine(from, to, 5 + c, Color.Red * (0.5f + c / 10f));
        return false;
    }
}

// ───────── 乗り物 ─────────

/// <summary>狙った側へ水平に飛ぶ乗り物。ai[0]=最初の角度</summary>
public abstract class Flyer : Shot
{
    protected override int Hp => 3;
    protected override int Size => 22;
    protected override int Life => 600;
    protected override float Boom => 1;
    protected override bool FaceVelocity => false;
    protected override int HitCooldown => 2; // 原作は触れている間、毎コマ当たる
    protected virtual float SpeedMax => 4;
    protected virtual float Accel => 0.5f;
    protected virtual float Ease => 32;
    protected float Speed = 1, Goal;

    // 原作は地面でも爆発する。地上に置いた玉でも使えるように、床や天井では滑らせる
    public override bool OnTileCollide(Vector2 old) => Projectile.velocity.X != old.X;

    protected override void Setup()
    {
        Rot = Projectile.ai[0];
        Goal = Tama.FacesRight(Rot) ? 0 : 180;
    }

    protected override void Step()
    {
        Rot = Util.Norm(Rot + Util.Diff(Rot, Goal) / Ease);
        Projectile.velocity = Util.Dir(Rot) * Speed / 2;
        Speed = Math.Min(Speed + Accel, SpeedMax);
    }

    public override bool PreDraw(ref Color light)
    {
        bool right = Tama.FacesRight(Util.Norm(Rot));
        S.Draw(Projectile.Center, Frame, right ? Rot : Rot - 180, !right, Vector2.One, Color.Lerp(light, Color.White, 0.4f));
        return false;
    }
}

public class Plane : Flyer
{
    protected override string Sprite => "ATK20_TOBI";

    protected override void Step()
    {
        base.Step();
        if (Cnt % 20 == 0)
        {
            Sound("TOBI_BOMB");
            Spawn<PlaneBomb>(Projectile.Center + new Vector2(0, 10), 0, 0);
        }
    }
}

public class Heli : Flyer
{
    protected override string Sprite => "ATK46_HERI";
    protected override float SpeedMax => 3;
    protected override float Accel => 0.4f;
    protected override float Ease => 16;

    protected override void Step()
    {
        base.Step();
        Projectile.velocity.Y += MathF.Sin(MathHelper.ToRadians(Cnt * 5)) * 1.5f;
        int c = Cnt % 42;
        if (Cnt >= 30 && c is 30 or 36 or 0)
        {
            Sound("HERI2");
            float deg = Rot + (Tama.FacesRight(Rot) ? 45 : -45);
            Spawn<Bullet>(Ahead(deg, 20), deg, 20);
        }
    }
}

/// <summary>放り投げられ、着地すると走り出す車両。ai[0]=最初の角度</summary>
public abstract class Vehicle : Shot
{
    protected override float Grav => 0.32f;
    protected override int Hp => 3;
    protected override int Size => 30;
    protected override int Life => 960;
    protected override float Boom => 1;
    protected override bool FaceVelocity => false;
    protected override int HitCooldown => 2; // 原作は触れている間、毎コマ当たる
    protected virtual float Drive => 2;
    protected virtual string LandSound => "TANK";
    protected bool Landed;
    protected int LandCnt, Side;
    float tumble;
    int blocked;

    protected override void Setup()
    {
        Rot = tumble = Projectile.ai[0];
        Side = Tama.FacesRight(Rot) ? 1 : -1;
    }

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 frac)
    {
        fallThrough = false;
        return true;
    }

    public override bool OnTileCollide(Vector2 old)
    {
        if (old.Y > 0 && Projectile.velocity.Y < old.Y && !Landed)
        {
            Landed = true;
            Sound(LandSound);
        }
        // 乗り越えられない段差にぶつかったら爆発する。段差を上る途中の一瞬の接触では壊さない
        if (Landed && Projectile.velocity.X != old.X)
            return ++blocked >= 3;
        blocked = 0;
        return false;
    }

    public override void AI()
    {
        base.AI();
        if (!Landed)
            return;
        Projectile.velocity.X = Drive * Side / 2;
        Collision.StepUp(ref Projectile.position, ref Projectile.velocity, Projectile.width, Projectile.height, ref Projectile.stepSpeed, ref Projectile.gfxOffY);
    }

    protected override void Step()
    {
        Rot = Util.Norm(Rot + Util.Diff(Rot, Side > 0 ? 0 : 180) / 16);
        if (Landed)
        {
            LandCnt++;
            Attack();
        }
        else
            tumble += Projectile.velocity.X * 8;
    }

    protected abstract void Attack();

    public override bool PreDraw(ref Color light)
    {
        // 空中では回転し、着地後は進む向きに合わせて反転する
        bool flip = Landed && !Tama.FacesRight(Rot);
        S.Draw(Projectile.Center + new Vector2(0, Projectile.gfxOffY), Frame, !Landed ? tumble : flip ? Rot - 180 : Rot, flip, Vector2.One, Color.Lerp(light, Color.White, 0.4f));
        return false;
    }
}

public class Tank : Vehicle
{
    protected override string Sprite => "ATK21_SEN";

    protected override void Attack()
    {
        if (LandCnt < 40)
            return;
        LandCnt = 0;
        float deg = Side > 0 ? -45 : -135;
        Sound("CANNON");
        Spawn<TankShell>(Projectile.Center + Util.Dir(deg) * 20, deg, 20);
    }
}

public class Truck : Vehicle
{
    protected override string Sprite => "ATK43_TUI";
    protected override float Drive => 3;
    protected override string LandSound => "CAR";

    protected override void Attack()
    {
        if (LandCnt is 40 or 44 or 60 or 64 or 80 or 84)
        {
            Sound("BAZOOKA");
            Spawn<TruckMissile>(Projectile.Center - new Vector2(0, 20), Side > 0 ? -60 : -120, 15);
        }
        if (LandCnt >= 84)
            LandCnt = 0;
    }
}

// ───────── 変玉の生き物 ─────────

/// <summary>ai[0]=変玉の identity</summary>
public abstract class Creature : Shot
{
    protected override int Size => 32;
    protected override int HitCooldown => 2; // 原作は触れている間、毎コマ当たる
    protected virtual string HitSound => "POKO";
    protected override bool FaceVelocity => false;
    protected abstract string DeadSprite { get; }
    protected float Dir0;
    protected Vector2 V;

    /// <summary>出た順番。大きいほど古い。</summary>
    public int Age => Cnt;

    /// <summary>誰かの画面に映っている間は消えない。画面の外へ出て20秒たつと消える。</summary>
    public override void AI()
    {
        base.AI();
        float w = Math.Max(NPC.sWidth, Main.screenWidth) / 2 + Size, h = Math.Max(NPC.sHeight, Main.screenHeight) / 2 + Size;
        foreach (var p in Main.ActivePlayers)
            if (Math.Abs(p.Center.X - Projectile.Center.X) < w && Math.Abs(p.Center.Y - Projectile.Center.Y) < h)
                Projectile.timeLeft = Life * 2;
    }

    /// <summary>何も起こさずに消す。</summary>
    public void Vanish()
    {
        Projectile.timeLeft = 0;
        Projectile.Kill();
    }

    protected override void Setup()
    {
        Dir0 = Rot;
        V = Projectile.velocity * 2;
    }

    public override void OnHitNPC(NPC t, NPC.HitInfo hit, int dmg) => OnClash();

    protected override void OnClash()
    {
        Frame = S.Label("yarare");
        Sound(HitSound);
        Recoil();
    }

    protected virtual void Recoil() => Projectile.position -= Util.Dir(Dir0) * 4;

    public override bool OnTileCollide(Vector2 old)
    {
        if (Projectile.velocity.X != old.X)
            V.X = -V.X;
        if (Projectile.velocity.Y != old.Y)
            V.Y = -V.Y;
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (timeLeft <= 0)
            return;
        Sound("IKIMONO");
        Fx.Sprite(DeadSprite, Projectile.Center, rot: Rot);
    }
}

/// <summary>くるくる回りながら漂い、60コマごとに雷を撃つ。</summary>
public class Kaminari : Creature
{
    protected override string Sprite => "ATK23_KAMINARI";
    protected override string DeadSprite => "ETC23_KAMINARI_D";
    protected override int Hp => 10;

    protected override void Step()
    {
        Rot = 0;
        Projectile.velocity = (V + Util.Dir(Cnt * 10) * 6) / 2;
        if (Cnt % 60 == 0 && Util.FindNPC(Projectile.Center, 1920, false, Owner) is { } n)
        {
            Sound("KAMINARI");
            float deg = Util.Deg(n.Center - Projectile.Center);
            Spawn<Bolt>(Ahead(deg, 10), deg, 10);
        }
    }
}

public class Katai : Creature
{
    protected override string Sprite => "ATK23_KATAI";
    protected override string DeadSprite => "ETC23_KATAI_D";
    protected override string HitSound => "METAL";
    protected override int Hp => 20;
    protected override void Recoil() => Projectile.position -= Util.Dir(Dir0);

    protected override void Step()
    {
        Projectile.velocity = V / 2;
        Rot += V.X * 4;
    }
}

public class Togatta : Creature
{
    protected override string Sprite => "ATK23_TOGATTA";
    protected override string DeadSprite => "ETC23_TOGATTA_D";
    protected override int Hp => 7;
    protected override int Size => 20;
    float speed;

    protected override void Recoil() => speed = -5;
    public override bool OnTileCollide(Vector2 old) => true;

    protected override void Step()
    {
        speed = Math.Min(speed + 1, 25);
        Projectile.velocity = Util.Dir(Dir0) * speed / 2;
        Rot = Dir0 - 90;
    }
}

public class Yowai : Creature
{
    protected override string Sprite => "ATK23_YOWAI";
    protected override string DeadSprite => "ETC23_YOWAI_D";
    protected override int Hp => 3;
    /// <summary>壁に押しつけられたまま、これだけ（3秒）進めなければ消える。</summary>
    const int StuckMax = 180;
    float push;
    /// <summary>touch は、最後に壁に触れてからの残り tick。動くのは 2 tick に 1 回なので、少し持続させる。</summary>
    int side, stuck, touch;
    Vector2 last;

    public override void AI()
    {
        bool still = touch-- > 0 && Vector2.Distance(last, Projectile.position) < 0.5f;
        stuck = still ? stuck + 1 : Math.Max(0, stuck - 2);
        last = Projectile.position;
        if (stuck >= StuckMax)
            Projectile.Kill();
        else
            base.AI();
    }

    public override bool OnTileCollide(Vector2 old)
    {
        touch = 4;
        return base.OnTileCollide(old);
    }

    protected override void Setup()
    {
        side = Tama.FacesRight(Util.Norm(Rot)) ? 1 : -1;
        Dir0 = 0; // 原作は必ず右向きから曲がり始める
    }

    protected override void Recoil() => push = -4 * side;

    protected override void Step()
    {
        if (Util.FindNPC(Projectile.Center, 1920, false, Owner) is { } n)
            Dir0 += Util.Diff(Dir0, Util.Deg(n.Center - Projectile.Center)) / 8;
        V = Util.Dir(Dir0) * 3;
        Projectile.velocity = (V + new Vector2(push, 0)) / 2;
        Rot += V.X;
        push *= 0.9f;
    }
}

// ───────── 設置物 ─────────

/// <summary>敵弾を受け止める設置物。</summary>
public abstract class Barrier : Shot
{
    protected abstract int MaxHp { get; }
    protected override int Hp => -1;
    protected override bool FaceVelocity => false;
    protected override int HitCooldown => 30;
    protected override bool Clashes => false;
    protected virtual bool Active => true;
    protected int Left;

    protected override void Setup() => Left = MaxHp;

    public void Repair()
    {
        if (Left >= MaxHp)
            return;
        Left = Math.Min(Left + 5, MaxHp);
        Fx.Sprite("ETC17_REPAIR_ICON", Projectile.Center, vel: new(0, -2), frames: 12);
    }

    protected override void Step()
    {
        if (!Active)
            return;
        foreach (var p in Main.ActiveProjectiles)
            if (Util.Blockable(p) && p.Hitbox.Intersects(Projectile.Hitbox))
            {
                Util.KillShot(p);
                Damage();
            }
        if (Left <= 0)
            Projectile.Kill();
    }

    protected virtual void Damage()
    {
        Left--;
        Sound("METAL2");
    }

    public override void OnHitNPC(NPC t, NPC.HitInfo hit, int dmg) => Damage();
    public override bool OnTileCollide(Vector2 old) => false;

    public override void OnKill(int timeLeft)
    {
        Sound("KUDAKE");
        Fx.Sprite("ETC03_KUDAKE", Projectile.Center, 2);
    }
}

/// <summary>前へ滑り出て止まり、宙に浮く障壁になる（障玉）。</summary>
public class FloatingBarrier : Barrier
{
    protected override string Sprite => "ATK36_SYOU";
    protected override int MaxHp => 10;
    protected override int Size => 28;
    protected override int Life => 200;
    protected override bool Active => Frame >= 11;
    public override bool? CanDamage() => Active ? null : false;
    float power = 20, dir;

    protected override void Setup()
    {
        base.Setup();
        dir = Rot;
    }

    protected override void Step()
    {
        if (power > 0)
        {
            power--;
            Projectile.velocity = Util.Dir(dir) * power / 2;
            if (power == 0)
            {
                Sound("METAL2");
                Frame = S.Label("change");
            }
        }
        base.Step();
    }
}

/// <summary>落ちて積まれるレンガの箱（箱玉）。ai[0]=玉の identity</summary>
public class Box : Barrier
{
    protected override string Sprite => "ATK44_HAKO";
    protected override float Grav => 1;
    protected override int MaxHp => 15;
    protected override int Size => 32;
    protected override int Life => 60 * 30;

    protected override void Setup()
    {
        base.Setup();
        Rot = 0;
    }

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 frac)
    {
        fallThrough = false;
        return true;
    }

    public override void AI()
    {
        base.AI();
        Projectile.velocity.X = 0;
        Wall.Support(Projectile);
        // 下にある箱の上に積む
        foreach (var p in Main.ActiveProjectiles)
            if (p.type == Type && p.whoAmI != Projectile.whoAmI && p.Center.Y > Projectile.Center.Y && Projectile.velocity.Y > 0)
            {
                var box = Projectile.Hitbox;
                box.Y += (int)Math.Ceiling(Projectile.velocity.Y);
                if (Math.Abs(p.Center.X - Projectile.Center.X) < 24 && box.Bottom > p.position.Y && box.Top < p.position.Y)
                {
                    Projectile.position.Y = p.position.Y - Projectile.height;
                    Projectile.velocity.Y = 0;
                }
            }
    }

    protected override void Step()
    {
        base.Step();
        Frame = 1 + Math.Clamp((MaxHp - Left) * 5 / MaxHp, 0, 4);
    }
}

/// <summary>壁玉の星形の盾。ai[0]=玉の identity</summary>
public class StarShield : Shot
{
    protected override string Sprite => "ATK17_KABE";
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 305;
    protected override bool FaceVelocity => false;
    public override bool? CanDamage() => false;

    protected override void Step()
    {
        var t = Tama.Find(Projectile.owner, Projectile.ai[0]);
        if (t == null || t.Frame < 4 || t.Frame > 6)
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = t.At(20);
        Rot = t.Rot;
        float r = 125 * Math.Min(Cnt, 5) / 5f;
        foreach (var p in Main.ActiveProjectiles)
            if (Util.Blockable(p) && Vector2.Distance(p.Center, Projectile.Center) < r)
            {
                Fx.Sprite("ETC03_KUDAKE", p.Center);
                Util.KillShot(p);
            }
    }

    public override void OnKill(int timeLeft) { }

    public override bool PreDraw(ref Color light)
    {
        S.Draw(Projectile.Center, Frame, Rot, false, Vector2.One, Color.White * 0.6f);
        return false;
    }
}

/// <summary>聖玉の復活の光。20コマ後に ai[0] の種類の玉が現れる。ai[1]=角度</summary>
public class HolyCross : Shot
{
    protected override string Sprite => "ETC34_HOLY";
    protected override bool Tiles => false;
    protected override int Hp => -1;
    protected override int Life => 30;
    protected override bool FaceVelocity => false;
    protected override int Fluff => 600;
    public override bool? CanDamage() => false;

    protected override void Setup() => Rot = 0;

    protected override void Step()
    {
        if (Cnt != 20 || !Mine)
            return;
        int type = (int)Projectile.ai[0];
        if (ContentSamples.ProjectilesByType[type].ModProjectile is not Tama)
            return;
        var pos = Projectile.Center;
        for (int i = 0; i < 4 && Collision.SolidCollision(pos - new Vector2(15), 30, 30); i++)
            pos.Y -= 16;
        TamaItem.Summon(Owner, Projectile.GetSource_FromAI(), pos, type, Projectile.ai[1]);
    }

    public override void OnKill(int timeLeft) { }
}
