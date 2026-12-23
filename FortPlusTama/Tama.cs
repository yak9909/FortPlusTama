using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FortPlusTama;

/// <summary>
/// 玉の共通処理。原作は 30fps なので、2 tick に 1 回 Step を呼び、数値は原作のまま使う。
/// 座標と速度の単位も原作と同じ 1px。速度だけは毎 tick 動かすために半分にする。
/// 向きは置くときに決める。変わるのは狙玉と、スイング・ターゲッティング要塞壁の上だけ。ai[1]=決めた角度, ai[2]=1 なら向きを決めている途中
/// </summary>
public abstract class Tama : ModProjectile
{
    public abstract int Id { get; }
    protected virtual string Anim => "shoot";
    /// <summary>構えてから撃つまでのコマ数。</summary>
    protected virtual int Delay => 0;
    /// <summary>攻撃を受けると攻撃の準備がやり直しになる玉。</summary>
    protected virtual bool ResetOnHurt => false;
    protected virtual void Fire() { }
    /// <summary>攻撃の届く距離の目安。これより近くに敵がいない玉を、采玉が動かす。</summary>
    public virtual float Range => 600;

    public TamaData D => TamaData.Get(Id);
    protected Spr S => Sprites.Unit(Id);
    protected Player Owner => Main.player[Projectile.owner];
    protected bool Mine => Main.myPlayer == Projectile.owner;

    public int Hp;
    public int Frame = 1;
    public int Cnt;
    public float Rot;
    public bool Jumping;
    /// <summary>地面で止まっている。</summary>
    public bool Resting => !Jumping && !Aiming && Math.Abs(Projectile.velocity.Y) < 0.5f;
    /// <summary>置いた直後で、持ち主が向きを決めている。その間は攻撃しない。</summary>
    public bool Aiming => Projectile.ai[2] == 1;
    protected bool init;
    bool grounded, recalled;
    int tick, hurtCd;
    /// <summary>乗っている要塞壁。</summary>
    Wall under;

    public override string Texture => "FortPlusTama/Assets/Icons/" + Sprites.Unit(Id).Name;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 200;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 30;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.sentry = true;
        Projectile.timeLeft = Projectile.SentryLifeTime;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
    }

    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        fallThrough = false;
        return true;
    }

    public override bool OnTileCollide(Vector2 old)
    {
        if (old.Y > 0 && Projectile.velocity.Y < old.Y)
        {
            grounded = true;
            Jumping = false;
        }
        return false;
    }

    public static bool FacesRight(float rot) => rot < 90 || rot > 270;

    public static IEnumerable<Tama> Owned(int owner)
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
            if (Main.projectile[i] is { active: true } p && p.owner == owner && p.ModProjectile is Tama t)
                yield return t;
    }

    public static Tama Find(int owner, float identity)
    {
        foreach (var t in Owned(owner))
            if (t.Projectile.identity == (int)identity)
                return t;
        return null;
    }

    /// <summary>原作と同じ位置から出す。地形に埋まるか、壁の向こうになるときだけ、玉の位置から出す。</summary>
    protected Vector2 Out(float dist, int size)
    {
        var p = At(dist);
        bool free = !Collision.SolidCollision(p - new Vector2(size / 2), size, size) && Collision.CanHitLine(Projectile.Center, 1, 1, p, 1, 1);
        return free ? p : Projectile.Center - new Vector2(0, size >= 20 ? 8 : 0);
    }

    public Vector2 At(float dist) => Projectile.Center + Util.Dir(Rot) * dist;

    protected void Play(string label) => Frame = S.Label(label);
    protected void Sound(string name) => Snd.Play(name, Projectile.Center);

    /// <summary>弾を出す。speed は原作の値（px / 原作1コマ）。</summary>
    protected Projectile Shoot<T>(Vector2 pos, float deg, float speed, float mul = 1, float a0 = 0, float a1 = 0, float a2 = 0) where T : ModProjectile
    {
        if (!Mine)
            return null;
        int dmg = Math.Max(1, (int)(Projectile.damage * mul * TamaConfig.I.DamageMultiplier));
        return Projectile.NewProjectileDirect(Projectile.GetSource_FromAI(), pos, Util.Dir(deg) * speed / 2, ModContent.ProjectileType<T>(), dmg, Projectile.knockBack, Projectile.owner, a0, a1, a2);
    }

    public override void AI()
    {
        if (!init)
        {
            init = true;
            Number();
            Hp = D.Hp;
            Rot = Projectile.ai[1];
            Setup();
        }
        if (grounded && !Jumping)
            Projectile.velocity.X *= 0.7f;
        Projectile.velocity.Y = Math.Min(Projectile.velocity.Y + (Jumping ? 0.08f : 0.25f), 12);
        under = Wall.Support(Projectile);
        if (under != null)
            Jumping = false;
        else if (Jumping)
            Wall.Side(Projectile);
        CheckHurt();
        if (Projectile.active && ++tick % 2 == 0)
            Step();
        grounded = under != null;
    }

    protected virtual void Setup() { }

    void Step()
    {
        Frame = S.Next(Frame);
        if (Jumping)
        {
            Play("jump");
            return;
        }
        if (Aiming)
            return;
        Cnt++;
        under?.Carry(this);
        Rot = Util.Norm(Projectile.ai[1] + (under?.Swing ?? 0));
        Act();
    }

    /// <summary>見えている敵のほうへ、1度だけ向きを変える。</summary>
    public void Seek()
    {
        if (Util.FindNPC(Projectile.Center, 1300, true, Owner) is not { } n)
            return;
        float d = Math.Clamp(Util.Diff(Rot, Util.Deg(n.Center - Projectile.Center)), -1, 1);
        Projectile.ai[1] = Util.Norm(Projectile.ai[1] + d);
        Rot = Util.Norm(Rot + d);
    }

    /// <summary>向きを決め始める・決め終える。</summary>
    public void SetAiming(bool on)
    {
        Projectile.ai[1] = Rot;
        Projectile.ai[2] = on ? 1 : 0;
        Projectile.netUpdate = true;
    }

    /// <summary>多くの玉に共通する「構える → Delay コマ後に撃つ」の流れ。</summary>
    protected virtual void Act()
    {
        if (D.Speed <= 0)
            return;
        if (Cnt == D.Speed)
            Play(Anim);
        if (Cnt >= D.Speed + Delay)
        {
            Cnt = 0;
            Fire();
        }
    }

    void CheckHurt()
    {
        if (hurtCd > 0)
            hurtCd--;
        if (!Mine || hurtCd > 0 || !TamaConfig.I.BallsTakeDamage)
            return;
        var box = Projectile.Hitbox;
        foreach (var n in Main.ActiveNPCs)
            if (!n.friendly && n.damage > 0 && !n.dontTakeDamage && n.Hitbox.Intersects(box))
            {
                Hurt();
                return;
            }
        foreach (var p in Main.ActiveProjectiles)
            if (p.hostile && !p.friendly && p.damage > 0 && p.Colliding(p.Hitbox, box))
            {
                OnShotHit(p);
                Hurt();
                return;
            }
    }

    protected virtual void OnShotHit(Projectile p) { }

    void Hurt()
    {
        hurtCd = 30;
        Hp--;
        Projectile.netUpdate = true;
        if (Hp <= 0)
            Die();
        else
            Flinch();
    }

    protected virtual void Flinch()
    {
        Play("itai");
        Sound("POKO");
        if (ResetOnHurt)
            Cnt = 0;
    }

    public void Die()
    {
        if (Mine && Projectile.sentry)
            Owner.GetModPlayer<TamaPlayer>().Fallen(Type);
        Projectile.Kill();
    }

    /// <summary>持ち主が片付ける。倒されたときと違い、原作の売却と同じく音だけで消える。</summary>
    public void Recall()
    {
        recalled = true;
        Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (!recalled)
            Fell();
    }

    /// <summary>倒されたときの演出。</summary>
    protected virtual void Fell()
    {
        Fx.Down(Id, Projectile.Center, Rot);
        Sound(Id == 31 ? "HONE_YARARE" : "YARARE" + Main.rand.Next(1, 4));
    }

    public void Heal(int amount)
    {
        if (Hp >= D.Hp)
            return;
        Hp = Math.Min(Hp + amount, D.Hp);
        Fx.Sprite("ETC16_HEAL_ICON", Projectile.Center, vel: new(0, -2), frames: 12);
        if (Mine)
            Projectile.netUpdate = true;
    }

    /// <summary>采玉の号令などで跳ぶ。速度は原作の値。</summary>
    public void Launch(float xs, float ys)
    {
        Jumping = true;
        Projectile.velocity = new Vector2(xs, ys) / 2;
        Play("jump");
        if (Mine)
            Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write((short)Hp);
        w.Write((short)Cnt);
        w.Write(Rot);
        w.Write(Jumping);
        w.Write(init);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        int hp = r.ReadInt16();
        Cnt = r.ReadInt16();
        float rot = r.ReadSingle();
        Jumping = r.ReadBoolean();
        if (!r.ReadBoolean())
            return;
        if (init && hp < Hp)
            Flinch();
        if (!init)
            Number();
        Hp = hp;
        Rot = rot;
        init = true;
    }

    static int placed;
    /// <summary>自動テストで、描いた順番を確かめるための記録。</summary>
    public static List<string> DrawLog;
    /// <summary>置いた順番。まだ動いていないものは、最も新しいとみなす。</summary>
    int order = int.MaxValue;
    protected void Number() => order = ++placed;

    /// <summary>
    /// 原作と同じ順（要塞壁 → 玉 → 弾）で描く。壁どうし・玉どうしは、後に置いたものほど手前。
    /// ゲームに任せると空いている番号の順になるので、ここでまとめて描き、個別の描画（PreDraw）では何もしない。
    /// </summary>
    public static void DrawAll()
    {
        var view = new Rectangle((int)Main.screenPosition.X - 200, (int)Main.screenPosition.Y - 200, Main.screenWidth + 400, Main.screenHeight + 400);
        var list = new List<Tama>();
        foreach (var p in Main.ActiveProjectiles)
            if (p.ModProjectile is Tama t && view.Contains(p.Center.ToPoint()))
                list.Add(t);
        if (list.Count == 0)
            return;
        list.Sort((a, b) => (a is Wall ? 0 : 1, a.order, a.Projectile.whoAmI).CompareTo((b is Wall ? 0 : 1, b.order, b.Projectile.whoAmI)));
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        DrawLog?.AddRange(list.ConvertAll(t => t.Name));
        foreach (var t in list)
            t.Draw(Lighting.GetColor(t.Projectile.Center.ToTileCoordinates()));
        Main.spriteBatch.End();
    }

    public override bool PreDraw(ref Color light) => false;

    protected virtual void Draw(Color light)
    {
        bool right = FacesRight(Rot);
        S.Draw(Projectile.Center, Frame, right ? Rot : Rot - 180, !right, Vector2.One, Color.Lerp(light, Color.White, 0.35f));
        if (init && Hp < D.Hp)
        {
            var a = Projectile.Center + new Vector2(-14, 24);
            Fx.DrawLine(a, a + new Vector2(28, 0), 4, Color.Black * 0.7f);
            Fx.DrawLine(a, a + new Vector2(28f * Hp / D.Hp, 0), 4, Color.LimeGreen);
        }
    }

    /// <summary>構えた盾が、正面の敵弾を消す（原作の h_shield）。</summary>
    protected void ShieldFront(float near, float far, float half)
    {
        foreach (var p in Main.ActiveProjectiles)
        {
            if (!Util.Blockable(p))
                continue;
            var d = (p.Center - Projectile.Center).RotatedBy(-MathHelper.ToRadians(Rot));
            float r = Math.Max(p.width, p.height) / 2f;
            if (d.X > near - r && d.X < far + r && Math.Abs(d.Y) < half + r)
            {
                Fx.Sprite("ETC03_KUDAKE", p.Center);
                Sound("METAL");
                Util.KillShot(p);
            }
        }
    }
}
