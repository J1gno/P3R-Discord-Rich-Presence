using p3rpc.rpc.Configuration;
using p3rpc.rpc.Template.Configuration;
using System.Text;
using Xunit;

namespace p3rpc.rpc.Tests;

public class StressTests
{
    private static readonly DateTime SessionStart = new(2026, 5, 9, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime BattleStart = new(2026, 5, 9, 12, 5, 0, DateTimeKind.Utc);

    [Fact]
    public void Stress_BuildPresence_10000RandomizedParallelStates_NeverThrowsOrViolatesDiscordLimits()
    {
        var styles = Enum.GetValues<PresenceDisplayStyle>();
        var dateStyles = Enum.GetValues<DateDisplayStyle>();
        var activities = Enum.GetValues<P3RActivityKind>();
        var times = Enum.GetValues<P3RTimeOfDay>();
        var moons = Enum.GetValues<P3RMoonPhase>();
        var sequences = Enum.GetValues<P3RSequenceType>();

        string[] spoilerBlocks =
        {
            "Tartarus: Harabah", "Tartarus: Adamah", "Top of Tartarus",
            "Abyss of Time: Judecca", "Abyss of Time: Empyrean", "Colosseo Purgatorio"
        };

        string[] wildTemplates =
        {
            "", "   ", "X", "{Location}", "{Date} - {TimeOfDay} | {MoonPhase} | {Protagonist} | {Yen}",
            "{Protagonist} | Lv. {Level} | {Block} ({Floor})", "{NonExistent} - | - {Unknown}",
            string.Concat(Enumerable.Repeat("🌙", 80)) + " {Location}",
            new string('¥', 90) + " {Block}",
            "{{{Location}}} -- | -- ({Floor})"
        };

        string[] wildNames =
        {
            "", "A", "Makoto Yuki", "Aigis", "結城 理", "Jean-Luc",
            string.Concat(Enumerable.Repeat("藍", 50))
        };

        Parallel.For(0, 10_000, i =>
        {
            var rng = new Random(i * 7919 + 17);
            bool hideSpoilers = rng.Next(2) == 0;
            bool isSpoiler = rng.Next(3) == 0;
            bool isEndgame = rng.Next(4) == 0;
            bool isAstrea = rng.Next(3) == 0;
            int month = isEndgame ? rng.Next(1, 4) : rng.Next(4, 13);
            int day = rng.Next(1, 28);
            int year = month >= 4 ? 2009 : 2010;
            var date = new DateOnly(year, month, day);

            string block = isSpoiler ? spoilerBlocks[rng.Next(spoilerBlocks.Length)] : "Tartarus: Arqa";
            var activity = activities[rng.Next(activities.Length)];

            var state = new P3RGameState
            {
                IsReady = true,
                IsEpisodeAigis = isAstrea,
                Sequence = sequences[rng.Next(sequences.Length)],
                Activity = activity,
                Month = month,
                Day = day,
                Date = date,
                DayOfWeek = date.DayOfWeek,
                TimeOfDay = times[rng.Next(times.Length)],
                IsEndgameDate = isEndgame && !isAstrea,
                MoonPhase = moons[rng.Next(moons.Length)],
                LocationName = activity is P3RActivityKind.Tartarus or P3RActivityKind.AbyssOfTime ? block : "Iwatodai Dorm - Lounge",
                BlockName = activity is P3RActivityKind.Tartarus or P3RActivityKind.AbyssOfTime ? block : string.Empty,
                FloorName = activity is P3RActivityKind.Tartarus or P3RActivityKind.AbyssOfTime ? $"Floor {rng.Next(2, 260)}F" : string.Empty,
                IsInTartarus = activity == P3RActivityKind.Tartarus,
                IsInAbyssOfTime = activity == P3RActivityKind.AbyssOfTime,
                IsInFullMoonOperation = activity == P3RActivityKind.FullMoonOperation,
                IsInBattle = activity == P3RActivityKind.Battle,
                IsStoryBoss = isSpoiler && activity == P3RActivityKind.Battle,
                IsSpoilerArea = isSpoiler,
                ProtagonistName = wildNames[rng.Next(wildNames.Length)],
                PlayerLevel = rng.Next(-5, 110),
                Yen = rng.Next(-100, 10_000_000)
            };

            var config = new Config
            {
                DisplayStyle = styles[rng.Next(styles.Length)],
                DateStyle = dateStyles[rng.Next(dateStyles.Length)],
                HideSpoilers = hideSpoilers,
                ShowElapsedTimestamp = rng.Next(2) == 0,
                ShowBattleElapsedTimestamp = rng.Next(2) == 0,
                ShowOverworldLocation = rng.Next(2) == 0,
                ShowTartarusFloor = rng.Next(2) == 0,
                ShowDateAndTime = rng.Next(2) == 0,
                ShowMoonPhase = rng.Next(2) == 0,
                ShowBattleStatus = rng.Next(2) == 0,
                ShowProtagonistName = rng.Next(2) == 0,
                ShowPlayerLevel = rng.Next(2) == 0,
                ShowYen = rng.Next(2) == 0,
                ShowLargeImage = rng.Next(2) == 0,
                UpdateIntervalSeconds = rng.Next(-50, 200),
                CustomDetailsFormat = wildTemplates[rng.Next(wildTemplates.Length)],
                CustomStateFormat = wildTemplates[rng.Next(wildTemplates.Length)],
                CustomDungeonDetailsFormat = wildTemplates[rng.Next(wildTemplates.Length)],
                CustomBattleDetailsFormat = wildTemplates[rng.Next(wildTemplates.Length)],
                CustomBattleStateFormat = wildTemplates[rng.Next(wildTemplates.Length)],
                LargeImageTextFormat = wildTemplates[rng.Next(wildTemplates.Length)]
            };

            var presence = Mod.BuildPresence(state, config, SessionStart, BattleStart);

            AssertValidDiscordString(presence.Details);
            AssertValidDiscordString(presence.State);
            if (presence.Assets != null)
                AssertValidDiscordString(presence.Assets.LargeImageText);

            // When HideSpoilers is enabled, spoiler block/door names must never leak into Details or State.
            if (hideSpoilers && isSpoiler)
            {
                foreach (var sp in spoilerBlocks)
                {
                    Assert.DoesNotContain(sp, presence.Details ?? string.Empty);
                    Assert.DoesNotContain(sp, presence.State ?? string.Empty);
                }
            }

            // When ShowPlayerLevel is disabled, preset modes must never render a dangling "Lv." label.
            if (!config.ShowPlayerLevel && config.DisplayStyle != PresenceDisplayStyle.Custom)
            {
                Assert.DoesNotContain("Lv.", presence.Details ?? string.Empty);
                Assert.DoesNotContain("Lv.", presence.State ?? string.Empty);
            }
        });
    }

    [Fact]
    public void Stress_ResolveFieldInfo_ExhaustiveEdgeValues_NeverThrows()
    {
        int[] majors = { int.MinValue, -1, 0, 101, 102, 103, 104, 105, 106, 107, 108, 122, 123, 150, 201, 202, 206, 207, 304, 308, 401, 402, 408, 409, int.MaxValue };
        int[] minors = { -1, 0, 1, 101, 102, 103, 104, 121, 141, 151 };
        int[] floors = { -1, 0, 1, 2, 22, 69, 118, 172, 226, 264, 300 };
        var sequences = Enum.GetValues<P3RSequenceType>();

        foreach (int major in majors)
        foreach (int minor in minors)
        foreach (int floor in floors)
        foreach (var seq in sequences)
        foreach (bool isAstrea in new[] { false, true })
        {
            var info = P3RStateReader.ResolveFieldInfo(
                major, minor, seq, isDungeonActive: floor > 0, dungeonFloorNo: floor,
                isEpisodeAigis: isAstrea, isStoryBoss: false, isEndgameDate: false);

            Assert.False(string.IsNullOrWhiteSpace(info.LocationName));
        }
    }

    [Fact]
    public void Stress_UniqueTransitionAndEventLabels_AreContextAwareAndNonGeneric()
    {
        Assert.Equal("Turning the Calendar",
            P3RStateReader.ResolveTransitionLabel(P3RSequenceType.Field, 2, P3RStateReader.LastFieldContext.Dormitory, false));
        Assert.Equal("Passing Time",
            P3RStateReader.ResolveTransitionLabel(P3RSequenceType.Field, 1, P3RStateReader.LastFieldContext.Overworld, false));
        Assert.Equal("Navigating the Abyss of Time",
            P3RStateReader.ResolveTransitionLabel(P3RSequenceType.AstreaProgress, 0, P3RStateReader.LastFieldContext.AbyssOfTime, true));
        Assert.Equal("Ascending Tartarus",
            P3RStateReader.ResolveTransitionLabel(P3RSequenceType.Field, 0, P3RStateReader.LastFieldContext.Tartarus, false));

        Assert.Equal("In a Tartarus Scene",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.DarkHour, DayOfWeek.Wednesday, P3RStateReader.LastFieldContext.Tartarus, false));
        Assert.Equal("In an Abyss of Time Scene",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.Unknown, DayOfWeek.Wednesday, P3RStateReader.LastFieldContext.AbyssOfTime, true));
        Assert.Equal("Heading to School",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.EarlyMorning, DayOfWeek.Thursday, P3RStateReader.LastFieldContext.Overworld, false));
        Assert.Equal("Attending Class",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.Morning, DayOfWeek.Thursday, P3RStateReader.LastFieldContext.Overworld, false));
        Assert.Equal("Morning Scene",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.Morning, DayOfWeek.Sunday, P3RStateReader.LastFieldContext.Overworld, false));
        Assert.Equal("On Lunch Break",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.Noon, DayOfWeek.Thursday, P3RStateReader.LastFieldContext.Overworld, false));
        Assert.Equal("Catching Up at Iwatodai Dorm",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.Evening, DayOfWeek.Thursday, P3RStateReader.LastFieldContext.Dormitory, false));
        Assert.Equal("Consulting the Velvet Room",
            P3RStateReader.ResolveEventLabel(P3RTimeOfDay.AfterSchool, DayOfWeek.Thursday, P3RStateReader.LastFieldContext.VelvetRoom, false));
    }

    [Fact]
    public void Stress_SanitizeDiscordText_EmojiAndMultiByteUnicode_NeverSplitsSurrogates()
    {
        string emojis = string.Concat(Enumerable.Repeat("🌙", 40));
        string? result = Mod.SanitizeDiscordText(emojis);

        Assert.NotNull(result);
        Assert.True(Encoding.UTF8.GetByteCount(result!) <= 128);
        Assert.EndsWith("...", result);
        foreach (Rune r in result!.EnumerateRunes())
            Assert.NotEqual(Rune.ReplacementChar, r);
    }

    [Fact]
    public void Stress_ConfigurableRapidSaves_NeverDropsLiveReloadSubscriber()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"p3rpc_stress_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string configPath = Path.Combine(tempDir, "Config.json");

        Config? activeConfig = null;
        try
        {
            activeConfig = Configurable<Config>.FromFile(configPath, "StressTest");
            activeConfig.Save!();

            int reloadCount = 0;
            var latestSignal = new ManualResetEventSlim(false);
            int targetInterval = 0;

            activeConfig.ConfigurationUpdated += updated =>
            {
                activeConfig = (Config)updated;
                Interlocked.Increment(ref reloadCount);
                if (activeConfig.UpdateIntervalSeconds == Volatile.Read(ref targetInterval))
                    latestSignal.Set();
            };

            for (int step = 1; step <= 10; step++)
            {
                latestSignal.Reset();
                Volatile.Write(ref targetInterval, step + 1);
                var toSave = new Config { UpdateIntervalSeconds = step + 1, ShowYen = step % 2 == 0 };
                File.WriteAllText(configPath, System.Text.Json.JsonSerializer.Serialize(toSave, Configurable<Config>.SerializerOptions));
                Assert.True(latestSignal.Wait(TimeSpan.FromSeconds(3)), $"Live reload subscriber was lost on rapid save #{step}!");
            }

            Assert.True(reloadCount >= 10);
            Assert.Equal(11, activeConfig!.UpdateIntervalSeconds);
        }
        finally
        {
            activeConfig?.DisposeEvents();
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void AssertValidDiscordString(string? text)
    {
        if (text == null)
            return;

        Assert.True(text.Length >= 2, $"Discord rejects 1-char strings: '{text}'");
        Assert.True(Encoding.UTF8.GetByteCount(text) <= 128, $"Exceeded 128 UTF-8 bytes: '{text}'");
        foreach (Rune r in text.EnumerateRunes())
            Assert.NotEqual(Rune.ReplacementChar, r);
    }
}
