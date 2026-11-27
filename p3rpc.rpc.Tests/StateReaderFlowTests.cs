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
            RawSequenceId = (int)P3RSequenceType.Dungeon,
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
        harness.RawSequenceId = (int)P3RSequenceType.Dungeon;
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
        harness.RawSequenceId = (int)P3RSequenceType.Dungeon;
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
            RawSequenceId = (int)P3RSequenceType.Dungeon,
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

        public P3RRawSnapshot Capture() => new(
            HasEngine, HasGlobalWork, RawSequenceId, IsMoviePlaying,
            IsCalendarTransition, CalendarChangeType, IsEpisodeAigis,
            DaysSinceApril1, RawMonth, RawDay, RawMoonAge, RawTimeOfDay,
            FieldMajor, FieldMinor, FieldOperatorState,
            IsDungeonActive, DungeonFloorNo,
            IsBattleActive, BattleType, EncounterId, IsBossFlag,
            PlayerLevel, Yen, HasPlayerStats);

        public P3RStateReader CreateReader(bool readMoon = true, bool readLevel = true, bool readYen = false) =>
            new(NoOpLoggerProxy.Create(), () => false, () => readMoon, () => readLevel, () => readYen, this);
    }

    public class NoOpLoggerProxy : DispatchProxy
    {
        public static ILogger Create() => Create<ILogger, NoOpLoggerProxy>();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.ReturnType.IsValueType == true ? Activator.CreateInstance(targetMethod.ReturnType) : null;
    }
}
