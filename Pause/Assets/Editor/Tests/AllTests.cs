using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Runs the *Test suites in a single editor launch. Run it through the
// wrapper, which queues on a machine-wide lock so only one Unity batch
// process is resident at a time (several at once crash an 18 GB Mac), runs
// from Pause/ with an absolute -projectPath, picks a unique log and cleans up
// Unity's helper processes:
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunAll          (or: make test)
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites ShopTest,AtlasLogTest
//
//   AllTests.RunAll     every suite, every check (what verification uses)
//   AllTests.RunSuites  only the suites named by -suites A,B,C (required)
//   AllTests.RunFast    every suite (or -suites A,B) minus the checks wrapped
//                       in TestHarness.Slow(...) -- quick iteration, not a sign-off
//
// Keep graphics on (no -nographics): AtlasLogTest, ShopTest, HomePauseTest,
// HomeIntroTest, ScreenFitTest, HostileProjectileTest, Rails*Test and more
// read pixels back from Camera.Render() / Graphics.Blit. Startup is the
// editor's own launch plus its asset refresh / script compile, which is only
// long after a pull or branch switch touched assets or scripts.
//
// Output: "[ALL] <suite>: PASS (1.2s, 2400 MB)" or "FAIL (n) (1.2s, 2400 MB)"
// per suite (MB = the editor's resident memory after it), then
//   [ALL] N suites, M failures, tests 123.4s (startup 30.1s)
//   [ALL] RESULT: PASS|FAIL failures=M failed=A,B
// A suite's failure count is the larger of what Execute() returned and the
// "[TAG] FAIL" lines it logged, so a logged failure can't be lost. The editor
// exits 1 on any failure (0 otherwise), also under -quit.
public static class AllTests
{
    // One line per suite (merge-friendly); order doesn't matter, each suite
    // cleans up after itself through TestHarness.Sandbox.
    static readonly HashSet<string> TimingPinned = new HashSet<string>
    {
        "EliteTest", "EliteBankTest", "EnemyAnimTest", "EliteFoundationTest", "EliteScriptTest", "EliteEvasionTest", "EliteHittableTest", "SpaceEliteTest", "FrostEliteTest", "TideEliteTest", "EmberEliteTest", "VerdantEliteTest", "StormEliteTest", "DesertEliteTest", "SpireEliteTest",
    };

    static readonly (string name, Func<int> execute)[] Suites =
    {
        ("WorldHazardsTest", WorldHazardsTest.Execute),
        ("WeatherOverhaulTest", WeatherOverhaulTest.Execute),
        ("WeatherArtTest", WeatherArtTest.Execute),
        ("SpaceSunTest", SpaceSunTest.Execute),
        ("PerfSafeWinsTest", PerfSafeWinsTest.Execute),
        ("PerfDenseCombatTest", PerfDenseCombatTest.Execute),
        ("EnemyPoolTest", EnemyPoolTest.Execute),
        ("PerfWarmupTest", PerfWarmupTest.Execute),
        ("FirstUseHitchTest", FirstUseHitchTest.Execute),
        ("FirstUseWarmTest", FirstUseWarmTest.Execute),
        ("PerfPassTest", PerfPassTest.Execute),
        ("HostileHitsPlayerTest", HostileHitsPlayerTest.Execute),
        ("PerfPass2Test", PerfPass2Test.Execute),
        ("AccountCloudSaveTest", AccountCloudSaveTest.Execute),
        ("AccountSignInTest", AccountSignInTest.Execute),
        ("HomeSignInTest", HomeSignInTest.Execute),
        ("PreRegistrationRewardTest", PreRegistrationRewardTest.Execute),
        ("ParagonPurchaseTest", ParagonPurchaseTest.Execute),
        ("SupportPurchaseTest", SupportPurchaseTest.Execute),
        ("IapDustLedgerTest", IapDustLedgerTest.Execute),
        ("DustOfferTest", DustOfferTest.Execute),
        ("RemoveAdsPurchaseTest", RemoveAdsPurchaseTest.Execute),
        ("AppleStoreTest", AppleStoreTest.Execute),
        ("PlayTimeTest", PlayTimeTest.Execute),
        ("ShopScreenTest", ShopScreenTest.Execute),
        ("AdsTest", AdsTest.Execute),
        ("LevelPlayProviderTest", LevelPlayProviderTest.Execute),
        ("AppIconTest", AppIconTest.Execute),
        ("AndroidPortraitFeatureTest", AndroidPortraitFeatureTest.Execute),
        ("ArtRestyleTest", ArtRestyleTest.Execute),
        ("AchievementCatalogTest", AchievementCatalogTest.Execute),
        ("AchievementTrackingTest", AchievementTrackingTest.Execute),
        ("AchievementClaimTest", AchievementClaimTest.Execute),
        ("AchievementMigrationTest", AchievementMigrationTest.Execute),
        ("AchievementReportingTest", AchievementReportingTest.Execute),
        ("AtlasLogAchievementsTabTest", AtlasLogAchievementsTabTest.Execute),
        ("AtlasLogNewDotsTest", AtlasLogNewDotsTest.Execute),
        ("AtlasLogDustWideTest", AtlasLogDustWideTest.Execute),
        ("AtlasLogCollectRowsTest", AtlasLogCollectRowsTest.Execute),
        ("AtlasLogCollectAllTest", AtlasLogCollectAllTest.Execute),
        ("AtlasLogComboMusicCollectTest", AtlasLogComboMusicCollectTest.Execute),
        ("AtlasLogPayoutTest", AtlasLogPayoutTest.Execute),
        ("DamageLogTest", DamageLogTest.Execute),
        ("KillCamTest", KillCamTest.Execute),
        ("PerfHotPathsTest", PerfHotPathsTest.Execute),
        ("KillCamTelegraphTest", KillCamTelegraphTest.Execute),
        ("AtlasLogMusicTest", AtlasLogMusicTest.Execute),
        ("AtlasLogShipBulletsTest", AtlasLogShipBulletsTest.Execute),
        ("AtlasLogShipSelectTest", AtlasLogShipSelectTest.Execute),
        ("MenuMusicTest", MenuMusicTest.Execute),
        ("AtlasLogBackdropTest", AtlasLogBackdropTest.Execute),
        ("AtlasLogVettingTest", AtlasLogVettingTest.Execute),
        ("AsteroidBackwardsAndShopColumnsTest", AsteroidBackwardsAndShopColumnsTest.Execute),
        ("AsteroidColliderTest", AsteroidColliderTest.Execute),
        ("AsteroidDriftTest", AsteroidDriftTest.Execute),
        ("SpaceRockCollideTest", SpaceRockCollideTest.Execute),
        ("SpaceAsteroidFieldTest", SpaceAsteroidFieldTest.Execute),
        ("SpaceHazardRocksTest", SpaceHazardRocksTest.Execute),
        ("AtomClarityTest", AtomClarityTest.Execute),
        ("AttackBudgetCoreTest", AttackBudgetCoreTest.Execute),
        ("AttackBudgetFrostTest", AttackBudgetFrostTest.Execute),
        ("AttackBudgetEmberTest", AttackBudgetEmberTest.Execute),
        ("AttackBudgetVerdantTest", AttackBudgetVerdantTest.Execute),
        ("AttackBudgetSpaceTest", AttackBudgetSpaceTest.Execute),
        ("AttackBudgetTideTest", AttackBudgetTideTest.Execute),
        ("AttackBudgetBossFrostTest", AttackBudgetBossFrostTest.Execute),
        ("AttackBudgetBossEmberTest", AttackBudgetBossEmberTest.Execute),
        ("AttackBudgetBossSpaceTest", AttackBudgetBossSpaceTest.Execute),
        ("AttackBudgetBossTideTest", AttackBudgetBossTideTest.Execute),
        ("AttackBudgetBossStormTest", AttackBudgetBossStormTest.Execute),
        ("AttackBudgetBossVerdantTest", AttackBudgetBossVerdantTest.Execute),
        ("AttackFairnessBudgetTest", AttackFairnessBudgetTest.Execute),
        ("AttackBotAbTest", AttackBotAbTest.Execute),
        ("AttackHazardTest", AttackHazardTest.Execute),
        ("AttackFairnessTest", AttackFairnessTest.Execute),
        ("AttackLashTest", AttackLashTest.Execute),
        ("AttackLogTest", AttackLogTest.Execute),
        ("ShotMotionTest", ShotMotionTest.Execute),
        ("ShotSkinTest", ShotSkinTest.Execute),
        ("BossLaserArtTest", BossLaserArtTest.Execute),
        ("BossAttackShotArtTest", BossAttackShotArtTest.Execute),
        ("MineFlameArtTest", MineFlameArtTest.Execute),
        ("AttackArtFolderTest", AttackArtFolderTest.Execute),
        ("VerdantAttackArtTest", VerdantAttackArtTest.Execute),
        ("AtomFlightTest", AtomFlightTest.Execute),
        ("BossDroneLingerTest", BossDroneLingerTest.Execute),
        ("AtomSpacingTest", AtomSpacingTest.Execute),
        ("PowerUpRefundTest", PowerUpRefundTest.Execute),
        ("BackNavigationTest", BackNavigationTest.Execute),
        ("BackButtonTest", BackButtonTest.Execute),
        ("BackdropCellClipTest", BackdropCellClipTest.Execute),
        ("BackdropLoopGuardTest", BackdropLoopGuardTest.Execute),
        ("EmberSmokeCutTest", EmberSmokeCutTest.Execute),
        ("BossAttackTest", BossAttackTest.Execute),
        ("BossDamageTest", BossDamageTest.Execute),
        ("BossAnimTest", BossAnimTest.Execute),
        ("BossAnimatorTest", BossAnimatorTest.Execute),
        ("EnemyAnimTest", EnemyAnimTest.Execute),
        ("BossImpactTest", BossImpactTest.Execute),
        ("NukeBossDamageTest", NukeBossDamageTest.Execute),
        ("FxLinksTest", FxLinksTest.Execute),
        ("BossEncounterTest", BossEncounterTest.Execute),
        ("BossEntranceTest", BossEntranceTest.Execute),
        ("BossHeartsTest", BossHeartsTest.Execute),
        ("HeartsInArtTest", HeartsInArtTest.Execute),
        ("BossEscapeClockTest", BossEscapeClockTest.Execute),
        ("BossThemedTest", BossThemedTest.Execute),
        ("BossLadderTest", BossLadderTest.Execute),
        ("BossPatternTest", BossPatternTest.Execute),
        ("BossSignatureTest", BossSignatureTest.Execute),
        ("BossRhythmTest", BossRhythmTest.Execute),
        ("BossBeatLandingTest", BossBeatLandingTest.Execute),
        ("BossPauseCheckTest", BossPauseCheckTest.Execute),
        ("BossAttackAudioTest", BossAttackAudioTest.Execute),
        ("BeatSyncTest", BeatSyncTest.Execute),
        ("BossBeatStartTest", BossBeatStartTest.Execute),
        ("BossMusicDirectorTest", BossMusicDirectorTest.Execute),
        ("BossDifficultyTest", BossDifficultyTest.Execute),
        ("BossWaveTest", BossWaveTest.Execute),
        ("BossSpecialsTest", BossSpecialsTest.ExecuteRest),
        ("BossSpecialsFairTest0", BossSpecialsTest.Fair0),
        ("BossSpecialsFairTest1", BossSpecialsTest.Fair1),
        ("BossSpecialsFairTest2", BossSpecialsTest.Fair2),
        ("BossSpecialsFairTest3", BossSpecialsTest.Fair3),
        ("BossSpecialsFairTest4", BossSpecialsTest.Fair4),
        ("BossSpecialsFairTest5", BossSpecialsTest.Fair5),
        ("BossSpecialsFairTest6", BossSpecialsTest.Fair6),
        ("BossTelegraphTest", BossTelegraphTest.Execute),
        ("BossLadderBotTest", BossLadderBotTest.Execute),
        ("BossFreeShotAtomsTest", BossFreeShotAtomsTest.Execute),
        ("BossHealAtomCapTest", BossHealAtomCapTest.Execute),
        ("BossVerdantBulletScaleTest", BossVerdantBulletScaleTest.Execute),
        ("VerdantShotVisibilityTest", VerdantShotVisibilityTest.Execute),
        ("BossRedAtomCapTest", BossRedAtomCapTest.Execute),
        ("BossIntroTest", BossIntroTest.Execute),
        ("BossWarningTest", BossWarningTest.Execute),
        ("BugBatch0907Test", BugBatch0907Test.Execute),
        ("CameraFitTest", CameraFitTest.Execute),
        ("CinematicEarlyClearTest", CinematicEarlyClearTest.Execute),
        ("PauseFreezesWeaponsTest", PauseFreezesWeaponsTest.Execute),
        ("CloakShieldTest", CloakShieldTest.Execute),
        ("ScoreHudStatusTest", ScoreHudStatusTest.Execute),
        ("CoverBoulderTest", CoverBoulderTest.Execute),
        ("AtlasLogTest", AtlasLogTest.Execute),
        ("AtlasLogWhiteSpriteTest", AtlasLogWhiteSpriteTest.Execute),
        ("AtlasLogToastStripTest", AtlasLogToastStripTest.Execute),
        ("CooldownAtomTest", CooldownAtomTest.Execute),
        ("MagnetAtomTest", MagnetAtomTest.Execute),
        ("DustReachTest", DustReachTest.Execute),
        ("PickupArtTest", PickupArtTest.Execute),
        ("MagnetComboTest", MagnetComboTest.Execute),
        ("AtomFusionTest", AtomFusionTest.Execute),
        ("CreditsTest", CreditsTest.Execute),
        ("DeathCrashTest", DeathCrashTest.Execute),
        ("DustDischargeTest", DustDischargeTest.Execute),
        ("DeathDominoTest", DeathDominoTest.Execute),
        ("DeathComboTest", DeathComboTest.Execute),
        ("DeathPanelTest", DeathPanelTest.Execute),
        ("DeathNameLayoutTest", DeathNameLayoutTest.Execute),
        ("DeveloperDustToolsTest", DeveloperDustToolsTest.Execute),
        ("DeveloperModeTest", DeveloperModeTest.Execute),
        ("DeveloperUiStartTest", DeveloperUiStartTest.Execute),
        ("DeveloperMenuTest", DeveloperMenuTest.Execute),
        ("DifficultyRebalanceTest", DifficultyRebalanceTest.Execute),
        ("DifficultyRetuneTest", DifficultyRetuneTest.Execute),
        ("PlayerStartWorldTest", PlayerStartWorldTest.Execute),
        ("SoundMuteTest", SoundMuteTest.Execute),
        ("ReviveRezTest", ReviveRezTest.Execute),
        ("RandomUpgradesTest", RandomUpgradesTest.Execute),
        ("UpgradeOfferTest", UpgradeOfferTest.Execute),
        ("UpgradeQueueTest", UpgradeQueueTest.Execute),
        ("FreezeFuzzTest", FreezeFuzzTest.Execute),
        ("ShipOfferTest", ShipOfferTest.Execute),
        ("DeathHapticsTest", DeathHapticsTest.Execute),
        ("PrivacyLinkTest", PrivacyLinkTest.Execute),
        ("EliteTest", EliteTest.Execute),
        ("EliteBankTest", EliteBankTest.Execute),
        ("EliteFoundationTest", EliteFoundationTest.Execute),
        ("EliteScriptTest", EliteScriptTest.Execute),
        ("EliteFightZoneTest", EliteFightZoneTest.Execute),
        ("EliteExitTest", EliteExitTest.Execute),
        ("EliteHittableTest", EliteHittableTest.Execute),
        ("PostBossLegTest", PostBossLegTest.Execute),
        ("EliteEvasionTest", EliteEvasionTest.Execute),
        ("EliteLockOnTest", EliteLockOnTest.Execute),
        ("ShipTierTest", ShipTierTest.Execute),
        ("ElitePolishTest", ElitePolishTest.Execute),
        ("ShipOutlineTest", ShipOutlineTest.Execute),
        ("EmberFramingTest", EmberFramingTest.Execute),
        ("DesertEmberFrameTest", DesertEmberFrameTest.Execute),
        ("StormFramingTest", StormFramingTest.Execute),
        ("TideEliteFramingTest", TideEliteFramingTest.Execute),
        ("FrostVerdantEliteFramesTest", FrostVerdantEliteFramesTest.Execute),
        ("EliteEngineFireTest", EliteEngineFireTest.Execute),
        ("EmberEliteFramingTest", EmberEliteFramingTest.Execute),
        ("VerdantFramingTest", VerdantFramingTest.Execute),
        ("TideStormFramesTest", TideStormFramesTest.Execute),
        ("EliteHdTest", EliteHdTest.Execute),
        ("EliteDeathStripTest", EliteDeathStripTest.Execute),
        ("FrameElitesDamagedTest", FrameElitesDamagedTest.Execute),
        ("EnemyBehaviourTest", EnemyBehaviourTest.Execute),
        ("EnemyJitterTest", EnemyJitterTest.Execute),
        ("EnemyAvoidanceTest", EnemyAvoidanceTest.Execute),
        ("EnemyDeathAudioTest", EnemyDeathAudioTest.Execute),
        ("EnemyDeathFlipbookTest", EnemyDeathFlipbookTest.Execute),
        ("EnemyDensityTest", EnemyDensityTest.Execute),
        ("EnemyRosterTest", EnemyRosterTest.Execute),
        ("ExhaustSkinTest", ExhaustSkinTest.Execute),
        ("ExhaustStyleTest", ExhaustStyleTest.Execute),
        ("FrameRateBootstrapTest", FrameRateBootstrapTest.Execute),
        ("GreenAtomSizeTest", GreenAtomSizeTest.Execute),
        ("HeartsPlacementTest", HeartsPlacementTest.Execute),
        ("PortalShipFactorTest", PortalShipFactorTest.Execute),
        ("HeartLossFxTest", HeartLossFxTest.Execute),
        ("HomePauseTest", HomePauseTest.Execute),
        ("HazardSizeTest", HazardSizeTest.Execute),
        ("ObsidianShardTest", ObsidianShardTest.Execute),
        ("HostileReachTest", HostileReachTest.Execute),
        ("HostileProjectileTest", HostileProjectileTest.Execute),
        ("HostileFireTest", HostileFireTest.Execute),
        ("FriendlyFireCoverageTest", FriendlyFireCoverageTest.Execute),
        ("LaunchBannerTest", LaunchBannerTest.Execute),
        ("LaunchCountdownTest", LaunchCountdownTest.Execute),
        ("StartGlideTest", StartGlideTest.Execute),
        ("LeaderboardTest", LeaderboardTest.Execute),
        ("PowerUpsLeaderboardTest", PowerUpsLeaderboardTest.Execute),
        ("UnifiedLeaderboardTest", UnifiedLeaderboardTest.Execute),
        ("SharedLeaderboardTest", SharedLeaderboardTest.Execute),
        ("LeaderboardSettingsTest", LeaderboardSettingsTest.Execute),
        ("LeaderboardAgeTest", LeaderboardAgeTest.Execute),
        ("LeaderboardReadabilityTest", LeaderboardReadabilityTest.Execute),
        ("LiftoffTest", LiftoffTest.Execute),
        ("LoopTest", LoopTest.Execute),
        ("MissingScriptsTest", MissingScriptsTest.Execute),
        ("NoAdsGuardTest", NoAdsGuardTest.Execute),
        ("NextFeatures0907Test", NextFeatures0907Test.Execute),
        ("HudButtonsTest", HudButtonsTest.Execute),
        ("HudSkinTest", HudSkinTest.Execute),
        ("OpenPortalTest", OpenPortalTest.Execute),
        ("EscapeWaveTest", EscapeWaveTest.Execute),
        ("PlanetSkipTest", PlanetSkipTest.Execute),
        ("FeatureFlagsTest", FeatureFlagsTest.Execute),
        ("Release130VerifyTest", Release130VerifyTest.Execute),
        ("PullBackDetectorTest", PullBackDetectorTest.Execute),
        ("PullBackUltimateTest", PullBackUltimateTest.Execute),
        ("WingAmmoTest", WingAmmoTest.Execute),
        ("PlanetfallTest", PlanetfallTest.Execute),
        ("LandingCleanTest", LandingCleanTest.Execute),
        ("PlanetfallHitchTest", PlanetfallHitchTest.Execute),
        ("EntryAnimTest", EntryAnimTest.Execute),
        ("PauseGlowTest", PauseGlowTest.Execute),
        ("PausedLabelTest", PausedLabelTest.Execute),
        ("PauseSlamTest", PauseSlamTest.Execute),
        ("PickupHitchTest", PickupHitchTest.Execute),
        ("PickupPoolTest", PickupPoolTest.Execute),
        ("AdaptiveDifficultyTest", AdaptiveDifficultyTest.Execute),
        ("PickupRulesTest", PickupRulesTest.Execute),
        ("PostHitInvulnTest", PostHitInvulnTest.Execute),
        ("RailMineArtTest", RailMineArtTest.Execute),
        ("RailMineLaserTest", RailMineLaserTest.Execute),
        ("PewSoundTest", PewSoundTest.Execute),
        ("RailMineThemedTest", RailMineThemedTest.Execute),
        ("NoPinkOutsideSpaceTest", NoPinkOutsideSpaceTest.Execute),
        ("RailMatchTest", RailMatchTest.Execute),
        ("RailTransparencyTest", RailTransparencyTest.Execute),
        ("RailMinePacingTest", RailMinePacingTest.Execute),
        ("RailsRollTest", RailsRollTest.Execute),
        ("RailsShipSizeTest", RailsShipSizeTest.Execute),
        ("LaneWidthTest", LaneWidthTest.Execute),
        ("RailsVettingTest", RailsVettingTest.Execute),
        ("RamKillTest", RamKillTest.Execute),
        ("BlowtorchDurationTest", BlowtorchDurationTest.Execute),
        ("RedAtomFreeShotTest", RedAtomFreeShotTest.Execute),
        ("ReleaseReadinessTest", ReleaseReadinessTest.Execute),
        ("ReplayTest", ReplayTest.Execute),
        ("RenderCostTest", RenderCostTest.Execute),
        ("ResumeFxTest", ResumeFxTest.Execute),
        ("ResumeSlowMoTest", ResumeSlowMoTest.Execute),
        ("RosterCleanupTest", RosterCleanupTest.Execute),
        ("PremiumShipTest", PremiumShipTest.Execute),
        ("ShipBalanceTest", ShipBalanceTest.Execute),
        ("OptionsScreenTest", OptionsScreenTest.Execute),
        ("ShipUnlocksTest", ShipUnlocksTest.Execute),
        ("ScoringTest", ScoringTest.Execute),
        ("TagPaletteTest", TagPaletteTest.Execute),
        ("UiContrastTest", UiContrastTest.Execute),
        ("PauseEnhancementsTest", PauseEnhancementsTest.Execute),
        ("ScoreBonusTest", ScoreBonusTest.Execute),
        ("ScoreMultiplierTest", ScoreMultiplierTest.Execute),
        ("NewRecordTest", NewRecordTest.Execute),
        ("NewBestTest", NewBestTest.Execute),
        ("Season2MigrationTest", Season2MigrationTest.Execute),
        ("ForceUpdateTest", ForceUpdateTest.Execute),
        ("DustEconomyTest", DustEconomyTest.Execute),
        ("BoostersTest", BoostersTest.Execute),
        ("LimitBreakTest", LimitBreakTest.Execute),
        ("ShipPriceTest", ShipPriceTest.Execute),
        ("ShieldFitTest", ShieldFitTest.Execute),
        ("SpaceBossMusicTest", SpaceBossMusicTest.Execute),
        ("ShieldPickupSkinTest", ShieldPickupSkinTest.Execute),
        ("BoostJetTest", BoostJetTest.Execute),
        ("ShieldShockwaveTest", ShieldShockwaveTest.Execute),
        ("LevelUpBurstTest", LevelUpBurstTest.Execute),
        ("ShoveCrashTest", ShoveCrashTest.Execute),
        ("ShieldRailCrashTest", ShieldRailCrashTest.Execute),
        ("ShipArtTest", ShipArtTest.Execute),
        ("ScreenFitTest1", ScreenFitTest.Slice1),
        ("ScreenFitTest2", ScreenFitTest.Slice2),
        ("ScreenFitTest3", ScreenFitTest.Slice3),
        ("ScreenFitTest4", ScreenFitTest.Slice4),
        ("ScreenFitViewerTest1", ScreenFitTest.Viewer1),
        ("ScreenFitViewerTest2", ScreenFitTest.Viewer2),
        ("ScreenFitViewerTest3", ScreenFitTest.Viewer3),
        ("ScreenFitViewerTest4", ScreenFitTest.Viewer4),
        ("PlayerZoneTopTest", PlayerZoneTopTest.Execute),
        ("ShipHitboxTest", ShipHitboxTest.Execute),
        ("TurtleShellAlphaTest", TurtleShellAlphaTest.Execute),
        ("ShipReachTest", ShipReachTest.Execute),
        ("PowersReworkTest", PowersReworkTest.Execute),
        ("ShipAttacksTest", ShipAttacksTest.Execute),
        ("UltimateAudioTest", UltimateAudioTest.Execute),
        ("ShipAttacksV3CheapTest", ShipAttacksV3CheapTest.Execute),
        ("UfoBossTest", UfoBossTest.Execute),
        ("BossFightTimeTest", BossFightTimeTest.Execute),
        ("ShipAttackSparkTest", ShipAttackSparkTest.Execute),
        ("FxLinksBTest", FxLinksBTest.Execute),
        ("ShipSignaturesG3Test", ShipSignaturesG3Test.Execute),
        ("HomingTargetTest", HomingTargetTest.Execute),
        ("FloatieGunTest", FloatieGunTest.Execute),
        ("ShotFeelTest", ShotFeelTest.Execute),
        ("ShipUltimateVetTest", ShipUltimateVetTest.Execute),
        ("ToughEnemiesTest", ToughEnemiesTest.Execute),
        ("ShotAtomsTest", ShotAtomsTest.Execute),
        ("DroneUpgradeVisibilityTest", DroneUpgradeVisibilityTest.Execute),
        ("DroneLooksTest", DroneLooksTest.Execute),
        ("DroneModuleLooksTest", DroneModuleLooksTest.Execute),
        ("DroneSquadTest", DroneSquadTest.Execute),
        ("DustLevelUpTest", DustLevelUpTest.Execute),
        ("ChestOpenTest", ChestOpenTest.Execute),
        ("FriendlyFireDustTest", FriendlyFireDustTest.Execute),
        ("PickPopupTest", PickPopupTest.Execute),
        ("StarDustVarietyTest", StarDustVarietyTest.Execute),
        ("DroneWave2Test", DroneWave2Test.Execute),
        ("PreviewVideoTest", PreviewVideoTest.Execute),
        ("DroneStartersTest", DroneStartersTest.Execute),
        ("ThreeDroneStartTest", ThreeDroneStartTest.Execute),
        ("RosterV3Test", RosterV3Test.Execute),
        ("ModuleSocketsTest", ModuleSocketsTest.Execute),
        ("ModuleFitTest", ModuleFitTest.Execute),
        ("FusionPowerTest", FusionPowerTest.Execute),
        ("BossReachTest", BossReachTest.Execute),
        ("DustLingerTest", DustLingerTest.Execute),
        ("DustFieldTest", DustFieldTest.Execute),
        ("DockDroneProgressionTest", DockDroneProgressionTest.Execute),
        ("HeartQuarterFramesTest", HeartQuarterFramesTest.Execute),
        ("QuarterHeartsTest", QuarterHeartsTest.Execute),
        ("HeartTiersTest", HeartTiersTest.Execute),
        ("AtlasLogHeartsTest", AtlasLogHeartsTest.Execute),
        ("EnemyThreatTest", EnemyThreatTest.Execute),
        ("RunUiPresentationTest", RunUiPresentationTest.Execute),
        ("ShotRowFirstFrameTest", ShotRowFirstFrameTest.Execute),
        ("DroneHudFadeTest", DroneHudFadeTest.Execute),
        ("PauseDronePanelTest", PauseDronePanelTest.Execute),
        ("AfterburnerNowTest", AfterburnerNowTest.Execute),
        ("SpeedCarryTest", SpeedCarryTest.Execute),
        ("HealEarlyHelpTest", HealEarlyHelpTest.Execute),
        ("PowerCreepTest", PowerCreepTest.Execute),
        ("ShipDamageTest", ShipDamageTest.Execute),
        ("HealDroneTest", HealDroneTest.Execute),
        ("DroneArtTest", DroneArtTest.Execute),
        ("DroneHaloTest", DroneHaloTest.Execute),
        ("ShipLivesIndicatorTest", ShipLivesIndicatorTest.Execute),
        ("ShipLivesTest", ShipLivesTest.Execute),
        ("ShipNozzlesTest", ShipNozzlesTest.Execute),
        ("ShipRotorsTest", ShipRotorsTest.Execute),
        ("ShipSelectionTest", ShipSelectionTest.Execute),
        ("ShipSkinsTest", ShipSkinsTest.Execute),
        ("ShipRollFramesTest", ShipRollFramesTest.Execute),
        ("SkinDamageGameplayTest", SkinDamageGameplayTest.Execute),
        ("ShipWeaponUpgradesTest", ShipWeaponUpgradesTest.Execute),
        ("SignatureUpgradesG1Test", SignatureUpgradesG1Test.Execute),
        ("ShipSignatures2Test", ShipSignatures2Test.Execute),
        ("JadeChainReactionTest", JadeChainReactionTest.Execute),
        ("ShipLinksTest", ShipLinksTest.Execute),
        ("SkinHeartsTest", SkinHeartsTest.Execute),
        ("UpgradeHeartsSizeTest", UpgradeHeartsSizeTest.Execute),
        ("ShopHealthCarryoverTest", ShopHealthCarryoverTest.Execute),
        ("ShopTest", ShopTest.Execute),
        ("DockPlanetTest", DockPlanetTest.Execute),
        ("WorldPlanetTest", WorldPlanetTest.Execute),
        ("SpaceTeasersTest", SpaceTeasersTest.Execute),
        ("SpaceEliteTest", SpaceEliteTest.Execute),
        ("SpaceDockTest", SpaceDockTest.Execute),
        ("FrostDockTest", FrostDockTest.Execute),
        ("DockAuditTest", DockAuditTest.Execute),
        ("FrostEliteTest", FrostEliteTest.Execute),
        ("EmberEliteTest", EmberEliteTest.Execute),
        ("EmberDockTest", EmberDockTest.Execute),
        ("VerdantEliteTest", VerdantEliteTest.Execute),
        ("TideEliteTest", TideEliteTest.Execute),
        ("TideDockTest", TideDockTest.Execute),
        ("StormEliteTest", StormEliteTest.Execute),
        ("StormDockTest", StormDockTest.Execute),
        ("DesertEliteTest", DesertEliteTest.Execute),
        ("SpireEliteTest", SpireEliteTest.Execute),
        ("DesertDockTest", DesertDockTest.Execute),
        ("DesertFramingTest", DesertFramingTest.Execute),
        ("TideSoundTest", TideSoundTest.Execute),
        ("StormSoundTest", StormSoundTest.Execute),
        ("AttackAudioTest", AttackAudioTest.Execute),
        ("DesertSoundTest", DesertSoundTest.Execute),
        ("OutOfPausesFlashTest", OutOfPausesFlashTest.Execute),
        ("DesertRosterTest", DesertRosterTest.Execute),
        ("EnemyWorldPaletteTest", EnemyWorldPaletteTest.Execute),
        ("WorldFlagsTest", WorldFlagsTest.Execute),
        ("SpacePlanetSheetTest", SpacePlanetSheetTest.Execute),
        ("SpawnSpaceTest", SpawnSpaceTest.Execute),
        ("SpeedCapTest", SpeedCapTest.Execute),
        ("SpeedRampTest", SpeedRampTest.Execute),
        ("WorldSpeedResetTest", WorldSpeedResetTest.Execute),
        ("HitSpeedBossScoreTest", HitSpeedBossScoreTest.Execute),
        ("HitSlowdownTest", HitSlowdownTest.Execute),
        ("SpinWindTest", SpinWindTest.Execute),
        ("IntroSimTest", IntroSimTest.Execute),
        ("HomeIntroTest", HomeIntroTest.Execute),
        ("ColdOpenSimTest", ColdOpenSimTest.Execute),
        ("ColdOpenTest", ColdOpenTest.Execute),
        ("ColdOpenHandOffTest", ColdOpenHandOffTest.Execute),
        ("FirstTimeHintsTest", FirstTimeHintsTest.Execute),
        ("FirstFlightRampTest", FirstFlightRampTest.Execute),
        ("GameMediaTest", GameMediaTest.Execute),
        ("GateAudioTest", GateAudioTest.Execute),
        ("StarDustPersistenceTest", StarDustPersistenceTest.Execute),
        ("ThrusterTest", ThrusterTest.Execute),
        ("TallScreenTest", TallScreenTest.Execute),
        ("TeleportKillTest", TeleportKillTest.Execute),
        ("PauseBlinkTest", PauseBlinkTest.Execute),
        ("PauseWindowCueTest", PauseWindowCueTest.Execute),
        ("PauseLineTest", PauseLineTest.Execute),
        ("PerfectPauseTest", PerfectPauseTest.Execute),
        ("RollPoseTest", RollPoseTest.Execute),
        ("SoCloseTest", SoCloseTest.Execute),
        ("ExhaleTest", ExhaleTest.Execute),
        ("EnemyHpBarsTest", EnemyHpBarsTest.Execute),
        ("BossHealthScaleTest", BossHealthScaleTest.Execute),
        ("BossSectionBarTest", BossSectionBarTest.Execute),
        ("TitleScreenTrafficTest", TitleScreenTrafficTest.Execute),
        ("TitleScreenCombatTest", TitleScreenCombatTest.Execute),
        ("TitleScreenEliteTest", TitleScreenEliteTest.Execute),
        ("TideLoopSoakTest", TideLoopSoakTest.Execute),
        ("SpireLoopSoakTest", SpireLoopSoakTest.Execute),
        ("TransitionChargeTest", TransitionChargeTest.Execute),
        ("UiScaleTest", UiScaleTest.Execute),
        ("PopupScaleTest", PopupScaleTest.Execute),
        ("UnusedAssetGuardTest", UnusedAssetGuardTest.Execute),
        ("WeaponChargeTest", WeaponChargeTest.Execute),
        ("PlayerWeaponArtTest", PlayerWeaponArtTest.Execute),
        ("ExplosionV2Test", ExplosionV2Test.Execute),
        ("WorldBackdropTest", WorldBackdropTest.Execute),
        ("MenuBackdropTest", MenuBackdropTest.Execute),
        ("MenuNavTest", MenuNavTest.Execute),
        ("HomeLayoutTest", HomeLayoutTest.Execute),
        ("OptionsRowOverlapTest", OptionsRowOverlapTest.Execute),
        ("ResponsiveLayoutTest", ResponsiveLayoutTest.Execute),
        ("ScreenFrameTest", ScreenFrameTest.Execute),
        ("CreditsBannerTest", CreditsBannerTest.Execute),
        ("HomeHighlightShapeTest", HomeHighlightShapeTest.Execute),
        ("FrostBackdropTest", FrostBackdropTest.Execute),
        ("FrostGroundLightsTest", FrostGroundLightsTest.Execute),
        ("FrostPropsTest", FrostPropsTest.Execute),
        ("FrostSitesTest1", FrostSitesTest.Variant1),
        ("FrostSitesTest2", FrostSitesTest.Variant2),
        ("FrostSitesTest3", FrostSitesTest.Variant3),
        ("FrostSitesTest4", FrostSitesTest.Variant4),
        ("CloudShadowTest", CloudShadowTest.Execute),
        ("BackdropAnchorTest", BackdropAnchorTest.Execute),
        ("PropPinTest", PropPinTest.Execute),
        ("AltitudeChangeTest", AltitudeChangeTest.Execute),
        ("ClimbPassTest", ClimbPassTest.Execute),
        ("SpireBandsTest", SpireBandsTest.Execute),
        ("SpireAliveTest", SpireAliveTest.Execute),
        ("SpireDockTest", SpireDockTest.Execute),
        ("SpireClimbOrderTest", SpireClimbOrderTest.Execute),
        ("BossTwinTest", BossTwinTest.Execute),
        ("AltitudeAirCloudsTest", AltitudeAirCloudsTest.Execute),
        ("AltitudeLowPassTest", AltitudeLowPassTest.Execute),
        ("LowBossTest", LowBossTest.Execute),
        ("AltitudeBannerFitTest", AltitudeBannerFitTest.Execute),
        ("WarningCardFitTest", WarningCardFitTest.Execute),
        ("AltitudeGlitchTest", AltitudeGlitchTest.Execute),
        ("AltitudeReplayTest", AltitudeReplayTest.Execute),
        ("GravityRunTest", GravityRunTest.Execute),
        ("CannonFriendlyFireTest", CannonFriendlyFireTest.Execute),
        ("DoveGustShellsTest", DoveGustShellsTest.Execute),
        ("CannonShellsReadableTest", CannonShellsReadableTest.Execute),
        ("BackdropCellBleedTest", BackdropCellBleedTest.Execute),
        ("StormCloudCutTest", StormCloudCutTest.Execute),
        ("TideCloudCutTest", TideCloudCutTest.Execute),
        ("BackdropResolutionTest", BackdropResolutionTest.Execute),
        ("TextureCapGuardTest", TextureCapGuardTest.Execute),
        ("EnemyResolutionTest", EnemyResolutionTest.Execute),
        ("FrameStillsTest", FrameStillsTest.Execute),
        ("CalmIdleTest", CalmIdleTest.Execute),
        ("VerdantBackdropTest", VerdantBackdropTest.Execute),
        ("VerdantBakedTest", VerdantBakedTest.Execute),
        ("VerdantBeastsTest", VerdantBeastsTest.Execute),
        ("VerdantBirdsTest", VerdantBirdsTest.Execute),
        ("EmberBackdropTest", EmberBackdropTest.Execute),
        ("EmberPropsTest", EmberPropsTest.Execute),
        ("EmberBakedTest", EmberBakedTest.Execute),
        ("TideBackdropTest", TideBackdropTest.Execute),
        ("TidePropsTest", TidePropsTest.Execute),
        ("TideBakedTest", TideBakedTest.Execute),
        ("BackdropStoryLoopTest", BackdropStoryLoopTest.Execute),
        ("BackdropSeamTest", BackdropSeamTest.Execute),
        ("PlacementSenseTest", PlacementSenseTest.Execute),
        ("StormBackdropTest", StormBackdropTest.Execute),
        ("StormPropsTest", StormPropsTest.Execute),
        ("StormBakedTest", StormBakedTest.Execute),
        ("StormLifeTest", StormLifeTest.Execute),
        ("StormAliveTest", StormAliveTest.Execute),
        ("DesertBackdropTest", DesertBackdropTest.Execute),
        ("DesertPropsTest", DesertPropsTest.Execute),
        ("SpaceSitesTest", SpaceSitesTest.Execute),
        ("SpaceLandmarksTest", SpaceLandmarksTest.Execute),
        ("SpaceSkyArtTest", SpaceSkyArtTest.Execute),
        ("WorldGatingTest", WorldGatingTest.Execute),
        ("WorldLeakTest", WorldLeakTest.Execute),
        ("PerfSoakTest", PerfSoakTest.Execute),
        ("EngineModuleGuardTest", EngineModuleGuardTest.Execute),
        ("PerfHitchTest", PerfHitchTest.Execute),
        ("SpaceLegSpawnTest", SpaceLegSpawnTest.Execute),
        ("WorldLogicTest", WorldLogicTest.Execute),
        ("WorldPaceTest", WorldPaceTest.Execute),
        ("RowHeartsTest", RowHeartsTest.Execute),
        ("ColumnSpeedTest", ColumnSpeedTest.Execute),
        ("DockPopupScaleTest", DockPopupScaleTest.Execute),
    };

    public static void RunAll() { Run(null, fast: false); }

    public static void RunSuites()
    {
        var names = CommandLineSuites();
        if (names == null || names.Count == 0)
        {
            Debug.LogError("[ALL] RunSuites needs -suites A,B,C");
            Debug.Log("[ALL] RESULT: FAIL failures=1 failed=-suites?");
            EditorApplication.Exit(1);
            return;
        }
        Run(names, fast: false);
    }

    public static void RunFast() { Run(CommandLineSuites(), fast: true); }

    // "-suites A,B,C" (names with or without the "Test" suffix).
    static List<string> CommandLineSuites()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-suites")
                return args[i + 1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                  .Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
        return null;
    }

    // "[TAG] FAIL ..." -- the line every suite's Check() logs for a failed check.
    static readonly Regex FailLine = new Regex(@"^\[[A-Za-z0-9_\-]+\] FAIL\b");

    static int loggedFails;
    static readonly Stopwatch suiteClock = new Stopwatch();
    static double lastLogAt;
    static readonly List<(double gap, string after)> gaps = new List<(double, string)>();

    static void OnLog(string message, string stackTrace, LogType type)
    {
        if (message == null) return;
        if (FailLine.IsMatch(message)) loggedFails++;
        // The longest silences inside a suite point at its slow step.
        double now = suiteClock.Elapsed.TotalSeconds;
        double gap = now - lastLogAt;
        lastLogAt = now;
        if (gap >= .3 && !message.StartsWith("[ALL]", StringComparison.Ordinal))
            gaps.Add((gap, message.Length > 140 ? message.Substring(0, 140) : message));
    }

    static void Run(List<string> only, bool fast)
    {
        var startup = DateTime.Now - Process.GetCurrentProcess().StartTime;
        var selected = Suites.ToList();
        int failed = 0;
        var failedNames = new List<string>();
        if (only != null)
        {
            foreach (string n in only)
                if (!Suites.Any(s => Matches(s.name, n)))
                {
                    Debug.LogError("[ALL] unknown suite '" + n + "'");
                    failedNames.Add(n + "?");
                    failed++;
                }
            selected = Suites.Where(s => only.Any(n => Matches(s.name, n))).ToList();
        }

        // In batch mode every Debug.Log carries a managed stack trace, and
        // every edit-mode SendMessage("Update") logs a ShouldRunBehaviour
        // assertion with one: hundreds of thousands of traces were a large
        // share of a run and its 400 MB log. Errors and exceptions keep theirs.
        // (Re-applied per suite: the setting lives in ProjectSettings, which a
        // suite that saves assets -- AppIconTest -- reloads from disk.)
        var traces = new Dictionary<LogType, StackTraceLogType>();
        foreach (var t in QuietTypes) traces[t] = Application.GetStackTraceLogType(t);
        QuietTraces();
        TestHarness.Fast = fast;
        TestHarness.SkippedSlow = 0;
        Application.logMessageReceived += OnLog;
        Debug.Log("[ALL] " + (fast ? "RunFast" : only != null ? "RunSuites" : "RunAll") + ": " + selected.Count +
                  " suites; editor startup took " + startup.TotalSeconds.ToString("F1") + "s");

        var all = Stopwatch.StartNew();
        var times = new List<(string name, double seconds)>();
        try
        {
            if (selected.Count > 3)   // pays off once several suites build ships
            {
                var warm = Stopwatch.StartNew();
                TestHarness.BeginRun();
                Debug.Log("[ALL] shared art warmed in " + warm.Elapsed.TotalSeconds.ToString("F1") + "s");
            }
            float liveAttackRate = EliteTuning.AttackRate;
            foreach (var suite in selected)
            {
                QuietTraces();
                loggedFails = 0;
                gaps.Clear();
                lastLogAt = 0;
                suiteClock.Restart();
                int returned;
                UnityEngine.Random.InitState(TestHarness.SuiteSeed);   // reproducible failures; suites that seed themselves override it
                // (suites that pin the elites' exact timing run at the old attack cadence; the cadence itself is EliteFightZoneTest's)
                EliteTuning.AttackRate = TimingPinned.Contains(suite.name) ? 1f : liveAttackRate;
                // (dust level-ups, ON by default since 1.5.0: every suite starts on the old rules -- TestHarness.Sandbox pins the
                // same; this covers the few suites without a sandbox. The suites about the new rules turn them on themselves.)
                RunLevel.ForceOffForTests = true;
                try { returned = suite.execute(); }
                catch (Exception e)
                {
                    // A throwing suite counts as (at least) one failure; keep going.
                    Debug.LogError("[ALL] " + suite.name + " threw: " + e);
                    returned = 1;
                }
                suiteClock.Stop();
                EliteTuning.AttackRate = liveAttackRate;
                TestHarness.FlushGpu();   // hand back the GPU memory of what the suite destroyed
                double seconds = suiteClock.Elapsed.TotalSeconds;
                int failures = Math.Max(returned, loggedFails);
                if (returned != loggedFails)
                    Debug.LogWarning("[ALL] " + suite.name + " returned " + returned + " failures but logged " +
                                     loggedFails + " FAIL lines; counting " + failures);
                if (failures > 0) { failed += failures; failedNames.Add(suite.name); }
                times.Add((suite.name, seconds));
                long rss = ResidentMB();
                peakRss = Math.Max(peakRss, rss);
                Debug.Log("[ALL] " + suite.name + ": " + (failures == 0 ? "PASS" : "FAIL (" + failures + ")") +
                          " (" + seconds.ToString("F1") + "s, " + rss + " MB)");
                if (seconds >= 2)
                    foreach (var g in gaps.OrderByDescending(g => g.gap).Take(3))
                        Debug.Log("[ALL]     " + g.gap.ToString("F1") + "s before: " + g.after);
            }
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
            TestHarness.Fast = false;
            TestHarness.EndRun();
            foreach (var pair in traces) Application.SetStackTraceLogType(pair.Key, pair.Value);
        }

        Debug.Log("[ALL] slowest: " + string.Join(", ", times.OrderByDescending(t => t.seconds).Take(15)
                                                       .Select(t => t.name + " " + t.seconds.ToString("F1") + "s")));
        Debug.Log("[ALL] " + selected.Count + " suites, " + failed + " failures, tests " +
                  all.Elapsed.TotalSeconds.ToString("F1") + "s (startup " + startup.TotalSeconds.ToString("F1") + "s), " +
                  "resident memory after a suite peaked at " + peakRss + " MB");
        if (fast) Debug.Log("[ALL] RunFast skipped " + TestHarness.SkippedSlow + " slow checks (RunAll runs them)");
        Debug.Log("[ALL] RESULT: " + (failed == 0 ? "PASS" : "FAIL") + " failures=" + failed +
                  " failed=" + string.Join(",", failedNames));
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    // The editor's resident memory (what the Mac has to find RAM for); each
    // suite's PASS/FAIL line carries it, so a leaking suite shows as a step.
    static long peakRss;
    static long ResidentMB()
    {
        try { return Process.GetCurrentProcess().WorkingSet64 >> 20; }
        catch (Exception) { return -1; }
    }

    static readonly LogType[] QuietTypes = { LogType.Log, LogType.Warning, LogType.Assert };

    static void QuietTraces()
    {
        foreach (var t in QuietTypes) Application.SetStackTraceLogType(t, StackTraceLogType.None);
    }

    static bool Matches(string suite, string name) =>
        string.Equals(suite, name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(suite, name + "Test", StringComparison.OrdinalIgnoreCase);
}
