using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;

namespace FortPlusTama;

/// <summary>
/// 原作と同じコピー。Ctrl を押しながら自分の玉や要塞壁を掴み、離した所に同じ種類・同じ向きで置く。
/// </summary>
public static class Copy
{
    const int Mana = 5;

    /// <summary>持っている物の番号。0 なら何も持っていない。</summary>
    public static int Id { get; private set; }
    public static float Rot { get; private set; }
    /// <summary>ボタンが離された。置く処理は、カーソルのワールド座標が正しいプレイヤーの更新で行う。</summary>
    public static bool Release;

    static bool smart;

    static bool Ctrl => Main.keyState.PressingControl();

    /// <summary>Ctrl を押しているときに、カーソルの下にある自分の玉か要塞壁。</summary>
    public static Tama Target(Player player) => !Ctrl ? null : Tama.Owned(player.whoAmI)
        .Where(t => t is not HoneServant && !t.Aiming && Unlock.Has(t.Id) && t.Projectile.Hitbox.Contains(Main.MouseWorld.ToPoint()))
        .MinBy(t => (t is Wall ? 1000 : 0) + Vector2.Distance(t.Projectile.Center, Main.MouseWorld)); // 重なっていたら玉が先

    /// <summary>マナは掴んだときに払い、やめたら返す（原作の値段と同じ扱い）。離したときに置けないことがないようにするため。</summary>
    public static void Begin(Tama t)
    {
        if (!Main.LocalPlayer.CheckMana(Mana, true))
        {
            Snd.Play("POI");
            return;
        }
        (Id, Rot) = (t.Id, t.Projectile.ai[1]);
        Release = false;
        Snd.Play("BUY");
    }

    public static void Clear()
    {
        Id = 0;
        Release = false;
    }

    public static void Cancel()
    {
        Clear();
        Main.LocalPlayer.statMana = System.Math.Min(Main.LocalPlayer.statMana + Mana, Main.LocalPlayer.statManaMax2);
        Snd.Play("BUY");
    }

    /// <summary>置く場所。地形に埋まるときは、4ブロックまで上へ押し上げる。</summary>
    public static Vector2 Spot(Player player)
    {
        var pos = TamaItem.Spot(player, Id);
        int step = TamaData.IsWall(Id) ? 16 : 2;
        for (int up = 0; up <= 64; up += step)
            if (TamaItem.Free(pos - new Vector2(0, up)))
                return pos - new Vector2(0, up);
        return pos;
    }

    public static void Update(Player player)
    {
        // Ctrl は自動カーソルの切り替えも兼ねるので、コピーで押した分は元に戻す
        if (Id > 0)
            Main.SmartCursorWanted_Mouse = smart;
        else if (!Ctrl)
            smart = Main.SmartCursorWanted_Mouse;
        if (Id == 0 || !Release)
            return;
        int id = Id;
        var pos = Spot(player);
        if (!TamaItem.Free(pos))
        {
            Cancel();
            return;
        }
        Clear();
        TamaItem.Summon(player, player.GetSource_ItemUse(player.HeldItem), pos, DesignMenu.Ball(id).Type, Rot);
        Snd.Play("CLICK");
    }
}
