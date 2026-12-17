using Reloaded.Memory.SigScan.ReloadedII.Interfaces;
using Reloaded.Mod.Interfaces;
using SharedScans.Interfaces;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace p3rpc.rpc;

// Matches P3R's native ECldTimeZone enum in Xrd777.
public enum P3RTimeOfDay
{
    Unknown = -1,
    None = 0,
    EarlyMorning = 1,
    Morning = 2,
    AM = 3,
    Noon = 4,
    PM = 5,
    AfterSchool = 6,
    Evening = 7,
    DarkHour = 8,
    LateNight = 9
}

// Derived from P3R's native ECldMoonAge (0..29 -> Moon01..Moon30).
public enum P3RMoonPhase
{
    Unknown = -1,
    NewMoon = 0,
    WaxingCrescent = 1,
    FirstQuarter = 2,
    WaxingGibbous = 3,
    FullMoon = 4,
    WaningGibbous = 5,
    LastQuarter = 6,
    WaningCrescent = 7
}

// Matches P3R's USequence active sequence IDs ([g_Sequence + 0x4C]) verified in P3R.exe.
public enum P3RSequenceType
{
    None = -1,
    Event = 1,
    SocialLinkEvent = 2,
    Field = 5,
    WeaponShop = 6,
    ItemShop = 7,
    VelvetRoom = 8,
    Boot = 9,
    Title = 10,
    DayTransition = 11,
    AntiqueShop = 12,
    AstreaTitle = 13,
    AstreaProgress = 14
}

public enum P3RActivityKind
{
    Unknown,
    MainMenu,
    Loading,
    Overworld,
    VelvetRoom,
    Shop,
    Tartarus,
    AbyssOfTime,
    FullMoonOperation,
    Battle,
    Event
}

public sealed record P3RGameState
{
    public bool IsReady { get; init; }
    public bool IsLoading { get; init; }
    public bool IsEpisodeAigis { get; init; }
    public P3RSequenceType Sequence { get; init; } = P3RSequenceType.None;
    public P3RActivityKind Activity { get; init; } = P3RActivityKind.MainMenu;
    public int Month { get; init; }
    public int Day { get; init; }
    public DateOnly? Date { get; init; }
    public DayOfWeek? DayOfWeek { get; init; }
    public P3RTimeOfDay TimeOfDay { get; init; } = P3RTimeOfDay.Unknown;
    public bool IsEndgameDate { get; init; }
    public bool IsDateUnknown { get; init; }
    public int RawMoonAge { get; init; } = -1;
    public P3RMoonPhase MoonPhase { get; init; } = P3RMoonPhase.Unknown;
    public int FieldMajor { get; init; }
    public int FieldMinor { get; init; }
    public string LocationName { get; init; } = "Title Screen";
    public string BlockName { get; init; } = string.Empty;
    public string FloorName { get; init; } = string.Empty;
    public int DungeonFloor { get; init; }
    public bool IsVelvetRoom { get; init; }
    public bool IsInTartarus { get; init; }
    public bool IsInAbyssOfTime { get; init; }
    public bool IsInFullMoonOperation { get; init; }
    public bool IsInBattle { get; init; }
    public bool IsStoryBoss { get; init; }
    public bool IsDarkHourContext { get; init; }
    public bool HasPlayerStats { get; init; }
    public int BattleId { get; init; }
    public int EncounterId { get; init; }
    public bool IsSpoilerArea { get; init; }
    public string LargeImageKey { get; init; } = "p3r_logo";
    public string ProtagonistName { get; init; } = string.Empty;
    public int PlayerLevel { get; init; }
    public int Yen { get; init; }

    public bool IsInDungeon => IsInTartarus || IsInAbyssOfTime || IsInFullMoonOperation;

    public static P3RGameState MainMenuDefault { get; } = new()
    {
        IsReady = false,
        Sequence = P3RSequenceType.Title,
        Activity = P3RActivityKind.MainMenu,
        LocationName = "Title Screen",
        LargeImageKey = "p3r_logo"
    };
}

/// <summary>
/// Raw passive snapshot read from P3R.exe memory (or injected by unit tests).
/// </summary>
internal readonly record struct P3RRawSnapshot(
    bool HasEngine,
    bool HasGlobalWork,
    int RawSequenceId,
    bool IsMoviePlaying,
    bool IsCalendarTransition,
    byte CalendarChangeType,
    bool IsEpisodeAigis,
    int DaysSinceApril1,
    int RawMonth,
    int RawDay,
    int RawMoonAge,
    int RawTimeOfDay,
    int FieldMajor,
    int FieldMinor,
    int FieldOperatorState,
    bool IsDungeonActive,
    int DungeonFloorNo,
    bool IsBattleActive,
    int BattleType,
    int EncounterId,
    bool IsBossFlag,
    int PlayerLevel,
    int Yen,
    bool HasPlayerStats,
    string ProtagonistName = "",
    bool HasHeroName = false);

internal interface IP3RMemorySnapshotSource
{
    P3RRawSnapshot Capture();
}

/// <summary>
/// Passively reads live Persona 3 Reload (Base Game + Episode Aigis) state via verified P3R.exe AOB scans
/// and Win32 ReadProcessMemory. Never invokes native UE4 functions from background threads, preventing
/// deadlocks and uncatchable AccessViolationExceptions during level loads or window pauses.
/// </summary>
public sealed class P3RStateReader : IDisposable
{
    /// <summary>
    /// Verified P3R Steam (x64, UE 4.27) signatures. Every pattern has 1 unique match in P3R.exe,
    /// and struct displacements are extracted dynamically from the matched instructions so Steam,
    /// Game Pass (UWP), and pre-Astrea builds adapt automatically.
    /// </summary>
    public static class Signatures
    {
        // UGlobalWork* GetUGlobalWork() -> extracts GEngine**, GameViewportOffset, GetWorld(), GameInstanceOffset.
        public const string GetUGlobalWorkScanId = "P3R_GetUGlobalWork";
        public const string GetUGlobalWorkPattern =
            "48 89 5C 24 ?? 57 48 83 EC 20 48 8B 0D ?? ?? ?? ?? 33 DB 48 85 C9 74 ?? 48 8B 91 ?? ?? 00 00";

        // uint UGlobalWork::GetMoney() -> extracts MoneyOffset (0x4260 Astrea / 0x3CF8 Base).
        public const string GetMoneyScanId = "P3R_GetMoney";
        public const string GetMoneyPattern =
            "48 83 EC 28 E8 ?? ?? ?? ?? 48 85 C0 75 05 48 83 C4 28 C3 8B 80 ?? ?? 00 00 48 83 C4 28 C3";

        // ECldWeek UCalendar::GetDayOfWeek() -> extracts CalendarOffset (0xA8E0 Astrea / 0xA378 Base).
        public const string GetDayOfWeekScanId = "P3R_GetDayOfWeek";
        public const string GetDayOfWeekPattern =
            "40 53 48 83 EC 20 E8 ?? ?? ?? ?? 48 85 C0 74 ?? 48 05 ?? ?? 00 00 74 ?? 8B 18 85 DB 74 ?? 44 8D 43 03";

        // Callsite of UAstreaFuncLib::IsPlayingAstrea() -> extracts EpisodeModeOffset (0x30A10 Steam / 0x30A30 UWP).
        public const string IsPlayingAstreaScanId = "P3R_IsPlayingAstrea";
        public const string IsPlayingAstreaPattern =
            "E8 ?? ?? ?? ?? 84 C0 0F 84 ?? ?? ?? ?? 48 8B CB E8 ?? ?? ?? ?? 44 89 63 ??";

        // UGlobalWork cleanup -> extracts mSequenceInstance_, mCalendarInstance_, mCldCommonData_ offsets.
        public const string GlobalWorkCleanupScanId = "P3R_GlobalWorkCleanup";
        public const string GlobalWorkCleanupPattern =
            "33 ED 48 8B D9 48 39 A9 ?? ?? ?? 00 74 0C 48 89 A9 ?? ?? ?? 00 E8 ?? ?? ?? ?? 48 39 AB ?? ?? ?? 00 74 0C 48 89 AB ?? ?? ?? 00 E8 ?? ?? ?? ?? 48 39 AB ?? ?? ?? 00";

        // USequence::IsActive(int seqId) -> extracts g_Sequence** ([seq + 0x4C] = current sequence ID).
        public const string SequenceIsActiveScanId = "P3R_USequenceIsActive";
        public const string SequenceIsActivePattern =
            "40 57 48 83 EC 60 48 8B 15 ?? ?? ?? ?? 8B F9 48 85 D2 75 ?? 48 89 5C 24 ?? E8 ?? ?? ?? ?? 48 8D 15 ?? ?? ?? ??";

        // FlowScript DUNGEON_GET_FLOORNO -> extracts g_DungeonObj**, GUObjectArray Objects/NumElements, FloorNoOffset (0x30C).
        public const string DungeonFloorScanId = "P3R_DungeonFloor";
        public const string DungeonFloorPattern =
            "40 53 48 83 EC 20 33 C0 48 8B D9 48 39 05 ?? ?? ?? ?? 74 05 E8 ?? ?? ?? ?? 8B D0 48 8B CB E8 ?? ?? ?? ?? B8 01 00 00 00";

        // AFldOperator battle check -> follows IsBtlManagerLive (g_BtlManager**) and ABtlManager::IsBattleInProgress
        // (mBattleControl_ offset 0x278, mState_ offset 0x2C0). Covers ALL battles (Tartarus, Abyss, Full Moon, Story).
        public const string BtlManagerScanId = "P3R_BtlManager";
        public const string BtlManagerPattern =
            "E8 ?? ?? ?? ?? 3C 01 75 11 E8 ?? ?? ?? ?? 48 8B C8 E8 ?? ?? ?? ?? 3C 01 74 0A C7 83 ?? ?? 00 00 03 00 00 00";

        // StartBattle (CALL_FIELDBATTLE / CALL_EVENTBATTLE) -> extracts g_BattleActor** (BtlScriptCommandEventBattle for event/boss metadata).
        public const string BattleActorScanId = "P3R_BattleActor";
        public const string BattleActorPattern =
            "48 89 5C 24 08 48 89 6C 24 10 48 89 74 24 18 48 89 7C 24 20 41 56 48 81 EC 80 00 00 00 48 8B 1D ?? ?? ?? ?? 41 8B E9";

        // FlowScript MOVIE_SYNC -> follows to IsMoviePlaying() -> extracts g_MoviePlayer** & active movie ptr offset (0x298).
        public const string MovieSyncScanId = "P3R_MovieSync";
        public const string MovieSyncPattern =
            "40 53 48 83 EC 40 48 8B D9 E8 ?? ?? ?? ?? 33 D2 C6 43 67 00 84 C0 0F 94 C2 48 89 93 E0 01 00 00";

        // FlowScript FLD_GET_MINOR -> follows GetFld -> GetUFldManagerSubsystem -> StaticClass -> g_FldSubClass**.
        public const string FieldMinorScanId = "P3R_FieldMinor";
        public const string FieldMinorPattern =
            "40 53 48 83 EC 20 48 8B D9 E8 ?? ?? ?? ?? 48 85 C0 74 16 8B 50 58 48 8B CB E8 ?? ?? ?? ?? B8 01 00 00 00 48 83 C4 20 5B C3 33 D2";

        // UGlobalWork::GetHeroName thunk -> extracts HeroNameOffset (0xC6D0 Astrea / 0xC168 Base).
        public const string HeroNameScanId = "P3R_GetHeroName";
        public const string HeroNamePattern =
            "40 53 4D 8B D1 48 8D 81 ?? ?? 00 00 44 8B 4C 24 30 45 8B D8 8B DA 48 89 44 24 30 4D 8B C2 41 8B D3 8B CB 5B E9";
        public const string HeroNameFallbackPattern =
            "48 83 EC 28 4C 8B CA 48 8D 91 ?? ?? 00 00 41 81 F8 9B 00 00 00 0F 85";

        public const string FNameCtorWideScanId = "FName_Ctor_Wide";
        public const string FNameCtorWidePattern =
            "48 89 5C 24 ?? 57 48 83 EC ?? 48 8B D9 48 89 54 24 ?? 33 C9 41 8B F8 4C 8B DA 44 8B D1 4C 8B CA 48 85 D2 74 ?? 0F B7 02 66 85 C0 74 ??";
        public const string FNameCtorWideFallbackPattern =
            "48 89 5C 24 ?? 57 48 83 EC ?? 48 8B D9 ?? ?? ?? ?? ?? 33 C9 41 8B F8 4C 8B DA ?? ?? ?? ?? ?? ?? 48 85 D2 74 ?? 0F B7 02 66 85 C0 74 ??";

        // Constant UE4.27 / Xrd777 struct offsets verified against P3R.exe and p3rpc.nativetypes.
        public const int UObjectInternalIndexOffset = 0x0C;
        public const int FUObjectItemSize = 0x18;
        public const int FUObjectItemFlagsOffset = 0x08;
        public const int SubsystemMapDataOffset = 0xF0; // UGameInstance::SubsystemCollection (0xE0) + TMap Data (0x10)
        public const int SubsystemMapEntrySize = 0x18;  // { UClass* Key (+0), USubsystem* Value (+8), int Next, int Hash }

        public const int UnitArrayOffset = 0x1B0;       // UGlobalWork.PlayerCharacters[0]
        public const int UnitStride = 0x2B4;            // sizeof(FDatUnitWork)
        public const int UnitLevelOffset = 0x1C;        // FDatUnitWork.Status (+0x0C) + FDatUnitStatus.Level (+0x10)
        public const int BaseHeroUnitIndex = 1;         // Makoto Yuki
        public const int AstreaHeroUnitIndex = 12;      // Aigis (Episode Aigis)

        // CharacterName inline struct inside UGlobalWork (UTF-8 null-terminated buffers verified in SetHeroName).
        public const int HeroNameFirstOffset = 0x58;    // 64 bytes (0x40)
        public const int HeroNameLastOffset = 0x98;     // 64 bytes (0x40)
        public const int HeroNameFullOffset = 0xD8;     // 129 bytes (0x81), locale-ordered
        public const int HeroNameReadLength = 0x101;    // 257 bytes covering FirstName..FullName in one RPM call

        public const int SequenceCurrentIdOffset = 0x4C;
        public const int CalendarChangeTypeOffset = 0x9C; // UCalendar.mChangeType_ (0=None, 1=TimeChange, 2=DayChange)
        public const int CldCommonDatesAssetOffset = 0x48; // UCldCommonData.mDatesData_
        public const int CldDateAssetTArrayOffset = 0x30;  // UCldDateDataAsset.Data (TArray<FCldDateTableItem>)
        public const int CldDateItemSize = 6;              // { byte Month, byte Day, byte MoonAge, ... }

        public const int FldSubMajorOffset = 0x54;
        public const int FldSubMinorOffset = 0x58;
        public const int FldSubOperatorOffset = 0x100;
        public const int FldOperatorStateOffset = 0x284;
        public const int FldOperatorStateBattle = 11;        // EFldOperatorState::Battle

        public const int BtlMgrEncountIdDeltaFromState = 0x28; // ABtlManager.mEncountParam_.EncountId (0x298) vs mState_ (0x2C0)
        public const int BattleActorTypeOffset = 0x28C;        // 0 = Field Battle, 1 = Event/Story Battle
        public const int BattleActorEncounterIdOffset = 0x290;
        public const int BattleActorCoreCompOffset = 0x2C8;
    }

    internal readonly record struct DungeonSnapshot(
        int FieldMajor,
        int FieldMinor,
        string LocationName,
        string BlockName,
        string FloorName,
        int DungeonFloor,
        bool IsInTartarus,
        bool IsInAbyssOfTime,
        bool IsInFullMoonOperation,
        bool IsSpoilerArea);

    internal enum LastFieldContext
    {
        None,
        Overworld,
        Dormitory,
        Tartarus,
        AbyssOfTime,
        FullMoonOperation,
        VelvetRoom
    }

    private readonly ILogger _logger;
    private readonly Func<bool> _isDebugEnabled;
    private readonly Func<bool> _shouldReadMoonPhase;
    private readonly Func<bool> _shouldReadLevel;
    private readonly Func<bool> _shouldReadYen;
    private readonly IP3RMemorySnapshotSource _snapshotSource;

    private P3RGameState _lastStableState = P3RGameState.MainMenuDefault;
    private LastFieldContext _lastFieldContext = LastFieldContext.None;
    private DungeonSnapshot? _lastDungeonSnapshot;
    private P3RSequenceType _lastPolledSequence = P3RSequenceType.None;
    private bool _lastEpisodeAigis;
    private bool _wasInBattle;
    private int _battleCounter;
    private int _activeBattleId;
    private int _lastEncounterId;
    private int _lastFieldMajor = int.MinValue;
    private int _lastFieldMinor = int.MinValue;
    private int _lastDungeonFloor;
    private int _lastDaysSinceApril1 = -1;
    private P3RTimeOfDay _lastTimeOfDay = P3RTimeOfDay.Unknown;
    private bool _isInSocialLink;
    private const int MaxSaveFadeHoldTicks = 3;

    private string _lastLoggedRawKey = string.Empty;
    private string _cachedProtagonistName = string.Empty;
    private int _cachedLevel;
    private int _cachedYen;
    private int _saveFadeHoldTicks;
    private bool _hasPlayerStatsCache;
    private bool _hasEnteredGame;
    private volatile bool _cacheInvalidated = true;
    private volatile bool _disposed;

    public event Action<P3RSequenceType>? SequenceTransitionDetected;

    public P3RStateReader(
        IStartupScanner? startupScanner,
        ISharedScans? sharedScans,
        ILogger logger,
        Func<bool> isDebugEnabled,
        Func<bool>? shouldReadMoonPhase = null,
        Func<bool>? shouldReadLevel = null,
        Func<bool>? shouldReadYen = null)
        : this(
            logger,
            isDebugEnabled,
            shouldReadMoonPhase,
            shouldReadLevel,
            shouldReadYen,
            snapshotSource: null,
            startupScanner: startupScanner,
            sharedScans: sharedScans)
    {
    }

    internal P3RStateReader(
        ILogger logger,
        Func<bool> isDebugEnabled,
        Func<bool>? shouldReadMoonPhase,
        Func<bool>? shouldReadLevel,
        Func<bool>? shouldReadYen,
        IP3RMemorySnapshotSource? snapshotSource,
        IStartupScanner? startupScanner = null,
        ISharedScans? sharedScans = null)
    {
        _logger = logger;
        _isDebugEnabled = isDebugEnabled;
        _shouldReadMoonPhase = shouldReadMoonPhase ?? (() => true);
        _shouldReadLevel = shouldReadLevel ?? (() => true);
        _shouldReadYen = shouldReadYen ?? (() => true);

        if (snapshotSource != null)
        {
            _snapshotSource = snapshotSource;
        }
        else
        {
            using var process = Process.GetCurrentProcess();
            nint baseAddress = process.MainModule?.BaseAddress ?? 0;
            _snapshotSource = new NativeP3RMemorySource(
                baseAddress,
                startupScanner,
                sharedScans,
                _logger,
                _isDebugEnabled);
        }
    }

    public void InvalidateCache() => _cacheInvalidated = true;

    public P3RGameState ReadState()
    {
        if (_disposed)
            return P3RGameState.MainMenuDefault;

        try
        {
            var raw = _snapshotSource.Capture();

            if (!raw.HasEngine || !raw.HasGlobalWork)
                return _hasEnteredGame ? _lastStableState : P3RGameState.MainMenuDefault;

            var sequence = Enum.IsDefined(typeof(P3RSequenceType), raw.RawSequenceId)
                ? (P3RSequenceType)raw.RawSequenceId
                : P3RSequenceType.None;

            bool episodeChanged = _hasEnteredGame && raw.IsEpisodeAigis != _lastEpisodeAigis;
            if (episodeChanged)
            {
                ClearSaveDependentCaches();
                _lastFieldContext = LastFieldContext.None;
            }
            _lastEpisodeAigis = raw.IsEpisodeAigis;

            // Boot splash & Title screen (Base Game or Episode Aigis).
            // Before entering gameplay, UFldManagerSubsystem defaults to field 101_101 with 4/1, time=Unknown, lv=0;
            // suppress that uninitialized frame so Gekkoukan High never flashes before the Title Screen.
            bool isPreGameUninitialized = !_hasEnteredGame && !raw.IsBattleActive && !raw.IsDungeonActive && !raw.IsMoviePlaying &&
                ((raw.FieldMajor <= 0 && raw.DaysSinceApril1 <= 0) ||
                 (raw.PlayerLevel <= 0 && raw.RawTimeOfDay <= 0 && sequence == P3RSequenceType.None));

            if (sequence is P3RSequenceType.Boot or P3RSequenceType.Title or P3RSequenceType.AstreaTitle || isPreGameUninitialized)
            {
                bool wasPlaying = _hasEnteredGame;
                var menuSeq = sequence == P3RSequenceType.AstreaTitle ? P3RSequenceType.AstreaTitle : P3RSequenceType.Title;
                ResetSessionCaches(menuSeq);
                _lastStableState = P3RGameState.MainMenuDefault with
                {
                    IsReady = true,
                    IsEpisodeAigis = raw.IsEpisodeAigis,
                    Sequence = menuSeq
                };
                if (wasPlaying)
                    SequenceTransitionDetected?.Invoke(_lastStableState.Sequence);
                return _lastStableState;
            }

            bool seqChanged = _cacheInvalidated || sequence != _lastPolledSequence || raw.IsBattleActive != _wasInBattle;
            _cacheInvalidated = false;

            if (raw.IsBattleActive && (!_wasInBattle || (raw.EncounterId > 0 && raw.EncounterId != _lastEncounterId)))
            {
                _battleCounter++;
                _activeBattleId = _battleCounter;
                _lastEncounterId = raw.EncounterId;
            }
            else if (!raw.IsBattleActive)
            {
                _lastEncounterId = 0;
            }

            // Detect mid-game save-load jumps (e.g. player loads another save in a different month, level, or protagonist name).
            int level = _shouldReadLevel() && raw.PlayerLevel is >= 1 and <= 99 ? raw.PlayerLevel : 0;
            int yen = _shouldReadYen() && raw.HasPlayerStats && raw.Yen is >= 0 and <= 9_999_999 ? raw.Yen : 0;
            string protagonistName = raw.IsEpisodeAigis
                ? "Aigis"
                : raw.HasHeroName
                    ? SanitizeProtagonistName(raw.ProtagonistName)
                    : _cachedProtagonistName;

            bool nameChanged = _hasEnteredGame &&
                               !string.IsNullOrEmpty(_cachedProtagonistName) &&
                               !string.IsNullOrEmpty(protagonistName) &&
                               !string.Equals(protagonistName, _cachedProtagonistName, StringComparison.Ordinal);

            bool statsJumped = _hasEnteredGame &&
                               (nameChanged ||
                                (_cachedLevel > 0 && level > 0 && Math.Abs(level - _cachedLevel) >= 2) ||
                                (_hasPlayerStatsCache && _shouldReadYen() && Math.Abs(yen - _cachedYen) >= 100_000));

            var (month, day, date, dayOfWeek, isEndgameDate, isDateUnknown) = ResolveCalendarDate(
                raw.DaysSinceApril1, raw.RawMonth, raw.RawDay, raw.IsEpisodeAigis);

            bool dateJumped = _hasEnteredGame && _lastStableState.Month > 0 && month > 0 &&
                              (month != _lastStableState.Month || day != _lastStableState.Day);

            // During in-game Load Data fade frames, P3R writes the new save's date/level/yen/name briefly before
            // switching FieldMajor/Minor. Hold for up to 3 polls (~900ms) so we never mix saves, then commit even
            // if Save B was saved in the exact same room (e.g., Dorm Lounge -> Dorm Lounge).
            bool fieldChanged = raw.FieldMajor != _lastFieldMajor || raw.FieldMinor != _lastFieldMinor;
            if (!raw.IsBattleActive && !raw.IsMoviePlaying && !fieldChanged && statsJumped && dateJumped && !episodeChanged)
            {
                if (_saveFadeHoldTicks < MaxSaveFadeHoldTicks)
                {
                    _saveFadeHoldTicks++;
                    LogDebug($"Detected mid-save-load fade ({_saveFadeHoldTicks}/{MaxSaveFadeHoldTicks}) on field={raw.FieldMajor}_{raw.FieldMinor} (date {_lastStableState.Month}/{_lastStableState.Day} -> {month}/{day}); holding previous state.");
                    return _lastStableState;
                }
            }
            _saveFadeHoldTicks = 0;

            bool daysWentBackwards = _hasEnteredGame &&
                                     _lastDaysSinceApril1 >= 0 &&
                                     raw.DaysSinceApril1 >= 0 &&
                                     raw.DaysSinceApril1 < _lastDaysSinceApril1;

            bool saveSwitched = _hasEnteredGame && !raw.IsBattleActive &&
                                (nameChanged || daysWentBackwards || (statsJumped && (dateJumped || fieldChanged)));

            _cachedProtagonistName = protagonistName;

            if (level > 0)
                _cachedLevel = level;
            else if (!_shouldReadLevel())
                _cachedLevel = 0;

            if (raw.HasPlayerStats && _shouldReadYen())
            {
                _cachedYen = yen;
                _hasPlayerStatsCache = true;
            }
            else if (!_shouldReadYen())
            {
                _cachedYen = 0;
            }

            var timeOfDay = ResolveTimeOfDay(raw.RawTimeOfDay, raw.IsDungeonActive, raw.FieldMajor, raw.IsEpisodeAigis);
            var moonPhase = _shouldReadMoonPhase() && !raw.IsEpisodeAigis
                ? ResolveMoonPhase(raw.RawMoonAge)
                : P3RMoonPhase.Unknown;

            bool timeChanged = timeOfDay != P3RTimeOfDay.Unknown &&
                               _lastTimeOfDay != P3RTimeOfDay.Unknown &&
                               timeOfDay != _lastTimeOfDay;

            bool dayRolledOver = _hasEnteredGame && !raw.IsBattleActive &&
                                 ((_lastDaysSinceApril1 >= 0 && raw.DaysSinceApril1 > _lastDaysSinceApril1) ||
                                  (dateJumped && timeOfDay is P3RTimeOfDay.EarlyMorning or P3RTimeOfDay.Morning or P3RTimeOfDay.AM) ||
                                  (_lastTimeOfDay is P3RTimeOfDay.DarkHour or P3RTimeOfDay.LateNight &&
                                   timeOfDay is P3RTimeOfDay.EarlyMorning or P3RTimeOfDay.Morning or P3RTimeOfDay.AM));

            if (timeChanged)
                _isInSocialLink = false;

            if (dayRolledOver || saveSwitched)
            {
                _lastDungeonSnapshot = null;
                _lastDungeonFloor = 0;
                _lastFieldMajor = int.MinValue;
                _lastFieldMinor = int.MinValue;
                _isInSocialLink = false;
                if (saveSwitched)
                {
                    _lastFieldContext = LastFieldContext.None;
                    _lastLoggedRawKey = string.Empty;
                }
                else if (_lastFieldContext is LastFieldContext.Tartarus or LastFieldContext.AbyssOfTime or LastFieldContext.FullMoonOperation)
                {
                    _lastFieldContext = LastFieldContext.Overworld;
                }
                _lastStableState = _lastStableState with
                {
                    LocationName = string.Empty,
                    BlockName = string.Empty,
                    FloorName = string.Empty,
                    DungeonFloor = 0,
                    IsInTartarus = false,
                    IsInAbyssOfTime = false,
                    IsInFullMoonOperation = false,
                    IsDarkHourContext = false,
                    ProtagonistName = _cachedProtagonistName
                };
            }

            if (raw.DaysSinceApril1 >= 0)
                _lastDaysSinceApril1 = raw.DaysSinceApril1;
            if (timeOfDay != P3RTimeOfDay.Unknown)
                _lastTimeOfDay = timeOfDay;

            if (sequence is P3RSequenceType.AstreaProgress or P3RSequenceType.DayTransition || raw.IsCalendarTransition)
            {
                bool leaveDungeon = raw.CalendarChangeType != 0 || sequence is P3RSequenceType.AstreaProgress or P3RSequenceType.DayTransition;
                if (leaveDungeon)
                {
                    _lastDungeonSnapshot = null;
                    _isInSocialLink = false;
                    if (_lastFieldContext is LastFieldContext.Tartarus or LastFieldContext.AbyssOfTime or LastFieldContext.FullMoonOperation)
                        _lastFieldContext = LastFieldContext.Overworld;
                }

                var effectiveTime = timeOfDay != P3RTimeOfDay.Unknown ? timeOfDay : _lastStableState.TimeOfDay;
                var effectiveDow = dayOfWeek ?? _lastStableState.DayOfWeek;
                string transLabel = sequence == P3RSequenceType.DayTransition && !raw.IsCalendarTransition
                    ? ResolveEventLabel(effectiveTime, effectiveDow, _lastFieldContext, raw.IsEpisodeAigis, raw.FieldMajor)
                    : ResolveTransitionLabel(sequence, raw.CalendarChangeType, _lastFieldContext, raw.IsEpisodeAigis);

                _lastPolledSequence = sequence;
                _wasInBattle = raw.IsBattleActive;

                if (!_hasEnteredGame)
                    return P3RGameState.MainMenuDefault with { IsReady = true, IsLoading = true, IsEpisodeAigis = raw.IsEpisodeAigis };

                var transState = _lastStableState with
                {
                    IsReady = true,
                    IsLoading = sequence != P3RSequenceType.DayTransition || raw.IsCalendarTransition,
                    IsEpisodeAigis = raw.IsEpisodeAigis,
                    Sequence = sequence,
                    Activity = sequence == P3RSequenceType.DayTransition && !raw.IsCalendarTransition
                        ? P3RActivityKind.Event
                        : P3RActivityKind.Loading,
                    Month = month > 0 ? month : _lastStableState.Month,
                    Day = day > 0 ? day : _lastStableState.Day,
                    Date = date ?? _lastStableState.Date,
                    DayOfWeek = effectiveDow,
                    TimeOfDay = effectiveTime,
                    IsEndgameDate = isEndgameDate,
                    IsDateUnknown = isDateUnknown,
                    RawMoonAge = raw.RawMoonAge,
                    MoonPhase = moonPhase != P3RMoonPhase.Unknown ? moonPhase : _lastStableState.MoonPhase,
                    IsInTartarus = false,
                    IsInAbyssOfTime = false,
                    IsInFullMoonOperation = false,
                    IsVelvetRoom = false,
                    IsInBattle = false,
                    IsStoryBoss = false,
                    IsDarkHourContext = effectiveTime == P3RTimeOfDay.DarkHour,
                    BlockName = string.Empty,
                    FloorName = string.Empty,
                    LocationName = transLabel,
                    ProtagonistName = _cachedProtagonistName,
                    PlayerLevel = _cachedLevel,
                    Yen = _cachedYen,
                    HasPlayerStats = _hasPlayerStatsCache
                };

                _lastStableState = transState;
                return transState;
            }

            // Anime Cutscene / Movie playback.
            if (raw.IsMoviePlaying)
            {
                _lastPolledSequence = sequence;
                _wasInBattle = false;

                if (!_hasEnteredGame)
                    return P3RGameState.MainMenuDefault with { IsReady = true, IsEpisodeAigis = raw.IsEpisodeAigis };

                return _lastStableState with
                {
                    IsReady = true,
                    IsLoading = false,
                    IsEpisodeAigis = raw.IsEpisodeAigis,
                    Sequence = sequence,
                    Activity = P3RActivityKind.Event,
                    Month = month > 0 ? month : _lastStableState.Month,
                    Day = day > 0 ? day : _lastStableState.Day,
                    Date = date ?? _lastStableState.Date,
                    DayOfWeek = dayOfWeek ?? _lastStableState.DayOfWeek,
                    TimeOfDay = timeOfDay != P3RTimeOfDay.Unknown ? timeOfDay : _lastStableState.TimeOfDay,
                    IsEndgameDate = isEndgameDate,
                    IsDateUnknown = isDateUnknown,
                    RawMoonAge = raw.RawMoonAge,
                    MoonPhase = moonPhase != P3RMoonPhase.Unknown ? moonPhase : _lastStableState.MoonPhase,
                    IsInTartarus = false,
                    IsInAbyssOfTime = false,
                    IsInFullMoonOperation = false,
                    IsVelvetRoom = false,
                    IsInBattle = false,
                    IsStoryBoss = false,
                    IsDarkHourContext = _lastDungeonSnapshot.HasValue || timeOfDay == P3RTimeOfDay.DarkHour,
                    BlockName = string.Empty,
                    FloorName = string.Empty,
                    LocationName = "Watching an Anime Cutscene",
                    ProtagonistName = _cachedProtagonistName,
                    PlayerLevel = _cachedLevel,
                    Yen = _cachedYen,
                    HasPlayerStats = _hasPlayerStatsCache
                };
            }

            if (raw.FieldMajor > 0 || raw.IsDungeonActive || raw.IsBattleActive || month > 0)
                _hasEnteredGame = true;

            // Active Battle (Tartarus/Abyss field battle, Full Moon boss, Strega/Nyx boss, or Colosseo Purgatorio).
            if (raw.IsBattleActive)
            {
                bool isColosseo = IsColosseumEncounter(raw.EncounterId);
                bool isStoryBoss = raw.IsBossFlag || raw.BattleType == 1 || isColosseo;
                int effectiveFloor = ResolveEffectiveFloor(raw.FieldMajor, raw.FieldMinor, raw.DungeonFloorNo);

                // Refresh dungeon snapshot if live dungeon/field info is already populated when combat starts.
                if ((raw.IsDungeonActive && effectiveFloor > 0) || IsDungeonFieldMajor(raw.FieldMajor))
                {
                    var liveInfo = ResolveFieldInfo(
                        raw.FieldMajor, raw.FieldMinor, P3RSequenceType.Field,
                        raw.IsDungeonActive, effectiveFloor, raw.IsEpisodeAigis,
                        isStoryBoss: false, isEndgameDate, _lastFieldContext, timeOfDay, dayOfWeek);
                    UpdateDungeonSnapshotFromResolved(raw.FieldMajor, raw.FieldMinor, liveInfo, effectiveFloor);
                }

                var battleState = BuildBattleState(
                    _lastStableState, sequence, raw.IsEpisodeAigis,
                    month, day, date, dayOfWeek, timeOfDay, isEndgameDate, isDateUnknown,
                    raw.RawMoonAge, moonPhase,
                    raw.FieldMajor, raw.FieldMinor, raw.IsDungeonActive, effectiveFloor,
                    isStoryBoss, isColosseo, raw.EncounterId, _activeBattleId,
                    _cachedLevel, _cachedYen, _hasPlayerStatsCache,
                    _lastDungeonSnapshot, _lastFieldContext, _cachedProtagonistName);

                bool enteredBattle = !_wasInBattle;
                if (enteredBattle || raw.EncounterId != _lastStableState.EncounterId)
                {
                    LogDebug($"Raw state -> BATTLE (id={_activeBattleId}, enc={raw.EncounterId}, type={raw.BattleType}, boss={isStoryBoss}), seq={raw.RawSequenceId}({sequence}), ep={(raw.IsEpisodeAigis ? "Aigis" : "Base")}, field={raw.FieldMajor}_{raw.FieldMinor}, dng={raw.IsDungeonActive}(F{effectiveFloor}), op={raw.FieldOperatorState}, lv={_cachedLevel}, yen={_cachedYen}");
                }

                _lastPolledSequence = sequence;
                _wasInBattle = true;
                if (raw.FieldMajor >= 0)
                {
                    _lastFieldMajor = raw.FieldMajor;
                    _lastFieldMinor = raw.FieldMinor;
                }
                if (effectiveFloor > 0)
                    _lastDungeonFloor = effectiveFloor;

                _lastStableState = battleState;
                if (enteredBattle)
                    SequenceTransitionDetected?.Invoke(sequence);
                return battleState;
            }

            bool exitedBattle = _wasInBattle;
            _wasInBattle = false;

            if (raw.FieldMajor <= 0 && !raw.IsDungeonActive &&
                sequence is P3RSequenceType.Field or P3RSequenceType.None &&
                timeOfDay is not (P3RTimeOfDay.EarlyMorning or P3RTimeOfDay.Morning or P3RTimeOfDay.AM) &&
                _lastDungeonSnapshot.HasValue)
            {
                var d = _lastDungeonSnapshot.Value;
                var preserved = new P3RGameState
                {
                    IsReady = true,
                    IsLoading = false,
                    IsEpisodeAigis = raw.IsEpisodeAigis,
                    Sequence = sequence,
                    Activity = d.IsInAbyssOfTime
                        ? P3RActivityKind.AbyssOfTime
                        : d.IsInFullMoonOperation ? P3RActivityKind.FullMoonOperation : P3RActivityKind.Tartarus,
                    Month = month > 0 ? month : _lastStableState.Month,
                    Day = day > 0 ? day : _lastStableState.Day,
                    Date = date ?? _lastStableState.Date,
                    DayOfWeek = dayOfWeek ?? _lastStableState.DayOfWeek,
                    TimeOfDay = timeOfDay != P3RTimeOfDay.Unknown ? timeOfDay : _lastStableState.TimeOfDay,
                    IsEndgameDate = isEndgameDate,
                    IsDateUnknown = isDateUnknown,
                    RawMoonAge = raw.RawMoonAge,
                    MoonPhase = moonPhase != P3RMoonPhase.Unknown ? moonPhase : _lastStableState.MoonPhase,
                    FieldMajor = d.FieldMajor,
                    FieldMinor = d.FieldMinor,
                    LocationName = d.LocationName,
                    BlockName = d.BlockName,
                    FloorName = d.FloorName,
                    DungeonFloor = d.DungeonFloor,
                    IsInTartarus = d.IsInTartarus,
                    IsInAbyssOfTime = d.IsInAbyssOfTime,
                    IsInFullMoonOperation = d.IsInFullMoonOperation,
                    IsDarkHourContext = true,
                    HasPlayerStats = _hasPlayerStatsCache,
                    IsSpoilerArea = d.IsSpoilerArea || isEndgameDate,
                    LargeImageKey = "p3r_logo",
                    ProtagonistName = _cachedProtagonistName,
                    PlayerLevel = _cachedLevel,
                    Yen = _cachedYen
                };

                _lastPolledSequence = sequence;
                _lastStableState = preserved;
                return preserved;
            }

            if (sequence is P3RSequenceType.Event or P3RSequenceType.SocialLinkEvent)
            {
                var effectiveTime = timeOfDay != P3RTimeOfDay.Unknown ? timeOfDay : _lastStableState.TimeOfDay;
                var effectiveDow = dayOfWeek ?? _lastStableState.DayOfWeek;
                if (sequence == P3RSequenceType.SocialLinkEvent && !timeChanged)
                    _isInSocialLink = true;
                else
                    _isInSocialLink = false;

                string eventLabel = _isInSocialLink
                    ? "Spending Time with a Social Link"
                    : ResolveEventLabel(effectiveTime, effectiveDow, _lastFieldContext, raw.IsEpisodeAigis, raw.FieldMajor);

                bool darkContext = effectiveTime == P3RTimeOfDay.DarkHour ||
                                   _lastFieldContext is LastFieldContext.Tartarus or LastFieldContext.AbyssOfTime
                                       or LastFieldContext.FullMoonOperation or LastFieldContext.VelvetRoom;

                var eventState = new P3RGameState
                {
                    IsReady = true,
                    IsLoading = false,
                    IsEpisodeAigis = raw.IsEpisodeAigis,
                    Sequence = _isInSocialLink ? P3RSequenceType.SocialLinkEvent : P3RSequenceType.Event,
                    Activity = P3RActivityKind.Event,
                    Month = month > 0 ? month : _lastStableState.Month,
                    Day = day > 0 ? day : _lastStableState.Day,
                    Date = date ?? _lastStableState.Date,
                    DayOfWeek = effectiveDow,
                    TimeOfDay = effectiveTime,
                    IsEndgameDate = isEndgameDate,
                    IsDateUnknown = isDateUnknown,
                    RawMoonAge = raw.RawMoonAge,
                    MoonPhase = moonPhase != P3RMoonPhase.Unknown ? moonPhase : _lastStableState.MoonPhase,
                    FieldMajor = raw.FieldMajor,
                    FieldMinor = raw.FieldMinor,
                    LocationName = eventLabel,
                    IsDarkHourContext = darkContext,
                    HasPlayerStats = _hasPlayerStatsCache,
                    IsSpoilerArea = isEndgameDate || (_lastDungeonSnapshot?.IsSpoilerArea ?? false),
                    LargeImageKey = "p3r_logo",
                    ProtagonistName = _cachedProtagonistName,
                    PlayerLevel = _cachedLevel,
                    Yen = _cachedYen
                };

                _lastPolledSequence = sequence;
                _lastStableState = eventState;
                return eventState;
            }

            _isInSocialLink = false;

            if (raw.FieldMajor <= 0 && !raw.IsDungeonActive &&
                sequence == P3RSequenceType.Field &&
                _hasEnteredGame &&
                !dayRolledOver &&
                !saveSwitched &&
                !string.IsNullOrEmpty(_lastStableState.LocationName))
            {
                _lastPolledSequence = sequence;
                return _lastStableState;
            }

            // Resolve standard Field, Dungeon (Tartarus / Abyss of Time), Velvet Room, or Shop.
            int currentFloor = ResolveEffectiveFloor(raw.FieldMajor, raw.FieldMinor, raw.DungeonFloorNo);
            var fieldInfo = ResolveFieldInfo(
                raw.FieldMajor, raw.FieldMinor, sequence,
                raw.IsDungeonActive, currentFloor, raw.IsEpisodeAigis,
                isStoryBoss: false, isEndgameDate, _lastFieldContext, timeOfDay, dayOfWeek);

            if (raw.FieldMajor > 0 || raw.IsDungeonActive)
            {
                _lastFieldContext = fieldInfo.Activity == P3RActivityKind.VelvetRoom
                    ? LastFieldContext.VelvetRoom
                    : fieldInfo.IsInTartarus
                        ? LastFieldContext.Tartarus
                        : fieldInfo.IsInAbyssOfTime
                            ? LastFieldContext.AbyssOfTime
                            : fieldInfo.IsInFullMoonOperation
                                ? LastFieldContext.FullMoonOperation
                                : raw.FieldMajor is 102 or 122
                                    ? LastFieldContext.Dormitory
                                    : LastFieldContext.Overworld;

                UpdateDungeonSnapshotFromResolved(raw.FieldMajor, raw.FieldMinor, fieldInfo, currentFloor);
            }

            bool isDarkContext = fieldInfo.IsInTartarus || fieldInfo.IsInAbyssOfTime || fieldInfo.IsInFullMoonOperation ||
                                 fieldInfo.Activity == P3RActivityKind.VelvetRoom ||
                                 timeOfDay == P3RTimeOfDay.DarkHour;

            var snapshot = new P3RGameState
            {
                IsReady = true,
                IsLoading = false,
                IsEpisodeAigis = raw.IsEpisodeAigis,
                Sequence = sequence,
                Activity = fieldInfo.Activity,
                Month = month,
                Day = day,
                Date = date,
                DayOfWeek = dayOfWeek,
                TimeOfDay = timeOfDay,
                IsEndgameDate = isEndgameDate,
                IsDateUnknown = isDateUnknown,
                RawMoonAge = raw.RawMoonAge,
                MoonPhase = moonPhase,
                FieldMajor = raw.FieldMajor,
                FieldMinor = raw.FieldMinor,
                LocationName = fieldInfo.LocationName,
                BlockName = fieldInfo.BlockName,
                FloorName = fieldInfo.FloorName,
                DungeonFloor = currentFloor,
                IsVelvetRoom = fieldInfo.Activity == P3RActivityKind.VelvetRoom,
                IsInTartarus = fieldInfo.IsInTartarus,
                IsInAbyssOfTime = fieldInfo.IsInAbyssOfTime,
                IsInFullMoonOperation = fieldInfo.IsInFullMoonOperation,
                IsInBattle = false,
                IsStoryBoss = false,
                IsDarkHourContext = isDarkContext,
                HasPlayerStats = _hasPlayerStatsCache,
                IsSpoilerArea = fieldInfo.IsSpoiler,
                LargeImageKey = fieldInfo.LargeImageKey,
                ProtagonistName = _cachedProtagonistName,
                PlayerLevel = _cachedLevel,
                Yen = _cachedYen
            };

            if (seqChanged || fieldChanged || timeChanged || dayRolledOver || saveSwitched || nameChanged ||
                !string.Equals(_cachedProtagonistName, _lastStableState.ProtagonistName, StringComparison.Ordinal) ||
                currentFloor != _lastDungeonFloor ||
                _cachedLevel != _lastStableState.PlayerLevel || _cachedYen != _lastStableState.Yen)
            {
                string rawKey = $"{raw.RawSequenceId}|{raw.IsEpisodeAigis}|{raw.FieldMajor}_{raw.FieldMinor}|{raw.IsDungeonActive}|{currentFloor}|{month}/{day}|{timeOfDay}|{moonPhase}|{_cachedProtagonistName}|{_cachedLevel}|{_cachedYen}";
                if (rawKey != _lastLoggedRawKey)
                {
                    _lastLoggedRawKey = rawKey;
                    LogDebug($"Raw state -> seq={raw.RawSequenceId}({sequence}), ep={(raw.IsEpisodeAigis ? "Aigis" : "Base")}, field={raw.FieldMajor}_{raw.FieldMinor}, dng={raw.IsDungeonActive}(F{currentFloor}), op={raw.FieldOperatorState}, date={month}/{day}, time={timeOfDay}, moon={moonPhase}, name='{_cachedProtagonistName}', lv={_cachedLevel}, yen={_cachedYen}");
                }
            }

            _lastPolledSequence = sequence;
            if (raw.FieldMajor >= 0)
            {
                _lastFieldMajor = raw.FieldMajor;
                _lastFieldMinor = raw.FieldMinor;
            }
            _lastDungeonFloor = currentFloor;
            _lastStableState = snapshot;

            if (exitedBattle)
                SequenceTransitionDetected?.Invoke(sequence);

            return snapshot;
        }
        catch (Exception ex)
        {
            LogDebug($"Recoverable error reading P3R state: {ex.Message}");
            return _lastStableState;
        }
    }

    private void UpdateDungeonSnapshotFromResolved(int major, int minor, ResolvedFieldInfo info, int floorNo)
    {
        if (info.IsInTartarus || info.IsInAbyssOfTime || info.IsInFullMoonOperation)
        {
            _lastDungeonSnapshot = new DungeonSnapshot(
                major,
                minor,
                info.LocationName,
                info.BlockName,
                info.FloorName,
                floorNo,
                info.IsInTartarus,
                info.IsInAbyssOfTime,
                info.IsInFullMoonOperation,
                info.IsSpoiler);
        }
        else if (info.Activity != P3RActivityKind.VelvetRoom && info.Activity != P3RActivityKind.Shop)
        {
            // Returning to Tatsumi Port Island / Dorm clears dungeon context; stepping into Velvet Room keeps it.
            _lastDungeonSnapshot = null;
        }
    }

    private void ClearSaveDependentCaches()
    {
        _lastFieldMajor = int.MinValue;
        _lastFieldMinor = int.MinValue;
        _lastDungeonFloor = 0;
        _lastDaysSinceApril1 = -1;
        _lastTimeOfDay = P3RTimeOfDay.Unknown;
        _isInSocialLink = false;
        _lastLoggedRawKey = string.Empty;
        _lastDungeonSnapshot = null;
        _hasPlayerStatsCache = false;
        _cachedProtagonistName = string.Empty;
        _cachedLevel = 0;
        _cachedYen = 0;
        _saveFadeHoldTicks = 0;
    }

    private void ResetSessionCaches(P3RSequenceType sequence)
    {
        _hasEnteredGame = false;
        _lastFieldContext = LastFieldContext.None;
        _lastPolledSequence = sequence;
        _activeBattleId = 0;
        _lastEncounterId = 0;
        _wasInBattle = false;
        ClearSaveDependentCaches();
    }

    internal static P3RGameState BuildBattleState(
        P3RGameState prior,
        P3RSequenceType sequence,
        bool isEpisodeAigis,
        int month,
        int day,
        DateOnly? date,
        DayOfWeek? dayOfWeek,
        P3RTimeOfDay timeOfDay,
        bool isEndgameDate,
        bool isDateUnknown,
        int rawMoonAge,
        P3RMoonPhase moonPhase,
        int fieldMajor,
        int fieldMinor,
        bool isDungeonActive,
        int dungeonFloorNo,
        bool isStoryBoss,
        bool isColosseo,
        int encounterId,
        int battleId,
        int level,
        int yen,
        bool hasPlayerStats,
        DungeonSnapshot? dungeonSnapshot = null,
        LastFieldContext lastContext = LastFieldContext.None,
        string? protagonistName = null)
    {
        string effectiveName = !string.IsNullOrWhiteSpace(protagonistName)
            ? protagonistName
            : (isEpisodeAigis ? "Aigis" : prior.ProtagonistName);

        if (isColosseo)
        {
            return new P3RGameState
            {
                IsReady = true,
                IsLoading = false,
                IsEpisodeAigis = true,
                Sequence = sequence,
                Activity = P3RActivityKind.Battle,
                Month = month > 0 ? month : prior.Month,
                Day = day > 0 ? day : prior.Day,
                Date = date ?? prior.Date,
                DayOfWeek = dayOfWeek ?? prior.DayOfWeek,
                TimeOfDay = timeOfDay != P3RTimeOfDay.Unknown ? timeOfDay : prior.TimeOfDay,
                IsEndgameDate = isEndgameDate,
                IsDateUnknown = isDateUnknown,
                RawMoonAge = rawMoonAge,
                MoonPhase = moonPhase != P3RMoonPhase.Unknown ? moonPhase : prior.MoonPhase,
                FieldMajor = fieldMajor > 0 ? fieldMajor : prior.FieldMajor,
                FieldMinor = fieldMinor > 0 ? fieldMinor : prior.FieldMinor,
                LocationName = "Colosseo Purgatorio",
                BlockName = "Colosseo Purgatorio",
                FloorName = string.Empty,
                IsInAbyssOfTime = true,
                IsInBattle = true,
                IsStoryBoss = true,
                IsDarkHourContext = true,
                HasPlayerStats = hasPlayerStats || prior.HasPlayerStats,
                BattleId = battleId,
                EncounterId = encounterId,
                IsSpoilerArea = true,
                LargeImageKey = "battle",
                ProtagonistName = "Aigis",
                PlayerLevel = level > 0 ? level : prior.PlayerLevel,
                Yen = hasPlayerStats ? yen : (yen > 0 ? yen : prior.Yen)
            };
        }

        if (dungeonSnapshot.HasValue)
        {
            var d = dungeonSnapshot.Value;
            bool spoiler = d.IsSpoilerArea || isEndgameDate;
            return new P3RGameState
            {
                IsReady = true,
                IsLoading = false,
                IsEpisodeAigis = isEpisodeAigis,
                Sequence = sequence,
                Activity = P3RActivityKind.Battle,
                Month = month > 0 ? month : prior.Month,
                Day = day > 0 ? day : prior.Day,
                Date = date ?? prior.Date,
                DayOfWeek = dayOfWeek ?? prior.DayOfWeek,
                TimeOfDay = timeOfDay != P3RTimeOfDay.Unknown ? timeOfDay : prior.TimeOfDay,
                IsEndgameDate = isEndgameDate,
                IsDateUnknown = isDateUnknown,
                RawMoonAge = rawMoonAge,
                MoonPhase = moonPhase != P3RMoonPhase.Unknown ? moonPhase : prior.MoonPhase,
                FieldMajor = d.FieldMajor,
                FieldMinor = d.FieldMinor,
                LocationName = d.BlockName.Length > 0 ? d.BlockName : d.LocationName,
                BlockName = d.BlockName,
                FloorName = d.FloorName,
                DungeonFloor = dungeonFloorNo > 0 ? dungeonFloorNo : d.DungeonFloor,
                IsInTartarus = d.IsInTartarus,
                IsInAbyssOfTime = d.IsInAbyssOfTime,
                IsInFullMoonOperation = d.IsInFullMoonOperation,
                IsInBattle = true,
                IsStoryBoss = isStoryBoss,
                IsDarkHourContext = true,
                HasPlayerStats = hasPlayerStats || prior.HasPlayerStats,
                BattleId = battleId,
                EncounterId = encounterId,
                IsSpoilerArea = spoiler,
                LargeImageKey = "battle",
                ProtagonistName = effectiveName,
                PlayerLevel = level > 0 ? level : prior.PlayerLevel,
                Yen = hasPlayerStats ? yen : (yen > 0 ? yen : prior.Yen)
            };
        }

        bool inVelvet = prior.IsVelvetRoom || lastContext == LastFieldContext.VelvetRoom;
        string fallbackLoc = inVelvet
            ? "Velvet Room"
            : isEpisodeAigis
                ? "Abyss of Time"
                : (isStoryBoss && moonPhase == P3RMoonPhase.FullMoon ? "Full Moon Operation" : "Dark Hour");

        return new P3RGameState
        {
            IsReady = true,
            IsLoading = false,
            IsEpisodeAigis = isEpisodeAigis,
            Sequence = sequence,
            Activity = P3RActivityKind.Battle,
            Month = month > 0 ? month : prior.Month,
            Day = day > 0 ? day : prior.Day,
            Date = date ?? prior.Date,
            DayOfWeek = dayOfWeek ?? prior.DayOfWeek,
            TimeOfDay = timeOfDay != P3RTimeOfDay.Unknown ? timeOfDay : prior.TimeOfDay,
            IsEndgameDate = isEndgameDate,
            IsDateUnknown = isDateUnknown,
            RawMoonAge = rawMoonAge,
            MoonPhase = moonPhase != P3RMoonPhase.Unknown ? moonPhase : prior.MoonPhase,
            FieldMajor = fieldMajor > 0 ? fieldMajor : prior.FieldMajor,
            FieldMinor = fieldMinor > 0 ? fieldMinor : prior.FieldMinor,
            LocationName = fallbackLoc,
            BlockName = string.Empty,
            FloorName = string.Empty,
            IsInBattle = true,
            IsStoryBoss = isStoryBoss,
            IsDarkHourContext = true,
            HasPlayerStats = hasPlayerStats || prior.HasPlayerStats,
            BattleId = battleId,
            EncounterId = encounterId,
            IsSpoilerArea = prior.IsSpoilerArea || isEndgameDate || isStoryBoss,
            LargeImageKey = "battle",
            ProtagonistName = effectiveName,
            PlayerLevel = level > 0 ? level : prior.PlayerLevel,
            Yen = hasPlayerStats ? yen : (yen > 0 ? yen : prior.Yen)
        };
    }

    internal readonly record struct ResolvedFieldInfo(
        P3RActivityKind Activity,
        string LocationName,
        string BlockName,
        string FloorName,
        bool IsInTartarus,
        bool IsInAbyssOfTime,
        bool IsInFullMoonOperation,
        bool IsSpoiler,
        string LargeImageKey);

    internal static (int Month, int Day, DateOnly? Date, DayOfWeek? DayOfWeek, bool IsEndgameDate, bool IsDateUnknown)
        ResolveCalendarDate(int daysSinceApril1, int rawMonth, int rawDay, bool isEpisodeAigis)
    {
        // Episode Aigis takes place inside the March 31 time loop ("??/??" when date is hidden in the Abyss).
        if (isEpisodeAigis && daysSinceApril1 <= 0)
            return (3, 31, new DateOnly(2010, 3, 31), DayOfWeek.Wednesday, false, true);

        int month = rawMonth is >= 1 and <= 12 ? rawMonth : 0;
        int day = rawDay is >= 1 and <= 31 ? rawDay : 0;
        DateOnly? date = null;

        if (month > 0 && day > 0)
        {
            int year = month >= 4 ? 2009 : 2010;
            if (day <= DateTime.DaysInMonth(year, month))
                date = new DateOnly(year, month, day);
        }
        else if (daysSinceApril1 is >= 0 and <= 400)
        {
            // Verified in UCalendar::GetDayOfWeek: DaysSinceApril1 == 0 -> Wednesday, April 1, 2009.
            date = new DateOnly(2009, 4, 1).AddDays(daysSinceApril1);
            month = date.Value.Month;
            day = date.Value.Day;
        }

        bool isDateUnknown = isEpisodeAigis && daysSinceApril1 <= 0;
        bool isEndgame = !isEpisodeAigis && month is >= 1 and <= 3;
        return (month, day, date, date?.DayOfWeek, isEndgame, isDateUnknown);
    }

    internal static P3RTimeOfDay ResolveTimeOfDay(int rawTime, bool isDungeonActive, int fieldMajor, bool isEpisodeAigis)
    {
        if (rawTime is >= 1 and <= 9)
            return (P3RTimeOfDay)rawTime;

        if (!isEpisodeAigis && (isDungeonActive || fieldMajor is (>= 201 and <= 207) or 299 or (>= 301 and <= 309)))
            return P3RTimeOfDay.DarkHour;

        return P3RTimeOfDay.Unknown;
    }

    internal static P3RMoonPhase ResolveMoonPhase(int rawMoonAge) => rawMoonAge switch
    {
        0 => P3RMoonPhase.NewMoon,
        >= 1 and <= 6 => P3RMoonPhase.WaxingCrescent,
        7 => P3RMoonPhase.FirstQuarter,
        >= 8 and <= 13 => P3RMoonPhase.WaxingGibbous,
        14 => P3RMoonPhase.FullMoon,
        >= 15 and <= 21 => P3RMoonPhase.WaningGibbous,
        22 => P3RMoonPhase.LastQuarter,
        >= 23 and <= 29 => P3RMoonPhase.WaningCrescent,
        _ => P3RMoonPhase.Unknown
    };

    internal static bool IsColosseumEncounter(int encounterId) => encounterId is >= 1202 and <= 1204;

    internal static bool IsDungeonFieldMajor(int major) =>
        major is (>= 201 and <= 207) or 299 or (>= 301 and <= 309) or (>= 402 and <= 499);

    internal static int ResolveEffectiveFloor(int fieldMajor, int fieldMinor, int dungeonFloorNo)
    {
        if (dungeonFloorNo > 0)
            return dungeonFloorNo;

        // Procedural Tartarus (299_XX) and Abyss of Time (499_XX) floors encode the floor number in FieldMinor.
        if (fieldMajor is 299 or 499 && fieldMinor is > 0 and <= 300)
            return fieldMinor;

        return 0;
    }

    internal static string ResolveTransitionLabel(
        P3RSequenceType sequence,
        byte calendarChangeType,
        LastFieldContext lastContext,
        bool isEpisodeAigis)
    {
        if (sequence == P3RSequenceType.AstreaProgress)
            return "Navigating the Abyss of Time";

        if (calendarChangeType == 2)
            return "Turning the Calendar";

        if (calendarChangeType == 1)
            return "Passing Time";

        return lastContext switch
        {
            LastFieldContext.Tartarus => "Ascending Tartarus",
            LastFieldContext.AbyssOfTime => "Descending the Abyss of Time",
            LastFieldContext.FullMoonOperation => "Full Moon Operation",
            _ => isEpisodeAigis ? "Exploring the Abyss of Time" : "Memento Mori..."
        };
    }

    internal static string ResolveEventLabel(
        P3RTimeOfDay timeOfDay,
        DayOfWeek? dayOfWeek,
        LastFieldContext lastContext,
        bool isEpisodeAigis,
        int fieldMajor = 0)
    {
        if (lastContext == LastFieldContext.Tartarus && timeOfDay == P3RTimeOfDay.DarkHour)
            return "In a Tartarus Scene";

        if (lastContext == LastFieldContext.AbyssOfTime)
            return "In an Abyss of Time Scene";

        if (lastContext == LastFieldContext.FullMoonOperation && timeOfDay == P3RTimeOfDay.DarkHour)
            return "In a Full Moon Operation Scene";

        if (lastContext == LastFieldContext.VelvetRoom)
            return "Consulting the Velvet Room";

        if (isEpisodeAigis)
            return lastContext == LastFieldContext.Dormitory ? "At Iwatodai Dorm" : "In a Story Scene";

        return timeOfDay switch
        {
            P3RTimeOfDay.EarlyMorning => "Heading to School",
            P3RTimeOfDay.Morning or P3RTimeOfDay.AM => dayOfWeek == DayOfWeek.Sunday ? "Morning Scene" : "Attending Class",
            P3RTimeOfDay.Noon => "On Lunch Break",
            P3RTimeOfDay.PM or P3RTimeOfDay.AfterSchool => "In a Story Scene",
            P3RTimeOfDay.Evening => (lastContext == LastFieldContext.Dormitory || fieldMajor is 102 or 122)
                ? "Catching Up at Iwatodai Dorm"
                : "In a Story Scene",
            P3RTimeOfDay.DarkHour => "During the Dark Hour",
            P3RTimeOfDay.LateNight => "Late-Night Dorm Scene",
            _ => "In a Story Scene"
        };
    }

    /// <summary>
    /// Maps P3R f{Major}_{Minor} field IDs, active Tartarus/Abyss floor numbers, and USequence types
    /// to human-readable locations, blocks/doors, floors, and spoiler flags.
    /// </summary>
    internal static ResolvedFieldInfo ResolveFieldInfo(
        int major,
        int minor,
        P3RSequenceType sequence,
        bool isDungeonActive,
        int dungeonFloorNo,
        bool isEpisodeAigis,
        bool isStoryBoss,
        bool isEndgameDate,
        LastFieldContext lastContext = LastFieldContext.None,
        P3RTimeOfDay timeOfDay = P3RTimeOfDay.Unknown,
        DayOfWeek? dayOfWeek = null)
    {
        // Velvet Room: USequence 8 (CALL_VELVET_ROOM_LV) or field 201_103 / 401_103.
        if (sequence == P3RSequenceType.VelvetRoom ||
            (major == 201 && minor == 103) ||
            (major == 401 && minor == 103))
        {
            return new ResolvedFieldInfo(
                P3RActivityKind.VelvetRoom,
                "Velvet Room",
                string.Empty,
                string.Empty,
                IsInTartarus: false,
                IsInAbyssOfTime: false,
                IsInFullMoonOperation: false,
                IsSpoiler: isEndgameDate,
                LargeImageKey: "velvet_room");
        }

        // Shops launched via USequence (6=Police Station, 7=Aohige Pharmacy, 12=Mayoido Antiques).
        if (sequence == P3RSequenceType.WeaponShop)
        {
            return new ResolvedFieldInfo(
                P3RActivityKind.Shop, "Paulownia Mall - Police Station",
                string.Empty, string.Empty, false, false, false, isEndgameDate, "paulownia_mall");
        }
        if (sequence == P3RSequenceType.ItemShop)
        {
            return new ResolvedFieldInfo(
                P3RActivityKind.Shop, "Paulownia Mall - Aohige Pharmacy",
                string.Empty, string.Empty, false, false, false, isEndgameDate, "paulownia_mall");
        }
        if (sequence == P3RSequenceType.AntiqueShop)
        {
            return new ResolvedFieldInfo(
                P3RActivityKind.Shop, "Paulownia Mall - Mayoido Antiques",
                string.Empty, string.Empty, false, false, false, isEndgameDate, "paulownia_mall");
        }

        // Episode Aigis - Abyss of Time Doors (402..409, procedural 499_XX, or active dungeon floor in Astrea).
        int effectiveFloor = ResolveEffectiveFloor(major, minor, dungeonFloorNo);
        if ((isEpisodeAigis && isDungeonActive && effectiveFloor > 0) ||
            major is >= 402 and <= 499)
        {
            var (doorName, floorLabel, doorSpoiler) = ResolveAbyssOfTimeArea(major, minor, effectiveFloor);
            string fullBlock = string.Equals(doorName, "Abyss of Time", StringComparison.OrdinalIgnoreCase)
                ? "Abyss of Time"
                : string.Equals(doorName, "Colosseo Purgatorio", StringComparison.OrdinalIgnoreCase)
                    ? "Colosseo Purgatorio"
                    : $"Abyss of Time: {doorName}";

            return new ResolvedFieldInfo(
                P3RActivityKind.AbyssOfTime,
                fullBlock,
                fullBlock,
                floorLabel,
                IsInTartarus: false,
                IsInAbyssOfTime: true,
                IsInFullMoonOperation: false,
                IsSpoiler: doorSpoiler,
                LargeImageKey: "abyss_of_time");
        }

        // Episode Aigis - Desert of Doors hub (401_xxx).
        if (major == 401)
        {
            return new ResolvedFieldInfo(
                P3RActivityKind.Overworld,
                "Desert of Doors",
                string.Empty,
                string.Empty,
                IsInTartarus: false,
                IsInAbyssOfTime: false,
                IsInFullMoonOperation: false,
                IsSpoiler: false,
                LargeImageKey: "desert_of_doors");
        }

        // Base Game - Tartarus Entrance, Gates, Blocks (201..207), procedural floors (299_XX), & active Tartarus floors (2..264).
        if ((!isEpisodeAigis && isDungeonActive && effectiveFloor > 0) ||
            major is (>= 201 and <= 207) or 299)
        {
            var (blockName, floorLabel, blockSpoiler, imageKey) = ResolveTartarusArea(major, minor, effectiveFloor);
            return new ResolvedFieldInfo(
                P3RActivityKind.Tartarus,
                blockName,
                blockName,
                floorLabel,
                IsInTartarus: true,
                IsInAbyssOfTime: false,
                IsInFullMoonOperation: false,
                IsSpoiler: blockSpoiler || isEndgameDate,
                LargeImageKey: imageKey);
        }

        // Base Game - Full Moon Operations (301..309, e.g. Monorail, Love Hotel / Champs de Fleurs, etc.).
        if (major is >= 301 and <= 309)
        {
            var (opName, areaName, opSpoiler) = ResolveFullMoonOperationArea(major, minor);
            return new ResolvedFieldInfo(
                P3RActivityKind.FullMoonOperation,
                opName,
                opName,
                areaName,
                IsInTartarus: false,
                IsInAbyssOfTime: false,
                IsInFullMoonOperation: true,
                IsSpoiler: opSpoiler || isEndgameDate,
                LargeImageKey: "dark_hour");
        }

        // Overworld locations (Base Game 101..119, 150..169; Episode Aigis 120..149, 170..199).
        var (locName, locKey, locSpoiler) = GetOverworldLocation(major, minor, isEpisodeAigis);
        return new ResolvedFieldInfo(
            P3RActivityKind.Overworld,
            locName,
            string.Empty,
            string.Empty,
            IsInTartarus: false,
            IsInAbyssOfTime: false,
            IsInFullMoonOperation: false,
            IsSpoiler: locSpoiler || isEndgameDate,
            LargeImageKey: locKey);
    }

    internal static (string BlockName, string FloorLabel, bool IsSpoiler, string ImageKey)
        ResolveTartarusArea(int major, int minor, int floorNo)
    {
        // Specific fixed story/border rooms in Adamah / Top of Tartarus.
        if (major == 207)
        {
            return minor switch
            {
                102 => ("Tartarus: Adamah", "Boss Floor", true, "tartarus_adamah"),
                103 => ("Tartarus: Adamah", "Boss Floor", true, "tartarus_adamah"),
                104 => ("Top of Tartarus", "264F", true, "tartarus_adamah"),
                _ => ("Tartarus: Adamah", floorNo > 0 ? $"Floor {floorNo}F" : "Border Floor", true, "tartarus_adamah")
            };
        }

        // Active procedural floor number takes priority (2F..264F).
        if (floorNo >= 2)
        {
            return floorNo switch
            {
                <= 22 => ("Tartarus: Thebel", $"Floor {floorNo}F", false, "tartarus_thebel"),
                <= 69 => ("Tartarus: Arqa", $"Floor {floorNo}F", false, "tartarus_arqa"),
                <= 118 => ("Tartarus: Yabbashah", $"Floor {floorNo}F", false, "tartarus_yabbashah"),
                <= 172 => ("Tartarus: Tziah", $"Floor {floorNo}F", false, "tartarus_tziah"),
                <= 226 => ("Tartarus: Harabah", $"Floor {floorNo}F", true, "tartarus_harabah"),
                <= 264 => ("Tartarus: Adamah", $"Floor {floorNo}F", true, "tartarus_adamah"),
                _ => ("Top of Tartarus", $"Floor {floorNo}F", true, "tartarus_adamah")
            };
        }

        // Fixed Entrance / Gates / Border Floor maps when FloorNo is 0 or 1.
        return (major, minor) switch
        {
            (201, 101) => ("Tartarus", "Gates", false, "tartarus_entrance"),
            (201, 102) => ("Tartarus", "Entrance", false, "tartarus_entrance"),
            (202, _) => ("Tartarus: Thebel", "Border Floor", false, "tartarus_thebel"),
            (203, _) => ("Tartarus: Arqa", "Border Floor", false, "tartarus_arqa"),
            (204, _) => ("Tartarus: Yabbashah", "Border Floor", false, "tartarus_yabbashah"),
            (205, _) => ("Tartarus: Tziah", "Border Floor", false, "tartarus_tziah"),
            (206, _) => ("Tartarus: Harabah", "Border Floor", true, "tartarus_harabah"),
            _ => ("Tartarus", floorNo == 1 ? "Entrance" : string.Empty, false, "tartarus_entrance")
        };
    }

    internal static (string DoorName, string FloorLabel, bool IsSpoiler)
        ResolveAbyssOfTimeArea(int major, int minor, int floorNo)
    {
        if (major == 409)
            return ("Colosseo Purgatorio", string.Empty, true);

        // If FieldMajor identifies the door explicitly (402..408), use it directly.
        if (major is >= 402 and <= 408)
        {
            var (door, localOffset, spoiler) = major switch
            {
                402 => ("Malebolge", 0, false),
                403 => ("Cocytus", 12, false),
                404 => ("Caina", 27, false),
                405 => ("Antenora", 47, false),
                406 => ("Ptolomea", 72, false),
                407 => ("Judecca", 97, true),
                408 => ("Empyrean", 122, true),
                _ => ("Abyss of Time", 0, false)
            };

            string floorLabel = string.Empty;
            if (floorNo > 0)
            {
                int localFloor = floorNo > localOffset ? floorNo - localOffset : floorNo;
                floorLabel = $"B{localFloor}F";
            }
            return (door, floorLabel, spoiler);
        }

        // Continuous FloorNo mapping across Episode Aigis's 7 doors (148 total floors).
        return floorNo switch
        {
            >= 1 and <= 12 => ("Malebolge", $"B{floorNo}F", false),
            >= 13 and <= 27 => ("Cocytus", $"B{floorNo - 12}F", false),
            >= 28 and <= 47 => ("Caina", $"B{floorNo - 27}F", false),
            >= 48 and <= 72 => ("Antenora", $"B{floorNo - 47}F", false),
            >= 73 and <= 97 => ("Ptolomea", $"B{floorNo - 72}F", false),
            >= 98 and <= 122 => ("Judecca", $"B{floorNo - 97}F", true),
            >= 123 and <= 148 => ("Empyrean", $"B{floorNo - 122}F", true),
            > 148 => ("Empyrean", $"B{floorNo - 122}F", true),
            _ => ("Abyss of Time", string.Empty, false)
        };
    }

    internal static (string OperationName, string AreaName, bool IsSpoiler)
        ResolveFullMoonOperationArea(int major, int minor) => (major, minor) switch
    {
        (301, _) => ("Monorail", "Full Moon Operation", false),
        (302, _) => ("Gekkoukan High (Dark Hour)", "Full Moon Operation", false),
        (303, _) => ("Shirakawa Blvd", "Full Moon Operation", false),
        (304, 101) => ("Champs de Fleurs", "Entrance", false),
        (304, 102) => ("Champs de Fleurs", "2F", false),
        (304, 103) => ("Champs de Fleurs", "3F", false),
        (304, 104) or (304, 105) => ("Champs de Fleurs", "Guest Room", false),
        (304, _) => ("Champs de Fleurs", "Full Moon Operation", false),
        (305, _) => ("Underground Military Facility", "Full Moon Operation", false),
        (306, _) => ("Club Escapade (Dark Hour)", "Full Moon Operation", false),
        (307, _) => ("Port Island", "Full Moon Operation", false),
        (308, _) => ("Moonlight Bridge", "Full Moon Operation", true),
        (309, _) => ("Moonlight Bridge", "Full Moon Operation", true),
        _ => ("Full Moon Operation", string.Empty, false)
    };

    // Verified against P3R Amicitia Fields table and P3R.exe F###_NpcExistTable.fbd list.
    private static (string Name, string ImageKey, bool IsSpoiler) GetOverworldLocation(int major, int minor, bool isEpisodeAigis)
    {
        // Episode Aigis Dormitory (122) and Mall (123) mirror Base Game 102 / 103 minor IDs.
        if (major == 122)
            major = 102;
        else if (major == 123)
            major = 103;

        return (major, minor) switch
        {
            // Gekkoukan High School (101_xxx)
            (101, 101) => ("Gekkoukan High - Entranceway", "gekkoukan", false),
            (101, 102) => ("Gekkoukan High - 1F Hallway", "gekkoukan", false),
            (101, 103) => ("Gekkoukan High - Gym Hallway", "gekkoukan", false),
            (101, 110) => ("Gekkoukan High - Auditorium", "gekkoukan", false),
            (101, 111) => ("Gekkoukan High - Nurse's Office", "gekkoukan", false),
            (101, 112) => ("Gekkoukan High - Faculty Office", "gekkoukan", false),
            (101, 113) => ("Gekkoukan High - Library", "gekkoukan", false),
            (101, 114) => ("Gekkoukan High - Music Room", "gekkoukan", false),
            (101, 115) => ("Gekkoukan High - Art Room", "gekkoukan", false),
            (101, 116) => ("Gekkoukan High - Home Economics Room", "gekkoukan", false),
            (101, 120) => ("Gekkoukan High - Track Field", "gekkoukan", false),
            (101, 121) => ("Gekkoukan High - Classroom 2-F", "gekkoukan", false),
            (101, 122) => ("Gekkoukan High - Classroom", "gekkoukan", false),
            (101, 123) => ("Gekkoukan High - Student Council Room", "gekkoukan", false),
            (101, 141) => ("Gekkoukan High - Rooftop", "gekkoukan", false),
            (101, _) => ("Gekkoukan High", "gekkoukan", false),

            // Iwatodai Dormitory (102_xxx / 122_xxx)
            (102, 101) => ("Iwatodai Dorm - Entrance", "iwatodai_dorm", false),
            (102, 102) => ("Iwatodai Dorm - Lounge", "iwatodai_dorm", false),
            (102, 121) => (isEpisodeAigis ? "Iwatodai Dorm - 2F Room" : "Iwatodai Dorm - Your Room", "iwatodai_dorm", false),
            (102, 122) => ("Iwatodai Dorm - Junpei's Room", "iwatodai_dorm", false),
            (102, 123) => ("Iwatodai Dorm - Ken's Room", "iwatodai_dorm", false),
            (102, 124) => ("Iwatodai Dorm - Akihiko's Room", "iwatodai_dorm", false),
            (102, 125) => ("Iwatodai Dorm - Shinjiro's Room", "iwatodai_dorm", false),
            (102, 131) => ("Iwatodai Dorm - Yukari's Room", "iwatodai_dorm", false),
            (102, 132) => ("Iwatodai Dorm - Aigis's Room", "iwatodai_dorm", false),
            (102, 133) => ("Iwatodai Dorm - Fuuka's Room", "iwatodai_dorm", false),
            (102, 134) => ("Iwatodai Dorm - Mitsuru's Room", "iwatodai_dorm", false),
            (102, 141) => ("Iwatodai Dorm - Command Room", "iwatodai_dorm", false),
            (102, 151) => ("Iwatodai Dorm - Rooftop", "iwatodai_dorm", false),
            (102, _) => ("Iwatodai Dorm", "iwatodai_dorm", false),

            // Paulownia Mall (103_xxx / 123_xxx)
            (103, 101) => ("Paulownia Mall", "paulownia_mall", false),
            (103, 111) => ("Paulownia Mall - Club Escapade", "paulownia_mall", false),
            (103, 112) => ("Paulownia Mall - Chagall Café", "paulownia_mall", false),
            (103, 113) => ("Paulownia Mall - Be Blue V", "paulownia_mall", false),
            (103, 114) => ("Paulownia Mall - Mandragora", "paulownia_mall", false),
            (103, 115) => ("Paulownia Mall - Mayoido Antiques", "paulownia_mall", false),
            (103, 116) => ("Paulownia Mall - Aohige Pharmacy", "paulownia_mall", false),
            (103, 118) => ("Paulownia Mall - Game Parade", "paulownia_mall", false),
            (103, 119) => ("Paulownia Mall - Police Station", "paulownia_mall", false),
            (103, _) => ("Paulownia Mall", "paulownia_mall", false),

            // Port Island Station (104_xxx)
            (104, 101) => ("Port Island Station", "port_island", false),
            (104, 102) => ("Port Island Station - Outskirts", "port_island", false),
            (104, 111) => ("Port Island Station - Screen Shot", "port_island", false),
            (104, _) => ("Port Island Station", "port_island", false),

            // Iwatodai Station & Strip Mall (105_xxx)
            (105, 1) or (105, 101) => ("Iwatodai Station", "iwatodai_strip", false),
            (105, 102) => ("Iwatodai Strip Mall", "iwatodai_strip", false),
            (105, 111) => ("Iwatodai Strip Mall - Bookworms", "iwatodai_strip", false),
            (105, 112) => ("Iwatodai Strip Mall - Wilduck Burger", "iwatodai_strip", false),
            (105, 121) => ("Iwatodai Strip Mall - Wakatsu Kitchen", "iwatodai_strip", false),
            (105, 122) => ("Iwatodai Strip Mall - Hagakure Ramen", "iwatodai_strip", false),
            (105, _) => ("Iwatodai Strip Mall", "iwatodai_strip", false),

            // Naganaki Shrine (106_xxx)
            (106, _) => ("Naganaki Shrine", "naganaki_shrine", false),

            // Yakushima (107_xxx)
            (107, 101) => ("Yakushima - Beach", "yakushima", false),
            (107, 102) => ("Yakushima - Kirijo Villa", "yakushima", false),
            (107, _) => ("Yakushima", "yakushima", false),

            // Kyoto School Trip (108_xxx)
            (108, 101) => ("Kyoto - Ryokan", "kyoto", false),
            (108, 102) => ("Kyoto - Hot Springs", "kyoto", false),
            (108, _) => ("Kyoto", "kyoto", false),

            // Event / Story Interiors (150_xxx / 170..199)
            (150, 101) or (150, 102) => ("Hospital", "port_island", false),
            (150, 103) => ("Track Field", "gekkoukan", false),
            (150, 104) => ("Yuko's Room", "port_island", false),
            (150, 105) => ("Chihiro's Room", "port_island", false),
            (150, 106) => ("Shirakawa Blvd", "port_island", false),
            (150, 113) => ("Screen Shot", "port_island", false),
            (150, 114) => ("Backstreets", "paulownia_mall", false),
            (>= 170 and <= 199, _) => ("Desert of Doors", "desert_of_doors", false),

            _ => isEpisodeAigis
                ? ("Desert of Doors", "desert_of_doors", false)
                : ("Tatsumi Port Island", "p3r_logo", false)
        };
    }

    public static string FormatTimeOfDay(P3RTimeOfDay time) => time switch
    {
        P3RTimeOfDay.EarlyMorning => "Early Morning",
        P3RTimeOfDay.Morning => "Morning",
        P3RTimeOfDay.AM => "Morning",
        P3RTimeOfDay.Noon => "Lunchtime",
        P3RTimeOfDay.PM => "Afternoon",
        P3RTimeOfDay.AfterSchool => "After School",
        P3RTimeOfDay.Evening => "Evening",
        P3RTimeOfDay.DarkHour => "Dark Hour",
        P3RTimeOfDay.LateNight => "Late Night",
        _ => string.Empty
    };

    public static string FormatMoonPhase(P3RMoonPhase phase) => phase switch
    {
        P3RMoonPhase.NewMoon => "New Moon",
        P3RMoonPhase.WaxingCrescent => "Waxing Crescent",
        P3RMoonPhase.FirstQuarter => "Half Moon",
        P3RMoonPhase.WaxingGibbous => "Waxing Gibbous",
        P3RMoonPhase.FullMoon => "Full Moon",
        P3RMoonPhase.WaningGibbous => "Waning Gibbous",
        P3RMoonPhase.LastQuarter => "Half Moon",
        P3RMoonPhase.WaningCrescent => "Waning Crescent",
        _ => string.Empty
    };

    // P3R initializes UGlobalWork.Name on a New Game with "主人公" ("Protagonist") in both FirstName and LastName
    // ("主人公 主人公" in FullName) until the player signs the Velvet Room contract at Iwatodai Dorm on 4/6.
    private const string DefaultHeroPlaceholder = "主人公";

    /// <summary>
    /// Decodes P3R's inline UGlobalWork.Name UTF-8 slice (+0x58..+0x158: FirstName[0x40], LastName[0x40], FullName[0x81]).
    /// Prefers locale-ordered FullName, falls back to FirstName + LastName, and hides P3R's pre-naming placeholder.
    /// </summary>
    internal static string DecodeHeroName(ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length < Signatures.HeroNameReadLength)
            return string.Empty;

        string firstName = DecodeNullTerminatedUtf8(buffer.Slice(0x00, 0x40));
        string lastName = DecodeNullTerminatedUtf8(buffer.Slice(0x40, 0x40));
        string fullName = DecodeNullTerminatedUtf8(buffer.Slice(0x80, 0x81));

        if (IsDefaultHeroPlaceholder(firstName, lastName, fullName))
            return string.Empty;

        if (!string.IsNullOrEmpty(fullName))
            return fullName;

        if (string.IsNullOrEmpty(firstName))
            return lastName;
        if (string.IsNullOrEmpty(lastName))
            return firstName;

        return $"{firstName} {lastName}";
    }

    private static bool IsDefaultHeroPlaceholder(string firstName, string lastName, string fullName)
    {
        if (string.Equals(firstName, DefaultHeroPlaceholder, StringComparison.Ordinal) &&
            string.Equals(lastName, DefaultHeroPlaceholder, StringComparison.Ordinal))
        {
            return true;
        }

        return IsDefaultHeroPlaceholderString(fullName);
    }

    private static bool IsDefaultHeroPlaceholderString(string name) =>
        string.Equals(name, DefaultHeroPlaceholder, StringComparison.Ordinal) ||
        string.Equals(name, $"{DefaultHeroPlaceholder} {DefaultHeroPlaceholder}", StringComparison.Ordinal) ||
        string.Equals(name, $"{DefaultHeroPlaceholder}{DefaultHeroPlaceholder}", StringComparison.Ordinal);

    private static string DecodeNullTerminatedUtf8(ReadOnlySpan<byte> slice)
    {
        int len = slice.IndexOf((byte)0);
        if (len < 0)
            len = slice.Length;
        if (len == 0)
            return string.Empty;

        return SanitizeProtagonistNameRaw(Encoding.UTF8.GetString(slice.Slice(0, len)));
    }

    internal static string SanitizeProtagonistName(string? raw)
    {
        string cleaned = SanitizeProtagonistNameRaw(raw);
        return IsDefaultHeroPlaceholderString(cleaned) ? string.Empty : cleaned;
    }

    private static string SanitizeProtagonistNameRaw(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var sb = new StringBuilder(raw.Length);
        bool prevSpace = false;
        foreach (char c in raw)
        {
            if (char.IsControl(c) || c == '\uFFFD')
                continue;
            if (char.IsWhiteSpace(c))
            {
                if (sb.Length > 0 && !prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
                continue;
            }
            sb.Append(c);
            prevSpace = false;
        }

        return sb.ToString().Trim();
    }

    private void LogDebug(string message)
    {
        if (_isDebugEnabled())
            _logger.WriteLine($"[p3rpc.rpc] {message}");
    }

    public void Dispose()
    {
        _disposed = true;
    }

    /// <summary>
    /// Native passive Win32 ReadProcessMemory backend backed by StartupScanner / SharedScans.
    /// </summary>
    private sealed class NativeP3RMemorySource : IP3RMemorySnapshotSource
    {
        private readonly nint _baseAddress;
        private readonly nint _processHandle;
        private readonly ILogger _logger;
        private readonly Func<bool> _isDebugEnabled;

        // Resolved globals (addresses in P3R.exe static data).
        private nint _gEnginePtrAddr;
        private nint _gSequencePtrAddr;
        private nint _gDungeonObjPtrAddr;
        private nint _gBtlManagerPtrAddr;
        private nint _gBattleActorPtrAddr;
        private nint _gMoviePlayerPtrAddr;
        private nint _gFldSubStaticClassPtrAddr;
        private nint _gUObjectArrayObjectsPtrAddr;
        private nint _gUObjectArrayNumElementsAddr;
        private nint _fNameCtorWideAddr;

        private int _gameViewportOffset = 0x780;
        private int _worldListOffset = 0xC38;
        private int _worldListCountOffset = 0xC40;
        private int _worldContextViewportOffset = 0x210;
        private int _gameInstanceOffset = 0x218;

        private int _moneyOffset = 0x4260;
        private int _calendarOffset = 0xA8E0;
        private int _heroNameOffset = 0xC6D0;
        private int _episodeModeOffset = 0x30A10;
        private bool _hasEpisodeModeOffset;
        private int _sequenceInstanceOffset = 0x30068;
        private int _calendarInstanceOffset = 0x30070;
        private int _cldCommonDataOffset = 0x30078;
        private int _dungeonFloorOffset = 0x30C;
        private int _btlMgrControlOffset = 0x278;
        private int _btlMgrStateOffset = 0x2C0;
        private int _movieActiveOffset = 0x298;

        private nint _cachedFldSubPtr;
        private nint _cachedGlobalWorkForFldSub;
        private nint _cachedCalendarGlobalWork;
        private nint _cachedCalInstPtr;
        private nint _cachedCldDatesPtr;
        private int _cachedCldDatesCount;
        private int _cachedDaysSinceApril1 = -1;
        private int _cachedRawTime = -1;
        private int _cachedRawMonth;
        private int _cachedRawDay;
        private int _cachedRawMoonAge = -1;

        public NativeP3RMemorySource(
            nint baseAddress,
            IStartupScanner? startupScanner,
            ISharedScans? sharedScans,
            ILogger logger,
            Func<bool> isDebugEnabled)
        {
            _baseAddress = baseAddress;
            _processHandle = GetCurrentProcess();
            _logger = logger;
            _isDebugEnabled = isDebugEnabled;

            if (_baseAddress == 0)
            {
                _logger.WriteLine("[p3rpc.rpc] Unable to resolve P3R.exe base address; memory reader disabled.", Color.Red);
                return;
            }

            RegisterScan(startupScanner, sharedScans, Signatures.GetUGlobalWorkScanId, Signatures.GetUGlobalWorkPattern, OnGetUGlobalWorkFound);
            RegisterScan(startupScanner, sharedScans, Signatures.GetMoneyScanId, Signatures.GetMoneyPattern, OnGetMoneyFound);
            RegisterScan(startupScanner, sharedScans, Signatures.GetDayOfWeekScanId, Signatures.GetDayOfWeekPattern, OnGetDayOfWeekFound);
            RegisterScan(startupScanner, sharedScans, Signatures.IsPlayingAstreaScanId, Signatures.IsPlayingAstreaPattern, OnIsPlayingAstreaFound);
            RegisterScan(startupScanner, sharedScans, Signatures.GlobalWorkCleanupScanId, Signatures.GlobalWorkCleanupPattern, OnGlobalWorkCleanupFound);
            RegisterScan(startupScanner, sharedScans, Signatures.SequenceIsActiveScanId, Signatures.SequenceIsActivePattern, OnSequenceIsActiveFound);
            RegisterScan(startupScanner, sharedScans, Signatures.DungeonFloorScanId, Signatures.DungeonFloorPattern, OnDungeonFloorFound);
            RegisterScan(startupScanner, sharedScans, Signatures.BtlManagerScanId, Signatures.BtlManagerPattern, OnBtlManagerFound);
            RegisterScan(startupScanner, sharedScans, Signatures.BattleActorScanId, Signatures.BattleActorPattern, OnBattleActorFound);
            RegisterScan(startupScanner, sharedScans, Signatures.MovieSyncScanId, Signatures.MovieSyncPattern, OnMovieSyncFound);
            RegisterScan(startupScanner, sharedScans, Signatures.FieldMinorScanId, Signatures.FieldMinorPattern, OnFieldMinorFound);
            RegisterScanWithFallback(startupScanner, sharedScans, Signatures.HeroNameScanId, Signatures.HeroNamePattern, Signatures.HeroNameFallbackPattern, OnHeroNameFound);
            RegisterScanWithFallback(startupScanner, sharedScans, Signatures.FNameCtorWideScanId, Signatures.FNameCtorWidePattern, Signatures.FNameCtorWideFallbackPattern, OnFNameCtorWideFound);
        }

        private void RegisterScanWithFallback(
            IStartupScanner? startupScanner,
            ISharedScans? sharedScans,
            string scanId,
            string primaryPattern,
            string fallbackPattern,
            Action<nint> onMatched)
        {
            int resolved = 0;
            void SafeCallback(nint addr)
            {
                if (addr == 0 || Interlocked.Exchange(ref resolved, 1) != 0)
                    return;
                try
                {
                    onMatched(addr);
                }
                catch (Exception ex)
                {
                    LogDebug($"Scan callback failed for {scanId}: {ex.Message}");
                }
            }

            if (sharedScans != null)
            {
                sharedScans.CreateListener(scanId, SafeCallback);
                sharedScans.AddScan(scanId, primaryPattern);
                startupScanner?.AddMainModuleScan(fallbackPattern, result =>
                {
                    if (result.Found)
                        SafeCallback(_baseAddress + result.Offset);
                });
                return;
            }

            startupScanner?.AddMainModuleScan(primaryPattern, result =>
            {
                if (result.Found)
                {
                    SafeCallback(_baseAddress + result.Offset);
                    return;
                }

                startupScanner.AddMainModuleScan(fallbackPattern, fallbackResult =>
                {
                    if (fallbackResult.Found)
                        SafeCallback(_baseAddress + fallbackResult.Offset);
                    else
                        LogDebug($"Signature not found for {scanId}; falling back gracefully.");
                });
            });
        }

        private void RegisterScan(
            IStartupScanner? startupScanner,
            ISharedScans? sharedScans,
            string scanId,
            string pattern,
            Action<nint> onMatched)
        {
            void SafeCallback(nint addr)
            {
                if (addr == 0)
                    return;
                try
                {
                    onMatched(addr);
                }
                catch (Exception ex)
                {
                    LogDebug($"Scan callback failed for {scanId}: {ex.Message}");
                }
            }

            if (sharedScans != null)
            {
                sharedScans.CreateListener(scanId, SafeCallback);
                sharedScans.AddScan(scanId, pattern);
                return;
            }

            startupScanner?.AddMainModuleScan(pattern, result =>
            {
                if (result.Found)
                    SafeCallback(_baseAddress + result.Offset);
                else
                    LogDebug($"Signature not found for {scanId}; falling back gracefully.");
            });
        }

        private void OnGetUGlobalWorkFound(nint addr)
        {
            if (TryResolveRipRelative(addr + 10, 3, 7, out var gEngineAddr))
                _gEnginePtrAddr = gEngineAddr;

            if (TryRead<int>(addr + 27, out var vpOff) && vpOff is > 0 and < 0x2000)
                _gameViewportOffset = vpOff;

            if (TryResolveCallTarget(addr + 36, out var getWorldAddr))
            {
                if (TryRead<int>(getWorldAddr + 3, out var wlOff) && wlOff is > 0 and < 0x4000)
                    _worldListOffset = wlOff;
                if (TryRead<int>(getWorldAddr + 10, out var wlcOff) && wlcOff is > 0 and < 0x4000)
                    _worldListCountOffset = wlcOff;
                if (TryRead<int>(getWorldAddr + 38, out var wcvpOff) && wcvpOff is > 0 and < 0x1000)
                    _worldContextViewportOffset = wcvpOff;
            }

            if (TryRead<int>(addr + 49, out var giOff) && giOff is > 0 and < 0x1000)
                _gameInstanceOffset = giOff;

            LogDebug($"Resolved GEngine=0x{_gEnginePtrAddr:X} (vp=0x{_gameViewportOffset:X}, wl=0x{_worldListOffset:X}, wcvp=0x{_worldContextViewportOffset:X}, gi=0x{_gameInstanceOffset:X})");
        }

        private void OnGetMoneyFound(nint addr)
        {
            if (TryRead<int>(addr + 21, out var off) && off is > 0x1000 and < 0x10000)
                _moneyOffset = off;
            LogDebug($"Resolved MoneyOffset=0x{_moneyOffset:X}");
        }

        private void OnGetDayOfWeekFound(nint addr)
        {
            if (TryRead<int>(addr + 18, out var off) && off is > 0x5000 and < 0x20000)
                _calendarOffset = off;
            LogDebug($"Resolved CalendarOffset=0x{_calendarOffset:X}");
        }

        private void OnIsPlayingAstreaFound(nint callsiteAddr)
        {
            // Follow E8 -> UAstreaFuncLib::IsPlayingAstrea -> follow 3rd E8 (+22) -> UGlobalWork::GetEpisodeMode (0F B6 81 [disp32] C3).
            if (!TryResolveCallTarget(callsiteAddr, out var isPlayingFn))
                return;

            if (!TryResolveCallTarget(isPlayingFn + 22, out var getModeFn))
                return;

            if (TryRead<byte>(getModeFn, out var b0) && b0 == 0x0F &&
                TryRead<byte>(getModeFn + 1, out var b1) && b1 == 0xB6 &&
                TryRead<byte>(getModeFn + 2, out var b2) && b2 == 0x81 &&
                TryRead<int>(getModeFn + 3, out var modeOff) && modeOff is > 0x20000 and < 0x40000)
            {
                _episodeModeOffset = modeOff;
                _hasEpisodeModeOffset = true;
                LogDebug($"Resolved EpisodeModeOffset=0x{_episodeModeOffset:X}");
            }
        }

        private void OnGlobalWorkCleanupFound(nint addr)
        {
            if (TryRead<int>(addr + 8, out var seqOff) && seqOff is > 0x10000 and < 0x50000)
                _sequenceInstanceOffset = seqOff;
            if (TryRead<int>(addr + 29, out var calOff) && calOff is > 0x10000 and < 0x50000)
                _calendarInstanceOffset = calOff;
            if (TryRead<int>(addr + 50, out var cldOff) && cldOff is > 0x10000 and < 0x50000)
                _cldCommonDataOffset = cldOff;

            LogDebug($"Resolved UGlobalWork subobjects: Seq=0x{_sequenceInstanceOffset:X}, Cal=0x{_calendarInstanceOffset:X}, CldCmn=0x{_cldCommonDataOffset:X}");
        }

        private void OnSequenceIsActiveFound(nint addr)
        {
            if (TryResolveRipRelative(addr + 6, 3, 7, out var gSeqAddr))
                _gSequencePtrAddr = gSeqAddr;
            LogDebug($"Resolved g_Sequence=0x{_gSequencePtrAddr:X}");
        }

        private void OnDungeonFloorFound(nint addr)
        {
            if (TryResolveRipRelative(addr + 11, 3, 7, out var gDngAddr))
                _gDungeonObjPtrAddr = gDngAddr;

            if (TryResolveCallTarget(addr + 20, out var getFloorFn))
            {
                if (TryResolveRipRelative(getFloorFn + 16, 2, 6, out var numElemAddr))
                    _gUObjectArrayNumElementsAddr = numElemAddr;

                if (TryResolveRipRelative(getFloorFn + 49, 3, 7, out var objsAddr))
                    _gUObjectArrayObjectsPtrAddr = objsAddr;

                if (TryRead<int>(getFloorFn + 82, out var floorOff) && floorOff is > 0x100 and < 0x1000)
                    _dungeonFloorOffset = floorOff;
            }

            LogDebug($"Resolved g_DungeonObj=0x{_gDungeonObjPtrAddr:X}, FloorOff=0x{_dungeonFloorOffset:X}, GUObjPtr=0x{_gUObjectArrayObjectsPtrAddr:X}, GUObjNum=0x{_gUObjectArrayNumElementsAddr:X}");
        }

        private void OnBtlManagerFound(nint addr)
        {
            // +0: CALL IsBtlManagerLive (48 8B 05 [disp32] -> g_BtlManager**)
            if (TryResolveCallTarget(addr, out var isLiveFn) &&
                TryResolveRipRelative(isLiveFn, 3, 7, out var gBtlMgrAddr))
            {
                _gBtlManagerPtrAddr = gBtlMgrAddr;
            }

            // +17: CALL ABtlManager::IsBattleInProgress (+7: mBattleControl_ offset 0x278, +88: mState_ offset 0x2C0)
            if (TryResolveCallTarget(addr + 17, out var isInProgressFn))
            {
                if (TryRead<int>(isInProgressFn + 7, out var ctrlOff) && ctrlOff is > 0x100 and < 0x1000)
                    _btlMgrControlOffset = ctrlOff;
                if (TryRead<int>(isInProgressFn + 88, out var stateOff) && stateOff is > 0x100 and < 0x1000)
                    _btlMgrStateOffset = stateOff;
            }

            LogDebug($"Resolved g_BtlManager=0x{_gBtlManagerPtrAddr:X} (ctrl=0x{_btlMgrControlOffset:X}, state=0x{_btlMgrStateOffset:X})");
        }

        private void OnBattleActorFound(nint addr)
        {
            if (TryResolveRipRelative(addr + 29, 3, 7, out var gBtlAddr))
                _gBattleActorPtrAddr = gBtlAddr;
            LogDebug($"Resolved g_BattleActor=0x{_gBattleActorPtrAddr:X}");
        }

        private void OnMovieSyncFound(nint addr)
        {
            if (!TryResolveCallTarget(addr + 9, out var isMovieFn))
                return;

            if (TryResolveRipRelative(isMovieFn, 3, 7, out var gMovAddr))
                _gMoviePlayerPtrAddr = gMovAddr;

            if (TryRead<int>(isMovieFn + 15, out var activeOff) && activeOff is > 0x100 and < 0x1000)
                _movieActiveOffset = activeOff;

            LogDebug($"Resolved g_MoviePlayer=0x{_gMoviePlayerPtrAddr:X}, ActiveOff=0x{_movieActiveOffset:X}");
        }

        private void OnFieldMinorFound(nint addr)
        {
            if (!TryResolveCallTarget(addr + 9, out var getFldFn))
                return;
            if (!TryResolveCallTarget(getFldFn + 17, out var getSubFn))
                return;
            if (!TryResolveCallTarget(getSubFn + 13, out var staticClassFn))
                return;
            if (TryResolveRipRelative(staticClassFn + 10, 3, 7, out var staticClassPtrAddr))
            {
                _gFldSubStaticClassPtrAddr = staticClassPtrAddr;
                LogDebug($"Resolved UFldManagerSubsystem::StaticClass ptr=0x{_gFldSubStaticClassPtrAddr:X}");
            }
        }

        private void OnHeroNameFound(nint addr)
        {
            // Primary (GetHeroName_Thunk): +5 = 48 8D 81 [disp32] -> disp32 at +8.
            // Fallback (CopyHeroName_Struct): +7 = 48 8D 91 [disp32] -> disp32 at +10.
            int dispPos = 0;
            if (TryRead<byte>(addr + 5, out var p0) && p0 == 0x48 &&
                TryRead<byte>(addr + 6, out var p1) && p1 == 0x8D &&
                TryRead<byte>(addr + 7, out var p2) && p2 == 0x81)
            {
                dispPos = 8;
            }
            else if (TryRead<byte>(addr + 7, out var f0) && f0 == 0x48 &&
                     TryRead<byte>(addr + 8, out var f1) && f1 == 0x8D &&
                     TryRead<byte>(addr + 9, out var f2) && f2 == 0x91)
            {
                dispPos = 10;
            }

            if (dispPos > 0 && TryRead<int>(addr + dispPos, out var off) && off is > 0x5000 and < 0x20000)
                _heroNameOffset = off;

            LogDebug($"Resolved HeroNameOffset=0x{_heroNameOffset:X}");
        }

        private void OnFNameCtorWideFound(nint addr)
        {
            _fNameCtorWideAddr = addr;
            LogDebug($"Resolved FName_Ctor_Wide=0x{_fNameCtorWideAddr:X}");
        }

        public P3RRawSnapshot Capture()
        {
            if (_gEnginePtrAddr == 0 || !TryRead<nint>(_gEnginePtrAddr, out var gEngine) || !IsValidPointer(gEngine))
                return default;

            nint globalWork = ResolveGlobalWork(gEngine);
            if (!IsValidPointer(globalWork))
                return new P3RRawSnapshot { HasEngine = true, HasGlobalWork = false };

            if (_cachedCalendarGlobalWork != globalWork)
            {
                _cachedCalendarGlobalWork = globalWork;
                _cachedCalInstPtr = 0;
                _cachedCldDatesPtr = 0;
                _cachedCldDatesCount = 0;
                _cachedDaysSinceApril1 = -1;
                _cachedRawTime = -1;
                _cachedRawMonth = 0;
                _cachedRawDay = 0;
                _cachedRawMoonAge = -1;
            }

            bool isEpisodeAigis = false;
            if (_hasEpisodeModeOffset && TryRead<byte>(globalWork + _episodeModeOffset, out var epByte))
                isEpisodeAigis = epByte == 1;

            int rawSeq = -1;
            nint seqPtr = 0;
            if (_gSequencePtrAddr != 0)
                TryRead<nint>(_gSequencePtrAddr, out seqPtr);
            if (!IsValidPointer(seqPtr))
                TryRead<nint>(globalWork + _sequenceInstanceOffset, out seqPtr);
            if (IsValidPointer(seqPtr) && TryRead<int>(seqPtr + Signatures.SequenceCurrentIdOffset, out var seqVal) && seqVal is >= -1 and <= 64)
                rawSeq = seqVal;

            bool isMoviePlaying = false;
            if (_gMoviePlayerPtrAddr != 0 &&
                TryRead<nint>(_gMoviePlayerPtrAddr, out var moviePlayer) &&
                IsValidPointer(moviePlayer) &&
                TryRead<nint>(moviePlayer + _movieActiveOffset, out var activeMoviePtr))
            {
                isMoviePlaying = activeMoviePtr != 0;
            }

            int fieldMajor = 0, fieldMinor = 0, operatorState = 0;
            nint fldSub = ResolveFieldSubsystem(globalWork);
            if (IsValidPointer(fldSub))
            {
                if (TryRead<int>(fldSub + Signatures.FldSubMajorOffset, out var fm) && fm is >= 0 and <= 9999)
                    fieldMajor = fm;
                if (TryRead<int>(fldSub + Signatures.FldSubMinorOffset, out var fn) && fn is >= 0 and <= 9999)
                    fieldMinor = fn;
                if (TryRead<nint>(fldSub + Signatures.FldSubOperatorOffset, out var opPtr) && IsValidPointer(opPtr) &&
                    TryRead<int>(opPtr + Signatures.FldOperatorStateOffset, out var opVal) && opVal is >= 0 and <= 32)
                {
                    operatorState = opVal;
                }
            }

            bool isDungeonActive = false;
            int dungeonFloor = 0;
            if (_gDungeonObjPtrAddr != 0 &&
                TryRead<nint>(_gDungeonObjPtrAddr, out var dngObj) &&
                IsLiveUObject(dngObj))
            {
                isDungeonActive = true;
                if (TryRead<int>(dngObj + _dungeonFloorOffset, out var flr) && flr is >= 0 and <= 300)
                    dungeonFloor = flr;
            }

            bool isBattleActive = false;
            int battleType = 0;
            int encounterId = 0;
            bool isBossFlag = false;

            if (_gBtlManagerPtrAddr != 0 &&
                TryRead<nint>(_gBtlManagerPtrAddr, out var btlMgr) &&
                IsLiveUObject(btlMgr) &&
                TryRead<int>(btlMgr + _btlMgrStateOffset, out var btlMgrState))
            {
                bool mgrActive = btlMgrState == 1 ||
                    (btlMgrState == 3 &&
                     TryRead<nint>(btlMgr + _btlMgrControlOffset, out var btlControl) &&
                     IsLiveUObject(btlControl));

                if (mgrActive)
                {
                    isBattleActive = true;
                    int encountOff = _btlMgrStateOffset - Signatures.BtlMgrEncountIdDeltaFromState;
                    if (encountOff > 0 && TryRead<int>(btlMgr + encountOff, out var mgrEncountId) && mgrEncountId is > 0 and <= 100_000)
                        encounterId = mgrEncountId;
                }
            }
            else if (_gBtlManagerPtrAddr == 0 && operatorState == Signatures.FldOperatorStateBattle)
            {
                isBattleActive = true;
            }

            if (_gBattleActorPtrAddr != 0 &&
                TryRead<nint>(_gBattleActorPtrAddr, out var btlActor) &&
                IsLiveUObject(btlActor))
            {
                isBattleActive = true;
                TryRead<int>(btlActor + Signatures.BattleActorTypeOffset, out battleType);
                if (encounterId <= 0 && TryRead<int>(btlActor + Signatures.BattleActorEncounterIdOffset, out var actorEncountId) && actorEncountId is > 0 and <= 100_000)
                    encounterId = actorEncountId;
                isBossFlag = TryReadBattleIsBoss(btlActor);
            }

            bool inCombatContext = isBattleActive || operatorState == Signatures.FldOperatorStateBattle;

            int daysSinceApril1 = -1;
            int rawTime = -1;
            if (TryRead<uint>(globalWork + _calendarOffset, out var daysVal) && daysVal <= 450)
                daysSinceApril1 = (int)daysVal;
            else if (inCombatContext && _cachedDaysSinceApril1 >= 0)
                daysSinceApril1 = _cachedDaysSinceApril1;

            if (TryRead<byte>(globalWork + _calendarOffset + 4, out var timeByte) && timeByte <= 9)
                rawTime = timeByte;
            else if (inCombatContext && _cachedRawTime >= 0)
                rawTime = _cachedRawTime;

            byte calChangeType = 0;
            nint calInst = 0;
            if (TryRead<nint>(globalWork + _calendarInstanceOffset, out var liveCalInst) && IsValidPointer(liveCalInst))
            {
                calInst = liveCalInst;
                if (!inCombatContext)
                    _cachedCalInstPtr = liveCalInst;
            }
            else if (inCombatContext && IsValidPointer(_cachedCalInstPtr))
            {
                calInst = _cachedCalInstPtr;
            }
            if (IsValidPointer(calInst))
                TryRead<byte>(calInst + Signatures.CalendarChangeTypeOffset, out calChangeType);
            bool isCalendarTransition = calChangeType is 1 or 2;

            nint datesPtr = 0;
            int datesCount = 0;
            if (TryRead<nint>(globalWork + _cldCommonDataOffset, out var cldCmn) && IsValidPointer(cldCmn) &&
                TryRead<nint>(cldCmn + Signatures.CldCommonDatesAssetOffset, out var datesAsset) && IsValidPointer(datesAsset) &&
                TryRead<nint>(datesAsset + Signatures.CldDateAssetTArrayOffset, out var liveDatesPtr) && IsValidPointer(liveDatesPtr) &&
                TryRead<int>(datesAsset + Signatures.CldDateAssetTArrayOffset + 8, out var liveDatesCount) &&
                liveDatesCount is > 0 and <= 1024)
            {
                datesPtr = liveDatesPtr;
                datesCount = liveDatesCount;
                if (!inCombatContext)
                {
                    _cachedCldDatesPtr = liveDatesPtr;
                    _cachedCldDatesCount = liveDatesCount;
                }
            }
            else if (inCombatContext && IsValidPointer(_cachedCldDatesPtr) && _cachedCldDatesCount is > 0 and <= 1024)
            {
                datesPtr = _cachedCldDatesPtr;
                datesCount = _cachedCldDatesCount;
            }

            int rawMonth = 0, rawDay = 0, rawMoonAge = -1;
            if (daysSinceApril1 >= 0 && IsValidPointer(datesPtr) && daysSinceApril1 < datesCount)
            {
                nint itemAddr = datesPtr + daysSinceApril1 * Signatures.CldDateItemSize;
                if (TryRead<byte>(itemAddr, out var m) && m is >= 1 and <= 12) rawMonth = m;
                if (TryRead<byte>(itemAddr + 1, out var d) && d is >= 1 and <= 31) rawDay = d;
                if (TryRead<byte>(itemAddr + 2, out var moon) && moon <= 29) rawMoonAge = moon;
            }
            else if (inCombatContext)
            {
                rawMonth = _cachedRawMonth;
                rawDay = _cachedRawDay;
                rawMoonAge = _cachedRawMoonAge;
            }

            if (!inCombatContext && daysSinceApril1 >= 0)
            {
                _cachedDaysSinceApril1 = daysSinceApril1;
                if (rawTime >= 0) _cachedRawTime = rawTime;
                if (rawMonth > 0 && rawDay > 0)
                {
                    _cachedRawMonth = rawMonth;
                    _cachedRawDay = rawDay;
                }
                if (rawMoonAge >= 0) _cachedRawMoonAge = rawMoonAge;
            }

            int playerLevel = 0;
            int heroIndex = isEpisodeAigis ? Signatures.AstreaHeroUnitIndex : Signatures.BaseHeroUnitIndex;
            nint levelAddr = globalWork + Signatures.UnitArrayOffset + heroIndex * Signatures.UnitStride + Signatures.UnitLevelOffset;
            if (TryRead<short>(levelAddr, out var lvl) && lvl is >= 1 and <= 99)
                playerLevel = lvl;

            int yen = 0;
            bool hasPlayerStats = false;
            if (TryRead<uint>(globalWork + _moneyOffset, out var rawYen) && rawYen <= 9_999_999)
            {
                yen = (int)rawYen;
                hasPlayerStats = true;
            }
            else if (playerLevel > 0)
            {
                hasPlayerStats = true;
            }

            string protagonistName = string.Empty;
            bool hasHeroName = false;
            if (isEpisodeAigis)
            {
                protagonistName = "Aigis";
                hasHeroName = true;
            }
            else
            {
                Span<byte> heroNameBuffer = stackalloc byte[Signatures.HeroNameReadLength];
                if (TryReadBytes(globalWork + _heroNameOffset + Signatures.HeroNameFirstOffset, heroNameBuffer))
                {
                    protagonistName = DecodeHeroName(heroNameBuffer);
                    hasHeroName = true;
                }
            }

            return new P3RRawSnapshot(
                HasEngine: true,
                HasGlobalWork: true,
                RawSequenceId: rawSeq,
                IsMoviePlaying: isMoviePlaying,
                IsCalendarTransition: isCalendarTransition,
                CalendarChangeType: calChangeType,
                IsEpisodeAigis: isEpisodeAigis,
                DaysSinceApril1: daysSinceApril1,
                RawMonth: rawMonth,
                RawDay: rawDay,
                RawMoonAge: rawMoonAge,
                RawTimeOfDay: rawTime,
                FieldMajor: fieldMajor,
                FieldMinor: fieldMinor,
                FieldOperatorState: operatorState,
                IsDungeonActive: isDungeonActive,
                DungeonFloorNo: dungeonFloor,
                IsBattleActive: isBattleActive,
                BattleType: battleType,
                EncounterId: encounterId,
                IsBossFlag: isBossFlag,
                PlayerLevel: playerLevel,
                Yen: yen,
                HasPlayerStats: hasPlayerStats,
                ProtagonistName: protagonistName,
                HasHeroName: hasHeroName);
        }

        private nint ResolveGlobalWork(nint gEngine)
        {
            if (!TryRead<nint>(gEngine + _gameViewportOffset, out var gameViewport) || !IsValidPointer(gameViewport))
                return 0;

            if (!TryRead<nint>(gEngine + _worldListOffset, out var worldListData) || !IsValidPointer(worldListData))
                return 0;

            if (!TryRead<int>(gEngine + _worldListCountOffset, out var worldCount) || worldCount is <= 0 or > 16)
                return 0;

            for (int i = 0; i < worldCount; i++)
            {
                if (!TryRead<nint>(worldListData + i * nint.Size, out var worldCtx) || !IsValidPointer(worldCtx))
                    continue;

                if (TryRead<nint>(worldCtx + _worldContextViewportOffset, out var ctxViewport) && ctxViewport == gameViewport)
                {
                    if (TryRead<nint>(worldCtx + _gameInstanceOffset, out var gi) && IsValidPointer(gi))
                        return gi;
                }
            }

            return 0;
        }

        private nint ResolveFieldSubsystem(nint globalWork)
        {
            if (_cachedGlobalWorkForFldSub == globalWork && IsLiveUObject(_cachedFldSubPtr))
                return _cachedFldSubPtr;

            _cachedFldSubPtr = 0;
            _cachedGlobalWorkForFldSub = globalWork;

            if (_gFldSubStaticClassPtrAddr == 0 ||
                !TryRead<nint>(_gFldSubStaticClassPtrAddr, out var targetClass) ||
                !IsValidPointer(targetClass))
            {
                return 0;
            }

            if (!TryRead<nint>(globalWork + Signatures.SubsystemMapDataOffset, out var mapDataPtr) ||
                !IsValidPointer(mapDataPtr))
            {
                return 0;
            }

            if (!TryRead<int>(globalWork + Signatures.SubsystemMapDataOffset + 8, out var mapNum) ||
                mapNum is <= 0 or > 128)
            {
                return 0;
            }

            for (int i = 0; i < mapNum; i++)
            {
                nint entryAddr = mapDataPtr + i * Signatures.SubsystemMapEntrySize;
                if (TryRead<nint>(entryAddr, out var keyClass) && keyClass == targetClass &&
                    TryRead<nint>(entryAddr + 8, out var subPtr) && IsValidPointer(subPtr))
                {
                    _cachedFldSubPtr = subPtr;
                    return subPtr;
                }
            }

            return 0;
        }

        private bool TryReadBattleIsBoss(nint btlActor)
        {
            // Mirrors AI_CHK_BOSS pointer chain in P3R.exe; every hop is guarded by ReadProcessMemory.
            if (!TryRead<nint>(btlActor + Signatures.BattleActorCoreCompOffset, out var coreComp) || !IsValidPointer(coreComp))
                return false;
            if (!TryRead<nint>(coreComp + 0x3D0, out var btlData) || !IsValidPointer(btlData))
                return false;
            if (!TryRead<nint>(btlData + 0xAE0, out var activeUnit) || !IsValidPointer(activeUnit))
                return false;
            if (!TryRead<nint>(activeUnit + 0x3D0, out var unitData) || !IsValidPointer(unitData))
                return false;
            if (!TryRead<nint>(unitData + 0xAE8, out var enemyInfo) || !IsValidPointer(enemyInfo))
                return false;

            return TryRead<byte>(enemyInfo + 0x267, out var bossByte) && bossByte != 0;
        }

        private bool IsLiveUObject(nint uobjPtr)
        {
            if (!IsValidPointer(uobjPtr))
                return false;

            // If GUObjectArray wasn't scanned, fall back to pointer validity.
            if (_gUObjectArrayObjectsPtrAddr == 0 || _gUObjectArrayNumElementsAddr == 0)
                return true;

            if (!TryRead<int>(uobjPtr + Signatures.UObjectInternalIndexOffset, out var internalIdx) || internalIdx < 0)
                return false;

            if (!TryRead<int>(_gUObjectArrayNumElementsAddr, out var numElements) || internalIdx >= numElements)
                return false;

            int chunkIndex = internalIdx >> 16;
            int withinChunk = internalIdx & 0xFFFF;
            if (chunkIndex is < 0 or > 1024)
                return false;

            if (!TryRead<nint>(_gUObjectArrayObjectsPtrAddr, out var chunksPtr) || !IsValidPointer(chunksPtr))
                return false;
            if (!TryRead<nint>(chunksPtr + chunkIndex * nint.Size, out var chunk) || !IsValidPointer(chunk))
                return false;

            nint itemAddr = chunk + withinChunk * Signatures.FUObjectItemSize;
            if (!TryRead<nint>(itemAddr, out var storedObj) || storedObj != uobjPtr)
                return false;

            if (!TryRead<uint>(itemAddr + Signatures.FUObjectItemFlagsOffset, out var flags))
                return false;

            return ((flags >> 29) & 1) == 0;
        }

        private static bool IsValidPointer(nint ptr) => (nuint)ptr >= 0x10000 && (nuint)ptr < 0x0000800000000000UL;

        private bool TryResolveRipRelative(nint instructionAddress, int dispOffset, int instructionLength, out nint targetAddress)
        {
            targetAddress = 0;
            if (!TryRead<int>(instructionAddress + dispOffset, out var rel32))
                return false;

            nint candidate = instructionAddress + instructionLength + rel32;
            if (!IsValidPointer(candidate))
                return false;

            targetAddress = candidate;
            return true;
        }

        private bool TryResolveCallTarget(nint callInstructionAddress, out nint targetAddress)
        {
            targetAddress = 0;
            if (!TryRead<byte>(callInstructionAddress, out var op) || (op != 0xE8 && op != 0xE9))
                return false;

            return TryResolveRipRelative(callInstructionAddress, 1, 5, out targetAddress);
        }

        private unsafe bool TryReadBytes(nint address, Span<byte> destination)
        {
            if (!IsValidPointer(address) || destination.IsEmpty)
                return false;

            fixed (byte* buffer = destination)
            {
                return ReadProcessMemory(_processHandle, address, buffer, (nuint)destination.Length, out var bytesRead)
                       && bytesRead == (nuint)destination.Length;
            }
        }

        private unsafe bool TryRead<T>(nint address, out T value) where T : unmanaged
        {
            value = default;
            if (!IsValidPointer(address))
                return false;

            int size = Unsafe.SizeOf<T>();
            fixed (T* buffer = &value)
            {
                return ReadProcessMemory(_processHandle, address, buffer, (nuint)size, out var bytesRead)
                       && bytesRead == (nuint)size;
            }
        }

        private void LogDebug(string message)
        {
            if (_isDebugEnabled())
                _logger.WriteLine($"[p3rpc.rpc] {message}");
        }
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern unsafe bool ReadProcessMemory(
        nint hProcess,
        nint lpBaseAddress,
        void* lpBuffer,
        nuint nSize,
        out nuint lpNumberOfBytesRead);
}
