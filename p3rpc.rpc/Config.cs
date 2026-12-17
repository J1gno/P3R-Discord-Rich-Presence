using p3rpc.rpc.Template.Configuration;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace p3rpc.rpc.Configuration;

public enum PresenceDisplayStyle
{
    Standard,
    Detailed,
    Minimal,
    Custom
}

public enum DateDisplayStyle
{
    MonthDayWithWeekday,
    DayMonthWithWeekday,
    MonthNameWithWeekday,
    MonthDayOnly
}

public class Config : Configurable<Config>
{
    public const string DefaultDiscordApplicationId = "1575973920127852705";
    public const string DefaultLargeImageAssetKey = "p3r_logo";

    private const string CatSimple = "1. Simple Settings";
    private const string CatVisibility = "2. What to Show on Discord";
    private const string CatAdvanced = "3. Advanced (Optional)";

    private string _discordApplicationId = DefaultDiscordApplicationId;
    private string _largeImageAssetKey = DefaultLargeImageAssetKey;

    [Category(CatSimple)]
    [Display(Order = 1)]
    [DisplayName("Enable Discord Rich Presence")]
    [Description("Turn Discord Rich Presence on or off while playing Persona 3 Reload. Changes apply immediately in-game.")]
    [DefaultValue(true)]
    public bool EnableRpc { get; set; } = true;

    [Category(CatSimple)]
    [Display(Order = 2)]
    [DisplayName("Display Style")]
    [Description("Standard: Clean layout using your checkboxes below. Detailed: Also shows Moon Phase in Tartarus/Abyss and Date/Time in Battles. Minimal: Location & Date/Time only. Custom: Uses the templates in Advanced.")]
    [DefaultValue(PresenceDisplayStyle.Standard)]
    public PresenceDisplayStyle DisplayStyle { get; set; } = PresenceDisplayStyle.Standard;

    [Category(CatSimple)]
    [Display(Order = 3)]
    [DisplayName("Date Format Style")]
    [Description("Pick how dates look on Discord: MonthDayWithWeekday (04/18 (Sat)), DayMonthWithWeekday (18/04 (Sat)), MonthNameWithWeekday (Apr 18 (Sat)), or MonthDayOnly (04/18).")]
    [DefaultValue(DateDisplayStyle.MonthDayWithWeekday)]
    public DateDisplayStyle DateStyle { get; set; } = DateDisplayStyle.MonthDayWithWeekday;

    [Category(CatSimple)]
    [Display(Order = 4)]
    [DisplayName("Hide Story Spoilers")]
    [Description("Replaces late-game Tartarus blocks (Harabah, Adamah, Top of Tartarus), January-March endgame dates, late Episode Aigis doors (Judecca, Empyrean, Colosseo Purgatorio), and story bosses with spoiler-free text.")]
    [DefaultValue(true)]
    public bool HideSpoilers { get; set; } = true;

    [Category(CatSimple)]
    [Display(Order = 5)]
    [DisplayName("Show Playtime Timer")]
    [Description("Displays how long you have been playing Persona 3 Reload on your Discord profile.")]
    [DefaultValue(true)]
    public bool ShowElapsedTimestamp { get; set; } = true;

    [Category(CatSimple)]
    [Display(Order = 6)]
    [DisplayName("Reset Timer During Battles")]
    [Description("When in a battle, shows how long the current fight has lasted instead of total session playtime.")]
    [DefaultValue(false)]
    public bool ShowBattleElapsedTimestamp { get; set; } = false;

    [Category(CatVisibility)]
    [Display(Order = 10)]
    [DisplayName("Show Port Island Locations")]
    [Description("Shows exact real-world places like Iwatodai Dorm, Gekkoukan High, Paulownia Mall, or Desert of Doors. When off, shows 'Exploring Tatsumi Port Island'.")]
    [DefaultValue(true)]
    public bool ShowOverworldLocation { get; set; } = true;

    [Category(CatVisibility)]
    [Display(Order = 11)]
    [DisplayName("Show Tartarus & Abyss of Time Details")]
    [Description("Shows which Tartarus block/floor (or Episode Aigis door/floor) you are in. When off, shows 'Exploring Tartarus' or 'Exploring the Abyss of Time'.")]
    [DefaultValue(true)]
    public bool ShowTartarusFloor { get; set; } = true;

    [Category(CatVisibility)]
    [Display(Order = 12)]
    [DisplayName("Show In-Game Date & Time")]
    [Description("Shows the calendar date and time of day (e.g., After School, Evening, Dark Hour).")]
    [DefaultValue(true)]
    public bool ShowDateAndTime { get; set; } = true;

    [Category(CatVisibility)]
    [Display(Order = 13)]
    [DisplayName("Show Moon Phase")]
    [Description("Shows the current Moon Phase (e.g., Full Moon, Half Moon, New Moon, Waxing Crescent).")]
    [DefaultValue(true)]
    public bool ShowMoonPhase { get; set; } = true;

    [Category(CatVisibility)]
    [Display(Order = 14)]
    [DisplayName("Show Battle Status")]
    [Description("Switches your Discord status to 'In Battle' while fighting Shadows.")]
    [DefaultValue(true)]
    public bool ShowBattleStatus { get; set; } = true;

    [Category(CatVisibility)]
    [Display(Order = 15)]
    [DisplayName("Show Protagonist's Name")]
    [Description("Shows your current save's protagonist name (e.g., Makoto Yuki in Base Game, Aigis in Episode Aigis) on Discord. Updates automatically if you switch saves mid-game.")]
    [DefaultValue(false)]
    public bool ShowProtagonistName { get; set; } = false;

    [Category(CatVisibility)]
    [Display(Order = 16)]
    [DisplayName("Show Protagonist's Level")]
    [Description("Shows or hides the protagonist's current level (Makoto in Base Game, Aigis in Episode Aigis, e.g. Lv. 42). Turn off for a shorter bottom line.")]
    [DefaultValue(true)]
    public bool ShowPlayerLevel { get; set; } = true;

    [Category(CatVisibility)]
    [Display(Order = 17)]
    [DisplayName("Show Current Yen")]
    [Description("Shows your current Yen balance (e.g., ¥12,450) on the bottom line.")]
    [DefaultValue(false)]
    public bool ShowYen { get; set; } = false;

    [Category(CatVisibility)]
    [Display(Order = 18)]
    [DisplayName("Show Persona 3 Reload Logo")]
    [Description("Shows the Persona 3 Reload artwork on your Discord activity card.")]
    [DefaultValue(true)]
    public bool ShowLargeImage { get; set; } = true;

    [Category(CatAdvanced)]
    [Display(Order = 20)]
    [DisplayName("Update Interval (Seconds)")]
    [Description("Legacy fallback interval (1-60 seconds). Polling is decoupled and automatic; most users don't need to change this.")]
    [DefaultValue(5)]
    public int UpdateIntervalSeconds { get; set; } = 5;

    [Category(CatAdvanced)]
    [Display(Order = 21)]
    [DisplayName("Custom Top Line (Custom Style Only)")]
    [Description("Only used when Display Style = Custom. Tokens: {Location}, {Block}, {Floor}, {Date}, {DayOfWeek}, {TimeOfDay}, {MoonPhase}, {Protagonist}, {Level}, {Yen}, {Activity}, {Episode}.")]
    [DefaultValue("{Location}")]
    public string CustomDetailsFormat { get; set; } = "{Location}";

    [Category(CatAdvanced)]
    [Display(Order = 22)]
    [DisplayName("Custom Bottom Line (Custom Style Only)")]
    [Description("Only used when Display Style = Custom. Tokens: {Location}, {Block}, {Floor}, {Date}, {DayOfWeek}, {TimeOfDay}, {MoonPhase}, {Protagonist}, {Level}, {Yen}, {Activity}, {Episode}.")]
    [DefaultValue("{Date} - {TimeOfDay} | {MoonPhase} | {Protagonist} | Lv. {Level} | {Yen}")]
    public string CustomStateFormat { get; set; } = "{Date} - {TimeOfDay} | {MoonPhase} | {Protagonist} | Lv. {Level} | {Yen}";

    [Category(CatAdvanced)]
    [Display(Order = 23)]
    [DisplayName("Custom Dungeon Top Line (Custom Style Only)")]
    [Description("Only used when Display Style = Custom while inside Tartarus or the Abyss of Time.")]
    [DefaultValue("{Block} - {Floor}")]
    public string CustomDungeonDetailsFormat { get; set; } = "{Block} - {Floor}";

    [Category(CatAdvanced)]
    [Display(Order = 24)]
    [DisplayName("Custom Battle Top Line (Custom Style Only)")]
    [Description("Only used when Display Style = Custom while in battle.")]
    [DefaultValue("In Battle - {Location}")]
    public string CustomBattleDetailsFormat { get; set; } = "In Battle - {Location}";

    [Category(CatAdvanced)]
    [Display(Order = 25)]
    [DisplayName("Custom Battle Bottom Line (Custom Style Only)")]
    [Description("Only used when Display Style = Custom while in battle.")]
    [DefaultValue("Lv. {Level} | {Floor}")]
    public string CustomBattleStateFormat { get; set; } = "Lv. {Level} | {Floor}";

    [Category(CatAdvanced)]
    [Display(Order = 26)]
    [DisplayName("Logo Hover Text")]
    [Description("Text shown when hovering over the Persona 3 Reload logo in Discord. Supports {Tokens}.")]
    [DefaultValue("{Location}")]
    public string LargeImageTextFormat { get; set; } = "{Location}";

    [Category(CatAdvanced)]
    [Display(Order = 27)]
    [DisplayName("Discord Application ID")]
    [Description("Pre-filled with the default Persona 3 Reload Rich Presence App ID (1575973920127852705). Leave as default unless you created your own Discord Developer Portal app.")]
    [DefaultValue(DefaultDiscordApplicationId)]
    public string DiscordApplicationId
    {
        get => string.IsNullOrWhiteSpace(_discordApplicationId)
            ? DefaultDiscordApplicationId
            : _discordApplicationId;
        set => _discordApplicationId = string.IsNullOrWhiteSpace(value)
            ? DefaultDiscordApplicationId
            : value.Trim();
    }

    [Category(CatAdvanced)]
    [Display(Order = 28)]
    [DisplayName("Discord Logo Asset Key")]
    [Description("Asset name uploaded in your Discord App's Art Assets. Default: 'p3r_logo'.")]
    [DefaultValue(DefaultLargeImageAssetKey)]
    public string LargeImageAssetKey
    {
        get => string.IsNullOrWhiteSpace(_largeImageAssetKey)
            ? DefaultLargeImageAssetKey
            : _largeImageAssetKey;
        set => _largeImageAssetKey = string.IsNullOrWhiteSpace(value)
            ? DefaultLargeImageAssetKey
            : value.Trim();
    }

    [Category(CatAdvanced)]
    [Display(Order = 29)]
    [DisplayName("Debug Logging")]
    [Description("Prints diagnostic state & Discord logs to the Reloaded-II console. Leave off unless troubleshooting.")]
    [DefaultValue(false)]
    public bool DebugLogging { get; set; } = false;
}

/// <summary>
/// Required by Reloaded-II's Configurator template to expose Config.json in the launcher UI.
/// </summary>
public class ConfiguratorMixin : ConfiguratorMixinBase
{
}
