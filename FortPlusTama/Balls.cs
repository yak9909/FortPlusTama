using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FortPlusTama;

// 玉ごとの違いだけを書く。間隔・HP・威力は TamaData にある。

public class Yumi : Tama
{
    public override int Id => 1;
    protected override int Delay => 6;
    protected override void Fire() { Sound("YUMI"); Shoot<Arrow>(Projectile.Center, Rot, 15); }
}

public class Gun : Tama
{
    public override int Id => 2;

    protected override void Act()
    {
        int c = Cnt - D.Speed;
        if (c is not (0 or 2 or 4))
            return;
        Play("shoot");
        if (c == 0)
            Sound("GUN");
        if (c == 4)
            Cnt = 0;
        Shoot<Bullet>(Out(20, 14), Rot, 20);
    }
}

public abstract class MeleeTama : Tama
{
    protected override string Anim => "attack";
    protected abstract string Swing { get; }
    protected override void Fire() { Sound(Swing); Shoot<Melee>(Projectile.Center, Rot, 0, 1, Projectile.identity, Rot, Id); }
}

public class Ken : MeleeTama
{
    public override int Id => 3;
    public override float Range => 62;
    protected override string Swing => "SWING";
}

public class Tate : Tama
{
    public override int Id => 4;
    protected override void Act()
    {
        if (Frame < 5)
            ShieldFront(17, 66, 26);
    }
}

public class Baku : Tama
{
    public override int Id => 5;
    protected override string Anim => "attack";
    protected override int Delay => 1;
    protected override void Fire() { Sound("YUMI"); Shoot<Bomb>(Projectile.Center - new Vector2(0, 10), Rot, 10); }
}

public class Ma : Tama
{
    public override int Id => 6;

    protected override void Act()
    {
        int c = Cnt - D.Speed;
        if (c == 0)
            Play("beam");
        else if (c == 1)
        {
            Sound("BEAM");
            Shoot<MagicBeam>(At(38), Rot, 0, 1, Projectile.identity);
        }
        else if (c >= 38)
        {
            Play("stay");
            Cnt = 0;
        }
    }
}

public class Dokyu : Tama
{
    public override int Id => 7;
    protected override int Delay => 6;
    protected override void Fire() { Sound("YUMI"); Shoot<HeavyArrow>(Projectile.Center, Rot, 25); }
}

public class Yari : MeleeTama
{
    public override int Id => 8;
    public override float Range => 145;
    protected override string Swing => "YARI";
}

public class Hou : Tama
{
    public override int Id => 9;

    protected override void Fire()
    {
        Sound("CANNON");
        var up = Util.Dir(FacesRight(Rot) ? Rot - 90 : Rot + 90);
        Shoot<CannonBall>(Projectile.Center + up * 38, Rot, 10);
    }
}

public class Nagi : MeleeTama
{
    public override int Id => 10;
    public override float Range => 75;
    protected override string Swing => "NAGI";
}

public class Hane : Tama
{
    public override int Id => 11;
    protected override void Fire() { Sound("BOUND"); Shoot<Bouncer>(Out(18, 12), Rot, 18); }
}

public class Retsu : Tama
{
    public override int Id => 12;
    protected override string Anim => "attack";
    protected override int Delay => 1;
    protected override void Fire() { Sound("YUMI"); Shoot<Splitter>(Projectile.Center - new Vector2(0, 10), Rot, 15); }
}

public class San : Tama
{
    public override int Id => 13;

    protected override void Fire()
    {
        Sound("SHOTGUN");
        for (int i = 0; i < 9; i++)
            Shoot<Pellet>(Out(40, 14), Rot - 40 + 10 * i, 30 + Main.rand.NextFloat() * 7 - 3);
    }
}

/// <summary>弾が一瞬で届く玉（狙・射）。</summary>
public abstract class InstantTama : Tama
{
    protected abstract float Muzzle { get; }
    protected abstract string Reload { get; }
    protected abstract string Bang { get; }
    protected abstract int Style { get; }

    protected override void Act()
    {
        if (Cnt == 3)
            Sound(Reload);
        base.Act();
    }

    protected override void Fire()
    {
        Sound(Bang);
        var from = Util.Solid(At(Muzzle)) ? Projectile.Center : At(Muzzle);
        var to = Util.Ray(from, Rot, 1500, true, out bool hit);
        Fx.Line(from, to, 2, Color.LightYellow * 0.7f, 4);
        if (hit)
            Shoot<Explosion>(to, 0, 0, 1, 0.3f, Style);
    }
}

/// <summary>原作で唯一、自分から敵のほうへ少しずつ（1コマに1度）向きを変える玉。</summary>
public class Nerai : InstantTama
{
    public override int Id => 14;
    protected override float Muzzle => 40;
    protected override string Reload => "SNIPER2";
    protected override string Bang => "SNIPER";
    protected override int Style => 0;

    protected override void Act()
    {
        Seek();
        base.Act();
    }
}

public class Uki : Tama
{
    public override int Id => 15;
    protected override int Delay => 8;
    protected override void Fire() { Sound("UKI"); Shoot<Floater>(Out(50, 26), Rot, 3); }
}

/// <summary>小さく円を描きながら漂う機雷（浮玉）。</summary>
public class Floater : Shot
{
    protected override string Sprite => "ATK15_UKI";
    protected override int Size => 26;
    protected override float Boom => 1.2f;
    protected override bool FaceVelocity => false;
    Vector2 v;
    protected override void Setup() => v = Projectile.velocity;

    protected override void Step()
    {
        Projectile.velocity = v + Util.Dir(Cnt * 10) / 2;
        Rot += v.X * 2;
    }

    // 床や天井では滑り、正面の壁に当たったときだけ爆発する
    public override bool OnTileCollide(Vector2 old) => Math.Abs(v.X) < 0.3f || Projectile.velocity.X != old.X;
}

public class Michibiki : Tama
{
    public override int Id => 16;
    protected override void Fire() { Sound("MISSILE"); Shoot<HomingMissile>(Out(45, 14), Rot, 4); }
}

/// <summary>味方を治す玉（繕・癒）。向いている方向の 120px 先に、半径 100px の効果を出す。</summary>
public abstract class SupportTama : Tama
{
    public const float Reach = 120;
    protected override int Delay => 4;
    protected void Zone(int kind) => Shoot<HealZone>(At(Reach), Rot, 0, 1, kind);
}

public class Tsukuroi : SupportTama
{
    public override int Id => 17;
    protected override void Fire() { Sound("REPAIR"); Zone(1); }
}

public class Iyashi : SupportTama
{
    public override int Id => 18;
    protected override void Fire() { Sound("HEAL"); Zone(0); }
}

public class Kabe : Tama
{
    public override int Id => 19;
    protected override bool ResetOnHurt => true;

    protected override void Act()
    {
        if (Cnt == D.Speed)
        {
            Play("shoot");
            Sound("TATE");
            Shoot<StarShield>(At(20), Rot, 0, 1, Projectile.identity);
        }
        if (Cnt > D.Speed + 300)
        {
            Cnt = 0;
            Play("stay");
        }
    }
}

public class Tobi : Tama
{
    public override int Id => 20;
    protected override int Delay => 4;
    protected override void Fire() { Sound("TOBI"); Shoot<Plane>(Out(25, 22), Rot, 1, 1, Rot); }
}

public class Sen : Tama
{
    public override int Id => 21;
    protected override int Delay => 3;
    protected override void Fire() { Sound("POI2"); Shoot<Tank>(Out(35, 30), Rot, 6, 1, Rot); }
}

public class Ki : Tama
{
    public override int Id => 22;
    protected override bool ResetOnHurt => true;

    protected override void Act()
    {
        if (Cnt >= D.Speed && Cnt % 4 == 0)
        {
            Play("shoot");
            Sound("MINIGUN");
            Shoot<MinigunBullet>(Out(66, 14), Rot, 22);
        }
        if (Cnt >= D.Speed + 200)
        {
            Sound("MINISTART");
            Cnt = 0;
        }
    }
}

public class Hen : Tama
{
    /// <summary>画面の中では消えないので、閉じた場所で増え続けないよう、1体の玉が出しておく数に上限を置く。</summary>
    const int MaxPets = 20;
    public override int Id => 23;
    protected override int Delay => 8;

    protected override void Fire()
    {
        Sound("UKI");
        if (!Mine)
            return;
        var pets = Main.projectile.Where(p => p.active && p.owner == Projectile.owner && p.ModProjectile is Creature && (int)p.ai[0] == Projectile.identity).Select(p => (Creature)p.ModProjectile).ToList();
        if (pets.Count >= MaxPets)
            pets.MaxBy(p => p.Age).Vanish();
        int id = Projectile.identity;
        switch ((int)Math.Round(Main.rand.NextDouble() * 7))
        {
            case 5: Shoot<Kaminari>(Out(25, 32), Rot, 2, 1, id); break;
            case 4: Shoot<Katai>(Out(25, 32), Rot, 2, 1, id); break;
            case 2 or 3: Shoot<Togatta>(Out(25, 20), Rot, 1, 1, id); break;
            default: Shoot<Yowai>(Out(25, 32), Rot, 3, 1, id); break;
        }
    }
}

/// <summary>2体以上を置くと、順番に結界の線で結ばれる。</summary>
public class Kai : Tama
{
    const float MaxLink = 1200;
    public override int Id => 24;
    public bool Ready => Frame <= 3 && !Jumping;

    public Kai Next()
    {
        var all = Owned(Projectile.owner).OfType<Kai>().OrderBy(k => k.Projectile.identity).ToList();
        int i = all.IndexOf(this);
        if (i < 0 || all.Count < 2 || all.Count == 2 && i == 1)
            return null;
        var next = all[(i + 1) % all.Count];
        return Vector2.Distance(next.Projectile.Center, Projectile.Center) <= MaxLink ? next : null;
    }

    protected override void Act()
    {
        if (!Mine || !Ready || Cnt % 5 != 0 || Next() is not { Ready: true } n)
            return;
        int type = ModContent.ProjectileType<Kekkai>();
        foreach (var p in Main.ActiveProjectiles)
            if (p.type == type && p.owner == Projectile.owner && (int)p.ai[0] == Projectile.identity && (int)p.ai[1] == n.Projectile.identity)
                return;
        Shoot<Kekkai>(Projectile.Center, 0, 0, 1, Projectile.identity, n.Projectile.identity);
    }
}

public class Hone : MeleeTama
{
    public override int Id => 31;
    public override float Range => 40;
    protected override string Swing => "HONE_ATTACK";
}

/// <summary>闇玉が呼ぶ骨玉。枠を使わず、20秒で消える。ai[0]=闇玉の identity, ai[1]=角度</summary>
public class HoneServant : Hone
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.sentry = false;
        Projectile.timeLeft = 60 * 20;
    }

    protected override void Setup() => Launch(Projectile.velocity.X * 2, Projectile.velocity.Y * 2);

    public override void AI()
    {
        base.AI();
        // 敵にぶつかったら、通り過ぎずにその場へ落ちる
        if (Jumping && Util.FindNPC(Projectile.Center, 16, false) != null)
            Projectile.velocity.X = 0;
    }
}

public class Geki : Tama
{
    public override int Id => 32;
    protected override void Fire() { Sound("BAZOOKA"); Shoot<Bazooka>(Out(45, 14), Rot, 5); }
}

public class Dan : Tama
{
    public override int Id => 33;
    protected override int Delay => 3;
    protected override void Fire() { Sound("POI2"); Shoot<BigBall>(Out(38, 32), Rot, 10); }
}

/// <summary>倒された玉を、枠が空いていれば復活させる。</summary>
public class Sei : Tama
{
    public override int Id => 34;
    protected override bool ResetOnHurt => true;
    bool HasRoom => TamaConfig.I.BallUnits == 0 || FortPlusTama.UsedSlots(Owner) + TamaConfig.I.BallUnits <= Owner.maxTurrets * FortPlusTama.SlotUnit;

    protected override void Act()
    {
        var dead = Owner.GetModPlayer<TamaPlayer>().Dead;
        if (Cnt > D.Speed + 5 && Mine && dead.Count > 0 && HasRoom)
        {
            Sound("HOLY");
            Play("shoot2");
            Shoot<HolyCross>(At(38), Rot, 0, 1, dead[^1], Rot);
            dead.RemoveAt(dead.Count - 1);
            Cnt = 0;
        }
        else if (Cnt >= D.Speed && Frame < 3)
            Play("shoot");
    }
}

public class Nin : Tama
{
    public override int Id => 35;
    protected override int Delay => 3;
    protected override void Fire() { Sound("SHURIKEN"); Shoot<Shuriken>(Projectile.Center, Rot, 18, 1, 0, Projectile.Center.X); }
}

public class Syou : Tama
{
    public override int Id => 36;
    protected override int Delay => 7;
    protected override void Fire() { Sound("PEN"); Shoot<FloatingBarrier>(Projectile.Center, Rot, 20); }
}

public class Hana : Tama
{
    public override int Id => 37;
    protected override void Fire() { Sound("HANABI2"); Shoot<Firework>(Out(55, 14), Rot, 10); }
}

/// <summary>敵弾に反応する玉（反・迎）。</summary>
public abstract class CounterTama : Tama
{
    protected abstract float Reach { get; }
    protected abstract float Spread { get; }
    protected override bool ResetOnHurt => true;
    protected abstract void Counter(Projectile p);

    protected override void Act()
    {
        if (Cnt >= D.Speed && Frame < 3)
            Play("shoot");
        if (Cnt > D.Speed + 5 && Util.FindShot(Projectile.Center, Reach, Rot, Spread) is { } p)
        {
            Play("shoot2");
            Counter(p);
            Cnt = 0;
        }
    }
}

public class Han : CounterTama
{
    public override int Id => 38;
    protected override float Reach => 65;
    protected override float Spread => 35;

    protected override void Counter(Projectile p)
    {
        Sound("HAN");
        Fx.Sprite("ETC38_HAN_EFFECT", At(42), rot: Rot, fade: 0.1f);
        float mul = Math.Max(1, p.damage * 2f / Math.Max(1, Projectile.damage));
        float skew = MathHelper.WrapAngle(p.rotation - p.velocity.ToRotation());
        Shoot<Reflected>(p.Center, Rot, Math.Clamp(p.velocity.Length() * 2, 12, 30), mul, p.type, skew);
        Util.KillShot(p);
    }
}

public class Push : Tama
{
    public override int Id => 39;
    protected override int Delay => 6;
    protected override void Fire() { Sound("ONPA"); Shoot<PushWave>(Out(70, 24), Rot, 20); }
}

public class Gei : CounterTama
{
    public override int Id => 40;
    protected override float Reach => 301;
    protected override float Spread => 30;

    protected override void Counter(Projectile p)
    {
        Sound("GEI");
        // 原作と同じ曲線（2次ベジエ）でビームを描く
        Vector2 a = At(45), b = At(130), c = p.Center, last = a;
        for (int i = 1; i <= 8; i++)
        {
            float t = i / 8f;
            var q = Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t);
            Fx.Line(last, q, 4, Color.Blue, 6);
            last = q;
        }
        Fx.Sprite("ETC29_GEI_HIT", c);
        Util.KillShot(p);
    }

    protected override void Act()
    {
        base.Act();
        // 命中待ちの構え（9〜11コマの繰り返し）は、すぐに当たるので6コマで終える
        if (Cnt == 6 && Frame is >= 9 and < 12)
            Play("stay");
    }
}

/// <summary>身代わり。効果は TamaPlayer.ConsumableDodge にある。</summary>
public class Nie : Tama
{
    public override int Id => 41;

    public override void OnKill(int timeLeft)
    {
        Fx.Sprite("ETC41_NIE", Projectile.Center, fade: 0.15f);
        base.OnKill(timeLeft);
    }
}

/// <summary>敵弾を自分へ引き寄せて受け止める。</summary>
public class Mato : Tama
{
    public override int Id => 42;
    protected override void Act()
    {
        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.owner != Main.myPlayer || !Util.Blockable(p))
                continue;
            var d = Projectile.Center - p.Center;
            float len = d.Length();
            if (len is > 400 or < 1)
                continue;
            float speed = p.velocity.Length();
            p.velocity = Vector2.Lerp(p.velocity, d / len * speed, 0.15f).SafeNormalize(Vector2.UnitY) * speed;
        }
    }

    protected override void OnShotHit(Projectile p)
    {
        if (Util.Blockable(p))
            Util.KillShot(p);
    }
}

public class Tui : Tama
{
    public override int Id => 43;
    protected override int Delay => 3;
    protected override void Fire() { Sound("POI2"); Shoot<Truck>(Out(35, 30), Rot, 6, 1, Rot); }
}

public class Hako : Tama
{
    const int MaxBoxes = 3;
    public override int Id => 44;
    protected override int Delay => 4;

    protected override void Act()
    {
        if (Cnt == D.Speed && (Boxes() >= MaxBoxes || Util.Solid(At(38)) || Wall.Overlaps(new Rectangle((int)At(38).X, (int)At(38).Y, 1, 1))))
            Cnt = D.Speed - 1;
        base.Act();
    }

    int Boxes()
    {
        int n = 0;
        foreach (var p in Main.ActiveProjectiles)
            if (p.owner == Projectile.owner && p.ModProjectile is Box && (int)p.ai[0] == Projectile.identity)
                n++;
        return n;
    }

    protected override void Fire() { Sound("POKO"); Shoot<Box>(At(38), Rot, 0, 1, Projectile.identity); }
}

public class Yami : Tama
{
    const int MaxBones = 4;
    public override int Id => 45;
    protected override int Delay => 4;

    protected override void Fire()
    {
        Sound("HONE_YARARE");
        int n = Owned(Projectile.owner).Count(t => t is HoneServant && (int)t.Projectile.ai[0] == Projectile.identity);
        if (n >= MaxBones)
            return;
        var p = Shoot<HoneServant>(Projectile.Center, Rot, 20, 1, Projectile.identity, Rot);
        if (p != null)
            p.originalDamage = Projectile.originalDamage;
    }
}

public class Senkai : Tama
{
    public override int Id => 46;
    protected override int Delay => 4;
    protected override void Fire() { Sound("HERI"); Shoot<Heli>(Out(25, 22), Rot, 1, 1, Rot); }
}

/// <summary>号令で、近くにいて敵から離れている玉を、自分の向いているほうへ跳ばせる。敵がいないときは動かさない。</summary>
public class Sai : Tama
{
    public override int Id => 47;
    protected override string Anim => "attack";
    protected override int Delay => 5;

    protected override void Fire()
    {
        Sound("TAIKO");
        if (Util.FindNPC(Projectile.Center, 1000, false) == null)
            return;
        float xs = MathF.Cos(MathHelper.ToRadians(Rot)) * 4;
        float ys = Math.Min(-2 + MathF.Sin(MathHelper.ToRadians(Rot)) * 4, -2);
        foreach (var t in Owned(Projectile.owner))
            if (t is not (Kai or Nie or Wall) && t.Resting && Vector2.Distance(t.Projectile.Center, Projectile.Center) < 500 && Util.FindNPC(t.Projectile.Center, t.Range, false) == null)
                t.Launch(xs, ys);
    }
}

public class Ki48 : MeleeTama
{
    public override int Id => 48;
    public override float Range => 74;
    protected override string Swing => "KNIGHT_SWORD";

    protected override void Act()
    {
        if (Frame < 10)
            ShieldFront(17, 50, 24);
        base.Act();
    }
}

public class Kaku : Tama
{
    public override int Id => 49;
    protected override int Delay => 4;
    protected override void Fire() { Sound("KAKU"); Shoot<Nuke>(At(15), Rot, 1); }
}

public class Sya : InstantTama
{
    public override int Id => 50;
    protected override float Muzzle => 70;
    protected override string Reload => "SHA2";
    protected override string Bang => "SHA";
    protected override int Style => 2;
}

public class Hoshi : Tama
{
    public override int Id => 51;

    protected override void Act()
    {
        int c = Cnt - D.Speed;
        if (c == 0)
            Play("beam");
        else if (c == 1)
        {
            Sound("STAR");
            Shoot<StarAim>(At(28), Rot, 0, 1, Projectile.identity);
        }
        else if (c >= 32)
        {
            Play("stay");
            Cnt = 0;
        }
    }
}

public class Kon : Tama
{
    public override int Id => 52;
    protected override void Fire() { Sound("CONTAINER"); Shoot<Container>(At(15), Rot, 1); }
}

public class Kan : Tama
{
    public override int Id => 53;
    protected override int Delay => 7;
    protected override void Fire() { Sound("PHOTON"); Shoot<Piercer>(At(90), Rot, 40); }
}

public class Sa : Tama
{
    public override int Id => 54;
    protected override string Anim => "beam";
    protected override int Delay => 4;
    protected override void Fire() { Sound("SLASER"); Shoot<SearchLaser>(At(20), Rot, 15); }
}
