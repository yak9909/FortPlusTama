using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FortPlusTama;

/// <summary>
/// 要塞壁。宙に浮いたまま動かず、敵弾を止める。味方の弾は通り抜ける。
/// 上に乗れるが、下と横からは通り抜けられる（Terraria のプラットフォームと同じ）。
/// ひび割れは5段階で、壊れると破片の絵（6コマ目から）を出して消える。
/// </summary>
public abstract class Wall : Tama
{
    public const int Size = 32;
    /// <summary>足が上面からこの範囲にあれば、乗っているとみなす。</summary>
    const float Foot = 4;

    /// <summary>今ある壁。tick ごとに集め直す（WallSystem）。</summary>
    public static readonly List<Wall> All = new();

    protected virtual string HitSound => "POKO";
    /// <summary>壊れ始めのコマ。</summary>
    protected virtual int Broken => 6;
    int contact;

    public Rectangle Box => new((int)MathF.Round(Projectile.Center.X) - Size / 2, (int)MathF.Round(Projectile.Center.Y) - Size / 2, Size, Size);
    float Top => Projectile.Center.Y - Size / 2;

    /// <summary>上に載った玉の向きに加える角度（スイング要塞壁）。</summary>
    public virtual float Swing => 0;
    /// <summary>上に載った玉を、1コマごとに変える。</summary>
    public virtual void Carry(Tama t) { }

    /// <summary>並べやすいように、タイルの格子に合わせる。</summary>
    public static Vector2 Snap(Vector2 p) => new(MathF.Round(p.X / 16) * 16, MathF.Round(p.Y / 16) * 16);

    /// <summary>足元か中心が壁の中にある玉を、原作と同じく壁の上まで押し上げた位置。</summary>
    public static Vector2 Lift(Vector2 p)
    {
        for (int i = 0; i < 100; i++)
        {
            var hit = All.Find(w => w.Projectile.active && (w.Box.Contains((int)p.X, (int)p.Y + 14) || w.Box.Contains((int)p.X, (int)p.Y)));
            if (hit == null)
                break;
            p.Y = hit.Top - 15;
        }
        return p;
    }

    public static bool Overlaps(Rectangle r, Wall except = null)
    {
        foreach (var w in All)
            if (w != except && w.Projectile.active && w.Box.Intersects(r))
                return true;
        return false;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.width = Projectile.height = Size;
        Projectile.tileCollide = false;
    }

    public override void AI()
    {
        if (!init)
        {
            init = true;
            Number();
            Hp = D.Hp;
            Projectile.ai[0] = Projectile.Center.Y;
            if (!All.Contains(this))
                All.Add(this);
            // 玉に重ねて置いたら、玉を上へ押し上げる
            foreach (var t in Owned(Projectile.owner))
                if (t is not Wall)
                    t.Projectile.Center = Lift(t.Projectile.Center);
        }
        Projectile.velocity = Vector2.Zero;
        Cnt++;
        Move();
        Block();
        Frame = 1 + Math.Clamp((D.Hp - Hp) * 5 / D.Hp, 0, Broken - 2);
    }

    protected virtual void Move() { }

    /// <summary>敵弾を止め、触れている敵や消せない攻撃から傷を受ける。</summary>
    void Block()
    {
        if (contact > 0)
            contact--;
        var box = Box;
        int hits = 0;
        foreach (var p in Main.ActiveProjectiles)
        {
            if (!p.hostile || p.friendly || p.damage <= 0 || !p.Colliding(p.Hitbox, box))
                continue;
            if (Util.Blockable(p))
            {
                Util.KillShot(p);
                hits++;
            }
            else if (contact == 0)
            {
                hits++;
                contact = 30;
            }
        }
        var near = box;
        near.Inflate(3, 3);
        if (contact == 0)
            foreach (var n in Main.ActiveNPCs)
                if (!n.friendly && n.damage > 0 && !n.dontTakeDamage && n.Hitbox.Intersects(near))
                {
                    hits++;
                    contact = 30;
                    break;
                }
        if (hits == 0 || !Mine || !TamaConfig.I.BallsTakeDamage)
            return;
        Hp -= hits;
        Projectile.netUpdate = true;
        if (Hp <= 0)
            Projectile.Kill();
        else
            Flinch();
    }

    protected override void Flinch() => Sound(HitSound);

    public void Repair()
    {
        if (Hp >= D.Hp)
            return;
        Hp = Math.Min(Hp + 5, D.Hp);
        Fx.Sprite("ETC17_REPAIR_ICON", Projectile.Center, vel: new(0, -2), frames: 12);
        if (Mine)
            Projectile.netUpdate = true;
    }

    protected override void Fell()
    {
        Fx.Break(S.Name, Projectile.Center, Broken);
        Sound("KUDAKE");
    }

    protected override void Draw(Color light) => S.Draw(Projectile.Center, Frame, 0, false, Vector2.One, Color.Lerp(light, Color.White, 0.35f));

    // ---- 足場 ----

    /// <summary>落ちてくるもの、乗っているものを上面で支える。支えた壁を返す。</summary>
    public static Wall Support(Entity e)
    {
        if (e.velocity.Y < 0)
            return null;
        Wall best = null;
        foreach (var w in All)
        {
            if (!w.Projectile.active || e.position.X + e.width <= w.Box.Left || e.position.X >= w.Box.Right)
                continue;
            float gap = w.Top - (e.position.Y + e.height);
            // 上面の少し下から、この tick で届く所まで。エレベータが下がるときに離れないよう、1px は余分に見る
            if (gap >= -Foot && gap <= e.velocity.Y + 1 && (best == null || w.Top < best.Top))
                best = w;
        }
        if (best == null)
            return null;
        e.position.Y = best.Top - e.height;
        e.velocity.Y = 0;
        return best;
    }

    /// <summary>横から壁にぶつかるなら、手前で止める。原作と同じく、跳んでいる玉だけに使う。</summary>
    public static bool Side(Entity e)
    {
        foreach (var w in All)
        {
            var b = w.Box;
            if (!w.Projectile.active || e.position.Y + e.height <= b.Top + Foot || e.position.Y >= b.Bottom)
                continue;
            float right = b.Left - (e.position.X + e.width), left = e.position.X - b.Right;
            if (e.velocity.X > 0 && right >= -Foot && right < e.velocity.X || e.velocity.X < 0 && left >= -Foot && left < -e.velocity.X)
            {
                e.velocity.X = 0;
                return true;
            }
        }
        return false;
    }
}

public class WoodWall : Wall
{
    public override int Id => 25;
}

public class StoneWall : Wall
{
    public override int Id => 26;
}

public class PaperWall : Wall
{
    public override int Id => 27;
    protected override int Broken => 2;
}

public class IronWall : Wall
{
    public override int Id => 28;
    protected override string HitSound => "METAL";
}

/// <summary>
/// 上に載った玉の向きを、左右に振り続ける。原作は 1コマ2度で、広は40コマ、狭は16コマごとに向きを変える。
/// 途中で載せても、決めた向きが振れの中心になるよう、壁の時刻から角度を求める。
/// </summary>
public abstract class SwingWall : Wall
{
    protected abstract int Leg { get; }
    protected abstract int Sign { get; }

    public override float Swing
    {
        get
        {
            int q = Cnt / 2 % (Leg * 2);
            return Sign * 2 * (q < Leg / 2 ? q : q < Leg * 3 / 2 ? Leg - q : q - Leg * 2);
        }
    }
}

public class SwingWide : SwingWall
{
    public override int Id => 57;
    protected override int Leg => 40;
    protected override int Sign => -1;
}

public class SwingNarrow : SwingWall
{
    public override int Id => 58;
    protected override int Leg => 16;
    protected override int Sign => 1;
}

/// <summary>上に載った玉を、敵のほうへ1コマに1度ずつ向ける。</summary>
public class TargetWall : Wall
{
    public override int Id => 59;
    public override void Carry(Tama t) => t.Seek();
}

/// <summary>置いた所から上へ 12 ブロックまでを、原作と同じ速さ（1コマ 1px）で往復する。ぶつかると折り返す。</summary>
public class Elevator : Wall
{
    public const float Travel = 12 * 16;
    /// <summary>乗っているものが天井に挟まれないための、上の空き。</summary>
    const int Head = 44;
    int dir = -1;

    public override int Id => 60;

    protected override void Move()
    {
        float y = Projectile.Center.Y + dir * 0.5f;
        bool turn = dir < 0
            ? y < Projectile.ai[0] - Travel || Hits((int)y - Size / 2 - Head, Head)
            : y > Projectile.ai[0] || Hits((int)MathF.Ceiling(y) + Size / 2 - 1, 1);
        if (turn)
            dir = -dir;
        else
            Projectile.Center = new Vector2(Projectile.Center.X, y);
    }

    bool Hits(int top, int height)
    {
        var r = new Rectangle((int)Projectile.Center.X - Size / 2 + 1, top, Size - 2, height);
        return Collision.SolidCollision(r.TopLeft(), r.Width, r.Height) || Overlaps(r, this);
    }

    public override void SendExtraAI(System.IO.BinaryWriter w)
    {
        base.SendExtraAI(w);
        w.Write((sbyte)dir);
    }

    public override void ReceiveExtraAI(System.IO.BinaryReader r)
    {
        base.ReceiveExtraAI(r);
        dir = r.ReadSByte();
    }
}

public class WallSystem : ModSystem
{
    public override void PreUpdatePlayers()
    {
        Wall.All.Clear();
        foreach (var p in Main.ActiveProjectiles)
            if (p.ModProjectile is Wall w)
                Wall.All.Add(w);
    }

    public override void ClearWorld() => Wall.All.Clear();
}

/// <summary>敵や町の住人も、プラットフォームと同じように上に立てる。狙う相手が下にいる敵は、すり抜けて降りる。</summary>
public class WallNPC : GlobalNPC
{
    public override void PostAI(NPC npc)
    {
        if (Wall.All.Count == 0 || npc.noGravity || npc.noTileCollide)
            return;
        if (!npc.friendly && npc.HasPlayerTarget && Main.player[npc.target].position.Y > npc.Bottom.Y)
            return;
        Wall.Support(npc);
    }
}

public class WallPlayer : ModPlayer
{
    /// <summary>壁の上に立つ。下を押している間は、足場と同じように降りられる。</summary>
    public override void PreUpdateMovement()
    {
        if (Wall.All.Count == 0 || Player.controlDown || Player.gravDir < 0 || Player.grappling[0] >= 0)
            return;
        if (Wall.Support(Player) != null)
            Player.fallStart = (int)(Player.position.Y / 16);
    }
}
