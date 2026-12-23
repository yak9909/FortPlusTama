// analysis/tools/build_data.py が生成。手で編集しない。
using System.Collections.Generic;
namespace FortPlusTama;

/// <summary>玉の性能。HP・攻撃間隔（原作コマ）・価格・技術レベルは原作の値。</summary>
public record TamaData(int Id, int Hp, int Speed, int Cost, int Tech, int Damage, float Knockback)
{
    static readonly Dictionary<int, TamaData> all = new()
    {
        [1] = new(1, 10, 30, 30, 0, 8, 2), // 弓玉
        [2] = new(2, 10, 60, 70, 0, 5, 1), // 銃玉
        [3] = new(3, 30, 10, 30, 0, 4, 4), // 剣玉
        [4] = new(4, 30, 0, 60, 0, 1, 0), // 盾玉
        [5] = new(5, 10, 80, 50, 0, 18, 5), // 爆玉
        [6] = new(6, 10, 150, 200, 0, 9, 0), // 魔玉
        [7] = new(7, 10, 30, 30, 0, 10, 3), // 弩玉
        [8] = new(8, 30, 15, 30, 0, 6, 3), // 槍玉
        [9] = new(9, 10, 120, 70, 2, 24, 6), // 砲玉
        [10] = new(10, 30, 20, 30, 3, 7, 4), // 薙玉
        [11] = new(11, 10, 50, 70, 6, 22, 2), // 跳玉
        [12] = new(12, 10, 120, 70, 1, 14, 2), // 裂玉
        [13] = new(13, 10, 50, 50, 1, 6, 3), // 散玉
        [14] = new(14, 10, 100, 70, 11, 150, 6), // 狙玉
        [15] = new(15, 10, 150, 70, 2, 38, 5), // 浮玉
        [16] = new(16, 10, 180, 80, 12, 110, 5), // 導玉
        [17] = new(17, 10, 150, 100, 5, 1, 0), // 繕玉
        [18] = new(18, 10, 150, 100, 5, 1, 0), // 癒玉
        [19] = new(19, 20, 60, 150, 12, 1, 0), // 壁玉
        [20] = new(20, 10, 300, 150, 10, 45, 4), // 飛玉
        [21] = new(21, 10, 300, 150, 14, 90, 5), // 戦玉
        [22] = new(22, 10, 200, 200, 15, 34, 1), // 機玉
        [23] = new(23, 10, 100, 100, 13, 30, 3), // 変玉
        [24] = new(24, 20, 0, 90, 15, 70, 1), // 界玉
        [31] = new(31, 10, 30, 10, 0, 5, 3), // 骨玉
        [32] = new(32, 10, 120, 70, 2, 28, 6), // 撃玉
        [33] = new(33, 10, 70, 60, 6, 24, 6), // 弾玉
        [34] = new(34, 10, 300, 200, 8, 1, 0), // 聖玉
        [35] = new(35, 10, 70, 70, 6, 28, 2), // 忍玉
        [36] = new(36, 10, 160, 60, 10, 20, 2), // 障玉
        [37] = new(37, 10, 120, 70, 1, 7, 2), // 花玉
        [38] = new(38, 15, 20, 60, 3, 30, 4), // 反玉
        [39] = new(39, 10, 80, 60, 4, 14, 10), // 押玉
        [40] = new(40, 15, 40, 60, 3, 1, 0), // 迎玉
        [41] = new(41, 30, 0, 150, 8, 1, 0), // 贄玉
        [42] = new(42, 30, 0, 50, 13, 1, 0), // 的玉
        [43] = new(43, 10, 300, 150, 14, 55, 5), // 墜玉
        [44] = new(44, 15, 200, 70, 7, 15, 2), // 箱玉
        [45] = new(45, 10, 200, 150, 15, 80, 3), // 闇玉
        [46] = new(46, 10, 300, 150, 10, 36, 2), // 旋玉
        [47] = new(47, 15, 200, 20, 11, 1, 0), // 采玉
        [48] = new(48, 50, 7, 150, 9, 18, 5), // 騎玉
        [49] = new(49, 10, 350, 200, 14, 900, 10), // 核玉
        [50] = new(50, 10, 70, 100, 14, 170, 7), // 射玉
        [51] = new(51, 10, 250, 200, 15, 130, 2), // 星玉
        [52] = new(52, 10, 200, 200, 12, 75, 4), // 梱玉
        [53] = new(53, 10, 170, 150, 11, 130, 3), // 貫玉
        [54] = new(54, 10, 100, 200, 13, 95, 3), // 査玉
        [25] = new(25, 35, 0, 15, 0, 1, 0), // 木の要塞壁
        [26] = new(26, 75, 0, 40, 0, 1, 0), // 石の要塞壁
        [27] = new(27, 1, 0, 5, 0, 1, 0), // 紙の要塞壁
        [28] = new(28, 150, 0, 100, 8, 1, 0), // 鉄の要塞壁
        [57] = new(57, 35, 0, 80, 7, 1, 0), // スイング要塞壁（広）
        [58] = new(58, 35, 0, 80, 7, 1, 0), // スイング要塞壁（狭）
        [59] = new(59, 50, 0, 200, 13, 1, 0), // ターゲッティング要塞壁
        [60] = new(60, 75, 0, 60, 5, 1, 0), // エレベータ要塞壁
    };

    public static TamaData Get(int id) => all[id];

    /// <summary>原作の編集画面での並び。6つずつで1つのタブ。0 は空き。</summary>
    public static readonly int[] Order = { 31, 3, 8, 10, 48, 47, 1, 7, 2, 33, 11, 35, 13, 12, 37, 39, 14, 50, 5, 9, 15, 16, 32, 49, 20, 21, 46, 43, 23, 45, 6, 51, 54, 53, 22, 52, 4, 19, 24, 38, 40, 42, 44, 36, 41, 34, 17, 18, 25, 26, 27, 28, 0, 0, 58, 57, 59, 60, 0, 0 };

    /// <summary>空きを除いた全種類。</summary>
    public static readonly int[] All = System.Array.FindAll(Order, i => i > 0);

    /// <summary>要塞壁の番号か（25〜30、55〜60）。</summary>
    public static bool IsWall(int id) => id is >= 25 and <= 30 or >= 55;
}

public class YumiItem : TamaItem<Yumi> { }
public class GunItem : TamaItem<Gun> { }
public class KenItem : TamaItem<Ken> { }
public class TateItem : TamaItem<Tate> { }
public class BakuItem : TamaItem<Baku> { }
public class MaItem : TamaItem<Ma> { }
public class DokyuItem : TamaItem<Dokyu> { }
public class YariItem : TamaItem<Yari> { }
public class HouItem : TamaItem<Hou> { }
public class NagiItem : TamaItem<Nagi> { }
public class HaneItem : TamaItem<Hane> { }
public class RetsuItem : TamaItem<Retsu> { }
public class SanItem : TamaItem<San> { }
public class NeraiItem : TamaItem<Nerai> { }
public class UkiItem : TamaItem<Uki> { }
public class MichibikiItem : TamaItem<Michibiki> { }
public class TsukuroiItem : TamaItem<Tsukuroi> { }
public class IyashiItem : TamaItem<Iyashi> { }
public class KabeItem : TamaItem<Kabe> { }
public class TobiItem : TamaItem<Tobi> { }
public class SenItem : TamaItem<Sen> { }
public class KiItem : TamaItem<Ki> { }
public class HenItem : TamaItem<Hen> { }
public class KaiItem : TamaItem<Kai> { }
public class HoneItem : TamaItem<Hone> { }
public class GekiItem : TamaItem<Geki> { }
public class DanItem : TamaItem<Dan> { }
public class SeiItem : TamaItem<Sei> { }
public class NinItem : TamaItem<Nin> { }
public class SyouItem : TamaItem<Syou> { }
public class HanaItem : TamaItem<Hana> { }
public class HanItem : TamaItem<Han> { }
public class PushItem : TamaItem<Push> { }
public class GeiItem : TamaItem<Gei> { }
public class NieItem : TamaItem<Nie> { }
public class MatoItem : TamaItem<Mato> { }
public class TuiItem : TamaItem<Tui> { }
public class HakoItem : TamaItem<Hako> { }
public class YamiItem : TamaItem<Yami> { }
public class SenkaiItem : TamaItem<Senkai> { }
public class SaiItem : TamaItem<Sai> { }
public class Ki48Item : TamaItem<Ki48> { }
public class KakuItem : TamaItem<Kaku> { }
public class SyaItem : TamaItem<Sya> { }
public class HoshiItem : TamaItem<Hoshi> { }
public class KonItem : TamaItem<Kon> { }
public class KanItem : TamaItem<Kan> { }
public class SaItem : TamaItem<Sa> { }
public class WoodWallItem : TamaItem<WoodWall> { }
public class StoneWallItem : TamaItem<StoneWall> { }
public class PaperWallItem : TamaItem<PaperWall> { }
public class IronWallItem : TamaItem<IronWall> { }
public class SwingWideItem : TamaItem<SwingWide> { }
public class SwingNarrowItem : TamaItem<SwingNarrow> { }
public class TargetWallItem : TamaItem<TargetWall> { }
public class ElevatorItem : TamaItem<Elevator> { }
