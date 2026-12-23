using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;

namespace FortPlusTama;

/// <summary>
/// 原作の編集画面と同じ「置く → 向きを決める → 決定」の手順。自分が置いた玉だけを扱う。
/// 置いた玉はマウスのほうを向き、もう一度クリックすると決まる。Shift を押している間は 45 度刻み。
/// </summary>
public static class Aim
{
    /// <summary>玉からこれより近いクリックでは決めない（原作の値）。</summary>
    const float Near = 20;
    const float Grab = 15;

    static Tama ball;
    static float dist;
    /// <summary>置いたクリックが離された。それまでは決めない（壁の上へ押し上げられた玉は、カーソルから離れているため）。</summary>
    public static bool Armed;

    /// <summary>向きを決めている途中の玉。なければ null。</summary>
    public static Tama Ball => ball is { Aiming: true } b && b.Projectile.active && b.Projectile.ModProjectile == b ? b : null;

    public static void Begin(Tama t)
    {
        if (t is Wall) // 要塞壁には向きがない
            return;
        ball = t;
        dist = 0;
        Armed = false;
        t.SetAiming(true);
    }

    /// <summary>カーソルの下にある自分の玉。クリックすると向きを決め直せる。要塞壁（id）を持っているときは、重ねて置けるよう対象にしない。</summary>
    public static Tama Under(Player player, int id) => TamaData.IsWall(id) ? null : Tama.Owned(player.whoAmI)
        .Where(t => t is not (HoneServant or Wall) && Vector2.Distance(t.Projectile.Center, Main.MouseWorld) < Grab)
        .MinBy(t => Vector2.Distance(t.Projectile.Center, Main.MouseWorld));

    /// <summary>玉をマウスのほうへ向ける。</summary>
    public static void Follow()
    {
        if (Ball is not { } b)
            return;
        var d = Main.MouseWorld - b.Projectile.Center;
        dist = d.Length();
        if (dist < 4)
            return;
        float rot = MathF.Round(Util.Deg(d));
        if (Main.keyState.PressingShift())
            rot = 45 * MathF.Round(rot / 45);
        b.Rot = Util.Norm(rot);
    }

    /// <summary>クリックで決める。玉に近すぎるときは何もしない。</summary>
    public static void Click()
    {
        if (dist <= Near || !Armed)
            return;
        Snd.Play("CLICK");
        Finish();
    }

    /// <summary>今の向きのまま決める。</summary>
    public static void Finish()
    {
        Ball?.SetAiming(false);
        ball = null;
    }

    /// <summary>置くのをやめて片付ける。</summary>
    public static void Cancel()
    {
        Ball?.Recall();
        ball = null;
        Snd.Play("BUY");
    }

    public static void Clear() => ball = null;
}
