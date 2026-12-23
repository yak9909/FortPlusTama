using System.Linq;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FortPlusTama;

/// <summary>
/// 玉の解禁。原作は1面クリアするごとに段階が1つ上がり、段階が玉の技術レベル（TECH）に届くと使える。
/// ここでは、まだ倒していないボスを倒すごとに段階が上がる。段階は、ワールドの「倒したボス」の記録から毎回数える。
/// </summary>
public class Unlock : ModSystem
{
    static int knownBosses = -1, knownStage;

    /// <summary>倒したボスの数。元からいるボスだけを数え、ほかの MOD のボスは対象外。</summary>
    public static int Bosses => new[]
    {
        NPC.downedSlimeKing, NPC.downedBoss1, NPC.downedBoss2, NPC.downedBoss3, NPC.downedQueenBee, NPC.downedDeerclops, Main.hardMode,
        NPC.downedQueenSlime, NPC.downedMechBoss1, NPC.downedMechBoss2, NPC.downedMechBoss3, NPC.downedPlantBoss, NPC.downedGolemBoss,
        NPC.downedFishron, NPC.downedEmpressOfLight, NPC.downedAncientCultist, NPC.downedMoonlord
    }.Count(x => x);

    static int Stage => TamaConfig.I.StartStage + Bosses * TamaConfig.I.StagesPerBoss;

    public static bool Has(int id) => !TamaConfig.I.UnlockByBoss || TamaData.Get(id).Tech <= Stage;

    /// <summary>未解禁の玉に出す「あと何体」の文。</summary>
    public static string Need(int id)
    {
        int per = TamaConfig.I.StagesPerBoss;
        return Language.GetTextValue("Mods.FortPlusTama.Common.NeedBoss", (TamaData.Get(id).Tech - Stage + per - 1) / per);
    }

    /// <summary>ワールドに入った時点の段階を覚える。それより上がったときだけ知らせる。</summary>
    public static void Remember() => (knownBosses, knownStage) = (Bosses, Stage);

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || knownBosses < 0)
            return;
        int before = knownStage;
        bool more = Bosses > knownBosses;
        Remember();
        if (!more || !TamaConfig.I.UnlockByBoss)
            return;
        var balls = TamaData.All.Where(i => TamaData.Get(i).Tech > before && TamaData.Get(i).Tech <= knownStage).ToList();
        if (balls.Count == 0)
            return;
        Snd.Play("WIN");
        DesignMenu.ShowPrize(balls);
        Main.NewText(Language.GetTextValue("Mods.FortPlusTama.Common.Unlocked", string.Join("、", balls.Take(8).Select(DesignMenu.NameOf)) + (balls.Count > 8 ? " …" : "")), 255, 230, 80);
    }

    public override void ClearWorld() => knownBosses = -1;
}
