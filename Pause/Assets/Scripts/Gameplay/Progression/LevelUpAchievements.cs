using System.Collections.Generic;
using UnityEngine;

// THE DUST LEVEL-UP ACHIEVEMENTS (docs/dust-levelup.md): 24 achievements for the run level, the dust stream, the
// chest, the cards, fusions, Recruit, rerolls, banishes and a maxed squad's payouts. 22 can be earned; "Mastered" and
// "Grand Master" are RETIRED (Retired below): Mastery cards are never dealt, so nothing tracks them any more.
//
// IN GAME ONLY: every id is in AchievementCatalog.InGameOnly, so there is no Play Games / Game Center row or store
// id, and AchievementSync never reports one (AchievementCatalog.InStores). They unlock, show in the Atlas Log tab, and
// are claimed and paid like any other (AchievementCatalog.RewardFor: 10-50 star dust by points).
//
// HIDDEN AND INACTIVE WHILE THE FLAG IS OFF: AchievementCatalog.IsActive is RunLevel.On for these ids, so they are
// not listed, not counted and cannot unlock (AchievementStore.Unlock checks IsActive).
//
// Every hook goes through the Achievements facade, so the usual guard applies: a real run, developer mode off.
public static class LevelUpAchievements
{
    // ---- lifetime counters ----
    public const string CBestLevel = "lvl_best", CPieces = "dust_pieces", CFusions = "lvl_fusions",
                        CRerolls = "lvl_rerolls", CBanishes = "lvl_banishes", CMaxedDust = "lvl_maxed_dust";
    // ---- one-shots ----
    public const string Streak = "lvl_streak", BossSweep = "lvl_boss_sweep", ChestFirst = "lvl_chest_first", ChestEpic = "lvl_chest_epic",
                        CardRare = "lvl_card_rare", CardEpic = "lvl_card_epic", CardLegendary = "lvl_card_legendary",
                        FusionFirst = "lvl_fusion_first", DroneL5 = "lvl_drone_l5", SquadL5 = "lvl_squad_l5",
                        RecruitFull = "lvl_recruit_full", MaxedDustFirst = "lvl_maxed_dust_first";

    // RETIRED (Mastery cards are never dealt, so these can no longer be earned): hidden from the list unless already earned, never
    // counted, never unlockable, never reported. A player who earned one keeps it (and can still collect its dust). Their ids stay
    // in Ids and in the catalogue, so the saved keys are never wiped and the ids are never reused.
    public const string MasteryFirst = "lvl_mastery_first", MasteryAll = "lvl_mastery_all";
    public static readonly string[] Retired = { MasteryFirst, MasteryAll };
    public static bool IsRetired(string id) { return id == MasteryFirst || id == MasteryAll; }

    public const int StreakPieces = DustStreak.MaxSteps + 1;   // 14 steps up the scale = 15 pieces in a row

    public static readonly string[] Ids =
    {
        "lvl_run_5", "lvl_run_10", "lvl_run_15", "dust_pieces_500", "dust_pieces_5000", "dust_pieces_50000", Streak, BossSweep,
        ChestFirst, ChestEpic, CardRare, CardEpic, CardLegendary, FusionFirst, "lvl_fusion_all", DroneL5, SquadL5, MasteryFirst,
        MasteryAll, RecruitFull, "lvl_reroll_10", "lvl_banish_10", MaxedDustFirst, "lvl_maxed_dust_10",
    };
    static readonly HashSet<string> idSet = new HashSet<string>(Ids);
    public static bool Owns(string id) { return id != null && idSet.Contains(id); }

    // ---- the per-type flags behind "every fusion" (lifetime; synced like the boss and elite flags). The Mastery flags stay: saves
    // keep them and the drone log (DroneDiscoveryStore) still reads them for older profiles. ----
    public const string FlagPrefix = "ach_lvl_";
    public static string FusionFlagKey(DroneType t) { return FlagPrefix + "f_" + DroneTypes.Key(t); }
    public static string MasteryFlagKey(DroneType t) { return FlagPrefix + "m_" + DroneTypes.Key(t); }
    public static List<string> FlagKeys()
    {
        var keys = new List<string>();
        foreach (var c in DroneTypes.AllCombos) keys.Add(FusionFlagKey(c.type));
        foreach (var c in DroneTypes.Fusions) keys.Add(FusionFlagKey(c.type));
        foreach (var t in DroneTypes.FullPool) keys.Add(MasteryFlagKey(t));
        return keys;
    }
    static int FlaggedFusions()
    {
        int n = 0;
        foreach (var c in DroneTypes.ActiveCombos) if (PlayerPrefs.GetInt(FusionFlagKey(c.type), 0) == 1) n++;
        return n;
    }
    static void Mark(string key)
    {
        if (PlayerPrefs.GetInt(key, 0) == 1) return;
        PlayerPrefs.SetInt(key, 1);
        PrefsSaver.MarkDirty();
    }
    // After a cloud restore: the flag sets win when larger (as AchievementStore.RecountDerived does for bosses and elites).
    public static void RecountDerived()
    {
        AchievementStore.SetCounterAtLeast(CFusions, FlaggedFusions());
    }

    // ---- hooks ----

    // RunLevel.AddXp: the run reached `level`.
    public static void OnLevel(int level) { Achievements.SetAtLeast(CBestLevel, level); }

    // collisionDetection: one dropped piece caught; `streak` is the running catch streak (DustStreak).
    public static void OnPieceCaught(int streak)
    {
        Achievements.Add(CPieces);
        if (streak >= StreakPieces) Achievements.Report(Streak);
    }

    // DustDrops: every piece of a boss's burst was caught.
    public static void OnBossBurstCleared() { Achievements.Report(BossSweep); }

    // DroneChestPickup.Open: an elite chest was caught.
    public static void OnEliteChestOpened() { Achievements.Report(ChestFirst); }

    public static void OnReroll() { Achievements.Add(CRerolls); }
    public static void OnBanish() { Achievements.Add(CBanishes); }

    // DronePicks.Choose: `card` was taken from a pick that came from `source`, and applied.
    public static void OnCardTaken(PickCard card, PickSource source)
    {
        if (card.rarity == PickRarity.Rare) Achievements.Report(CardRare);
        else if (card.rarity == PickRarity.Epic) Achievements.Report(CardEpic);
        else if (card.rarity == PickRarity.Legendary) Achievements.Report(CardLegendary);
        if (source == PickSource.EliteChest && card.rarity == PickRarity.Epic) Achievements.Report(ChestEpic);
        switch (card.kind)
        {
            case PickKind.Combo:
            case PickKind.Fusion:
                Achievements.Report(FusionFirst);
                if (Achievements.Real) { Mark(FusionFlagKey(card.type)); Achievements.SetAtLeast(CFusions, FlaggedFusions()); }
                break;
            case PickKind.Dust:
                Achievements.Report(MaxedDustFirst);
                Achievements.Add(CMaxedDust);
                break;
            case PickKind.Recruit:
                if (!DroneBuild.CanRecruit) Achievements.Report(RecruitFull);
                break;
        }
        if ((card.kind == PickKind.LevelUp || card.kind == PickKind.NewType) && card.to >= DroneTypes.MaxLevel) Achievements.Report(DroneL5);
        // a full squad (at the run's cap), every drone typed and at L5 or more
        if (!DroneBuild.CanRecruit && DroneBuild.AllMaxed) Achievements.Report(SquadL5);
    }
}
