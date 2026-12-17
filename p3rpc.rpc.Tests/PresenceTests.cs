using p3rpc.rpc.Configuration;
using Xunit;

namespace p3rpc.rpc.Tests;

public class PresenceTests
{
    private static readonly DateTime SessionStart = new(2026, 4, 18, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime BattleStart = new(2026, 4, 18, 12, 5, 0, DateTimeKind.Utc);

    [Fact]
    public void BuildPresence_StandardOverworld_FormatsCleanly()
    {
        var config = new Config();
        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Overworld,
            Month = 4,
            Day = 18,
            Date = new DateOnly(2009, 4, 18),
            DayOfWeek = DayOfWeek.Saturday,
            TimeOfDay = P3RTimeOfDay.AfterSchool,
            MoonPhase = P3RMoonPhase.WaningCrescent,
            LocationName = "Iwatodai Dorm - Lounge",
            PlayerLevel = 12,
            Yen = 54000
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, null);

        Assert.Equal("Iwatodai Dorm - Lounge", presence.Details);
        Assert.Equal("04/18 (Sat) - After School | Waning Crescent | Lv. 12", presence.State);
        Assert.Equal("p3r_logo", presence.Assets.LargeImageKey);
    }

    [Fact]
    public void BuildPresence_ShowPlayerLevelToggle_WorksAcrossAllActivities()
    {
        var overworld = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Overworld,
            Date = new DateOnly(2009, 6, 8),
            TimeOfDay = P3RTimeOfDay.AfterSchool,
            MoonPhase = P3RMoonPhase.FullMoon,
            LocationName = "Paulownia Mall",
            PlayerLevel = 32,
            Yen = 8466
        };

        var tartarus = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Tartarus,
            Date = new DateOnly(2009, 6, 7),
            TimeOfDay = P3RTimeOfDay.DarkHour,
            LocationName = "Tartarus: Arqa",
            BlockName = "Tartarus: Arqa",
            FloorName = "Floor 42F",
            IsInTartarus = true,
            PlayerLevel = 32,
            Yen = 8466
        };

        var battle = tartarus with
        {
            Activity = P3RActivityKind.Battle,
            IsInBattle = true
        };

        var levelOn = new Config { ShowPlayerLevel = true, ShowYen = true };
        var levelOff = new Config { ShowPlayerLevel = false, ShowYen = true };

        Assert.Equal("06/08 (Mon) - After School | Full Moon | Lv. 32 | ¥8,466", Mod.BuildPresence(overworld, levelOn, SessionStart, null).State);
        Assert.Equal("06/08 (Mon) - After School | Full Moon | ¥8,466", Mod.BuildPresence(overworld, levelOff, SessionStart, null).State);

        Assert.Equal("06/07 (Sun) - Dark Hour | Lv. 32 | ¥8,466", Mod.BuildPresence(tartarus, levelOn, SessionStart, null).State);
        Assert.Equal("06/07 (Sun) - Dark Hour | ¥8,466", Mod.BuildPresence(tartarus, levelOff, SessionStart, null).State);

        Assert.Equal("Lv. 32 | Floor 42F | ¥8,466", Mod.BuildPresence(battle, levelOn, SessionStart, BattleStart).State);
        Assert.Equal("Floor 42F | ¥8,466", Mod.BuildPresence(battle, levelOff, SessionStart, BattleStart).State);

        var customOff = new Config
        {
            DisplayStyle = PresenceDisplayStyle.Custom,
            ShowPlayerLevel = false,
            CustomStateFormat = "Lv. {Level} Exploring"
        };
        Assert.Equal("Exploring", Mod.BuildPresence(overworld, customOff, SessionStart, null).State);
    }

    [Fact]
    public void BuildPresence_ShowYenEnabled_AppearsImmediatelyInStandardMode()
    {
        var config = new Config { ShowYen = true };
        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Overworld,
            Month = 5,
            Day = 9,
            Date = new DateOnly(2009, 5, 9),
            DayOfWeek = DayOfWeek.Saturday,
            TimeOfDay = P3RTimeOfDay.Evening,
            MoonPhase = P3RMoonPhase.FullMoon,
            LocationName = "Iwatodai Strip Mall",
            Yen = 12450
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, null);

        Assert.Equal("Iwatodai Strip Mall", presence.Details);
        Assert.Equal("05/09 (Sat) - Evening | Full Moon | ¥12,450", presence.State);
    }

    [Fact]
    public void BuildPresence_DetailedAndMinimalPresets_ChangeDisplayedFields()
    {
        var tartarus = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Tartarus,
            Month = 6,
            Day = 15,
            Date = new DateOnly(2009, 6, 15),
            DayOfWeek = DayOfWeek.Monday,
            TimeOfDay = P3RTimeOfDay.DarkHour,
            MoonPhase = P3RMoonPhase.LastQuarter,
            LocationName = "Tartarus: Arqa",
            BlockName = "Tartarus: Arqa",
            FloorName = "Floor 55F",
            IsInTartarus = true,
            PlayerLevel = 28,
            Yen = 8046
        };

        var standard = Mod.BuildPresence(tartarus, new Config { DisplayStyle = PresenceDisplayStyle.Standard, ShowYen = true }, SessionStart, null);
        Assert.Equal("Tartarus: Arqa - Floor 55F", standard.Details);
        Assert.Equal("06/15 (Mon) - Dark Hour | Lv. 28 | ¥8,046", standard.State);

        var detailed = Mod.BuildPresence(tartarus, new Config { DisplayStyle = PresenceDisplayStyle.Detailed, ShowYen = true }, SessionStart, null);
        Assert.Equal("06/15 (Mon) - Dark Hour | Half Moon | Lv. 28 | ¥8,046", detailed.State);

        var minimal = Mod.BuildPresence(tartarus, new Config { DisplayStyle = PresenceDisplayStyle.Minimal, ShowYen = true }, SessionStart, null);
        Assert.Equal("Tartarus: Arqa", minimal.Details);
        Assert.Equal("06/15 (Mon) - Dark Hour", minimal.State);
    }

    [Theory]
    [InlineData(DateDisplayStyle.MonthDayWithWeekday, "05/09 (Sat)")]
    [InlineData(DateDisplayStyle.DayMonthWithWeekday, "09/05 (Sat)")]
    [InlineData(DateDisplayStyle.MonthNameWithWeekday, "May 9 (Sat)")]
    [InlineData(DateDisplayStyle.MonthDayOnly, "05/09")]
    public void BuildPresence_DateStyleDropdown_FormatsAllPresets(DateDisplayStyle style, string expectedDate)
    {
        var config = new Config { DateStyle = style, ShowMoonPhase = false };
        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Overworld,
            Month = 5,
            Day = 9,
            Date = new DateOnly(2009, 5, 9),
            DayOfWeek = DayOfWeek.Saturday,
            TimeOfDay = P3RTimeOfDay.AfterSchool,
            LocationName = "Naganaki Shrine"
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, null);
        Assert.Equal($"{expectedDate} - After School", presence.State);
    }

    [Fact]
    public void BuildPresence_CustomStyle_SupportsP3RAndMigratedTokens()
    {
        var config = new Config
        {
            DisplayStyle = PresenceDisplayStyle.Custom,
            CustomDetailsFormat = "[{Episode}] {Location}",
            CustomStateFormat = "{Weather} | Lv. {Level} | {Yen}",
            ShowYen = true
        };
        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Overworld,
            LocationName = "Gekkoukan High - Rooftop",
            MoonPhase = P3RMoonPhase.FullMoon,
            PlayerLevel = 55,
            Yen = 12000
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, null);

        Assert.Equal("[Main Story] Gekkoukan High - Rooftop", presence.Details);
        Assert.Equal("Full Moon | Lv. 55 | ¥12,000", presence.State);
    }

    [Fact]
    public void BuildPresence_HideSpoilers_MasksEndgameTartarusAndJanuaryDate()
    {
        var config = new Config { HideSpoilers = true };
        var resolved = P3RStateReader.ResolveFieldInfo(
            major: 207, minor: 101, sequence: P3RSequenceType.Field,
            isDungeonActive: true, dungeonFloorNo: 254, isEpisodeAigis: false,
            isStoryBoss: false, isEndgameDate: true);

        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = resolved.Activity,
            Month = 1,
            Day = 31,
            Date = new DateOnly(2010, 1, 31),
            DayOfWeek = DayOfWeek.Sunday,
            TimeOfDay = P3RTimeOfDay.DarkHour,
            MoonPhase = P3RMoonPhase.FullMoon,
            IsEndgameDate = true,
            LocationName = resolved.LocationName,
            BlockName = resolved.BlockName,
            FloorName = resolved.FloorName,
            IsInTartarus = resolved.IsInTartarus,
            IsSpoilerArea = resolved.IsSpoiler,
            PlayerLevel = 88
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, null);

        Assert.Equal("Exploring Tartarus", presence.Details);
        Assert.Equal("Lv. 88", presence.State);
        Assert.Equal("p3r_logo", presence.Assets.LargeImageKey);
    }

    [Fact]
    public void BuildPresence_PrivacyToggles_CleanlyOmitHiddenFields()
    {
        var config = new Config
        {
            ShowDateAndTime = false,
            ShowMoonPhase = true,
            ShowOverworldLocation = false
        };

        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Overworld,
            Date = new DateOnly(2009, 5, 10),
            TimeOfDay = P3RTimeOfDay.Evening,
            MoonPhase = P3RMoonPhase.WaningGibbous,
            LocationName = "Port Island Station"
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, null);

        Assert.Equal("Exploring Tatsumi Port Island", presence.Details);
        Assert.Equal("Waning Gibbous", presence.State);
    }

    [Fact]
    public void BuildPresence_BattleMode_ShowsLevelFloorAndDefaultSessionTimestamp()
    {
        var config = new Config { HideSpoilers = false };
        Assert.False(config.ShowBattleElapsedTimestamp);

        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Battle,
            LocationName = "Tartarus: Thebel",
            BlockName = "Tartarus: Thebel",
            FloorName = "Floor 14F",
            IsInTartarus = true,
            IsInBattle = true,
            PlayerLevel = 11
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, BattleStart);

        Assert.Equal("In Battle - Tartarus: Thebel", presence.Details);
        Assert.Equal("Lv. 11 | Floor 14F", presence.State);
        Assert.Equal(new DiscordRPC.Timestamps(SessionStart).StartUnixMilliseconds, presence.Timestamps.StartUnixMilliseconds);

        config.ShowBattleElapsedTimestamp = true;
        var withBattleTimer = Mod.BuildPresence(state, config, SessionStart, BattleStart);
        Assert.Equal(new DiscordRPC.Timestamps(BattleStart).StartUnixMilliseconds, withBattleTimer.Timestamps.StartUnixMilliseconds);
    }

    [Fact]
    public void BuildPresence_BattleWithHiddenTartarus_DoesNotShowAwkwardPrefix()
    {
        var config = new Config
        {
            HideSpoilers = false,
            ShowBattleStatus = true,
            ShowTartarusFloor = false,
            ShowPlayerLevel = true
        };

        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Battle,
            LocationName = "Tartarus: Yabbashah",
            BlockName = "Tartarus: Yabbashah",
            FloorName = "Floor 85F",
            IsInTartarus = true,
            IsInBattle = true,
            PlayerLevel = 44
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, BattleStart);

        Assert.Equal("In Battle", presence.Details);
        Assert.Equal("Lv. 44", presence.State);
    }

    [Fact]
    public void BuildPresence_BattleStatusDisabled_HidesBattleLabel()
    {
        var config = new Config
        {
            HideSpoilers = false,
            ShowBattleStatus = false,
            ShowOverworldLocation = false
        };

        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Battle,
            LocationName = "Full Moon Operation",
            IsInBattle = true
        };

        var presence = Mod.BuildPresence(state, config, SessionStart, BattleStart);

        Assert.Equal("Exploring Tatsumi Port Island", presence.Details);
    }

    [Theory]
    [InlineData(101, 101, false, "Gekkoukan High - Entranceway")]
    [InlineData(101, 121, false, "Gekkoukan High - Classroom 2-F")]
    [InlineData(101, 141, false, "Gekkoukan High - Rooftop")]
    [InlineData(102, 102, false, "Iwatodai Dorm - Lounge")]
    [InlineData(102, 121, false, "Iwatodai Dorm - Your Room")]
    [InlineData(102, 141, false, "Iwatodai Dorm - Command Room")]
    [InlineData(122, 102, true, "Iwatodai Dorm - Lounge")]
    [InlineData(122, 121, true, "Iwatodai Dorm - 2F Room")]
    [InlineData(103, 101, false, "Paulownia Mall")]
    [InlineData(103, 111, false, "Paulownia Mall - Club Escapade")]
    [InlineData(103, 112, false, "Paulownia Mall - Chagall Café")]
    [InlineData(104, 101, false, "Port Island Station")]
    [InlineData(105, 102, false, "Iwatodai Strip Mall")]
    [InlineData(105, 122, false, "Iwatodai Strip Mall - Hagakure Ramen")]
    [InlineData(106, 101, false, "Naganaki Shrine")]
    [InlineData(107, 101, false, "Yakushima - Beach")]
    [InlineData(108, 101, false, "Kyoto - Ryokan")]
    [InlineData(401, 101, true, "Desert of Doors")]
    public void ResolveFieldInfo_OverworldMajors_MatchP3RFieldTable(int major, int minor, bool isAstrea, string expected)
    {
        var resolved = P3RStateReader.ResolveFieldInfo(
            major, minor, P3RSequenceType.Field,
            isDungeonActive: false, dungeonFloorNo: 0, isEpisodeAigis: isAstrea,
            isStoryBoss: false, isEndgameDate: false);

        Assert.Equal(P3RActivityKind.Overworld, resolved.Activity);
        Assert.Equal(expected, resolved.LocationName);
    }

    [Theory]
    [InlineData(201, 101, false, 0, "Tartarus", "Gates", P3RActivityKind.Tartarus, false)]
    [InlineData(201, 102, false, 1, "Tartarus", "Entrance", P3RActivityKind.Tartarus, false)]
    [InlineData(201, 103, false, 0, "Velvet Room", "", P3RActivityKind.VelvetRoom, false)]
    [InlineData(202, 101, true, 12, "Tartarus: Thebel", "Floor 12F", P3RActivityKind.Tartarus, false)]
    [InlineData(203, 101, true, 42, "Tartarus: Arqa", "Floor 42F", P3RActivityKind.Tartarus, false)]
    [InlineData(204, 101, true, 90, "Tartarus: Yabbashah", "Floor 90F", P3RActivityKind.Tartarus, false)]
    [InlineData(205, 101, true, 145, "Tartarus: Tziah", "Floor 145F", P3RActivityKind.Tartarus, false)]
    [InlineData(206, 101, true, 200, "Tartarus: Harabah", "Floor 200F", P3RActivityKind.Tartarus, true)]
    [InlineData(207, 101, true, 255, "Tartarus: Adamah", "Floor 255F", P3RActivityKind.Tartarus, true)]
    [InlineData(207, 104, false, 0, "Top of Tartarus", "264F", P3RActivityKind.Tartarus, true)]
    [InlineData(304, 102, false, 0, "Champs de Fleurs", "2F", P3RActivityKind.FullMoonOperation, false)]
    [InlineData(308, 101, false, 0, "Moonlight Bridge", "Full Moon Operation", P3RActivityKind.FullMoonOperation, true)]
    public void ResolveFieldInfo_TartarusAndFullMoonOps_ResolveAccurately(
        int major, int minor, bool isDng, int floorNo,
        string expectedLocation, string expectedFloor, P3RActivityKind expectedActivity, bool expectedSpoiler)
    {
        var resolved = P3RStateReader.ResolveFieldInfo(
            major, minor, P3RSequenceType.Field,
            isDungeonActive: isDng, dungeonFloorNo: floorNo, isEpisodeAigis: false,
            isStoryBoss: false, isEndgameDate: false);

        Assert.Equal(expectedActivity, resolved.Activity);
        Assert.Equal(expectedLocation, resolved.LocationName);
        Assert.Equal(expectedFloor, resolved.FloorName);
        Assert.Equal(expectedSpoiler, resolved.IsSpoiler);
    }

    [Theory]
    [InlineData(402, 5, "Abyss of Time: Malebolge", "B5F", false)]
    [InlineData(403, 18, "Abyss of Time: Cocytus", "B6F", false)]
    [InlineData(404, 35, "Abyss of Time: Caina", "B8F", false)]
    [InlineData(405, 60, "Abyss of Time: Antenora", "B13F", false)]
    [InlineData(406, 80, "Abyss of Time: Ptolomea", "B8F", false)]
    [InlineData(407, 110, "Abyss of Time: Judecca", "B13F", true)]
    [InlineData(408, 148, "Abyss of Time: Empyrean", "B26F", true)]
    [InlineData(401, 20, "Abyss of Time: Cocytus", "B8F", false)]
    [InlineData(401, 130, "Abyss of Time: Empyrean", "B8F", true)]
    public void ResolveFieldInfo_EpisodeAigisAbyssOfTime_ResolvesAllSevenDoors(
        int major, int floorNo, string expectedBlock, string expectedFloor, bool expectedSpoiler)
    {
        var resolved = P3RStateReader.ResolveFieldInfo(
            major, 101, P3RSequenceType.Field,
            isDungeonActive: true, dungeonFloorNo: floorNo, isEpisodeAigis: true,
            isStoryBoss: false, isEndgameDate: false);

        Assert.Equal(P3RActivityKind.AbyssOfTime, resolved.Activity);
        Assert.Equal(expectedBlock, resolved.BlockName);
        Assert.Equal(expectedFloor, resolved.FloorName);
        Assert.Equal(expectedSpoiler, resolved.IsSpoiler);
    }

    [Fact]
    public void BuildPresence_VelvetRoom_OmitsMoonPhaseInStandardAndShowsInDetailed()
    {
        var state = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.VelvetRoom,
            Activity = P3RActivityKind.VelvetRoom,
            Date = new DateOnly(2009, 6, 15),
            TimeOfDay = P3RTimeOfDay.AfterSchool,
            MoonPhase = P3RMoonPhase.LastQuarter,
            LocationName = "Velvet Room",
            IsVelvetRoom = true,
            PlayerLevel = 32,
            Yen = 8466
        };

        var standard = Mod.BuildPresence(state, new Config { DisplayStyle = PresenceDisplayStyle.Standard }, SessionStart, null);
        Assert.Equal("Velvet Room", standard.Details);
        Assert.Equal("06/15 (Mon) - After School | Lv. 32", standard.State);

        var detailed = Mod.BuildPresence(state, new Config { DisplayStyle = PresenceDisplayStyle.Detailed }, SessionStart, null);
        Assert.Equal("06/15 (Mon) - After School | Half Moon | Lv. 32", detailed.State);
    }

    [Fact]
    public void ResolveCalendarDate_Matches2009CalendarAndMoonPhases()
    {
        // April 1, 2009 = Day 0 (Wednesday); April 6, 2009 = Day 5 (Monday); March 5, 2010 = Day 338 (Friday).
        var apr1 = P3RStateReader.ResolveCalendarDate(0, 0, 0, isEpisodeAigis: false);
        Assert.Equal(new DateOnly(2009, 4, 1), apr1.Date);
        Assert.Equal(DayOfWeek.Wednesday, apr1.DayOfWeek);
        Assert.False(apr1.IsEndgameDate);

        var apr6 = P3RStateReader.ResolveCalendarDate(5, 0, 0, isEpisodeAigis: false);
        Assert.Equal(new DateOnly(2009, 4, 6), apr6.Date);
        Assert.Equal(DayOfWeek.Monday, apr6.DayOfWeek);

        var jan31 = P3RStateReader.ResolveCalendarDate(305, 1, 31, isEpisodeAigis: false);
        Assert.Equal(new DateOnly(2010, 1, 31), jan31.Date);
        Assert.True(jan31.IsEndgameDate);

        // Episode Aigis hidden date inside Abyss of Time (days == 0) must stay unknown even if rawMonth came from Base table.
        var astreaUnknown = P3RStateReader.ResolveCalendarDate(0, 4, 1, isEpisodeAigis: true);
        Assert.True(astreaUnknown.IsDateUnknown);
        Assert.False(astreaUnknown.IsEndgameDate);

        Assert.Equal("New Moon", P3RStateReader.FormatMoonPhase(P3RStateReader.ResolveMoonPhase(0)));
        Assert.Equal("Half Moon", P3RStateReader.FormatMoonPhase(P3RStateReader.ResolveMoonPhase(7)));
        Assert.Equal("Full Moon", P3RStateReader.FormatMoonPhase(P3RStateReader.ResolveMoonPhase(14)));
        Assert.Equal("Half Moon", P3RStateReader.FormatMoonPhase(P3RStateReader.ResolveMoonPhase(22)));
    }

    [Fact]
    public void SanitizeDiscordText_TruncatesOver128Utf8Bytes()
    {
        string longText = new('A', 200);
        string? sanitized = Mod.SanitizeDiscordText(longText);

        Assert.NotNull(sanitized);
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(sanitized!) <= 128);
        Assert.EndsWith("...", sanitized);
    }

    [Fact]
    public void Config_DiscordApplicationId_DefaultsAndAutoRestoresOnFreshOrBlankJson()
    {
        // Fresh Config instance always carries the default Discord App ID.
        var fresh = new Config();
        Assert.Equal("1575973920127852705", fresh.DiscordApplicationId);
        Assert.Equal("p3r_logo", fresh.LargeImageAssetKey);

        // Blank/whitespace assignment snaps back to the built-in default; custom IDs are preserved and trimmed.
        fresh.DiscordApplicationId = "   ";
        Assert.Equal("1575973920127852705", fresh.DiscordApplicationId);
        fresh.DiscordApplicationId = " 999888777666555444 ";
        Assert.Equal("999888777666555444", fresh.DiscordApplicationId);

        string tempDir = Path.Combine(Path.GetTempPath(), $"p3rpc_cfg_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string missingPath = Path.Combine(tempDir, "FreshConfig.json");
        string blankPath = Path.Combine(tempDir, "BlankConfig.json");
        File.WriteAllText(blankPath, """{ "DiscordApplicationId": "", "LargeImageAssetKey": "  " }""");

        Config? loadedMissing = null;
        Config? loadedBlank = null;
        try
        {
            loadedMissing = Template.Configuration.Configurable<Config>.FromFile(missingPath, "Default");
            Assert.Equal("1575973920127852705", loadedMissing.DiscordApplicationId);
            Assert.Equal("p3r_logo", loadedMissing.LargeImageAssetKey);

            loadedBlank = Template.Configuration.Configurable<Config>.FromFile(blankPath, "Default");
            Assert.Equal("1575973920127852705", loadedBlank.DiscordApplicationId);
            Assert.Equal("p3r_logo", loadedBlank.LargeImageAssetKey);
        }
        finally
        {
            loadedMissing?.DisposeEvents();
            loadedBlank?.DisposeEvents();
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void Config_CategoryDisplayOrders_PlaceAdvancedSectionAtBottom()
    {
        var props = typeof(Config).GetProperties()
            .Select(p => new
            {
                Category = p.GetCustomAttributes(typeof(System.ComponentModel.CategoryAttribute), false)
                    .Cast<System.ComponentModel.CategoryAttribute>().FirstOrDefault()?.Category,
                Order = p.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.DisplayAttribute), false)
                    .Cast<System.ComponentModel.DataAnnotations.DisplayAttribute>().FirstOrDefault()?.GetOrder()
            })
            .Where(x => x.Category != null)
            .ToList();

        Assert.All(props, p => Assert.True(p.Order.HasValue));

        int maxSimple = props.Where(p => p.Category!.StartsWith("1.")).Max(p => p.Order!.Value);
        int minVisibility = props.Where(p => p.Category!.StartsWith("2.")).Min(p => p.Order!.Value);
        int maxVisibility = props.Where(p => p.Category!.StartsWith("2.")).Max(p => p.Order!.Value);
        int minAdvanced = props.Where(p => p.Category!.StartsWith("3.")).Min(p => p.Order!.Value);

        Assert.True(maxSimple < minVisibility);
        Assert.True(maxVisibility < minAdvanced);
    }

    [Fact]
    public void BuildPresence_ShowProtagonistNameToggle_FormatsCleanlyAcrossPresetsAndUnicode()
    {
        var overworld = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Overworld,
            Date = new DateOnly(2009, 6, 8),
            TimeOfDay = P3RTimeOfDay.AfterSchool,
            MoonPhase = P3RMoonPhase.FullMoon,
            LocationName = "Paulownia Mall",
            ProtagonistName = "Makoto Yuki",
            PlayerLevel = 32,
            Yen = 8466
        };

        var tartarus = new P3RGameState
        {
            IsReady = true,
            Sequence = P3RSequenceType.Field,
            Activity = P3RActivityKind.Tartarus,
            Date = new DateOnly(2009, 6, 7),
            TimeOfDay = P3RTimeOfDay.DarkHour,
            LocationName = "Tartarus: Arqa",
            BlockName = "Tartarus: Arqa",
            FloorName = "Floor 42F",
            IsInTartarus = true,
            ProtagonistName = "Makoto Yuki",
            PlayerLevel = 32,
            Yen = 8466
        };

        var battle = tartarus with
        {
            Activity = P3RActivityKind.Battle,
            IsInBattle = true
        };

        // Default config has ShowProtagonistName = false, leaving existing output unchanged.
        var defaultCfg = new Config();
        Assert.False(defaultCfg.ShowProtagonistName);
        Assert.Equal("06/08 (Mon) - After School | Full Moon | Lv. 32", Mod.BuildPresence(overworld, defaultCfg, SessionStart, null).State);

        var nameOn = new Config { ShowProtagonistName = true, ShowPlayerLevel = true, ShowYen = true };
        Assert.Equal("06/08 (Mon) - After School | Full Moon | Makoto Yuki | Lv. 32 | ¥8,466", Mod.BuildPresence(overworld, nameOn, SessionStart, null).State);
        Assert.Equal("06/07 (Sun) - Dark Hour | Makoto Yuki | Lv. 32 | ¥8,466", Mod.BuildPresence(tartarus, nameOn, SessionStart, null).State);
        Assert.Equal("Makoto Yuki | Lv. 32 | Floor 42F | ¥8,466", Mod.BuildPresence(battle, nameOn, SessionStart, BattleStart).State);

        // Name on, Level off, Yen off -> no dangling separators.
        var nameOnly = new Config { ShowProtagonistName = true, ShowPlayerLevel = false, ShowYen = false };
        Assert.Equal("06/08 (Mon) - After School | Full Moon | Makoto Yuki", Mod.BuildPresence(overworld, nameOnly, SessionStart, null).State);
        Assert.Equal("Makoto Yuki | Floor 42F", Mod.BuildPresence(battle, nameOnly, SessionStart, BattleStart).State);

        // Minimal mode hides protagonist name just like level/yen.
        var minimal = new Config { DisplayStyle = PresenceDisplayStyle.Minimal, ShowProtagonistName = true };
        Assert.Equal("06/08 (Mon) - After School", Mod.BuildPresence(overworld, minimal, SessionStart, null).State);

        // Custom style supports {Protagonist}, {Name}, and {Hero} tokens plus Japanese UTF-8 names.
        var cjk = overworld with { ProtagonistName = "結城 理" };
        var custom = new Config
        {
            DisplayStyle = PresenceDisplayStyle.Custom,
            ShowProtagonistName = true,
            CustomDetailsFormat = "{Protagonist} @ {Location}",
            CustomStateFormat = "{Name} | Lv. {Level}"
        };
        var customPresence = Mod.BuildPresence(cjk, custom, SessionStart, null);
        Assert.Equal("結城 理 @ Paulownia Mall", customPresence.Details);
        Assert.Equal("結城 理 | Lv. 32", customPresence.State);
    }

    [Fact]
    public void DecodeHeroName_DecodesFullNameFallbackAndSanitizesUtf8()
    {
        // FullName (+0x80) preferred when populated.
        byte[] buf = new byte[P3RStateReader.Signatures.HeroNameReadLength];
        System.Text.Encoding.UTF8.GetBytes("Makoto").CopyTo(buf, 0x00);
        System.Text.Encoding.UTF8.GetBytes("Yuki").CopyTo(buf, 0x40);
        System.Text.Encoding.UTF8.GetBytes("Makoto Yuki").CopyTo(buf, 0x80);
        Assert.Equal("Makoto Yuki", P3RStateReader.DecodeHeroName(buf));

        // Falls back to FirstName + LastName if FullName is empty.
        Array.Clear(buf, 0x80, 0x81);
        Assert.Equal("Makoto Yuki", P3RStateReader.DecodeHeroName(buf));

        // CJK UTF-8 FullName decodes cleanly and strips stray control chars.
        Array.Clear(buf);
        System.Text.Encoding.UTF8.GetBytes("  結城\t\r\n 理  ").CopyTo(buf, 0x80);
        Assert.Equal("結城 理", P3RStateReader.DecodeHeroName(buf));

        // Pre-naming New Game placeholder ("主人公" / "主人公 主人公") is suppressed until the player enters a name.
        Array.Clear(buf);
        System.Text.Encoding.UTF8.GetBytes("主人公").CopyTo(buf, 0x00);
        System.Text.Encoding.UTF8.GetBytes("主人公").CopyTo(buf, 0x40);
        System.Text.Encoding.UTF8.GetBytes("主人公 主人公").CopyTo(buf, 0x80);
        Assert.Equal(string.Empty, P3RStateReader.DecodeHeroName(buf));

        // Empty or short buffer returns empty string safely.
        Array.Clear(buf);
        Assert.Equal(string.Empty, P3RStateReader.DecodeHeroName(buf));
        Assert.Equal(string.Empty, P3RStateReader.DecodeHeroName(new byte[16]));
    }
}
