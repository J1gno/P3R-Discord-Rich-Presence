using p3rpc.rpc.Configuration;
using Reloaded.Mod.Interfaces;
using System.Reflection;
using Xunit;

namespace p3rpc.rpc.Tests;

public class StateReaderFlowTests
{
    private static readonly DateTime SessionStart = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime BattleStart = new(2026, 6, 15, 12, 5, 0, DateTimeKind.Utc);

    [Fact]
    public void Tartarus_PreBossCutscene_IntoBossBattle_IntoPostBattleUnload_PreservesExactBlockAndFloor()
    {
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 75, // June 15, 2009 (Mon)
            RawMonth = 6,
            RawDay = 15,
            RawMoonAge = 22, // Half Moon
            RawTimeOfDay = (int)P3RTimeOfDay.DarkHour,
            FieldMajor = 203,
            FieldMinor = 101,
            IsDungeonActive = true,
            DungeonFloorNo = 42,
            PlayerLevel = 28,
            Yen = 18500
        };

        using var reader = harness.CreateReader(readYen: true);
        var config = new Config { HideSpoilers = true, ShowYen = true };

        // 1. Exploring Tartarus: Arqa - Floor 42F.
        var dngState = reader.ReadState();
        var dngPresence = Mod.BuildPresence(dngState, config, SessionStart, null);
        Assert.Equal("Tartarus: Arqa - Floor 42F", dngPresence.Details);
        Assert.Equal("06/15 (Mon) - Dark Hour | Lv. 28 | ¥18,500", dngPresence.State);

        // 2. Pre-boss cutscene (Sequence = Event): shows Tartarus scene without leaking Moon Phase.
        harness.RawSequenceId = (int)P3RSequenceType.Event;
        harness.FieldMajor = 0;
        harness.FieldMinor = 0;
        var eventState = reader.ReadState();
        var eventPresence = Mod.BuildPresence(eventState, config, SessionStart, null);
        Assert.Equal("In a Tartarus Scene", eventPresence.Details);
        Assert.Equal("06/15 (Mon) - Dark Hour | Lv. 28 | ¥18,500", eventPresence.State);

        // 3. Gatekeeper Boss Battle starts (BattleActive = true, BattleType = 1, IsBoss = true):
        // Early non-spoiler Arqa boss must NOT be masked and must retain Floor 42F!
        harness.IsBattleActive = true;
        harness.BattleType = 1;
        harness.IsBossFlag = true;
        harness.EncounterId = 402;
        var battleState = reader.ReadState();
        var battlePresence = Mod.BuildPresence(battleState, config, SessionStart, BattleStart);
        Assert.Equal("In Battle - Tartarus: Arqa", battlePresence.Details);
        Assert.Equal("Lv. 28 | Floor 42F | ¥18,500", battlePresence.State);
        Assert.Equal(1, battleState.BattleId);

        // 4. 1-frame post-battle unload (BattleActive = false, FieldMajor = 0, DungeonActive = false briefly):
        // Must preserve Tartarus: Arqa - Floor 42F rather than flashing Title Screen or Story Scene.
        harness.IsBattleActive = false;
        harness.IsBossFlag = false;
        harness.IsDungeonActive = false;
        harness.RawSequenceId = (int)P3RSequenceType.Field;
        harness.Yen = 24900;
        var postUnload = reader.ReadState();
        var postPresence = Mod.BuildPresence(postUnload, config, SessionStart, null);
        Assert.Equal("Tartarus: Arqa - Floor 42F", postPresence.Details);
        Assert.Equal("06/15 (Mon) - Dark Hour | Lv. 28 | ¥24,900", postPresence.State);
    }

    [Fact]
    public void EpisodeAigis_DesertOfDoors_IntoAbyss_IntoColosseoPurgatorio_RespectsSpoilersAndAigisLevel()
    {
        var harness = new FakeP3RHarness
        {
            IsEpisodeAigis = true,
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 0, // Unknown date in Abyss loop
            RawMonth = 4,        // Stale base-game table row 0 must be ignored when Days == 0 in Episode Aigis
            RawDay = 1,
            RawTimeOfDay = 0,
            FieldMajor = 401,
            FieldMinor = 101,
            PlayerLevel = 35,
            Yen = 42000
        };

        using var reader = harness.CreateReader(readYen: true);
        var spoilerOn = new Config { HideSpoilers = true, ShowYen = true };
        var spoilerOff = new Config { HideSpoilers = false, ShowYen = true };

        // 1. Hub: Desert of Doors (hides unknown date cleanly).
        var hub = reader.ReadState();
        var hubPresence = Mod.BuildPresence(hub, spoilerOn, SessionStart, null);
        Assert.Equal("Desert of Doors", hubPresence.Details);
        Assert.Equal("Lv. 35 | ¥42,000", hubPresence.State);

        // 2. Entering Abyss of Time: Malebolge B5F (non-spoiler).
        harness.RawSequenceId = (int)P3RSequenceType.Field;
        harness.FieldMajor = 402;
        harness.IsDungeonActive = true;
        harness.DungeonFloorNo = 5;
        var malebolge = reader.ReadState();
        Assert.Equal("Abyss of Time: Malebolge - B5F", Mod.BuildPresence(malebolge, spoilerOn, SessionStart, null).Details);

        // 3. Battle inside Malebolge B5F.
        harness.IsBattleActive = true;
        harness.BattleType = 0;
        harness.EncounterId = 901;
        var malebolgeBattle = reader.ReadState();
        Assert.Equal("In Battle - Abyss of Time: Malebolge", Mod.BuildPresence(malebolgeBattle, spoilerOn, SessionStart, BattleStart).Details);
        Assert.Equal("Lv. 35 | B5F | ¥42,000", Mod.BuildPresence(malebolgeBattle, spoilerOn, SessionStart, BattleStart).State);

        // 4. Late-game Colosseo Purgatorio fight (EncounterId 1202) is spoiler-masked when HideSpoilers = true.
        harness.IsDungeonActive = false;
        harness.FieldMajor = 409;
        harness.EncounterId = 1202;
        harness.PlayerLevel = 74;
        var colosseo = reader.ReadState();
        Assert.Equal("In a Battle", Mod.BuildPresence(colosseo, spoilerOn, SessionStart, BattleStart).Details);
        Assert.Equal("In Battle - Colosseo Purgatorio", Mod.BuildPresence(colosseo, spoilerOff, SessionStart, BattleStart).Details);
        Assert.Equal("Lv. 74 | ¥42,000", Mod.BuildPresence(colosseo, spoilerOff, SessionStart, BattleStart).State);
    }

    [Fact]
    public void InGameSaveLoad_PreventsHybridSaveBleedAndResetsCleanlyOnEpisodeOrTitleSwitch()
    {
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 75, // June 15
            RawMonth = 6,
            RawDay = 15,
            RawTimeOfDay = (int)P3RTimeOfDay.DarkHour,
            FieldMajor = 203,
            FieldMinor = 101,
            IsDungeonActive = true,
            DungeonFloorNo = 42,
            PlayerLevel = 28,
            Yen = 15000
        };

        using var reader = harness.CreateReader(readYen: true);
        var initial = reader.ReadState();
        Assert.Equal(6, initial.Month);
        Assert.Equal(28, initial.PlayerLevel);

        // Mid-load fade frame: date/level/yen jump to endgame Save B while old FieldMajor (203) is still resident.
        harness.DaysSinceApril1 = 295; // Jan 21
        harness.RawMonth = 1;
        harness.RawDay = 21;
        harness.PlayerLevel = 85;
        harness.Yen = 950000;

        var fadeFrame = reader.ReadState();
        Assert.Equal(6, fadeFrame.Month);
        Assert.Equal(28, fadeFrame.PlayerLevel);
        Assert.Equal("Tartarus: Arqa", fadeFrame.BlockName);

        // Next frame finishes loading Save B in Iwatodai Dorm Lounge (102_102).
        harness.RawSequenceId = (int)P3RSequenceType.Field;
        harness.IsDungeonActive = false;
        harness.DungeonFloorNo = 0;
        harness.FieldMajor = 102;
        harness.FieldMinor = 102;
        harness.RawTimeOfDay = (int)P3RTimeOfDay.Evening;

        var loadedSaveB = reader.ReadState();
        Assert.Equal(1, loadedSaveB.Month);
        Assert.Equal(21, loadedSaveB.Day);
        Assert.Equal(85, loadedSaveB.PlayerLevel);
        Assert.Equal("Iwatodai Dorm - Lounge", loadedSaveB.LocationName);
        Assert.True(loadedSaveB.IsEndgameDate);

        // Return to Title Screen resets all session caches cleanly.
        harness.RawSequenceId = (int)P3RSequenceType.Title;
        var title = reader.ReadState();
        Assert.Equal(P3RActivityKind.MainMenu, title.Activity);
        Assert.Equal("On the Title Screen", Mod.BuildPresence(title, new Config(), SessionStart, null).Details);
    }

    [Fact]
    public void MovieCutscene_CalendarTransition_AndSocialLinkEvent_FormatCleanly()
    {
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 38, // May 9, 2009 (Full Moon)
            RawMonth = 5,
            RawDay = 9,
            RawMoonAge = 14,
            RawTimeOfDay = (int)P3RTimeOfDay.AfterSchool,
            FieldMajor = 101,
            FieldMinor = 121,
            PlayerLevel = 16
        };

        using var reader = harness.CreateReader();
        var config = new Config { HideSpoilers = true };
        reader.ReadState();

        // 1. Social Link Event.
        harness.RawSequenceId = (int)P3RSequenceType.SocialLinkEvent;
        var slState = reader.ReadState();
        Assert.Equal("Spending Time with a Social Link", Mod.BuildPresence(slState, config, SessionStart, null).Details);

        // 2. Anime Cutscene / Movie.
        harness.IsMoviePlaying = true;
        var movieState = reader.ReadState();
        Assert.Equal("Watching an Anime Cutscene", Mod.BuildPresence(movieState, config, SessionStart, null).Details);
        harness.IsMoviePlaying = false;

        // 3. Calendar Day Change.
        harness.IsCalendarTransition = true;
        harness.CalendarChangeType = 2;
        var calState = reader.ReadState();
        Assert.Equal("Turning the Calendar", Mod.BuildPresence(calState, config, SessionStart, null).Details);
    }

    [Fact]
    public void BootSplash_Seq9AndUninitializedField101_StaysOnTitleScreenWithoutFlashingGekkoukan()
    {
        // Reproduces exact live-log startup frame before Title Screen: seq=9, field=101_101, date=4/1, time=0, lv=0.
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Boot,
            DaysSinceApril1 = 0,
            RawMonth = 4,
            RawDay = 1,
            RawTimeOfDay = 0,
            FieldMajor = 101,
            FieldMinor = 101,
            PlayerLevel = 0,
            Yen = 0
        };

        using var reader = harness.CreateReader();
        var config = new Config();

        var bootState = reader.ReadState();
        Assert.Equal(P3RActivityKind.MainMenu, bootState.Activity);
        Assert.Equal("On the Title Screen", Mod.BuildPresence(bootState, config, SessionStart, null).Details);

        // Even if sequence momentarily reads unknown (-1) with uninitialized field=101_101 / time=0 / lv=0 before entering game:
        harness.RawSequenceId = -1;
        var uninitState = reader.ReadState();
        Assert.Equal(P3RActivityKind.MainMenu, uninitState.Activity);

        // Once real gameplay loads (seq=5, field=102_102, Evening, Lv. 99), transitions cleanly into the dorm.
        harness.RawSequenceId = (int)P3RSequenceType.Field;
        harness.DaysSinceApril1 = 77;
        harness.RawMonth = 6;
        harness.RawDay = 17;
        harness.RawTimeOfDay = (int)P3RTimeOfDay.Evening;
        harness.FieldMajor = 102;
        harness.FieldMinor = 102;
        harness.PlayerLevel = 99;
        var dormState = reader.ReadState();
        Assert.Equal("Iwatodai Dorm - Lounge", Mod.BuildPresence(dormState, config, SessionStart, null).Details);
    }

    [Fact]
    public void ProceduralDungeonMajors_299And499_ResolveFloorsAndTartarusShadowBattle()
    {
        // Live P3R procedural Tartarus floors report seq=5(Field), field=299_<floor>.
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 77, // June 17
            RawMonth = 6,
            RawDay = 17,
            RawMoonAge = 23,
            RawTimeOfDay = (int)P3RTimeOfDay.DarkHour,
            FieldMajor = 299,
            FieldMinor = 68,
            IsDungeonActive = false, // Even if g_DungeonObj momentarily lags, 299_68 must resolve Arqa Floor 68F!
            DungeonFloorNo = 0,
            PlayerLevel = 99,
            Yen = 56194
        };

        using var reader = harness.CreateReader(readYen: true);
        var config = new Config { HideSpoilers = true, ShowYen = true };

        var arqa = reader.ReadState();
        Assert.Equal("Tartarus: Arqa - Floor 68F", Mod.BuildPresence(arqa, config, SessionStart, null).Details);
        Assert.Equal(68, arqa.DungeonFloor);

        // Normal Tartarus shadow encounter on Thebel 2F (field=299_2, BattleType=0, IsBossFlag=false).
        harness.FieldMajor = 299;
        harness.FieldMinor = 2;
        harness.IsDungeonActive = true;
        harness.DungeonFloorNo = 2;
        var thebel = reader.ReadState();
        Assert.Equal("Tartarus: Thebel - Floor 2F", Mod.BuildPresence(thebel, config, SessionStart, null).Details);

        harness.IsBattleActive = true;
        harness.BattleType = 0;
        harness.EncounterId = 105;
        var shadowFight = reader.ReadState();
        var fightPresence = Mod.BuildPresence(shadowFight, config, SessionStart, BattleStart);
        Assert.Equal("In Battle - Tartarus: Thebel", fightPresence.Details);
        Assert.Equal("Lv. 99 | Floor 2F | ¥56,194", fightPresence.State);

        // Procedural Abyss of Time floor 499_18 -> Cocytus B6F.
        var astrea499 = P3RStateReader.ResolveFieldInfo(
            499, 18, P3RSequenceType.Field, isDungeonActive: false, dungeonFloorNo: 0,
            isEpisodeAigis: true, isStoryBoss: false, isEndgameDate: false);
        Assert.Equal(P3RActivityKind.AbyssOfTime, astrea499.Activity);
        Assert.Equal("Abyss of Time: Cocytus", astrea499.BlockName);
        Assert.Equal("B6F", astrea499.FloorName);
    }

    [Fact]
    public void VelvetRoomAndShop_FieldZero_StopsDebugLogSpamAcrossIdleTicks()
    {
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 77,
            RawMonth = 6,
            RawDay = 17,
            RawTimeOfDay = (int)P3RTimeOfDay.Evening,
            FieldMajor = 103,
            FieldMinor = 101,
            PlayerLevel = 99,
            Yen = 56194
        };

        int logCount = 0;
        var countingLogger = CountingLoggerProxy.Create(() => logCount++);
        using var reader = new P3RStateReader(countingLogger, () => true, () => true, () => true, () => true, harness);

        reader.ReadState(); // Enters Paulownia Mall (1 log)
        harness.RawSequenceId = (int)P3RSequenceType.VelvetRoom;
        harness.FieldMajor = 0;
        harness.FieldMinor = 0;

        reader.ReadState(); // Enters Velvet Room (1 log)
        int afterEnter = logCount;

        // 5 consecutive idle polls in Velvet Room with field=0_0 must produce ZERO additional logs!
        for (int i = 0; i < 5; i++)
            reader.ReadState();

        Assert.Equal(afterEnter, logCount);
    }

    [Fact]
    public void Seq11DayTransition_TimeRollover_SocialLinkWipe_AndLunchtimeVsEveningEvents_BehaveAccurately()
    {
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 77,
            RawMonth = 6,
            RawDay = 17,
            RawTimeOfDay = (int)P3RTimeOfDay.DarkHour,
            FieldMajor = 299,
            FieldMinor = 68,
            IsDungeonActive = true,
            DungeonFloorNo = 68,
            PlayerLevel = 99,
            Yen = 50000
        };

        using var reader = harness.CreateReader(readYen: true);
        var config = new Config { HideSpoilers = false, ShowYen = true };

        var tartarus = reader.ReadState();
        Assert.Equal("Tartarus: Arqa - Floor 68F", Mod.BuildPresence(tartarus, config, SessionStart, null).Details);

        harness.DaysSinceApril1 = 78;
        harness.RawMonth = 6;
        harness.RawDay = 18;
        harness.RawTimeOfDay = (int)P3RTimeOfDay.EarlyMorning;
        harness.FieldMajor = 0;
        harness.FieldMinor = 0;
        harness.IsDungeonActive = false;
        harness.DungeonFloorNo = 0;
        harness.RawSequenceId = (int)P3RSequenceType.DayTransition;

        var morningTransition = reader.ReadState();
        Assert.False(morningTransition.IsInTartarus);
        Assert.Equal("Heading to School", Mod.BuildPresence(morningTransition, config, SessionStart, null).Details);

        harness.RawSequenceId = (int)P3RSequenceType.Field;
        harness.FieldMajor = 102;
        harness.FieldMinor = 102;
        harness.RawTimeOfDay = (int)P3RTimeOfDay.Noon;
        reader.ReadState();

        harness.RawSequenceId = (int)P3RSequenceType.Event;
        var lunchEvent = reader.ReadState();
        Assert.Equal("On Lunch Break", Mod.BuildPresence(lunchEvent, config, SessionStart, null).Details);

        harness.RawTimeOfDay = (int)P3RTimeOfDay.PM;
        var afternoonEvent = reader.ReadState();
        Assert.Equal("In a Story Scene", Mod.BuildPresence(afternoonEvent, config, SessionStart, null).Details);

        harness.RawTimeOfDay = (int)P3RTimeOfDay.AfterSchool;
        harness.RawSequenceId = (int)P3RSequenceType.SocialLinkEvent;
        var slAfterSchool = reader.ReadState();
        Assert.Equal("In a Story Scene", Mod.BuildPresence(slAfterSchool, config, SessionStart, null).Details);

        var slSteady = reader.ReadState();
        Assert.Equal("Spending Time with a Social Link", Mod.BuildPresence(slSteady, config, SessionStart, null).Details);

        harness.RawTimeOfDay = (int)P3RTimeOfDay.Evening;
        var slAfterTimeChange = reader.ReadState();
        Assert.Equal("Catching Up at Iwatodai Dorm", Mod.BuildPresence(slAfterTimeChange, config, SessionStart, null).Details);
    }

    [Fact]
    public void PresencePushScheduler_DebouncesCoalescesRateLimitsAndSupportsImmediateYenRefresh()
    {
        var scheduler = new PresencePushScheduler();
        var p1 = new DiscordRPC.RichPresence { Details = "Floor 124F" };
        var p2 = new DiscordRPC.RichPresence { Details = "Floor 125F" };
        var p3 = new DiscordRPC.RichPresence { Details = "Floor 126F" };
        var pYen = new DiscordRPC.RichPresence { Details = "Floor 126F", State = "¥60,000" };

        scheduler.Offer("f124", p1, 0);
        Assert.False(scheduler.TryTakeDue(200, out _, out _));

        scheduler.Offer("f125", p2, 250);
        Assert.False(scheduler.TryTakeDue(500, out _, out _));

        scheduler.Offer("f126", p3, 550);
        Assert.True(scheduler.TryTakeDue(1000, out var sent1, out _));
        Assert.Equal("Floor 126F", sent1!.Details);

        scheduler.Offer("f126_yen", pYen, 1100, immediate: true);
        Assert.False(scheduler.TryTakeDue(1500, out _, out _));
        Assert.True(scheduler.TryTakeDue(2500, out var sent2, out _));
        Assert.Equal("¥60,000", sent2!.State);

        scheduler.Offer("f126_yen", pYen, 2600);
        Assert.False(scheduler.TryTakeDue(5000, out _, out _));
    }

    [Fact]
    public void MidGameSaveSwitch_SameRoomDifferentNameAndBackwardDate_UpdatesSeamlesslyWithoutDeadlockOrBleed()
    {
        var harness = new FakeP3RHarness
        {
            RawSequenceId = (int)P3RSequenceType.Field,
            DaysSinceApril1 = 77, // June 17
            RawMonth = 6,
            RawDay = 17,
            RawTimeOfDay = (int)P3RTimeOfDay.Evening,
            FieldMajor = 102,
            FieldMinor = 102, // Iwatodai Dorm - Lounge
            PlayerLevel = 53,
            Yen = 40000,
            ProtagonistName = "Makoto Yuki",
            HasHeroName = true
        };

        using var reader = harness.CreateReader(readYen: true);
        var config = new Config { ShowProtagonistName = true, ShowPlayerLevel = true };

        var saveA = reader.ReadState();
        Assert.Equal("Makoto Yuki", saveA.ProtagonistName);
        Assert.Equal("06/17 (Wed) - Evening | Makoto Yuki | Lv. 53", Mod.BuildPresence(saveA, config, SessionStart, null).State);

        // Switch to Save B ALSO saved in Iwatodai Dorm Lounge (102_102) with different date, level, and protagonist name.
        harness.DaysSinceApril1 = 204; // Oct 22
        harness.RawMonth = 10;
        harness.RawDay = 22;
        harness.PlayerLevel = 99;
        harness.Yen = 900000;
        harness.ProtagonistName = "Minato Arisato";

        // First 3 fade-hold polls protect against transient cross-save fade frames.
        for (int i = 0; i < 3; i++)
        {
            var held = reader.ReadState();
            Assert.Equal("Makoto Yuki", held.ProtagonistName);
            Assert.Equal(6, held.Month);
        }

        // 4th poll releases the bounded fade hold and commits Save B cleanly (no permanent same-room deadlock!).
        var saveB = reader.ReadState();
        Assert.Equal("Minato Arisato", saveB.ProtagonistName);
        Assert.Equal(10, saveB.Month);
        Assert.Equal(22, saveB.Day);
        Assert.Equal(99, saveB.PlayerLevel);
        Assert.Equal("10/22 (Thu) - Evening | Minato Arisato | Lv. 99", Mod.BuildPresence(saveB, config, SessionStart, null).State);

        // Enter Tartarus Tziah 125F on Save B, then load an EARLIER save (Save C) in an Event with same Lv. 99 & new name.
        harness.FieldMajor = 299;
        harness.FieldMinor = 125;
        harness.IsDungeonActive = true;
        harness.DungeonFloorNo = 125;
        harness.RawTimeOfDay = (int)P3RTimeOfDay.DarkHour;
        var tziah = reader.ReadState();
        Assert.True(tziah.IsInTartarus);

        harness.DaysSinceApril1 = 38; // May 9 (backward date jump!)
        harness.RawMonth = 5;
        harness.RawDay = 9;
        harness.RawTimeOfDay = (int)P3RTimeOfDay.AfterSchool;
        harness.IsDungeonActive = false;
        harness.DungeonFloorNo = 0;
        harness.FieldMajor = 101;
        harness.FieldMinor = 121;
        harness.RawSequenceId = (int)P3RSequenceType.Event;
        harness.ProtagonistName = "Sakuya Shiomi";

        var saveC = reader.ReadState();
        Assert.False(saveC.IsInTartarus);
        Assert.Equal("Sakuya Shiomi", saveC.ProtagonistName);
        Assert.Equal("In a Story Scene", Mod.BuildPresence(saveC, config, SessionStart, null).Details);

        // Switching to an unnamed New Game (P3R initializes Name to "主人公 主人公" until 4/6 Velvet Room contract)
        // suppresses the placeholder until the player enters their protagonist name.
        harness.ProtagonistName = "主人公 主人公";
        harness.DaysSinceApril1 = 5; // April 6
        harness.RawMonth = 4;
        harness.RawDay = 6;
        harness.RawTimeOfDay = (int)P3RTimeOfDay.DarkHour;
        harness.PlayerLevel = 1;
        harness.Yen = 3000;
        harness.RawSequenceId = (int)P3RSequenceType.Field;
        harness.FieldMajor = 104;
        harness.FieldMinor = 101;
        var newGameBeforeNaming = reader.ReadState();
        Assert.Equal(string.Empty, newGameBeforeNaming.ProtagonistName);
        Assert.Equal("04/06 (Mon) - Dark Hour | Lv. 1", Mod.BuildPresence(newGameBeforeNaming, config, SessionStart, null).State);

        // Once the player enters their name at Iwatodai Dorm, it appears immediately.
        harness.ProtagonistName = "Makoto Yuki";
        var afterNaming = reader.ReadState();
        Assert.Equal("Makoto Yuki", afterNaming.ProtagonistName);
        Assert.Equal("04/06 (Mon) - Dark Hour | Makoto Yuki | Lv. 1", Mod.BuildPresence(afterNaming, config, SessionStart, null).State);

        // Switching to Episode Aigis resolves protagonist name to "Aigis".
        harness.IsEpisodeAigis = true;
        harness.DaysSinceApril1 = 0;
        harness.RawTimeOfDay = 0;
        harness.FieldMajor = 401;
        harness.FieldMinor = 101;
        harness.PlayerLevel = 35;
        var aigis = reader.ReadState();
        Assert.Equal("Aigis", aigis.ProtagonistName);
        Assert.Equal("Aigis | Lv. 35", Mod.BuildPresence(aigis, config, SessionStart, null).State);
    }

    public class CountingLoggerProxy : DispatchProxy
    {
        private Action? _onWrite;

        public static ILogger Create(Action onWrite)
        {
            var proxy = Create<ILogger, CountingLoggerProxy>();
            ((CountingLoggerProxy)(object)proxy)._onWrite = onWrite;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name.StartsWith("Write", StringComparison.Ordinal) == true)
                _onWrite?.Invoke();
            return targetMethod?.ReturnType is { IsValueType: true } rt && rt != typeof(void)
                ? Activator.CreateInstance(rt)
                : null;
        }
    }

    private sealed class FakeP3RHarness : IP3RMemorySnapshotSource
    {
        public bool HasEngine { get; set; } = true;
        public bool HasGlobalWork { get; set; } = true;
        public int RawSequenceId { get; set; } = (int)P3RSequenceType.Title;
        public bool IsMoviePlaying { get; set; }
        public bool IsCalendarTransition { get; set; }
        public byte CalendarChangeType { get; set; }
        public bool IsEpisodeAigis { get; set; }
        public int DaysSinceApril1 { get; set; } = -1;
        public int RawMonth { get; set; }
        public int RawDay { get; set; }
        public int RawMoonAge { get; set; } = -1;
        public int RawTimeOfDay { get; set; } = -1;
        public int FieldMajor { get; set; }
        public int FieldMinor { get; set; }
        public int FieldOperatorState { get; set; }
        public bool IsDungeonActive { get; set; }
        public int DungeonFloorNo { get; set; }
        public bool IsBattleActive { get; set; }
        public int BattleType { get; set; }
        public int EncounterId { get; set; }
        public bool IsBossFlag { get; set; }
        public int PlayerLevel { get; set; }
        public int Yen { get; set; }
        public bool HasPlayerStats { get; set; } = true;
        public string ProtagonistName { get; set; } = string.Empty;
        public bool HasHeroName { get; set; }

        public P3RRawSnapshot Capture() => new(
            HasEngine, HasGlobalWork, RawSequenceId, IsMoviePlaying,
            IsCalendarTransition, CalendarChangeType, IsEpisodeAigis,
            DaysSinceApril1, RawMonth, RawDay, RawMoonAge, RawTimeOfDay,
            FieldMajor, FieldMinor, FieldOperatorState,
            IsDungeonActive, DungeonFloorNo,
            IsBattleActive, BattleType, EncounterId, IsBossFlag,
            PlayerLevel, Yen, HasPlayerStats, ProtagonistName, HasHeroName);

        public P3RStateReader CreateReader(bool readMoon = true, bool readLevel = true, bool readYen = false) =>
            new(NoOpLoggerProxy.Create(), () => false, () => readMoon, () => readLevel, () => readYen, this);
    }

    public class NoOpLoggerProxy : DispatchProxy
    {
        public static ILogger Create() => Create<ILogger, NoOpLoggerProxy>();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.ReturnType is { IsValueType: true } rt && rt != typeof(void)
                ? Activator.CreateInstance(rt)
                : null;
    }
}
