using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace TrainCheckingViral
{
    public enum MysteryLootType
    {
        KidnappedHostages = 0,
        HiddenSupercar = 1,
        MilitaryChopper = 2,
        GoldCashVault = 3,
        TickingBombTrap = 4,
        GangAmbush = 5,
        AnimalTrollSurprise = 6,
        UndercoverPoliceRaid = 7,
        VipMysteryBox = 8,
        VipRescue = 9,
        IllegalArmory = 10,
        LuckyFireworkParty = 11
    }

    internal enum TrainThemePreset
    {
        AllRandom = 0,
        KidnapAndRescue = 1,
        CarsAndMoney = 2,
        ChaosAndMonsters = 3,
        FunnyAndTroll = 4
    }

    internal enum SkyEventType
    {
        Subscribe,
        Like,
        SuperChat,
        Command
    }

    internal enum InterrogationResponseType
    {
        Haan,
        Nahi,
        LieDetected,
        BribeOffer
    }

    internal enum PickerMode
    {
        None,
        Punishment,
        PoliceBackup
    }

    internal enum FakeCallPhase
    {
        Idle,
        Ringing,
        Active
    }

    internal class SkyShoutout
    {
        public SkyEventType Type;
        public string ViewerName;
        public string Subtitle;
        public float TimeRemaining;
        public float TotalDuration;
    }

    internal class InterrogationBubble
    {
        public Ped Target;
        public InterrogationResponseType ResponseType;
        public string Headline;
        public string ReplyLine;
        public string LieVerdict;
        public int BribeAmount;
        public float TimeRemaining;
    }

    internal class WagonInspectionState
    {
        public int Index;
        public Vehicle Carriage;
        public MysteryLootType LootType;
        public bool Checked;
        public bool Scanned;
        public string ScanHint;
        public string Label;
    }

    internal class DriverProfile
    {
        public string Name;
        public string PermitStatus;
        public string Reason;
        public bool IsSuspicious;
        public int FineAmount;
        public int ReactionType; // 0: Surrender, 1: Flee, 2: Hostile, 3: Immediate Bribe
    }

    internal class ActiveBombTrap
    {
        public Prop Crate;
        public Vector3 Position;
        public float TimeLeft;
        public float NextBeepAt;
        public int RewardAmount;
    }

    internal class ActiveHostageEncounter
    {
        public List<Ped> Kidnappers = new List<Ped>();
        public List<Ped> Hostages = new List<Ped>();
        public bool Completed;
    }

    internal class ActiveTransportDispatch
    {
        public Vehicle Van;
        public Ped DriverCop;
        public Ped Suspect;
        public float Timer;
        public bool LoadedSuspect;
    }

    internal class ActiveScannerState
    {
        public WagonInspectionState Wagon;
        public float TimeLeft;
        public float NextBeepAt;
    }

    internal class CrossingPreset
    {
        public string Name;
        public Vector3 Position;
        public float Heading;
    }

    /// <summary>
    /// Viral GTA V Vertical Stream "Train Checking" mod for ScriptHookVDotNet v3 (Legacy & SHVDNE Enhanced).
    /// Designed for high replayability: multiple randomized sub-variants inside every train, driver check,
    /// roadblock, interrogation gesture, fake phone call, and punishment spin wheel.
    /// </summary>
    public class TrainCheckingViral : Script
    {
        // Configurable hotkeys & paths
        private Keys _keySpawnTrain = Keys.F6;
        private Keys _keyOpenMenu = Keys.F7;
        private Keys _keyTestSky = Keys.F9;
        private Keys _keyToggleVerticalGuide = Keys.F10;
        private Keys _keyToggleStopTrain = Keys.J;
        private Keys _keyRoadblockChaos = Keys.K;
        private Keys _keyHaan = Keys.PageUp;
        private Keys _keyNahi = Keys.PageDown;
        private Keys _keyLieDetector = Keys.Insert;
        private Keys _keySlapSuspect = Keys.Delete;
        private Keys _keyPunishmentPicker = Keys.P;
        private Keys _keyPolicePicker = Keys.B;
        private Keys _keyFakeCall = Keys.U;
        private Keys _keyXrayScan = Keys.X;
        private Keys _keyCommandBar = Keys.OemQuestion;

        private string _scriptsDir;
        private string _configPath;
        private string _eventsPath;
        private string _soundsDir;
        private SoundPlayer _soundPlayer;
        private bool _customHaanNahiSounds = true;
        private bool _playInterrogationBeeps = false;

        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern int mciSendString(string command, StringBuilder returnValue, int returnLength, IntPtr winHandle);

        // Settings
        private bool _verticalSafeMode = true;
        private bool _showVerticalCropGuides = false;
        private bool _skyFireworksEnabled = true;
        private bool _autoSlowMoEnabled = true;
        private bool _rpCopImmunity = true;
        private bool _autoWeaponRainbow = false;
        private float _weaponRainbowInterval = 0.35f;
        private float _weaponRainbowTimer;
        private int _weaponTintIndex;
        private WeaponHash _lastWeaponHash = WeaponHash.Unarmed;
        private readonly float[] _rainbowSpeedPresets = new[] { 0.70f, 0.35f, 0.14f };
        private readonly string[] _rainbowSpeedLabels = { "Slow", "Normal", "Fast" };
        private int _rainbowSpeedIdx = 1;
        private float _skyDurationSeconds = 9.0f;
        private float _skyDistance = 42.0f;
        private float _skyHeight = 16.5f;
        private float _skyTextScale = 0.68f;
        private int _trainVariation = 10;
        private float _trainCruiseSpeed = 14.0f;
        private TrainThemePreset _trainTheme = TrainThemePreset.AllRandom;
        private List<string> _customAddonVehicles = new List<string>();

        // Core state
        private readonly Random _rng = new Random();
        private Vehicle _activeTrain;
        private bool _trainStopped;
        private bool _trainCompletionAwarded;
        private readonly List<WagonInspectionState> _wagons = new List<WagonInspectionState>();
        private readonly List<Entity> _spawnedEntities = new List<Entity>();
        private readonly List<Blip> _spawnedBlips = new List<Blip>();

        // Helper police & transport state
        private readonly List<Ped> _helperCops = new List<Ped>();
        private readonly List<Vehicle> _helperVehicles = new List<Vehicle>();
        private ActiveTransportDispatch _activeTransport;

        // Stream session stats
        private int _statTrainsChecked;
        private int _statHostagesSaved;
        private int _statInterrogations;

        // Driver inspection & Haan/Nahi interrogation state
        private Ped _activeDriver;
        private DriverProfile _activeDriverProfile;
        private bool _driverAwaitingVerdict;
        private bool _driverCheckedOnThisTrain;
        private Ped _interrogationTarget;
        private InterrogationBubble _activeBubble;

        // Pickers & Quick Command Input Bar
        private PickerMode _pickerMode = PickerMode.None;
        private int _pickerIndex;
        private bool _commandBarOpen;
        private string _commandInput = string.Empty;

        // Fake phone call state
        private FakeCallPhase _fakeCallPhase = FakeCallPhase.Idle;
        private string _fakeCallerName = "DIG SAHAB (POLICE HQ)";
        private string _fakeCallerTag = "PRIORITY CALL";
        private string _fakeCallScriptLine = "Train mein gold aur hostages hain, check karo!";
        private float _fakeCallTimer;
        private float _fakeCallRingTick;
        private Prop _fakePhoneProp;
        private int _fakeCallerPresetIdx;
        private readonly string[] _callerPresets =
        {
            "DIG SAHAB (POLICE HQ)",
            "RAILWAY MINISTER",
            "CBI SPECIAL CHIEF",
            "SECRET INFORMER",
            "COMMISSIONER SIR"
        };
        private readonly string[] _callerDialogues =
        {
            "\"Khabar pakki hai — train mein black money aur hostages hain!\"",
            "\"Kisi ko chhodna mat, har wagon ka X-Ray scan karo!\"",
            "\"Alert! Ek wagon mein ticking bomb ho sakta hai!\"",
            "\"Driver mera khaas aadmi hai, setting karle bhai!\"",
            "\"CBI team raaste mein hai, suspect ko pakad ke rakhna!\""
        };

        // Slow-mo state
        private float _slowMoTimer;

        // Active encounters
        private ActiveBombTrap _activeBomb;
        private ActiveScannerState _activeScan;
        private readonly List<ActiveHostageEncounter> _hostageEncounters = new List<ActiveHostageEncounter>();

        // Viewer interactive polls & sky shoutout state
        private readonly Dictionary<int, int> _wagonVotes = new Dictionary<int, int>();
        private string _lastWagonVoter = string.Empty;
        private int _judgeVotesYesOrArrest;
        private int _judgeVotesNoOrFree;
        private readonly int[] _punishmentVotes = new int[8];

        private readonly List<SkyShoutout> _skyShoutouts = new List<SkyShoutout>();
        private Vector3 _smoothedSkyPos = Vector3.Zero;
        private int _nextFilePollTick;
        private int _lastProcessedEventCount;

        // Vertical Center HUD banner
        private string _centerBannerTitle = string.Empty;
        private string _centerBannerBody = string.Empty;
        private Color _centerBannerColor = Color.Gold;
        private float _centerBannerTimer;

        // Main Menu state
        private bool _menuOpen;
        private int _menuIndex;
        private int _crossingIndex;
        private int _variationPresetIndex;
        private readonly int[] _variationPresets = new[] { 10, 6, 8, 14, 2, 0 };
        private readonly string[] _variationLabels = { "Container Heavy (10)", "Mixed Cargo (6)", "Long Multi-Car (8)", "Mega Container (14)", "Heavy Mixed (2)", "Open Flatbed (0)" };
        private readonly string[] _themeLabels = { "All Random (12 Types)", "Kidnap & Rescue Focus", "Supercars & Gold Focus", "Chaos & Monsters Focus", "Funny & Troll Focus" };

        private readonly List<CrossingPreset> _crossings = new List<CrossingPreset>
        {
            new CrossingPreset { Name = "Sandy Shores Crossing", Position = new Vector3(2697.0f, 3042.0f, 44.5f), Heading = 155f },
            new CrossingPreset { Name = "La Mesa Industrial", Position = new Vector3(888.0f, -1028.0f, 29.0f), Heading = 90f },
            new CrossingPreset { Name = "Paleto Bay Tracks", Position = new Vector3(-25.0f, 6582.0f, 31.5f), Heading = 45f },
            new CrossingPreset { Name = "Cypress Flats Yard", Position = new Vector3(688.0f, -2035.0f, 29.0f), Heading = 180f }
        };

        private static readonly string[] SupercarPool = { "t20", "zentorno", "adder", "scramjet", "vigilante", "krieger", "emerus" };
        private static readonly string[] SuvOffroadPool = { "dubsta2", "kamacho", "insurgent", "nightshark", "patriot2", "sandking" };
        private static readonly string[] BikePool = { "bati", "oppressor", "hakuchou", "shotaro", "sanchez" };

        private static readonly string[] DriverNames =
        {
            "Raju Bhai", "Pappu Express", "Bablu Don", "Guddu Sharma",
            "Chintu Pilot", "Kallu Bhai", "Rocky Yadav", "Bunty Mechanic",
            "Munna Bhai", "Tikku Ustad", "Shera Singh", "Lallan Top"
        };

        private static readonly string[] HaanReplies =
        {
            "Haan sir, sach bol raha hoon!",
            "Haan bhai, galti ho gayi!",
            "Haan ji, sab check karlo!",
            "Haan sir, main hi tha!",
            "Haan maalik, maaf kardo!",
            "Haan sir, paise leke kiya tha!",
            "Haan bhai, us wagon mein maal hai!",
            "Haan sir, abhi sach bata deta hoon!",
            "Haan ji, main dar gaya tha!",
            "Haan bhai, chat sach bol raha hai!"
        };

        private static readonly string[] NahiReplies =
        {
            "Nahi sir, maine kuch nahi kiya!",
            "Nahi bhai, kasam se innocent hoon!",
            "Nahi ji, mujhe mat maaro!",
            "Nahi sir, yeh mera maal nahi hai!",
            "Nahi bhai, main sirf driver hoon!",
            "Nahi sir, mujhe fasaya gaya hai!",
            "Nahi bhai, mummy kasam jhut nahi!",
            "Nahi sir, check karlo khali hai!",
            "Nahi ji, galti se baith gaya!",
            "Nahi bhai, police ko mat bulao!"
        };

        private static readonly string[] YesAnimClips = { "gesture_nod_yes_hard", "gesture_nod_yes_soft", "gesture_convo_agree" };
        private static readonly string[] NoAnimClips = { "gesture_nod_no_hard", "gesture_nod_no_soft", "gesture_no_way", "gesture_shrug_hard", "gesture_why" };

        private static readonly string[] ShortKeywords =
        {
            "train", "stop", "turbo", "scan", "block", "mode",
            "punish", "spin", "cuff", "car", "trunk", "van", "taser", "roof", "slap",
            "backup", "cop", "swat", "naka", "heli", "imm", "dismiss",
            "call", "haan", "nahi", "lie", "bribe", "slow", "rainbow", "tint", "sub", "like", "tp", "clean"
        };

        public TrainCheckingViral()
        {
            InitializePathsAndConfig();
            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += OnAborted;

            ShowCenterBanner(
                "TRAIN CHECKING VIRAL READY",
                "/: Cmd Box | P: Punish | B: Backup | U: Fake Call | F7: Menu",
                Color.FromArgb(255, 255, 200, 40),
                7.0f);
        }

        private void InitializePathsAndConfig()
        {
            try
            {
                string baseDir = BaseDirectory;
                if (string.IsNullOrEmpty(baseDir))
                {
                    baseDir = AppDomain.CurrentDomain.BaseDirectory;
                }

                string candidateScripts = Path.Combine(baseDir, "scripts");
                _scriptsDir = Directory.Exists(candidateScripts)
                    ? candidateScripts
                    : (baseDir.EndsWith("scripts", StringComparison.OrdinalIgnoreCase) ? baseDir : candidateScripts);

                if (!Directory.Exists(_scriptsDir))
                {
                    Directory.CreateDirectory(_scriptsDir);
                }

                _configPath = Path.Combine(_scriptsDir, "TrainCheckingConfig.ini");
                _eventsPath = Path.Combine(_scriptsDir, "TrainCheckingEvents.txt");
                _soundsDir = Path.Combine(_scriptsDir, "TrainCheckingSounds");

                if (!Directory.Exists(_soundsDir))
                {
                    Directory.CreateDirectory(_soundsDir);
                }

                LoadOrCreateConfig();

                if (!File.Exists(_eventsPath))
                {
                    File.WriteAllText(_eventsPath, string.Empty);
                }
            }
            catch
            {
                _scriptsDir = AppDomain.CurrentDomain.BaseDirectory;
                _configPath = Path.Combine(_scriptsDir, "TrainCheckingConfig.ini");
                _eventsPath = Path.Combine(_scriptsDir, "TrainCheckingEvents.txt");
                _soundsDir = Path.Combine(_scriptsDir, "TrainCheckingSounds");
            }
        }

        private void LoadOrCreateConfig()
        {
            if (!File.Exists(_configPath))
            {
                string defaultIni =
                    "[Controls]\r\n" +
                    "SpawnTrainKey=F6\r\n" +
                    "OpenMenuKey=F7\r\n" +
                    "ToggleStopTrainKey=J\r\n" +
                    "SpawnRoadblockKey=K\r\n" +
                    "TestSkyShoutoutKey=F9\r\n" +
                    "ToggleVerticalGuideKey=F10\r\n" +
                    "InterrogateHaanKey=PageUp\r\n" +
                    "InterrogateNahiKey=PageDown\r\n" +
                    "InterrogateLieDetectorKey=Insert\r\n" +
                    "InterrogateSlapKey=Delete\r\n" +
                    "PunishmentPickerKey=P\r\n" +
                    "PolicePickerKey=B\r\n" +
                    "FakeCallKey=U\r\n" +
                    "XrayScanKey=X\r\n" +
                    "CommandBarKey=OemQuestion\r\n\r\n" +
                    "[VerticalStream]\r\n" +
                    "VerticalSafeMode=true\r\n" +
                    "ShowGuidesOnStart=false\r\n" +
                    "AutoSlowMo=true\r\n" +
                    "RpCopImmunity=true\r\n" +
                    "AutoWeaponRainbow=false\r\n" +
                    "WeaponRainbowInterval=0.35\r\n" +
                    "CustomHaanNahiSounds=true\r\n" +
                    "PlayInterrogationBeeps=false\r\n\r\n" +
                    "[SkyShoutout]\r\n" +
                    "EnableFireworks=true\r\n" +
                    "DurationSeconds=9.0\r\n" +
                    "Distance=42.0\r\n" +
                    "Height=16.5\r\n" +
                    "TextScale=0.68\r\n\r\n" +
                    "[Train]\r\n" +
                    "DefaultVariation=10\r\n" +
                    "CruiseSpeed=14.0\r\n" +
                    "CustomAddonVehicles=\r\n";
                File.WriteAllText(_configPath, defaultIni);
                return;
            }

            ScriptSettings cfg = ScriptSettings.Load(_configPath);
            _keySpawnTrain = ParseKey(cfg.GetValue("Controls", "SpawnTrainKey", "F6"), Keys.F6);
            _keyOpenMenu = ParseKey(cfg.GetValue("Controls", "OpenMenuKey", "F7"), Keys.F7);
            _keyToggleStopTrain = ParseKey(cfg.GetValue("Controls", "ToggleStopTrainKey", "J"), Keys.J);
            _keyRoadblockChaos = ParseKey(cfg.GetValue("Controls", "SpawnRoadblockKey", "K"), Keys.K);
            _keyTestSky = ParseKey(cfg.GetValue("Controls", "TestSkyShoutoutKey", "F9"), Keys.F9);
            _keyToggleVerticalGuide = ParseKey(cfg.GetValue("Controls", "ToggleVerticalGuideKey", "F10"), Keys.F10);
            _keyHaan = ParseKey(cfg.GetValue("Controls", "InterrogateHaanKey", "PageUp"), Keys.PageUp);
            _keyNahi = ParseKey(cfg.GetValue("Controls", "InterrogateNahiKey", "PageDown"), Keys.PageDown);
            _keyLieDetector = ParseKey(cfg.GetValue("Controls", "InterrogateLieDetectorKey", "Insert"), Keys.Insert);
            _keySlapSuspect = ParseKey(cfg.GetValue("Controls", "InterrogateSlapKey", "Delete"), Keys.Delete);
            _keyPunishmentPicker = ParseKey(cfg.GetValue("Controls", "PunishmentPickerKey", "P"), Keys.P);
            _keyPolicePicker = ParseKey(cfg.GetValue("Controls", "PolicePickerKey", "B"), Keys.B);
            _keyFakeCall = ParseKey(cfg.GetValue("Controls", "FakeCallKey", "U"), Keys.U);
            _keyXrayScan = ParseKey(cfg.GetValue("Controls", "XrayScanKey", "X"), Keys.X);
            _keyCommandBar = ParseKey(cfg.GetValue("Controls", "CommandBarKey", "OemQuestion"), Keys.OemQuestion);

            _verticalSafeMode = cfg.GetValue("VerticalStream", "VerticalSafeMode", true);
            _showVerticalCropGuides = cfg.GetValue("VerticalStream", "ShowGuidesOnStart", false);
            _autoSlowMoEnabled = cfg.GetValue("VerticalStream", "AutoSlowMo", true);
            _rpCopImmunity = cfg.GetValue("VerticalStream", "RpCopImmunity", true);
            _autoWeaponRainbow = cfg.GetValue("VerticalStream", "AutoWeaponRainbow", false);
            _weaponRainbowInterval = ClampFloat(cfg.GetValue("VerticalStream", "WeaponRainbowInterval", 0.35f), 0.08f, 3.0f);
            _customHaanNahiSounds = cfg.GetValue("VerticalStream", "CustomHaanNahiSounds", true);
            _playInterrogationBeeps = cfg.GetValue("VerticalStream", "PlayInterrogationBeeps", false);

            _skyFireworksEnabled = cfg.GetValue("SkyShoutout", "EnableFireworks", true);
            _skyDurationSeconds = ClampFloat(cfg.GetValue("SkyShoutout", "DurationSeconds", 9.0f), 3.0f, 25.0f);
            _skyDistance = ClampFloat(cfg.GetValue("SkyShoutout", "Distance", 42.0f), 20.0f, 90.0f);
            _skyHeight = ClampFloat(cfg.GetValue("SkyShoutout", "Height", 16.5f), 6.0f, 45.0f);
            _skyTextScale = ClampFloat(cfg.GetValue("SkyShoutout", "TextScale", 0.68f), 0.35f, 1.4f);

            _trainVariation = cfg.GetValue("Train", "DefaultVariation", 10);
            _trainCruiseSpeed = ClampFloat(cfg.GetValue("Train", "CruiseSpeed", 14.0f), 4.0f, 45.0f);

            string rawAddons = cfg.GetValue("Train", "CustomAddonVehicles", "");
            _customAddonVehicles.Clear();
            if (!string.IsNullOrWhiteSpace(rawAddons))
            {
                string[] parts = rawAddons.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string part in parts)
                {
                    string clean = part.Trim();
                    if (!string.IsNullOrEmpty(clean))
                    {
                        _customAddonVehicles.Add(clean);
                    }
                }
            }
        }

        private static Keys ParseKey(string raw, Keys fallback)
        {
            Keys parsed;
            return Enum.TryParse(raw, true, out parsed) ? parsed : fallback;
        }

        private static float ClampFloat(float val, float min, float max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        private void OnAborted(object sender, EventArgs e)
        {
            Game.TimeScale = 1.0f;
            Game.Player.IgnoredByPolice = false;
            StopCustomSound();
            EndFakeCall();
            CleanupAllEntities(false);
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (_commandBarOpen)
            {
                HandleCommandBarKey(e);
                return;
            }

            if (e.KeyCode == _keyCommandBar)
            {
                _menuOpen = false;
                _pickerMode = PickerMode.None;
                _commandBarOpen = true;
                _commandInput = string.Empty;
                Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                return;
            }

            if (e.KeyCode == _keyOpenMenu)
            {
                _pickerMode = PickerMode.None;
                _menuOpen = !_menuOpen;
                Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                return;
            }

            if (_menuOpen)
            {
                HandleMenuInput(e.KeyCode);
                return;
            }

            if (e.KeyCode == _keyPunishmentPicker)
            {
                OpenPicker(_pickerMode == PickerMode.Punishment ? PickerMode.None : PickerMode.Punishment);
                return;
            }

            if (e.KeyCode == _keyPolicePicker)
            {
                OpenPicker(_pickerMode == PickerMode.PoliceBackup ? PickerMode.None : PickerMode.PoliceBackup);
                return;
            }

            if (_pickerMode != PickerMode.None)
            {
                HandlePickerInput(e.KeyCode);
                return;
            }

            if (e.KeyCode == _keyFakeCall)
            {
                AdvanceFakePhoneCall(null);
            }
            else if (e.KeyCode == _keyXrayScan)
            {
                StartWagonXrayScan();
            }
            else if (e.KeyCode == _keySpawnTrain)
            {
                SpawnOrFindInspectionTrain(true);
            }
            else if (e.KeyCode == _keyToggleStopTrain)
            {
                ToggleTrainStop();
            }
            else if (e.KeyCode == _keyRoadblockChaos)
            {
                SpawnTrackRoadblock();
            }
            else if (e.KeyCode == _keyTestSky)
            {
                TriggerDemoSkyShoutouts();
            }
            else if (e.KeyCode == _keyToggleVerticalGuide)
            {
                _showVerticalCropGuides = !_showVerticalCropGuides;
                ShowCenterBanner(
                    _showVerticalCropGuides ? "9:16 GUIDE ON" : "9:16 GUIDE OFF",
                    "Keep action inside the middle lines for Shorts/Reels",
                    Color.Cyan,
                    3.0f);
            }
            else if (e.KeyCode == _keyHaan)
            {
                TriggerInterrogationAnswer(InterrogationResponseType.Haan, null);
            }
            else if (e.KeyCode == _keyNahi)
            {
                TriggerInterrogationAnswer(InterrogationResponseType.Nahi, null);
            }
            else if (e.KeyCode == _keyLieDetector)
            {
                TriggerRandomInterrogationTwist();
            }
            else if (e.KeyCode == _keySlapSuspect)
            {
                SlapNearestTarget();
            }
            else if (_driverAwaitingVerdict)
            {
                if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) ResolveDriverVerdict(1);
                else if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) ResolveDriverVerdict(2);
                else if (e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3) ResolveDriverVerdict(3);
            }
            else if (_activeBubble != null && _activeBubble.ResponseType == InterrogationResponseType.BribeOffer)
            {
                if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) AcceptSuspectBribe();
                else if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) SlapNearestTarget();
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (Game.IsPaused && _commandBarOpen)
            {
                _commandBarOpen = false;
            }

            if (_commandBarOpen)
            {
                Game.DisableAllControlsThisFrame();
            }

            float unscaledDt = Game.LastFrameTime;
            if (unscaledDt <= 0f || unscaledDt > 0.25f) unscaledDt = 0.016f;

            UpdateSlowMo(unscaledDt);
            UpdateAutoWeaponColor(unscaledDt);
            ApplyRpCopImmunity();
            KeepTrainControlled();
            PollLiveEvents();
            UpdateBombTrap(unscaledDt);
            UpdateWagonXrayScan(unscaledDt);
            UpdateTransportDispatch(unscaledDt);
            UpdateHostageEncounters();
            UpdateFakePhoneCall(unscaledDt);
            UpdateAndRenderSkyShoutouts(unscaledDt);
            UpdateAndRenderInterrogation(unscaledDt);
            UpdateAndRenderTrainPrompts();
            RenderViewerPollsAndStats();
            UpdateCenterBanner(unscaledDt);

            if (_showVerticalCropGuides)
            {
                DrawVerticalCropGuides();
            }

            if (_pickerMode != PickerMode.None)
            {
                DrawActivePicker();
            }

            if (_commandBarOpen)
            {
                DrawCommandBar();
            }

            if (_menuOpen)
            {
                DrawCustomMenu();
            }
        }

        #region Quick Keyword Command Input Bar (No NumPad Needed)

        private void HandleCommandBarKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                _commandBarOpen = false;
                _commandInput = string.Empty;
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                string cmd = _commandInput.Trim();
                _commandBarOpen = false;
                _commandInput = string.Empty;
                if (!string.IsNullOrEmpty(cmd))
                {
                    ExecuteKeywordCommand(cmd);
                }
                return;
            }

            if (e.KeyCode == Keys.Back)
            {
                if (_commandInput.Length > 0)
                {
                    _commandInput = _commandInput.Substring(0, _commandInput.Length - 1);
                }
                return;
            }

            if (e.KeyCode == Keys.Tab)
            {
                string suggestion = FindFirstKeywordMatch(_commandInput);
                if (!string.IsNullOrEmpty(suggestion))
                {
                    _commandInput = suggestion + " ";
                }
                return;
            }

            char ch = KeyToChar(e.KeyCode, e.Shift);
            if (ch != '\0' && _commandInput.Length < 42)
            {
                _commandInput += ch;
            }
        }

        private static char KeyToChar(Keys key, bool shift)
        {
            if (key >= Keys.A && key <= Keys.Z)
            {
                char c = (char)('a' + (key - Keys.A));
                return shift ? char.ToUpperInvariant(c) : c;
            }
            if (key >= Keys.D0 && key <= Keys.D9 && !shift)
            {
                return (char)('0' + (key - Keys.D0));
            }
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
            {
                return (char)('0' + (key - Keys.NumPad0));
            }
            if (key == Keys.Space) return ' ';
            if (key == Keys.OemMinus) return shift ? '_' : '-';
            if (key == Keys.OemPeriod) return '.';
            return '\0';
        }

        private static string FindFirstKeywordMatch(string prefix)
        {
            if (string.IsNullOrWhiteSpace(prefix)) return string.Empty;
            string low = prefix.Trim().ToLowerInvariant();
            foreach (string kw in ShortKeywords)
            {
                if (kw.StartsWith(low)) return kw;
            }
            return string.Empty;
        }

        private List<string> GetMatchingKeywords(string input)
        {
            List<string> matches = new List<string>();
            string firstWord = (input ?? string.Empty).Trim().Split(' ')[0].ToLowerInvariant();
            foreach (string kw in ShortKeywords)
            {
                if (string.IsNullOrEmpty(firstWord) || kw.StartsWith(firstWord))
                {
                    matches.Add(kw);
                    if (matches.Count >= 7) break;
                }
            }
            return matches;
        }

        private void DrawCommandBar()
        {
            float x = 0.50f;
            float y = 0.875f;
            float w = _verticalSafeMode ? 0.27f : 0.36f;

            Function.Call(Hash.DRAW_RECT, x, y, w, 0.088f, 10, 14, 24, 238);
            Function.Call(Hash.DRAW_RECT, x, y - 0.043f, w, 0.004f, 0, 230, 255, 255);

            DrawScreenText("QUICK COMMAND (Tab: Autocomplete | Enter: Run)", x, y - 0.036f, 0.22f, Color.Cyan, 0, true);
            DrawScreenText("> " + _commandInput + "_", x - (w * 0.44f), y - 0.012f, 0.34f, Color.White, 4, false);

            List<string> hints = GetMatchingKeywords(_commandInput);
            string hintText = string.Join("  ", hints.ToArray());
            DrawScreenText(hintText, x, y + 0.018f, 0.23f, Color.Gold, 0, true);
        }

        private void ExecuteKeywordCommand(string raw)
        {
            string trimmed = raw.Trim();
            int spaceIdx = trimmed.IndexOf(' ');
            string cmd = (spaceIdx > 0 ? trimmed.Substring(0, spaceIdx) : trimmed).ToLowerInvariant();
            string arg = spaceIdx > 0 ? trimmed.Substring(spaceIdx + 1).Trim() : string.Empty;

            switch (cmd)
            {
                case "train":
                    SpawnOrFindInspectionTrain(true);
                    break;
                case "stop":
                    ToggleTrainStop();
                    break;
                case "turbo":
                    SetTrainChaosSpeed(42.0f);
                    break;
                case "scan":
                    StartWagonXrayScan();
                    break;
                case "block":
                    SpawnTrackRoadblock();
                    break;
                case "mode":
                    SetTrainThemeByKeyword(arg);
                    break;
                case "punish":
                    OpenPicker(PickerMode.Punishment);
                    break;
                case "spin":
                    ExecutePunishment(7);
                    break;
                case "cuff":
                    ExecutePunishment(0);
                    break;
                case "car":
                    ExecutePunishment(1);
                    break;
                case "trunk":
                    ExecutePunishment(2);
                    break;
                case "van":
                    ExecutePunishment(3);
                    break;
                case "taser":
                    ExecutePunishment(4);
                    break;
                case "roof":
                    ExecutePunishment(5);
                    break;
                case "slap":
                    ExecutePunishment(6);
                    break;
                case "backup":
                    OpenPicker(PickerMode.PoliceBackup);
                    break;
                case "cop":
                    ExecutePoliceBackup(0);
                    break;
                case "swat":
                    ExecutePoliceBackup(1);
                    break;
                case "naka":
                    ExecutePoliceBackup(2);
                    break;
                case "heli":
                    ExecutePoliceBackup(3);
                    break;
                case "imm":
                    ExecutePoliceBackup(4);
                    break;
                case "dismiss":
                    ExecutePoliceBackup(5);
                    break;
                case "call":
                    AdvanceFakePhoneCall(arg);
                    break;
                case "haan":
                    TriggerInterrogationAnswer(InterrogationResponseType.Haan, arg);
                    break;
                case "nahi":
                    TriggerInterrogationAnswer(InterrogationResponseType.Nahi, arg);
                    break;
                case "lie":
                    TriggerRandomInterrogationTwist();
                    break;
                case "bribe":
                    TriggerInterrogationAnswer(InterrogationResponseType.BribeOffer, arg);
                    break;
                case "slow":
                    TriggerSlowMo(2.5f);
                    break;
                case "rainbow":
                case "tint":
                    ToggleOrConfigureWeaponRainbow(arg);
                    break;
                case "sub":
                    EnqueueSkyShoutout(SkyEventType.Subscribe, string.IsNullOrEmpty(arg) ? "VIP_Subscriber" : arg, "THANKS FOR SUBSCRIBING!");
                    break;
                case "like":
                    EnqueueSkyShoutout(SkyEventType.Like, string.IsNullOrEmpty(arg) ? "Stream_Supporter" : arg, "LIKED THE STREAM!");
                    break;
                case "tp":
                    TeleportByKeyword(arg);
                    break;
                case "clean":
                    CleanupAllEntities(true);
                    break;
                default:
                    ShowCenterBanner("UNKNOWN KEYWORD", "Try: spin, cuff, van, roof, mode chaos, call dig, scan", Color.OrangeRed, 3.5f);
                    break;
            }
        }

        private void SetTrainThemeByKeyword(string arg)
        {
            string low = (arg ?? string.Empty).ToLowerInvariant();
            if (low.Contains("kidnap") || low.Contains("rescue")) _trainTheme = TrainThemePreset.KidnapAndRescue;
            else if (low.Contains("car") || low.Contains("gold") || low.Contains("money")) _trainTheme = TrainThemePreset.CarsAndMoney;
            else if (low.Contains("chaos") || low.Contains("monster") || low.Contains("alien")) _trainTheme = TrainThemePreset.ChaosAndMonsters;
            else if (low.Contains("fun") || low.Contains("troll")) _trainTheme = TrainThemePreset.FunnyAndTroll;
            else _trainTheme = TrainThemePreset.AllRandom;

            ShowCenterBanner("TRAIN THEME CHANGED!", _themeLabels[(int)_trainTheme] + " (Next F6 train)", Color.Gold, 4.0f);
        }

        private void TeleportByKeyword(string arg)
        {
            string low = (arg ?? string.Empty).ToLowerInvariant();
            CrossingPreset chosen = _crossings[0];
            if (low.Contains("mesa")) chosen = _crossings[1];
            else if (low.Contains("paleto")) chosen = _crossings[2];
            else if (low.Contains("yard") || low.Contains("cypress")) chosen = _crossings[3];

            Game.Player.Character.Position = chosen.Position;
            Game.Player.Character.Heading = chosen.Heading;
            ShowCenterBanner("TELEPORTED!", chosen.Name + " — press F6 for train!", Color.Cyan, 3.5f);
        }

        #endregion

        #region On-Screen Punishment Picker & Helper Police Picker

        private void OpenPicker(PickerMode mode)
        {
            _pickerMode = mode;
            _pickerIndex = 0;
            Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
        }

        private void HandlePickerInput(Keys key)
        {
            int count = _pickerMode == PickerMode.Punishment ? 8 : 6;

            if (key == Keys.Up || key == Keys.NumPad8)
            {
                _pickerIndex = (_pickerIndex - 1 + count) % count;
                Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                return;
            }
            if (key == Keys.Down || key == Keys.NumPad2)
            {
                _pickerIndex = (_pickerIndex + 1) % count;
                Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                return;
            }
            if (key == Keys.Escape || key == Keys.Back)
            {
                _pickerMode = PickerMode.None;
                Audio.PlaySoundFrontend("BACK", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                return;
            }

            int chosen = -1;
            if (key == Keys.Enter || key == Keys.NumPad5) chosen = _pickerIndex;
            else if (key == Keys.D1 || key == Keys.NumPad1) chosen = 0;
            else if (key == Keys.D2 || key == Keys.NumPad2) chosen = 1;
            else if (key == Keys.D3 || key == Keys.NumPad3) chosen = 2;
            else if (key == Keys.D4 || key == Keys.NumPad4) chosen = 3;
            else if (key == Keys.D5 || key == Keys.NumPad5) chosen = 4;
            else if (key == Keys.D6 || key == Keys.NumPad6) chosen = 5;
            else if (key == Keys.D7 || key == Keys.NumPad7) chosen = 6;
            else if (key == Keys.D8 || key == Keys.NumPad8) chosen = 7;

            if (chosen >= 0 && chosen < count)
            {
                PickerMode active = _pickerMode;
                _pickerMode = PickerMode.None;
                if (active == PickerMode.Punishment) ExecutePunishment(chosen);
                else ExecutePoliceBackup(chosen);
            }
        }

        private void DrawActivePicker()
        {
            float x = 0.50f;
            float w = _verticalSafeMode ? 0.27f : 0.31f;
            float startY = 0.32f;

            bool isPunish = (_pickerMode == PickerMode.Punishment);
            string title = isPunish ? "CHOOSE SAZA (ASK VIEWERS!)" : "CALL POLICE BACKUP";
            string sub = isPunish ? "Chat: !cuff !car !trunk !van !taser !roof !slap !spin" : "Keys 1-6 or Arrows + Enter";
            Color headerCol = isPunish ? Color.FromArgb(240, 210, 45, 45) : Color.FromArgb(240, 24, 95, 195);

            string[] items = isPunish
                ? new[]
                {
                    "1. Kneel & Handcuff Pose (" + _punishmentVotes[0] + ")",
                    "2. Put Inside Police Car (" + _punishmentVotes[1] + ")",
                    "3. Stuff Inside Car Trunk (" + _punishmentVotes[2] + ")",
                    "4. Call Jail Transport Van (" + _punishmentVotes[3] + ")",
                    "5. Taser Shock! (" + _punishmentVotes[4] + ")",
                    "6. Throw on Train Roof! (" + _punishmentVotes[5] + ")",
                    "7. Heavy Challan + Thappad (" + _punishmentVotes[6] + ")",
                    "8. RANDOM MYSTERY SAZA! (SPIN)"
                }
                : new[]
                {
                    "1. Loyal Police Partner (Follow)",
                    "2. SWAT Backup Squad (2 Heavy)",
                    "3. Railway Naka (2 Cars + Barriers)",
                    "4. Police Chopper Overwatch",
                    "5. RP Cop Immunity: " + (_rpCopImmunity ? "ON" : "OFF"),
                    "6. Dismiss All Helper Police"
                };

            Function.Call(Hash.DRAW_RECT, x, startY - 0.042f, w, 0.056f, headerCol.R, headerCol.G, headerCol.B, headerCol.A);
            DrawScreenText(title, x, startY - 0.062f, 0.34f, Color.White, 4, true);
            DrawScreenText(sub, x, startY - 0.034f, 0.21f, Color.Gold, 0, true);

            float rowH = 0.034f;
            for (int i = 0; i < items.Length; i++)
            {
                float cy = startY + (i * rowH);
                bool sel = (i == _pickerIndex);
                if (sel)
                {
                    Function.Call(Hash.DRAW_RECT, x, cy, w, rowH, 245, 245, 245, 235);
                    DrawScreenText(items[i], x - (w * 0.45f), cy - 0.011f, 0.26f, Color.Black, 0, false);
                }
                else
                {
                    Function.Call(Hash.DRAW_RECT, x, cy, w, rowH, 16, 20, 30, 220);
                    DrawScreenText(items[i], x - (w * 0.45f), cy - 0.011f, 0.26f, Color.White, 0, false);
                }
            }
        }

        private void ExecutePunishment(int option)
        {
            if (option == 7) // Random Mystery Saza Spin!
            {
                option = _rng.Next(7);
                Audio.PlaySoundFrontend("CHALLENGE_UNLOCKED", "HUD_AWARDS");
            }

            Ped target = FindInterrogationCandidate();
            if (target == null || !target.Exists())
            {
                ShowCenterBanner("NO SUSPECT NEARBY", "Stand close to a driver, kidnapper, or NPC!", Color.OrangeRed, 3.0f);
                return;
            }

            _driverAwaitingVerdict = false;
            _activeBubble = null;
            Array.Clear(_punishmentVotes, 0, _punishmentVotes.Length);
            TrackEntity(target);
            target.BlockPermanentEvents = true;
            target.Task.ClearAllImmediately();

            switch (option)
            {
                case 0:
                    PlayLoopingAnim(target, "random@arrests", "kneeling_arrest_idle", false);
                    Blip arrestBlip = target.AddBlip();
                    arrestBlip.Color = BlipColor.Blue;
                    arrestBlip.Scale = 0.75f;
                    arrestBlip.Name = "Arrested Suspect";
                    _spawnedBlips.Add(arrestBlip);
                    Audio.PlaySoundFrontend("PROPERTY_PURCHASE", "HUD_AWARDS");
                    ShowCenterBanner("SUSPECT CUFFED!", "Dropped on knees! Press P for next punishment!", Color.Cyan, 4.0f);
                    break;

                case 1:
                case 2:
                    Vehicle copCar = FindOrSpawnNearbyPoliceCar();
                    if (copCar == null) return;
                    if (option == 1)
                    {
                        target.Task.WarpIntoVehicle(copCar, VehicleSeat.RightRear);
                        ShowCenterBanner("LOADED IN POLICE CAR!", "Suspect locked in back seat!", Color.DeepSkyBlue, 4.0f);
                    }
                    else
                    {
                        copCar.Doors[VehicleDoorIndex.Trunk].Open(false, false);
                        PlayLoopingAnim(target, "mp_arresting", "idle", true);
                        target.AttachTo(copCar, new Vector3(0f, -2.15f, 0.35f), new Vector3(0f, 0f, 90f));
                        ShowCenterBanner("STUFFED IN CAR TRUNK!", "Viral Naka punishment complete!", Color.Gold, 4.0f);
                    }
                    Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                    break;

                case 3:
                    DispatchPrisonerTransportVan(target);
                    break;

                case 4:
                    Vector3 shockFrom = Game.Player.Character.Position + new Vector3(0f, 0f, 1.3f);
                    Vector3 shockTo = GetHeadBubblePosition(target, -0.1f);
                    World.ShootBullet(shockFrom, shockTo, Game.Player.Character, new WeaponAsset(WeaponHash.StunGun), 1, 120f);
                    Function.Call(Hash.SET_PED_TO_RAGDOLL, target.Handle, 4000, 4000, 0, false, false, false);
                    TriggerSlowMo(1.8f);
                    ShowCenterBanner("TAZED! HIGH VOLTAGE!", "Suspect shocked on live stream!", Color.Yellow, 3.5f);
                    break;

                case 5:
                    Vehicle roofTarget = (_activeTrain != null && _activeTrain.Exists())
                        ? _activeTrain
                        : FindClosestTrainEngine(Game.Player.Character.Position, 100f);
                    if (roofTarget == null || !roofTarget.Exists())
                    {
                        ShowCenterBanner("NO TRAIN NEARBY", "Spawn a train (F6) first to put suspect on roof!", Color.OrangeRed, 3.5f);
                        return;
                    }
                    Vector3 roofPos = roofTarget.GetOffsetPosition(new Vector3(0f, -2.5f, 4.6f));
                    target.Position = roofPos;
                    target.Task.HandsUp(30000);
                    TriggerSlowMo(2.0f);
                    TriggerSkyFirework(roofPos + new Vector3(0f, 0f, 14f));
                    ShowCenterBanner("TRAIN CHHAT PE BHEJA!", "Suspect sent onto the train roof!", Color.Orange, 4.5f);
                    break;

                default:
                    SlapNearestTarget();
                    Game.Player.Money += 10000;
                    break;
            }
        }

        private Vehicle FindOrSpawnNearbyPoliceCar()
        {
            Ped player = Game.Player.Character;
            Vehicle[] nearby = World.GetNearbyVehicles(player.Position, 45f, VehicleHash.Police, VehicleHash.Police2, VehicleHash.Police3, VehicleHash.Sheriff, VehicleHash.FBI2);
            foreach (Vehicle v in nearby)
            {
                if (v != null && v.Exists() && v.IsDriveable) return v;
            }

            Vector3 spawnPos = player.Position + player.RightVector * 4.5f;
            float gz = World.GetGroundHeight(new Vector2(spawnPos.X, spawnPos.Y));
            if (gz > -100f) spawnPos.Z = gz + 0.4f;
            string[] copModels = { "police3", "police2", "sheriff", "fbi2" };
            Vehicle spawned = SpawnVehicleSafe(copModels[_rng.Next(copModels.Length)], spawnPos, player.Heading);
            if (spawned != null)
            {
                spawned.IsSirenActive = true;
                _helperVehicles.Add(spawned);
            }
            return spawned;
        }

        private void DispatchPrisonerTransportVan(Ped suspect)
        {
            Ped player = Game.Player.Character;
            Vector3 roadPos = World.GetNextPositionOnStreet(player.Position + player.ForwardVector * 22f, true);
            if (roadPos == Vector3.Zero) roadPos = player.Position + player.ForwardVector * 14f;

            Vehicle van = SpawnVehicleSafe("policet", roadPos, player.Heading + 180f);
            if (van == null)
            {
                ShowCenterBanner("TRANSPORT BUSY", "Could not spawn Police Van here.", Color.OrangeRed, 3.0f);
                return;
            }
            van.IsSirenActive = true;
            _helperVehicles.Add(van);

            Ped driver = van.CreatePedOnSeat(VehicleSeat.Driver, new Model("s_m_y_cop_01"));
            if (driver != null && driver.Exists())
            {
                driver.BlockPermanentEvents = true;
                TrackEntity(driver);
            }

            suspect.Detach();
            suspect.Task.EnterVehicle(van, VehicleSeat.RightRear, 8000, 1.5f, EnterVehicleFlags.None);

            _activeTransport = new ActiveTransportDispatch
            {
                Van = van,
                DriverCop = driver,
                Suspect = suspect,
                Timer = 0f,
                LoadedSuspect = false
            };

            Audio.PlaySoundFrontend("CHALLENGE_UNLOCKED", "HUD_AWARDS");
            ShowCenterBanner("JAIL VAN DISPATCHED!", "Loading suspect & heading to central jail!", Color.DeepSkyBlue, 4.5f);
        }

        private void UpdateTransportDispatch(float dt)
        {
            if (_activeTransport == null) return;
            _activeTransport.Timer += dt;

            if (_activeTransport.Van == null || !_activeTransport.Van.Exists())
            {
                _activeTransport = null;
                return;
            }

            if (!_activeTransport.LoadedSuspect)
            {
                bool inside = _activeTransport.Suspect == null
                    || !_activeTransport.Suspect.Exists()
                    || _activeTransport.Suspect.IsInVehicle(_activeTransport.Van);

                if (inside || _activeTransport.Timer > 5.5f)
                {
                    if (_activeTransport.Suspect != null && _activeTransport.Suspect.Exists() && !_activeTransport.Suspect.IsInVehicle(_activeTransport.Van))
                    {
                        _activeTransport.Suspect.Task.WarpIntoVehicle(_activeTransport.Van, VehicleSeat.RightRear);
                    }
                    _activeTransport.LoadedSuspect = true;
                    if (_activeTransport.DriverCop != null && _activeTransport.DriverCop.Exists())
                    {
                        _activeTransport.DriverCop.Task.CruiseWithVehicle(_activeTransport.Van, 18.0f, DrivingStyle.Normal);
                    }
                }
            }
            else if (_activeTransport.Timer > 22.0f)
            {
                _activeTransport = null;
            }
        }

        private void ExecutePoliceBackup(int option)
        {
            Ped player = Game.Player.Character;
            switch (option)
            {
                case 0:
                    string[] copTypes = { "s_m_y_cop_01", "s_m_y_hwaycop_01", "s_m_y_sheriff_01" };
                    SpawnLoyalHelperCop(copTypes[_rng.Next(copTypes.Length)], WeaponHash.CarbineRifle, player.Position + player.RightVector * 2.2f);
                    ShowCenterBanner("POLICE PARTNER READY!", "Backup cop following & guarding you!", Color.DeepSkyBlue, 4.0f);
                    break;

                case 1:
                    SpawnLoyalHelperCop("s_m_y_swat_01", WeaponHash.SpecialCarbine, player.Position + player.RightVector * 2.4f);
                    SpawnLoyalHelperCop("s_m_y_swat_01", WeaponHash.PumpShotgun, player.Position - player.RightVector * 2.4f);
                    ShowCenterBanner("SWAT SQUAD DEPLOYED!", "2 Heavy SWAT officers backing you up!", Color.Cyan, 4.0f);
                    break;

                case 2:
                    SpawnRailwayNakaCheckpoint();
                    break;

                case 3:
                    Vector3 heliPos = player.Position + new Vector3(12f, 12f, 38f);
                    Vehicle heli = SpawnVehicleSafe("polmav", heliPos, player.Heading);
                    if (heli != null)
                    {
                        _helperVehicles.Add(heli);
                        heli.IsSearchLightOn = true;
                        Ped pilot = heli.CreatePedOnSeat(VehicleSeat.Driver, new Model("s_m_y_cop_01"));
                        if (pilot != null && pilot.Exists())
                        {
                            TrackEntity(pilot);
                            pilot.RelationshipGroup = player.RelationshipGroup;
                            pilot.Task.VehicleChase(player);
                        }
                        ShowCenterBanner("CHOPPER OVERWATCH!", "Police heli scanning tracks from above!", Color.DeepSkyBlue, 4.5f);
                    }
                    break;

                case 4:
                    _rpCopImmunity = !_rpCopImmunity;
                    if (!_rpCopImmunity) Game.Player.IgnoredByPolice = false;
                    ShowCenterBanner(
                        "RP COP IMMUNITY: " + (_rpCopImmunity ? "ON" : "OFF"),
                        _rpCopImmunity ? "Cops ignore your gunfire during raids!" : "Normal police wanted behavior restored.",
                        _rpCopImmunity ? Color.LimeGreen : Color.Orange,
                        3.5f);
                    break;

                case 5:
                    DismissHelperPolice();
                    ShowCenterBanner("BACKUP DISMISSED", "Helper police & checkpoint cleared.", Color.Cyan, 3.0f);
                    break;
            }
        }

        private void SpawnLoyalHelperCop(string modelName, WeaponHash weapon, Vector3 pos)
        {
            Ped player = Game.Player.Character;
            Ped cop = SpawnPedSafe(modelName, pos, player.Heading);
            if (cop == null) return;

            cop.RelationshipGroup = player.RelationshipGroup;
            player.PedGroup.Add(cop, false);
            cop.NeverLeavesGroup = true;
            cop.Armor = 120;
            cop.Weapons.Give(weapon, 400, true, true);
            cop.CanSufferCriticalHits = false;

            Blip b = cop.AddBlip();
            b.Sprite = BlipSprite.PolicePlayer;
            b.Color = BlipColor.Blue;
            b.Scale = 0.75f;
            b.Name = "Helper Police";
            _spawnedBlips.Add(b);
            _helperCops.Add(cop);
        }

        private void SpawnRailwayNakaCheckpoint()
        {
            Ped player = Game.Player.Character;
            Vector3 fwd = player.ForwardVector;
            Vector3 right = player.RightVector;

            for (int i = 0; i < 2; i++)
            {
                float side = (i == 0) ? -4.2f : 4.2f;
                Vector3 carPos = player.Position + fwd * 6.0f + right * side;
                float gz = World.GetGroundHeight(new Vector2(carPos.X, carPos.Y));
                if (gz > -100f) carPos.Z = gz + 0.4f;

                Vehicle cruiser = SpawnVehicleSafe(i == 0 ? "police3" : "fbi2", carPos, player.Heading + (i == 0 ? -35f : 35f));
                if (cruiser != null)
                {
                    cruiser.IsSirenActive = true;
                    cruiser.AreLightsOn = true;
                    _helperVehicles.Add(cruiser);
                }

                Vector3 barrierPos = player.Position + fwd * 8.5f + right * (side * 0.6f);
                Prop barrier = SpawnPropSafe("prop_barrier_work05", barrierPos);
                if (barrier != null)
                {
                    barrier.Heading = player.Heading;
                }
            }

            SpawnLoyalHelperCop("s_m_y_cop_01", WeaponHash.CarbineRifle, player.Position + fwd * 4.0f - right * 2.0f);
            SpawnLoyalHelperCop("s_m_y_cop_01", WeaponHash.PumpShotgun, player.Position + fwd * 4.0f + right * 2.0f);
            ShowCenterBanner("RAILWAY NAKA DEPLOYED!", "Police barricades & squad ready!", Color.DeepSkyBlue, 4.5f);
        }

        private void DismissHelperPolice()
        {
            foreach (Ped p in _helperCops)
            {
                if (p != null && p.Exists()) p.Delete();
            }
            _helperCops.Clear();

            foreach (Vehicle v in _helperVehicles)
            {
                if (v != null && v.Exists()) v.Delete();
            }
            _helperVehicles.Clear();
        }

        private void ApplyRpCopImmunity()
        {
            if (_rpCopImmunity)
            {
                Game.Player.IgnoredByPolice = true;
                if (Game.Player.WantedLevel > 0)
                {
                    Game.Player.WantedLevel = 0;
                }
            }
        }

        #endregion

        #region Fake Phone Call System (Randomized Call Scripts)

        private void AdvanceFakePhoneCall(string customCaller)
        {
            if (!string.IsNullOrWhiteSpace(customCaller))
            {
                _fakeCallerName = customCaller.Trim().ToUpperInvariant();
                _fakeCallerTag = "PRIORITY CALL";
                _fakeCallScriptLine = _callerDialogues[_rng.Next(_callerDialogues.Length)];
                StartFakeRing();
                return;
            }

            if (_fakeCallPhase == FakeCallPhase.Idle)
            {
                _fakeCallerName = _callerPresets[_fakeCallerPresetIdx % _callerPresets.Length];
                _fakeCallerPresetIdx++;
                _fakeCallerTag = _rng.Next(2) == 0 ? "ENCRYPTED LINE" : "URGENT INTEL";
                _fakeCallScriptLine = _callerDialogues[_rng.Next(_callerDialogues.Length)];
                StartFakeRing();
            }
            else if (_fakeCallPhase == FakeCallPhase.Ringing)
            {
                AnswerFakeCall();
            }
            else
            {
                EndFakeCall();
            }
        }

        private void StartFakeRing()
        {
            _fakeCallPhase = FakeCallPhase.Ringing;
            _fakeCallTimer = 0f;
            _fakeCallRingTick = 0f;
            Function.Call(Hash.PLAY_PED_RINGTONE, "Remote_Ring", Game.Player.Character.Handle, true);
        }

        private void AnswerFakeCall()
        {
            _fakeCallPhase = FakeCallPhase.Active;
            _fakeCallTimer = 0f;
            Function.Call(Hash.STOP_PED_RINGTONE, Game.Player.Character.Handle);
            Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");

            Ped player = Game.Player.Character;
            if (player != null && player.Exists())
            {
                if (_fakePhoneProp == null || !_fakePhoneProp.Exists())
                {
                    _fakePhoneProp = SpawnPropSafe("prop_npc_phone_02", player.Position);
                    if (_fakePhoneProp != null && _fakePhoneProp.Exists())
                    {
                        _fakePhoneProp.AttachTo(
                            player.Bones[Bone.PHRightHand],
                            new Vector3(0.0f, 0.0f, 0.0f),
                            new Vector3(0.0f, 0.0f, 0.0f));
                    }
                }
                PlayLoopingAnim(player, "cellphone@", "cellphone_call_listen_base", true);
            }
        }

        private void EndFakeCall()
        {
            if (_fakeCallPhase == FakeCallPhase.Idle) return;

            _fakeCallPhase = FakeCallPhase.Idle;
            Ped player = Game.Player.Character;
            if (player != null && player.Exists())
            {
                Function.Call(Hash.STOP_PED_RINGTONE, player.Handle);
                player.Task.ClearSecondary();
            }

            if (_fakePhoneProp != null && _fakePhoneProp.Exists())
            {
                _fakePhoneProp.Delete();
            }
            _fakePhoneProp = null;
            Audio.PlaySoundFrontend("BACK", "HUD_FRONTEND_DEFAULT_SOUNDSET");
        }

        private void UpdateFakePhoneCall(float dt)
        {
            if (_fakeCallPhase == FakeCallPhase.Idle) return;

            _fakeCallTimer += dt;
            float x = 0.50f;
            float y = 0.255f;
            float w = _verticalSafeMode ? 0.27f : 0.32f;

            if (_fakeCallPhase == FakeCallPhase.Ringing)
            {
                _fakeCallRingTick += dt;
                bool pulse = ((int)(_fakeCallRingTick * 4f) % 2) == 0;
                Color ringCol = pulse ? Color.LimeGreen : Color.Gold;

                Function.Call(Hash.DRAW_RECT, x, y, w, 0.11f, 14, 24, 18, 232);
                Function.Call(Hash.DRAW_RECT, x, y - 0.054f, w, 0.005f, ringCol.R, ringCol.G, ringCol.B, 255);
                DrawScreenText("INCOMING " + _fakeCallerTag + "...", x, y - 0.044f, 0.29f, ringCol, 4, true);
                DrawScreenText(_fakeCallerName, x, y - 0.015f, 0.35f, Color.White, 4, true);
                DrawScreenText("[U] ANSWER CALL", x, y + 0.022f, 0.25f, Color.Cyan, 0, true);

                if (_fakeCallTimer > 12.0f)
                {
                    EndFakeCall();
                }
            }
            else
            {
                int mins = (int)(_fakeCallTimer / 60f);
                int secs = (int)(_fakeCallTimer % 60f);
                string clock = mins.ToString("00") + ":" + secs.ToString("00");

                Function.Call(Hash.DRAW_RECT, x, y, w, 0.132f, 12, 18, 28, 232);
                Function.Call(Hash.DRAW_RECT, x, y - 0.065f, w, 0.004f, 40, 220, 130, 255);
                DrawScreenText("CONNECTED  " + clock, x, y - 0.056f, 0.27f, Color.LimeGreen, 4, true);
                DrawScreenText(_fakeCallerName, x, y - 0.028f, 0.34f, Color.White, 4, true);
                DrawScreenText(_fakeCallScriptLine, x, y + 0.002f, 0.24f, Color.Gold, 0, true);
                DrawScreenText("[U] END CALL", x, y + 0.036f, 0.24f, Color.OrangeRed, 0, true);
            }
        }

        #endregion

        #region Train Spawning, Speed Control & X-Ray Scanner

        private void SpawnOrFindInspectionTrain(bool spawnFresh)
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            if (!spawnFresh)
            {
                Vehicle nearbyEngine = FindClosestTrainEngine(player.Position, 80f);
                if (nearbyEngine != null && nearbyEngine.Exists())
                {
                    AttachScriptToTrain(nearbyEngine);
                    return;
                }
            }

            CleanupTrainOnly();

            string[] requiredModels = { "freight", "freightcar", "freightcar2", "freightcont1", "freightcont2", "freightgrain", "tankercar" };
            List<Model> loadedModels = new List<Model>();
            foreach (string name in requiredModels)
            {
                Model m = new Model(name);
                if (m.IsValid)
                {
                    m.Request();
                    loadedModels.Add(m);
                }
            }

            int waits = 0;
            while (waits < 50)
            {
                bool allReady = true;
                foreach (Model m in loadedModels)
                {
                    if (!m.IsLoaded)
                    {
                        allReady = false;
                        break;
                    }
                }
                if (allReady) break;
                Wait(20);
                waits++;
            }

            Function.Call(Hash.DELETE_ALL_TRAINS);

            Vector3 spawnTarget = player.Position;
            int trainHandle = Function.Call<int>(
                Hash.CREATE_MISSION_TRAIN,
                _trainVariation,
                spawnTarget.X,
                spawnTarget.Y,
                spawnTarget.Z,
                true);

            foreach (Model m in loadedModels)
            {
                m.MarkAsNoLongerNeeded();
            }

            if (trainHandle == 0)
            {
                ShowCenterBanner(
                    "NO TRACK NEARBY",
                    "Open F7 -> Teleport to Railway Crossing, then press F6!",
                    Color.OrangeRed,
                    4.5f);
                return;
            }

            Vehicle train = Entity.FromHandle(trainHandle) as Vehicle;
            if (train == null || !train.Exists())
            {
                ShowCenterBanner("TRAIN SPAWN ERROR", "Could not initialize train entity.", Color.OrangeRed, 3.5f);
                return;
            }

            Function.Call(Hash.SET_MISSION_TRAIN_COORDS, train.Handle, spawnTarget.X, spawnTarget.Y, spawnTarget.Z);
            Function.Call(Hash.SET_TRAIN_SPEED, train.Handle, _trainCruiseSpeed);
            Function.Call(Hash.SET_TRAIN_CRUISE_SPEED, train.Handle, _trainCruiseSpeed);

            AttachScriptToTrain(train);
            Audio.PlaySoundFrontend("CHALLENGE_UNLOCKED", "HUD_AWARDS");
            ShowCenterBanner(
                "MYSTERY TRAIN INCOMING!",
                "Theme: " + _themeLabels[(int)_trainTheme] + " | J: Stop | X: Scan",
                Color.Gold,
                5.5f);
        }

        private void AttachScriptToTrain(Vehicle trainEngine)
        {
            _activeTrain = trainEngine;
            _trainStopped = false;
            _trainCompletionAwarded = false;
            _driverCheckedOnThisTrain = false;
            _driverAwaitingVerdict = false;
            _activeScan = null;
            _wagons.Clear();
            _wagonVotes.Clear();
            _lastWagonVoter = string.Empty;

            Blip trainBlip = trainEngine.AddBlip();
            trainBlip.Sprite = BlipSprite.Cab;
            trainBlip.Color = BlipColor.Yellow;
            trainBlip.Name = "Mystery Inspection Train";
            _spawnedBlips.Add(trainBlip);

            List<MysteryLootType> rolledLoot = BuildShuffledMysteryPool(14);

            for (int i = 1; i <= 14; i++)
            {
                int carHandle = Function.Call<int>(Hash.GET_TRAIN_CARRIAGE, trainEngine.Handle, i);
                if (carHandle == 0) break;

                Vehicle car = Entity.FromHandle(carHandle) as Vehicle;
                if (car == null || !car.Exists()) continue;

                MysteryLootType loot = rolledLoot[(i - 1) % rolledLoot.Count];
                _wagons.Add(new WagonInspectionState
                {
                    Index = i,
                    Carriage = car,
                    LootType = loot,
                    Checked = false,
                    Scanned = false,
                    ScanHint = GetXrayHintForLoot(loot),
                    Label = "WAGON #" + i
                });
            }
        }

        private List<MysteryLootType> BuildShuffledMysteryPool(int count)
        {
            MysteryLootType[] basePool;
            switch (_trainTheme)
            {
                case TrainThemePreset.KidnapAndRescue:
                    basePool = new[]
                    {
                        MysteryLootType.KidnappedHostages, MysteryLootType.KidnappedHostages,
                        MysteryLootType.VipRescue, MysteryLootType.GangAmbush,
                        MysteryLootType.TickingBombTrap, MysteryLootType.UndercoverPoliceRaid,
                        MysteryLootType.HiddenSupercar, MysteryLootType.LuckyFireworkParty
                    };
                    break;
                case TrainThemePreset.CarsAndMoney:
                    basePool = new[]
                    {
                        MysteryLootType.HiddenSupercar, MysteryLootType.HiddenSupercar,
                        MysteryLootType.GoldCashVault, MysteryLootType.VipMysteryBox,
                        MysteryLootType.MilitaryChopper, MysteryLootType.LuckyFireworkParty,
                        MysteryLootType.IllegalArmory, MysteryLootType.KidnappedHostages
                    };
                    break;
                case TrainThemePreset.ChaosAndMonsters:
                    basePool = new[]
                    {
                        MysteryLootType.GangAmbush, MysteryLootType.GangAmbush,
                        MysteryLootType.TickingBombTrap, MysteryLootType.MilitaryChopper,
                        MysteryLootType.UndercoverPoliceRaid, MysteryLootType.IllegalArmory,
                        MysteryLootType.AnimalTrollSurprise, MysteryLootType.KidnappedHostages
                    };
                    break;
                case TrainThemePreset.FunnyAndTroll:
                    basePool = new[]
                    {
                        MysteryLootType.AnimalTrollSurprise, MysteryLootType.AnimalTrollSurprise,
                        MysteryLootType.LuckyFireworkParty, MysteryLootType.GangAmbush,
                        MysteryLootType.HiddenSupercar, MysteryLootType.VipRescue,
                        MysteryLootType.TickingBombTrap, MysteryLootType.GoldCashVault
                    };
                    break;
                default:
                    basePool = (MysteryLootType[])Enum.GetValues(typeof(MysteryLootType));
                    break;
            }

            List<MysteryLootType> pool = new List<MysteryLootType>();
            while (pool.Count < count)
            {
                List<MysteryLootType> bag = new List<MysteryLootType>(basePool);
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = _rng.Next(i + 1);
                    MysteryLootType tmp = bag[i];
                    bag[i] = bag[j];
                    bag[j] = tmp;
                }
                pool.AddRange(bag);
            }

            return pool;
        }

        private static string GetXrayHintForLoot(MysteryLootType loot)
        {
            switch (loot)
            {
                case MysteryLootType.KidnappedHostages:
                case MysteryLootType.GangAmbush:
                case MysteryLootType.UndercoverPoliceRaid:
                case MysteryLootType.AnimalTrollSurprise:
                case MysteryLootType.VipRescue:
                    return "LIVING HEARTBEAT DETECTED!";
                case MysteryLootType.TickingBombTrap:
                    return "DANGER! EXPLOSIVE SIGNATURE!";
                case MysteryLootType.LuckyFireworkParty:
                    return "MYSTERY SPARKLE ENERGY DETECTED!";
                default:
                    return "HIGH-VALUE METAL / WEAPON / VEHICLE!";
            }
        }

        private void StartWagonXrayScan()
        {
            if (_activeTrain == null || !_activeTrain.Exists())
            {
                ShowCenterBanner("NO TRAIN TO SCAN", "Spawn a train (F6) first!", Color.OrangeRed, 3.0f);
                return;
            }

            Ped player = Game.Player.Character;
            WagonInspectionState closest = null;
            float bestDist = 14.0f;
            foreach (WagonInspectionState w in _wagons)
            {
                if (w.Checked || w.Carriage == null || !w.Carriage.Exists()) continue;
                float d = player.Position.DistanceTo(w.Carriage.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    closest = w;
                }
            }

            if (closest == null)
            {
                ShowCenterBanner("MOVE CLOSER TO WAGON", "Walk beside an unchecked wagon and press X!", Color.Orange, 3.0f);
                return;
            }

            _activeScan = new ActiveScannerState
            {
                Wagon = closest,
                TimeLeft = 2.6f,
                NextBeepAt = 2.2f
            };
            Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
        }

        private void UpdateWagonXrayScan(float dt)
        {
            if (_activeScan == null) return;
            _activeScan.TimeLeft -= dt;

            if (_activeScan.TimeLeft <= _activeScan.NextBeepAt && _activeScan.TimeLeft > 0f)
            {
                Audio.PlaySoundFrontend("CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET");
                _activeScan.NextBeepAt -= 0.65f;
            }

            if (_activeScan.Wagon != null && _activeScan.Wagon.Carriage != null && _activeScan.Wagon.Carriage.Exists())
            {
                int pct = (int)ClampFloat(((2.6f - _activeScan.TimeLeft) / 2.6f) * 100f, 0f, 99f);
                DrawCenterPrompt("X-RAY SCANNING WAGON #" + _activeScan.Wagon.Index + "... " + pct + "%", Color.Cyan);
            }

            if (_activeScan.TimeLeft <= 0f)
            {
                WagonInspectionState w = _activeScan.Wagon;
                _activeScan = null;
                if (w != null)
                {
                    w.Scanned = true;
                    Audio.PlaySoundFrontend("CHALLENGE_UNLOCKED", "HUD_AWARDS");
                    ShowCenterBanner("X-RAY RESULT: WAGON #" + w.Index, w.ScanHint + " (Ask chat!)", Color.Cyan, 5.0f);
                }
            }
        }

        private Vehicle FindClosestTrainEngine(Vector3 pos, float radius)
        {
            Vehicle[] nearby = World.GetNearbyVehicles(pos, radius, VehicleHash.Freight, VehicleHash.MetroTrain);
            Vehicle best = null;
            float bestDist = float.MaxValue;
            foreach (Vehicle v in nearby)
            {
                if (v == null || !v.Exists()) continue;
                float d = v.Position.DistanceTo(pos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = v;
                }
            }
            return best;
        }

        private void ToggleTrainStop()
        {
            if (_activeTrain == null || !_activeTrain.Exists())
            {
                Vehicle nearest = FindClosestTrainEngine(Game.Player.Character.Position, 90f);
                if (nearest != null)
                {
                    AttachScriptToTrain(nearest);
                }
                else
                {
                    ShowCenterBanner("NO TRAIN FOUND", "Press F6 near tracks to spawn Mystery Train", Color.OrangeRed, 3.0f);
                    return;
                }
            }

            _trainStopped = !_trainStopped;
            float targetSpeed = _trainStopped ? 0f : _trainCruiseSpeed;
            Function.Call(Hash.SET_TRAIN_SPEED, _activeTrain.Handle, targetSpeed);
            Function.Call(Hash.SET_TRAIN_CRUISE_SPEED, _activeTrain.Handle, targetSpeed);

            Audio.PlaySoundFrontend(_trainStopped ? "TIMER_STOP" : "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET");
            ShowCenterBanner(
                _trainStopped ? "TRAIN STOPPED FOR CHECKING!" : "TRAIN ROLLING!",
                _trainStopped ? "E: Check | X: X-Ray Scan | PgUp/PgDn: Haan/Nahi | P: Punish" : "Speed set to " + _trainCruiseSpeed.ToString("0"),
                _trainStopped ? Color.LimeGreen : Color.Gold,
                4.0f);
        }

        private void SetTrainChaosSpeed(float speed)
        {
            if (_activeTrain == null || !_activeTrain.Exists()) return;
            _trainStopped = false;
            Function.Call(Hash.SET_TRAIN_SPEED, _activeTrain.Handle, speed);
            Function.Call(Hash.SET_TRAIN_CRUISE_SPEED, _activeTrain.Handle, speed);
            ShowCenterBanner("TRAIN SPEED BOOST!", "Train running at " + speed.ToString("0") + "!", Color.Orange, 3.0f);
        }

        private void KeepTrainControlled()
        {
            if (_activeTrain == null || !_activeTrain.Exists()) return;

            if (_trainStopped)
            {
                Function.Call(Hash.SET_TRAIN_SPEED, _activeTrain.Handle, 0.0f);
                Function.Call(Hash.SET_TRAIN_CRUISE_SPEED, _activeTrain.Handle, 0.0f);
            }
        }

        #endregion

        #region Haan / Nahi Interrogation & Head Nodding System

        private Ped FindInterrogationCandidate()
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return null;

            if (_interrogationTarget != null && _interrogationTarget.Exists() && _interrogationTarget.IsAlive)
            {
                if (_interrogationTarget.Position.DistanceTo(player.Position) < 5.5f)
                {
                    return _interrogationTarget;
                }
            }

            if (_activeDriver != null && _activeDriver.Exists() && _activeDriver.IsAlive)
            {
                if (_activeDriver.Position.DistanceTo(player.Position) < 7.5f)
                {
                    return _activeDriver;
                }
            }

            Ped[] nearby = World.GetNearbyPeds(player, 8.0f);
            Ped best = null;
            float bestScore = float.MinValue;
            Vector3 pPos = player.Position;
            Vector3 fwd = player.ForwardVector;

            foreach (Ped p in nearby)
            {
                if (p == null || !p.Exists() || !p.IsAlive || !p.IsHuman) continue;
                if (_helperCops.Contains(p)) continue;
                float dist = p.Position.DistanceTo(pPos);
                Vector3 dir = (p.Position - pPos);
                dir.Z = 0f;
                if (dir.Length() > 0.01f) dir.Normalize();

                float dot = Vector3.Dot(fwd, dir);
                float score = (dot * 4.0f) - dist;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }

            return best;
        }

        private void TriggerInterrogationAnswer(InterrogationResponseType type, string customText)
        {
            Ped target = FindInterrogationCandidate();
            if (target == null || !target.Exists())
            {
                ShowCenterBanner("NO CHARACTER NEARBY", "Stand close to a driver, hostage, or NPC first!", Color.OrangeRed, 3.0f);
                return;
            }

            _interrogationTarget = target;
            _statInterrogations++;

            if (target.IsInVehicle())
            {
                target.Task.WarpOutOfVehicle(target.CurrentVehicle);
            }

            target.BlockPermanentEvents = true;
            target.Task.ClearAll();
            target.Task.TurnTo(Game.Player.Character, 3500);
            target.Task.LookAt(Game.Player.Character, 4500);

            bool isYes = (type == InterrogationResponseType.Haan || type == InterrogationResponseType.BribeOffer);
            PlayHeadGesture(target, isYes);

            string headline;
            string reply;
            string verdict = string.Empty;
            int bribeAmt = 0;

            if (type == InterrogationResponseType.Haan)
            {
                headline = "HAAN! (YES)";
                reply = string.IsNullOrWhiteSpace(customText) ? HaanReplies[_rng.Next(HaanReplies.Length)] : customText;
                PlayInterrogationSound(target, true, false);
            }
            else if (type == InterrogationResponseType.Nahi)
            {
                headline = "NAHI! (NO)";
                reply = string.IsNullOrWhiteSpace(customText) ? NahiReplies[_rng.Next(NahiReplies.Length)] : customText;
                PlayInterrogationSound(target, false, false);
            }
            else if (type == InterrogationResponseType.LieDetected)
            {
                bool truth = _rng.Next(2) == 0;
                if (truth)
                {
                    type = InterrogationResponseType.Haan;
                    PlayHeadGesture(target, true);
                    headline = "HAAN! (TRUTH)";
                    reply = string.IsNullOrWhiteSpace(customText) ? HaanReplies[_rng.Next(HaanReplies.Length)] : customText;
                    verdict = "LIE DETECTOR: SACH BOL RAHA HAI!";
                    PlayInterrogationSound(target, true, false);
                }
                else
                {
                    PlayHeadGesture(target, false);
                    headline = "NAHI! (JHUT!)";
                    reply = string.IsNullOrWhiteSpace(customText) ? NahiReplies[_rng.Next(NahiReplies.Length)] : customText;
                    verdict = "LIE DETECTOR: JHUT BOL RAHA HAI!!";
                    PlayInterrogationSound(target, false, true);
                }
            }
            else
            {
                bribeAmt = 5000 + _rng.Next(1, 7) * 2500;
                headline = "SETTING KARLO SIR!";
                reply = string.IsNullOrWhiteSpace(customText)
                    ? "Haan sir galti hui, Rs." + bribeAmt.ToString("N0") + " lelo jaane do!"
                    : customText;
                verdict = "[1] ACCEPT BRIBE   [2] SLAP!";
                target.PlayAmbientSpeech("GENERIC_HI", SpeechModifier.Force);
                Audio.PlaySoundFrontend("PICK_UP_MONEY", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            }

            _activeBubble = new InterrogationBubble
            {
                Target = target,
                ResponseType = type,
                Headline = headline,
                ReplyLine = reply,
                LieVerdict = verdict,
                BribeAmount = bribeAmt,
                TimeRemaining = 4.8f
            };
        }

        private void TriggerRandomInterrogationTwist()
        {
            int roll = _rng.Next(100);
            if (roll < 30)
            {
                TriggerInterrogationAnswer(InterrogationResponseType.BribeOffer, null);
            }
            else if (roll < 45)
            {
                Ped target = FindInterrogationCandidate();
                if (target != null && target.Exists())
                {
                    target.BlockPermanentEvents = false;
                    target.Task.ReactAndFlee(Game.Player.Character);
                    ShowCenterBanner("SUSPECT BHAG GAYA!", "Catch them! Use P -> Punish / Taser!", Color.Red, 4.0f);
                }
            }
            else
            {
                TriggerInterrogationAnswer(InterrogationResponseType.LieDetected, null);
            }
        }

        private void AcceptSuspectBribe()
        {
            if (_activeBubble == null || _activeBubble.ResponseType != InterrogationResponseType.BribeOffer) return;
            int cash = _activeBubble.BribeAmount;
            Game.Player.Money += cash;
            if (_activeBubble.Target != null && _activeBubble.Target.Exists())
            {
                PlayHeadGesture(_activeBubble.Target, true);
                _activeBubble.Target.Task.WanderAround();
            }
            _activeBubble = null;
            Audio.PlaySoundFrontend("PROPERTY_PURCHASE", "HUD_AWARDS");
            ShowCenterBanner("BRIBE ACCEPTED! +$" + cash.ToString("N0"), "Chat dekh raha hai sir!!", Color.Gold, 4.0f);
        }

        private void SlapNearestTarget()
        {
            Ped target = FindInterrogationCandidate();
            if (target == null || !target.Exists())
            {
                ShowCenterBanner("NO SUSPECT NEARBY", "Move close to an NPC to slap/arrest!", Color.OrangeRed, 2.5f);
                return;
            }

            _activeBubble = null;
            target.BlockPermanentEvents = false;
            target.Task.ClearAllImmediately();
            Function.Call(Hash.SET_PED_TO_RAGDOLL, target.Handle, 3200, 3200, 0, false, false, false);
            Vector3 pushDir = Game.Player.Character.ForwardVector * 7.5f + new Vector3(0f, 0f, 3.8f);
            target.ApplyForce(pushDir);
            GameplayCamera.Shake(CameraShake.Hand, 0.35f);
            if (!PlayCustomSoundByPrefix("slap", "thappad") && _playInterrogationBeeps)
            {
                Audio.PlaySoundFrontend("LOSER", "HUD_AWARDS");
            }
            TriggerSlowMo(1.5f);
            ShowCenterBanner("BHAI NE MAARA THAPPAD!", "Suspect flying on stream!", Color.Orange, 3.0f);
        }

        private void PlayInterrogationSound(Ped target, bool isHaan, bool isLieAlarm)
        {
            bool playedHumanFile;
            if (isHaan)
            {
                playedHumanFile = PlayCustomSoundByPrefix("haan", "ha", "yes");
            }
            else if (isLieAlarm)
            {
                playedHumanFile = PlayCustomSoundByPrefix("lie", "jhut") || PlayCustomSoundByPrefix("nahi", "naa", "na", "no");
            }
            else
            {
                playedHumanFile = PlayCustomSoundByPrefix("nahi", "naa", "na", "no");
            }

            if (playedHumanFile)
            {
                PlayFacialTalk(target, true);
            }
            else if (target != null && target.Exists())
            {
                // Fallback to GTA V's built-in human ped voice when no custom audio file is added yet
                target.PlayAmbientSpeech(isHaan ? "GENERIC_YES" : "GENERIC_NO", isLieAlarm ? SpeechModifier.ForceShouted : SpeechModifier.Force);
            }

            if (_playInterrogationBeeps)
            {
                if (isHaan) Audio.PlaySoundFrontend("Beep_Green", "DLC_HEIST_HACKING_SNAKE_SOUNDS");
                else Audio.PlaySoundFrontend("Beep_Red", "DLC_HEIST_HACKING_SNAKE_SOUNDS");
            }
        }

        private void PlayFacialTalk(Ped ped, bool talking)
        {
            if (ped == null || !ped.Exists()) return;

            string dict = talking
                ? "mp_facial"
                : (ped.Gender == Gender.Female ? "facials@gen_female@variations@normal" : "facials@gen_male@variations@normal");
            string clip = talking ? "mic_chatter" : "mood_normal_1";

            Function.Call(Hash.REQUEST_ANIM_DICT, dict);
            int waits = 0;
            while (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict) && waits < 20)
            {
                Wait(10);
                waits++;
            }
            if (Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict))
            {
                Function.Call(Hash.PLAY_FACIAL_ANIM, ped.Handle, clip, dict);
            }
        }

        private bool PlayCustomSoundByPrefix(params string[] prefixes)
        {
            if (!_customHaanNahiSounds || string.IsNullOrEmpty(_soundsDir) || !Directory.Exists(_soundsDir))
            {
                return false;
            }

            try
            {
                List<string> matches = new List<string>();
                string[] allFiles = Directory.GetFiles(_soundsDir);
                foreach (string file in allFiles)
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".wav" && ext != ".mp3") continue;

                    string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                    foreach (string p in prefixes)
                    {
                        if (name.StartsWith(p.ToLowerInvariant()))
                        {
                            matches.Add(file);
                            break;
                        }
                    }
                }

                if (matches.Count == 0) return false;

                string chosen = matches[_rng.Next(matches.Count)];
                string chosenExt = Path.GetExtension(chosen).ToLowerInvariant();

                if (chosenExt == ".wav")
                {
                    if (_soundPlayer != null) _soundPlayer.Stop();
                    _soundPlayer = new SoundPlayer(chosen);
                    _soundPlayer.Play();
                }
                else
                {
                    mciSendString("close tc_sfx", null, 0, IntPtr.Zero);
                    mciSendString("open \"" + chosen + "\" type mpegvideo alias tc_sfx", null, 0, IntPtr.Zero);
                    mciSendString("play tc_sfx", null, 0, IntPtr.Zero);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void StopCustomSound()
        {
            try
            {
                if (_soundPlayer != null) _soundPlayer.Stop();
                mciSendString("close tc_sfx", null, 0, IntPtr.Zero);
            }
            catch
            {
            }
        }

        private void PlayHeadGesture(Ped ped, bool isYes)
        {
            if (ped == null || !ped.Exists()) return;

            bool isFemale = (ped.Gender == Gender.Female);
            string dict = isFemale ? "gestures@f@standing@casual" : "gestures@m@standing@casual";
            string clip = isYes
                ? (isFemale ? "gesture_nod_yes_hard" : YesAnimClips[_rng.Next(YesAnimClips.Length)])
                : (isFemale ? "gesture_nod_no_hard" : NoAnimClips[_rng.Next(NoAnimClips.Length)]);

            Function.Call(Hash.REQUEST_ANIM_DICT, dict);
            int waits = 0;
            while (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict) && waits < 25)
            {
                Wait(10);
                waits++;
            }

            if (Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict))
            {
                ped.Task.PlayAnimation(
                    dict,
                    clip,
                    8.0f,
                    -8.0f,
                    2200,
                    AnimationFlags.UpperBodyOnly | AnimationFlags.Secondary,
                    0.0f);
            }
        }

        private void PlayLoopingAnim(Ped ped, string dict, string clip, bool upperBodyOnly)
        {
            if (ped == null || !ped.Exists()) return;

            Function.Call(Hash.REQUEST_ANIM_DICT, dict);
            int waits = 0;
            while (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict) && waits < 30)
            {
                Wait(10);
                waits++;
            }

            if (Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict))
            {
                AnimationFlags flags = upperBodyOnly
                    ? (AnimationFlags.UpperBodyOnly | AnimationFlags.Secondary | AnimationFlags.Loop)
                    : AnimationFlags.Loop;
                ped.Task.PlayAnimation(dict, clip, 8.0f, -8.0f, -1, flags, 0.0f);
            }
        }

        private void UpdateAndRenderInterrogation(float dt)
        {
            Ped candidate = FindInterrogationCandidate();
            if (candidate != null && candidate.Exists() && candidate != _activeDriver && !_driverAwaitingVerdict)
            {
                Vector3 headPos = GetHeadBubblePosition(candidate, 0.36f);
                World.DrawMarker(
                    MarkerType.UpsideDownCone,
                    headPos,
                    Vector3.Zero,
                    Vector3.Zero,
                    new Vector3(0.22f, 0.22f, 0.22f),
                    Color.FromArgb(180, 0, 235, 255),
                    false,
                    true,
                    false,
                    null,
                    null,
                    false);
            }

            if (_activeBubble == null) return;

            _activeBubble.TimeRemaining -= dt;
            if (_activeBubble.TimeRemaining <= 0f || _activeBubble.Target == null || !_activeBubble.Target.Exists() || !_activeBubble.Target.IsAlive)
            {
                if (_activeBubble.Target != null && _activeBubble.Target.Exists() && _activeBubble.Target.IsAlive)
                {
                    PlayFacialTalk(_activeBubble.Target, false);
                }
                _activeBubble = null;
                return;
            }

            Vector3 bubblePos = GetHeadBubblePosition(_activeBubble.Target, 0.52f);
            Color bubbleColor = (_activeBubble.ResponseType == InterrogationResponseType.Haan)
                ? Color.LimeGreen
                : (_activeBubble.ResponseType == InterrogationResponseType.BribeOffer ? Color.Gold : Color.OrangeRed);

            DrawWorldText3D(_activeBubble.Headline, bubblePos + new Vector3(0f, 0f, 0.26f), 0.56f, bubbleColor);
            DrawWorldText3D(_activeBubble.ReplyLine, bubblePos, 0.36f, Color.White);

            float cardY = 0.70f;
            float w = _verticalSafeMode ? 0.27f : 0.34f;
            Function.Call(Hash.DRAW_RECT, 0.50f, cardY, w, 0.105f, 12, 14, 22, 220);
            Function.Call(Hash.DRAW_RECT, 0.50f, cardY - 0.051f, w, 0.004f, bubbleColor.R, bubbleColor.G, bubbleColor.B, 255);
            DrawScreenText(_activeBubble.Headline, 0.50f, cardY - 0.044f, 0.38f, bubbleColor, 4, true);
            DrawScreenText(_activeBubble.ReplyLine, 0.50f, cardY - 0.012f, 0.28f, Color.White, 0, true);
            if (!string.IsNullOrEmpty(_activeBubble.LieVerdict))
            {
                DrawScreenText(_activeBubble.LieVerdict, 0.50f, cardY + 0.020f, 0.28f, Color.Gold, 4, true);
            }
        }

        private static Vector3 GetHeadBubblePosition(Ped ped, float zExtra)
        {
            EntityBone headBone = ped.Bones[Bone.SkelHead];
            if (headBone != null && headBone.IsValid)
            {
                return headBone.Position + new Vector3(0f, 0f, zExtra);
            }
            return ped.Position + new Vector3(0f, 0f, 1.0f + zExtra);
        }

        #endregion

        #region Train Inspection Prompts, Driver Check & 12 Randomized Mystery Scenarios

        private void UpdateAndRenderTrainPrompts()
        {
            if (_activeTrain == null || !_activeTrain.Exists()) return;

            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            Vector3 pPos = player.Position;
            int topVotedWagon = GetTopVotedWagon();

            WagonInspectionState closestWagon = null;
            float closestWagonDist = 7.5f;
            int checkedCount = 0;

            foreach (WagonInspectionState w in _wagons)
            {
                if (w.Checked)
                {
                    checkedCount++;
                    continue;
                }
                if (w.Carriage == null || !w.Carriage.Exists()) continue;

                Vector3 markerPos = w.Carriage.GetOffsetPosition(new Vector3(0f, 0f, 4.2f));
                float d = pPos.DistanceTo(w.Carriage.Position);
                bool isChatPick = (w.Index == topVotedWagon);

                if (d < 85f)
                {
                    Color markerCol = isChatPick ? Color.FromArgb(240, 0, 235, 255) : Color.FromArgb(220, 255, 200, 0);
                    World.DrawMarker(
                        MarkerType.UpsideDownCone,
                        markerPos,
                        Vector3.Zero,
                        Vector3.Zero,
                        new Vector3(isChatPick ? 1.15f : 0.9f, isChatPick ? 1.15f : 0.9f, 0.9f),
                        markerCol,
                        true,
                        true,
                        false,
                        null,
                        null,
                        false);

                    string tag = isChatPick ? "~b~CHAT PICK! WAGON #" + w.Index : (w.Scanned ? "~c~SCANNED WAGON #" + w.Index : "~y~WAGON #" + w.Index + " [?]");
                    DrawWorldText3D(tag, markerPos + new Vector3(0f, 0f, 0.95f), 0.42f, Color.White);
                }

                if (d < closestWagonDist)
                {
                    closestWagonDist = d;
                    closestWagon = w;
                }
            }

            if (_wagons.Count > 0)
            {
                DrawScreenText("WAGONS CHECKED: " + checkedCount + " / " + _wagons.Count, 0.50f, 0.048f, 0.30f, Color.Gold, 4, true);

                if (checkedCount == _wagons.Count && !_trainCompletionAwarded)
                {
                    _trainCompletionAwarded = true;
                    _statTrainsChecked++;
                    Game.Player.Money += 20000;
                    TriggerSkyFirework(pPos + new Vector3(0f, 0f, 22f));
                    Audio.PlaySoundFrontend("MISSION_PASS_NOTIFY", "HUD_AWARDS");
                    ShowCenterBanner("TRAIN FULLY CHECKED! +$20,000", "Press F6 anytime for a fresh Mystery Train!", Color.LimeGreen, 5.5f);
                }
            }

            if (_activeBomb != null && pPos.DistanceTo(_activeBomb.Position) < 5.5f)
            {
                DrawCenterPrompt("[E] DEFUSE BOMB NOW! (" + _activeBomb.TimeLeft.ToString("0.0") + "s)", Color.Red);
                if (Game.IsControlJustPressed(GTA.Control.Context))
                {
                    DefuseBomb();
                }
                return;
            }

            if (_driverAwaitingVerdict && _activeDriverProfile != null)
            {
                DrawDriverInspectionCard(_activeDriverProfile);
                return;
            }

            float engineDist = pPos.DistanceTo(_activeTrain.Position);
            if (!_driverCheckedOnThisTrain && engineDist < 8.5f && (closestWagon == null || engineDist < closestWagonDist))
            {
                DrawCenterPrompt("[E] CHECK TRAIN DRIVER & PERMIT", Color.Cyan);
                if (Game.IsControlJustPressed(GTA.Control.Context))
                {
                    StartDriverInspection();
                }
                return;
            }

            if (closestWagon != null && _activeScan == null)
            {
                DrawCenterPrompt("[E] BUST OPEN WAGON #" + closestWagon.Index + "   |   [X] X-RAY SCAN", Color.Gold);
                if (Game.IsControlJustPressed(GTA.Control.Context))
                {
                    RevealWagonMystery(closestWagon);
                }
            }
        }

        private void StartDriverInspection()
        {
            if (_activeTrain == null || !_activeTrain.Exists()) return;

            if (!_trainStopped)
            {
                _trainStopped = true;
                Function.Call(Hash.SET_TRAIN_SPEED, _activeTrain.Handle, 0.0f);
                Function.Call(Hash.SET_TRAIN_CRUISE_SPEED, _activeTrain.Handle, 0.0f);
            }

            Ped driver = _activeTrain.GetPedOnSeat(VehicleSeat.Driver);
            Vector3 exitPos = _activeTrain.GetOffsetPosition(new Vector3(3.4f, 2.0f, 0.2f));
            float gz = World.GetGroundHeight(new Vector2(exitPos.X, exitPos.Y));
            Vector3 safePos = new Vector3(exitPos.X, exitPos.Y, gz > -100f ? gz : exitPos.Z);

            if (driver != null && driver.Exists())
            {
                driver.Task.WarpOutOfVehicle(_activeTrain);
                driver.Position = safePos;
            }
            else
            {
                string[] driverModels = { "s_m_m_trucker_01", "s_m_m_cntrybar_01", "s_m_y_construct_01", "g_m_y_mexgoon_01" };
                driver = SpawnPedSafe(driverModels[_rng.Next(driverModels.Length)], safePos, 0f);
            }

            _judgeVotesYesOrArrest = 0;
            _judgeVotesNoOrFree = 0;

            string name = DriverNames[_rng.Next(DriverNames.Length)];
            int roll = _rng.Next(8);
            DriverProfile profile;
            switch (roll)
            {
                case 0:
                    profile = new DriverProfile { Name = name, PermitStatus = "VALID IRCTC PERMIT", Reason = "Clean cargo manifest & ID verified", IsSuspicious = false, FineAmount = 0, ReactionType = 0 };
                    break;
                case 1:
                    profile = new DriverProfile { Name = name, PermitStatus = "EXPIRED LICENSE!", Reason = "Permit expired in 2021 — suspicious cargo!", IsSuspicious = true, FineAmount = 5000, ReactionType = 0 };
                    break;
                case 2:
                    profile = new DriverProfile { Name = name, PermitStatus = "DRUNK ON DUTY!", Reason = "Breathalyzer 4x limit — check wagons!", IsSuspicious = true, FineAmount = 12000, ReactionType = 3 };
                    break;
                case 3:
                    profile = new DriverProfile { Name = name, PermitStatus = "ESCAPED PRISONER!", Reason = "Running away from checkpoint!!", IsSuspicious = true, FineAmount = 20000, ReactionType = 1 };
                    break;
                case 4:
                    profile = new DriverProfile { Name = name, PermitStatus = "ARMED SMUGGLER!", Reason = "Pulled a pistol at checkpoint!", IsSuspicious = true, FineAmount = 25000, ReactionType = 2 };
                    break;
                case 5:
                    profile = new DriverProfile { Name = name, PermitStatus = "MINISTER VIP PASS", Reason = "Claims VIP escort — real or fake?", IsSuspicious = _rng.Next(2) == 0, FineAmount = 15000, ReactionType = 0 };
                    break;
                case 6:
                    profile = new DriverProfile { Name = name, PermitStatus = "BRIBE KING!", Reason = "Already hiding cash in pocket!", IsSuspicious = true, FineAmount = 18000, ReactionType = 3 };
                    break;
                default:
                    profile = new DriverProfile { Name = name, PermitStatus = "NERVOUS ROOKIE", Reason = "Shaking badly — says hostages aboard!", IsSuspicious = true, FineAmount = 8000, ReactionType = 0 };
                    break;
            }
            _activeDriverProfile = profile;
            _driverCheckedOnThisTrain = true;

            if (driver != null && driver.Exists())
            {
                _activeDriver = driver;
                _interrogationTarget = driver;
                TrackEntity(driver);

                if (profile.ReactionType == 1)
                {
                    driver.BlockPermanentEvents = false;
                    driver.Task.ReactAndFlee(Game.Player.Character);
                    ShowCenterBanner("DRIVER BHAG RAHA HAI!", profile.Name + " fled on foot! Chase or Taze (P)!", Color.Red, 5.0f);
                    return;
                }
                if (profile.ReactionType == 2)
                {
                    driver.BlockPermanentEvents = false;
                    driver.Weapons.Give(WeaponHash.Pistol, 120, true, true);
                    driver.Task.FightAgainst(Game.Player.Character);
                    ShowCenterBanner("DRIVER OPENED FIRE!", profile.Name + " is armed! Take cover!", Color.Red, 5.0f);
                    return;
                }

                driver.BlockPermanentEvents = true;
                driver.Task.TurnTo(Game.Player.Character, 5000);
                driver.Task.HandsUp(25000);

                if (profile.ReactionType == 3)
                {
                    TriggerInterrogationAnswer(InterrogationResponseType.BribeOffer, null);
                }
            }

            _driverAwaitingVerdict = true;
            Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
        }

        private void ResolveDriverVerdict(int choice)
        {
            if (!_driverAwaitingVerdict || _activeDriverProfile == null) return;
            _driverAwaitingVerdict = false;

            if (_activeDriver != null && _activeDriver.Exists())
            {
                _activeDriver.Task.ClearAll();

                if (choice == 1)
                {
                    PlayHeadGesture(_activeDriver, true);
                    _activeDriver.Task.WanderAround();
                    if (_activeDriverProfile.IsSuspicious)
                    {
                        ShowCenterBanner("OOPS! SMUGGLER ESCAPED!", _activeDriverProfile.Name + " fooled you!", Color.OrangeRed, 4.0f);
                    }
                    else
                    {
                        Game.Player.Money += 2500;
                        ShowCenterBanner("GOOD OFFICER! +$2,500", _activeDriverProfile.Name + " cleared cleanly.", Color.LimeGreen, 3.5f);
                    }
                }
                else if (choice == 2)
                {
                    Function.Call(Hash.SET_PED_TO_RAGDOLL, _activeDriver.Handle, 3500, 3500, 0, false, false, false);
                    _activeDriver.ApplyForce(new Vector3(0f, 0f, 3.5f) + Game.Player.Character.ForwardVector * 6.0f);
                    int payout = _activeDriverProfile.IsSuspicious ? _activeDriverProfile.FineAmount : 1500;
                    Game.Player.Money += payout;
                    TriggerSlowMo(1.5f);
                    Audio.PlaySoundFrontend("MEDAL_UP", "HUD_AWARDS");
                    ShowCenterBanner("CHALLAN + SLAP! +$" + payout.ToString("N0"), "Taught " + _activeDriverProfile.Name + " a lesson!", Color.Gold, 4.0f);
                }
                else
                {
                    _activeDriver.Task.HandsUp(60000);
                    Game.Player.Money += 10000;
                    Audio.PlaySoundFrontend("PROPERTY_PURCHASE", "HUD_AWARDS");
                    ShowCenterBanner("DRIVER ARRESTED! +$10,000", "Press P anytime to pick a punishment!", Color.Cyan, 4.0f);
                }
            }
        }

        private void RevealWagonMystery(WagonInspectionState wagon)
        {
            wagon.Checked = true;
            _wagonVotes.Remove(wagon.Index);

            Vector3 sideDrop = GetSafeTracksidePosition(wagon.Carriage, 3.9f, 0.0f);
            Vector3 deckPos = wagon.Carriage.GetOffsetPosition(new Vector3(0f, 0f, 1.35f));

            GameplayCamera.Shake(CameraShake.SmallExplosion, 0.45f);
            Audio.PlaySoundFrontend("LOSER", "HUD_AWARDS");

            switch (wagon.LootType)
            {
                case MysteryLootType.KidnappedHostages:
                    SpawnKidnappedHostagesScenario(sideDrop, wagon.Index);
                    break;
                case MysteryLootType.HiddenSupercar:
                    SpawnHiddenSupercarScenario(sideDrop, wagon.Carriage.Heading, wagon.Index);
                    break;
                case MysteryLootType.MilitaryChopper:
                    SpawnMilitaryChopperScenario(sideDrop, wagon.Carriage.Heading, wagon.Index);
                    break;
                case MysteryLootType.GoldCashVault:
                    SpawnGoldVaultScenario(sideDrop, deckPos, wagon.Index);
                    break;
                case MysteryLootType.TickingBombTrap:
                    SpawnTickingBombScenario(sideDrop, wagon.Index);
                    break;
                case MysteryLootType.GangAmbush:
                    SpawnGangAmbushScenario(sideDrop, wagon.Index);
                    break;
                case MysteryLootType.AnimalTrollSurprise:
                    SpawnAnimalTrollScenario(sideDrop, wagon.Carriage.Heading, wagon.Index);
                    break;
                case MysteryLootType.UndercoverPoliceRaid:
                    SpawnPoliceRaidScenario(sideDrop, wagon.Index);
                    break;
                case MysteryLootType.VipMysteryBox:
                    SpawnVipSurpriseScenario(sideDrop, wagon.Carriage.Heading, wagon.Index);
                    break;
                case MysteryLootType.VipRescue:
                    SpawnVipRescueScenario(sideDrop, wagon.Index);
                    break;
                case MysteryLootType.IllegalArmory:
                    SpawnIllegalArmoryScenario(sideDrop, wagon.Index);
                    break;
                case MysteryLootType.LuckyFireworkParty:
                    SpawnLuckyPartyScenario(sideDrop, wagon.Index);
                    break;
            }
        }

        private Vector3 GetSafeTracksidePosition(Vehicle carriage, float xOffset, float yOffset)
        {
            Vector3 rightPos = carriage.GetOffsetPosition(new Vector3(Math.Abs(xOffset), yOffset, 0.5f));
            Vector3 leftPos = carriage.GetOffsetPosition(new Vector3(-Math.Abs(xOffset), yOffset, 0.5f));
            Vector3 pPos = Game.Player.Character.Position;
            Vector3 chosen = rightPos.DistanceTo(pPos) <= leftPos.DistanceTo(pPos) ? rightPos : leftPos;

            float gz = World.GetGroundHeight(new Vector2(chosen.X, chosen.Y));
            if (gz > -100f && Math.Abs(gz - carriage.Position.Z) < 6.0f)
            {
                chosen.Z = gz + 0.35f;
            }
            else
            {
                chosen.Z = carriage.Position.Z + 0.35f;
            }
            return chosen;
        }

        private void SpawnKidnappedHostagesScenario(Vector3 pos, int wagonIdx)
        {
            ActiveHostageEncounter encounter = new ActiveHostageEncounter();
            int variant = _rng.Next(3); // 0: VIPs+Cartel, 1: Kidnapped Cop+Goons, 2: Tourists+Clowns

            string[] victimModels = variant == 1
                ? new[] { "s_m_y_cop_01", "a_f_y_business_01" }
                : new[] { "a_f_y_business_01", "a_m_y_hipster_01", "a_f_y_tourist_01" };

            int victimCount = 2 + _rng.Next(2);
            for (int i = 0; i < victimCount; i++)
            {
                Vector3 vPos = pos + new Vector3(i * 1.3f - 0.8f, 0f, 0f);
                Ped hostage = SpawnPedSafe(victimModels[i % victimModels.Length], vPos, _rng.Next(360));
                if (hostage != null)
                {
                    hostage.BlockPermanentEvents = true;
                    hostage.Task.HandsUp(120000);
                    encounter.Hostages.Add(hostage);
                }
            }

            string[] kidnapperModels = variant == 2
                ? new[] { "s_m_y_clown_01", "s_m_y_clown_01" }
                : new[] { "g_m_y_mexgoon_01", "g_m_y_lost_01" };

            int badCount = 2 + _rng.Next(2);
            for (int i = 0; i < badCount; i++)
            {
                Vector3 kPos = pos + new Vector3(i * 1.9f - 1.1f, 1.8f, 0f);
                Ped kidnapper = SpawnPedSafe(kidnapperModels[i % kidnapperModels.Length], kPos, 180f);
                if (kidnapper != null)
                {
                    kidnapper.Weapons.Give(i == 0 ? WeaponHash.MicroSMG : WeaponHash.Pistol, 200, true, true);
                    kidnapper.Armor = 60;
                    kidnapper.Task.FightAgainst(Game.Player.Character);
                    Blip kb = kidnapper.AddBlip();
                    kb.Color = BlipColor.Red;
                    kb.Scale = 0.75f;
                    kb.Name = "Kidnapper";
                    _spawnedBlips.Add(kb);
                    encounter.Kidnappers.Add(kidnapper);
                }
            }

            _hostageEncounters.Add(encounter);
            string subTitle = variant == 1 ? "KIDNAPPED POLICE OFFICER!" : (variant == 2 ? "CLOWNS KIDNAPPED TOURISTS!" : "KIDNAPPED VIP HOSTAGES!");
            ShowCenterBanner(
                subTitle,
                "Wagon #" + wagonIdx + ": Save hostages! Interrogate w/ PgUp/PgDn!",
                Color.Red,
                6.0f);
        }

        private void SpawnHiddenSupercarScenario(Vector3 pos, float heading, int wagonIdx)
        {
            List<string> candidates = new List<string>();
            int category = _rng.Next(_customAddonVehicles.Count > 0 ? 4 : 3);
            string categoryLabel;
            if (category == 3 && _customAddonVehicles.Count > 0)
            {
                candidates.AddRange(_customAddonVehicles);
                categoryLabel = "INDIAN SPECIAL RIDE";
            }
            else if (category == 1)
            {
                candidates.AddRange(SuvOffroadPool);
                categoryLabel = "HEAVY SUV / OFFROAD";
            }
            else if (category == 2)
            {
                candidates.AddRange(BikePool);
                categoryLabel = "SUPERBIKE";
            }
            else
            {
                candidates.AddRange(SupercarPool);
                categoryLabel = "SUPERCAR";
            }

            string chosenModel = candidates[_rng.Next(candidates.Count)];
            Vehicle car = SpawnVehicleSafe(chosenModel, pos, heading);
            if (car == null)
            {
                car = SpawnVehicleSafe("t20", pos, heading);
                chosenModel = "t20";
            }

            if (car != null)
            {
                car.IsDriveable = true;
                car.LockStatus = VehicleLockStatus.Unlocked;
                car.AreLightsOn = true;
                car.AlarmTimeLeft = 4000;
                Blip b = car.AddBlip();
                b.Color = BlipColor.Green;
                b.Name = "Train Loot: " + chosenModel.ToUpperInvariant();
                _spawnedBlips.Add(b);
            }

            Audio.PlaySoundFrontend("MEDAL_UP", "HUD_AWARDS");
            ShowCenterBanner(
                "JACKPOT! " + categoryLabel + "!",
                "Wagon #" + wagonIdx + " had a smuggled " + chosenModel.ToUpperInvariant() + "!",
                Color.LimeGreen,
                5.5f);
        }

        private void SpawnMilitaryChopperScenario(Vector3 pos, float heading, int wagonIdx)
        {
            string[] milModels = { "buzzard", "savage", "valkyrie", "insurgent", "halftrack", "apc", "rhino" };
            string chosen = milModels[_rng.Next(milModels.Length)];
            Vehicle mil = SpawnVehicleSafe(chosen, pos + new Vector3(0f, 1.5f, 0.5f), heading);
            if (mil != null)
            {
                mil.LockStatus = VehicleLockStatus.Unlocked;
                Blip b = mil.AddBlip();
                b.Color = BlipColor.Orange;
                b.Name = "Smuggled " + chosen.ToUpperInvariant();
                _spawnedBlips.Add(b);
            }

            int mercCount = 2 + _rng.Next(2);
            for (int i = 0; i < mercCount; i++)
            {
                Ped merc = SpawnPedSafe("s_m_y_blackops_01", pos + new Vector3(i * 1.8f - 1.2f, -2.0f, 0f), 0f);
                if (merc != null)
                {
                    merc.Weapons.Give(WeaponHash.CarbineRifle, 250, true, true);
                    merc.Armor = 100;
                    merc.Task.FightAgainst(Game.Player.Character);
                }
            }

            ShowCenterBanner(
                "MILITARY SMUGGLING!",
                "Wagon #" + wagonIdx + ": Smuggled " + chosen.ToUpperInvariant() + " + Mercs!",
                Color.Orange,
                5.5f);
        }

        private void SpawnGoldVaultScenario(Vector3 pos, Vector3 deckPos, int wagonIdx)
        {
            SpawnPropSafe("prop_cash_crate_01", pos);
            SpawnPropSafe("prop_ld_case_01", deckPos);

            int bagCount = 3 + _rng.Next(4);
            for (int i = 0; i < bagCount; i++)
            {
                Vector3 bagPos = pos + new Vector3((float)(_rng.NextDouble() * 2.5 - 1.25), (float)(_rng.NextDouble() * 2.5 - 1.25), 0.2f);
                World.CreateAmbientPickup(PickupType.MoneyMedBag, bagPos, new Model("prop_money_bag_01"), 5000);
            }

            int guardCount = 1 + _rng.Next(2);
            for (int i = 0; i < guardCount; i++)
            {
                Ped guard = SpawnPedSafe("s_m_m_armoured_01", pos + new Vector3(1.5f + i, 1.0f, 0f), 0f);
                if (guard != null)
                {
                    guard.Weapons.Give(WeaponHash.PumpShotgun, 60, true, true);
                    guard.Task.FightAgainst(Game.Player.Character);
                }
            }

            Audio.PlaySoundFrontend("PICK_UP_MONEY", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            ShowCenterBanner(
                "BLACK MONEY & GOLD VAULT!",
                "Wagon #" + wagonIdx + ": " + bagCount + " Cash Bags inside!",
                Color.Gold,
                5.5f);
        }

        private void SpawnTickingBombScenario(Vector3 pos, int wagonIdx)
        {
            string[] bombProps = { "prop_mil_crate_01", "prop_barrel_exp_01a" };
            Prop crate = SpawnPropSafe(bombProps[_rng.Next(bombProps.Length)], pos);
            float duration = 8.0f + _rng.Next(6);
            _activeBomb = new ActiveBombTrap
            {
                Crate = crate,
                Position = pos,
                TimeLeft = duration,
                NextBeepAt = duration - 1.0f,
                RewardAmount = 15000 + _rng.Next(4) * 5000
            };
            Audio.PlaySoundFrontend("TIMER_STOP", "HUD_MINI_GAME_SOUNDSET");
            ShowCenterBanner(
                "BOMB TRAP IN WAGON #" + wagonIdx + "!",
                "Press [E] within " + duration.ToString("0") + "s to DEFUSE or RUN!",
                Color.Red,
                5.0f);
        }

        private void SpawnGangAmbushScenario(Vector3 pos, int wagonIdx)
        {
            int theme = _rng.Next(5);
            string model;
            string label;
            WeaponHash wep;
            switch (theme)
            {
                case 0:
                    model = "s_m_y_clown_01";
                    label = "KILLER CLOWN SQUAD!";
                    wep = WeaponHash.PumpShotgun;
                    break;
                case 1:
                    model = "s_m_m_movalien_01";
                    label = "ALIEN INVASION WAGON!";
                    wep = WeaponHash.StunGun;
                    break;
                case 2:
                    model = "ig_orleans";
                    label = "BIGFOOT / SASQUATCH ATTACK!";
                    wep = WeaponHash.Nightstick;
                    break;
                case 3:
                    model = "s_m_y_prisoner_01";
                    label = "JAILBREAK PRISONERS!";
                    wep = WeaponHash.Pistol;
                    break;
                default:
                    model = "g_m_y_ballasout_01";
                    label = "CARTEL GANG AMBUSH!";
                    wep = WeaponHash.MicroSMG;
                    break;
            }

            int enemyCount = 3 + _rng.Next(3);
            for (int i = 0; i < enemyCount; i++)
            {
                Ped g = SpawnPedSafe(model, pos + new Vector3((i - 1.5f) * 1.2f, 0.5f, 0f), _rng.Next(360));
                if (g != null)
                {
                    g.Weapons.Give(wep, 180, true, true);
                    g.Task.FightAgainst(Game.Player.Character);
                }
            }
            ShowCenterBanner(
                label,
                "Wagon #" + wagonIdx + " unleashed " + enemyCount + " crazy attackers!",
                Color.OrangeRed,
                5.5f);
        }

        private void SpawnAnimalTrollScenario(Vector3 pos, float heading, int wagonIdx)
        {
            int variant = _rng.Next(4);
            string animal;
            string veh;
            string caption;
            switch (variant)
            {
                case 0:
                    animal = "a_c_cow"; veh = "faggio"; caption = "Only a COW & rusty Faggio inside!";
                    break;
                case 1:
                    animal = "a_c_mtlion"; veh = "caddy"; caption = "Angry Mountain Lion & Golf Cart!";
                    break;
                case 2:
                    animal = "a_c_chop"; veh = "tractor2"; caption = "Chop the Dog & Village Tractor!";
                    break;
                default:
                    animal = "a_c_pug"; veh = "bmx"; caption = "Cute Pug & BMX Cycle Scam!";
                    break;
            }

            Ped pet = SpawnPedSafe(animal, pos + new Vector3(-1.0f, 0f, 0f), heading);
            if (pet != null && animal == "a_c_mtlion") pet.Task.FightAgainst(Game.Player.Character);
            else if (pet != null) pet.Task.WanderAround();

            Vehicle ride = SpawnVehicleSafe(veh, pos + new Vector3(1.2f, 0f, 0f), heading);
            if (ride != null) ride.LockStatus = VehicleLockStatus.Unlocked;

            ShowCenterBanner("LOL! SCAMMED IN WAGON #" + wagonIdx + "!", caption, Color.DeepPink, 5.0f);
        }

        private void SpawnPoliceRaidScenario(Vector3 pos, int wagonIdx)
        {
            for (int i = 0; i < 3; i++)
            {
                Ped swat = SpawnPedSafe("s_m_y_swat_01", pos + new Vector3((i - 1) * 1.5f, 0f, 0f), 0f);
                if (swat != null)
                {
                    swat.Weapons.Give(WeaponHash.CarbineRifle, 200, true, true);
                    swat.Armor = 100;
                    swat.Task.FightAgainst(Game.Player.Character);
                }
            }
            if (!_rpCopImmunity && Game.Player.WantedLevel < 3) Game.Player.WantedLevel = 3;
            ShowCenterBanner(
                "IT'S A STING OPERATION!",
                "Wagon #" + wagonIdx + " had hostile rogue SWAT waiting!",
                Color.DeepSkyBlue,
                5.5f);
        }

        private void SpawnVipSurpriseScenario(Vector3 pos, float heading, int wagonIdx)
        {
            Vehicle kuruma = SpawnVehicleSafe("kuruma2", pos, heading);
            if (kuruma != null)
            {
                kuruma.LockStatus = VehicleLockStatus.Unlocked;
            }
            World.CreateAmbientPickup(PickupType.WeaponSpecialCarbine, pos + new Vector3(0f, -2.0f, 0.3f), new Model("w_ar_specialcarbine"), 120);
            TriggerSkyFirework(pos + new Vector3(0f, 0f, 18f));
            ShowCenterBanner(
                "VIP ARMOURED JACKPOT!",
                "Wagon #" + wagonIdx + ": Armored Kuruma + Special Carbine!",
                Color.Cyan,
                5.5f);
        }

        private void SpawnVipRescueScenario(Vector3 pos, int wagonIdx)
        {
            Ped vip = SpawnPedSafe("ig_bankman", pos, _rng.Next(360));
            bool crookedGuards = _rng.Next(2) == 0;
            if (vip != null)
            {
                vip.BlockPermanentEvents = true;
                vip.Task.HandsUp(30000);
            }

            for (int i = 0; i < 2; i++)
            {
                Ped guard = SpawnPedSafe("s_m_m_highsec_01", pos + new Vector3(i * 2.0f - 1.0f, 1.5f, 0f), 0f);
                if (guard != null && crookedGuards)
                {
                    guard.Weapons.Give(WeaponHash.MicroSMG, 150, true, true);
                    guard.Task.FightAgainst(Game.Player.Character);
                }
                else if (guard != null)
                {
                    PlayHeadGesture(guard, true);
                }
            }

            if (!crookedGuards)
            {
                Game.Player.Money += 35000;
                TriggerSkyFirework(pos + new Vector3(0f, 0f, 20f));
                ShowCenterBanner("VIP THANKED YOU! +$35,000", "Wagon #" + wagonIdx + " had a billionaire VIP!", Color.Gold, 5.5f);
            }
            else
            {
                ShowCenterBanner("ROGUE BODYGUARDS!", "Wagon #" + wagonIdx + ": Protect the VIP & interrogate!", Color.Orange, 5.5f);
            }
        }

        private void SpawnIllegalArmoryScenario(Vector3 pos, int wagonIdx)
        {
            SpawnPropSafe("prop_mil_crate_01", pos);
            PickupType[] weapons = { PickupType.WeaponHeavySniper, PickupType.WeaponMinigun, PickupType.WeaponRPG, PickupType.WeaponSpecialCarbine };
            PickupType picked = weapons[_rng.Next(weapons.Length)];
            World.CreateAmbientPickup(picked, pos + new Vector3(0f, -1.5f, 0.35f), new Model("w_ar_specialcarbine"), 999);

            Ped dealer = SpawnPedSafe("g_m_y_mexgoon_01", pos + new Vector3(1.5f, 1.2f, 0f), 0f);
            if (dealer != null)
            {
                dealer.Weapons.Give(WeaponHash.PumpShotgun, 80, true, true);
                dealer.Task.FightAgainst(Game.Player.Character);
            }

            ShowCenterBanner(
                "ILLEGAL WEAPON ARMORY!",
                "Wagon #" + wagonIdx + ": Grab " + picked.ToString().Replace("Weapon", "") + "!",
                Color.Orange,
                5.5f);
        }

        private void SpawnLuckyPartyScenario(Vector3 pos, int wagonIdx)
        {
            Ped player = Game.Player.Character;
            player.Health = player.MaxHealth;
            player.Armor = 100;
            for (int i = 0; i < 4; i++)
            {
                World.CreateAmbientPickup(PickupType.MoneyPaperBag, pos + new Vector3((i - 1.5f) * 0.9f, 0f, 0.3f), new Model("prop_money_bag_01"), 5000);
            }
            TriggerSkyFirework(pos + new Vector3(-6f, 0f, 18f));
            TriggerSkyFirework(pos + new Vector3(6f, 0f, 20f));
            Audio.PlaySoundFrontend("MISSION_PASS_NOTIFY", "HUD_AWARDS");
            ShowCenterBanner(
                "LUCKY PARTY WAGON #" + wagonIdx + "!",
                "Full Health + Armor + Cash Rain + Fireworks!",
                Color.LimeGreen,
                5.5f);
        }

        private void UpdateBombTrap(float dt)
        {
            if (_activeBomb == null) return;

            _activeBomb.TimeLeft -= dt;
            if (_activeBomb.TimeLeft <= _activeBomb.NextBeepAt && _activeBomb.TimeLeft > 0f)
            {
                Audio.PlaySoundFrontend("CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET");
                _activeBomb.NextBeepAt -= 1.0f;
            }

            if (_activeBomb.TimeLeft <= 0f)
            {
                Vector3 boomPos = _activeBomb.Position;
                if (_activeBomb.Crate != null && _activeBomb.Crate.Exists())
                {
                    _activeBomb.Crate.Delete();
                }
                _activeBomb = null;

                World.AddExplosion(boomPos, ExplosionType.StickyBomb, 8.0f, 1.2f, null, true, false);
                TriggerSlowMo(1.8f);
                ShowCenterBanner("BOOM! WAGON EXPLODED!", "Too slow on the defuse!", Color.Red, 4.5f);
            }
        }

        private void DefuseBomb()
        {
            if (_activeBomb == null) return;
            int reward = _activeBomb.RewardAmount;
            if (_activeBomb.Crate != null && _activeBomb.Crate.Exists())
            {
                _activeBomb.Crate.Delete();
            }
            _activeBomb = null;
            Game.Player.Money += reward;
            Audio.PlaySoundFrontend("MEDAL_UP", "HUD_AWARDS");
            ShowCenterBanner("BOMB DEFUSED! +$" + reward.ToString("N0"), "Hero move right on stream!", Color.LimeGreen, 4.5f);
        }

        private void UpdateHostageEncounters()
        {
            for (int i = _hostageEncounters.Count - 1; i >= 0; i--)
            {
                ActiveHostageEncounter enc = _hostageEncounters[i];
                if (enc.Completed) continue;

                bool anyKidnapperAlive = false;
                foreach (Ped k in enc.Kidnappers)
                {
                    if (k != null && k.Exists() && k.IsAlive)
                    {
                        anyKidnapperAlive = true;
                        break;
                    }
                }

                if (!anyKidnapperAlive)
                {
                    enc.Completed = true;
                    _statHostagesSaved += enc.Hostages.Count;
                    foreach (Ped h in enc.Hostages)
                    {
                        if (h != null && h.Exists() && h.IsAlive)
                        {
                            h.Task.ClearAll();
                            PlayHeadGesture(h, true);
                            h.Task.ReactAndFlee(Game.Player.Character);
                        }
                    }

                    Game.Player.Money += 25000;
                    Audio.PlaySoundFrontend("MISSION_PASS_NOTIFY", "HUD_AWARDS");
                    TriggerSlowMo(2.0f);
                    TriggerSkyFirework(Game.Player.Character.Position + new Vector3(0f, 0f, 22f));
                    ShowCenterBanner("HOSTAGES RESCUED! +$25,000", "All kidnappers neutralized!", Color.LimeGreen, 5.0f);
                    _hostageEncounters.RemoveAt(i);
                }
            }
        }

        private void SpawnTrackRoadblock()
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            Vector3 basePos = (_activeTrain != null && _activeTrain.Exists())
                ? _activeTrain.GetOffsetPosition(new Vector3(0f, 38f, 0f))
                : player.Position + player.ForwardVector * 14f;

            int theme = _rng.Next(4);
            string[] blockCars;
            string label;
            switch (theme)
            {
                case 0:
                    blockCars = new[] { "police3", "police2", "riot", "fbi2" };
                    label = "POLICE NAKA ROADBLOCK!";
                    break;
                case 1:
                    blockCars = new[] { "dump", "phantom", "tanker", "barracks" };
                    label = "MONSTER TRUCK & TANKER BLOCK!";
                    break;
                case 2:
                    blockCars = new[] { "t20", "adder", "zentorno", "scramjet" };
                    label = "50 CRORE SUPERCAR BLOCK!";
                    break;
                default:
                    blockCars = new[] { "bus", "pbus", "tractor2", "taxi" };
                    label = "BUS & TRACTOR CHAOS BLOCK!";
                    break;
            }

            for (int i = 0; i < 4; i++)
            {
                Vector3 spawnPos = basePos + new Vector3((i - 1.5f) * 2.5f, i * 3.8f, 0.4f);
                Vehicle v = SpawnVehicleSafe(blockCars[i % blockCars.Length], spawnPos, player.Heading + 90f);
                if (v != null && theme == 0)
                {
                    v.IsSirenActive = true;
                }
            }

            ShowCenterBanner(label, "Can the train smash through?!", Color.Orange, 4.0f);
        }

        private void TriggerSlowMo(float realSeconds)
        {
            if (!_autoSlowMoEnabled) return;
            _slowMoTimer = realSeconds;
            Game.TimeScale = 0.35f;
        }

        private void UpdateSlowMo(float unscaledDt)
        {
            if (_slowMoTimer <= 0f) return;
            _slowMoTimer -= unscaledDt;
            if (_slowMoTimer <= 0f)
            {
                _slowMoTimer = 0f;
                Game.TimeScale = 1.0f;
            }
        }

        private void ToggleOrConfigureWeaponRainbow(string arg)
        {
            string low = (arg ?? string.Empty).Trim().ToLowerInvariant();
            if (low == "fast")
            {
                _autoWeaponRainbow = true;
                _rainbowSpeedIdx = 2;
                _weaponRainbowInterval = _rainbowSpeedPresets[2];
            }
            else if (low == "slow")
            {
                _autoWeaponRainbow = true;
                _rainbowSpeedIdx = 0;
                _weaponRainbowInterval = _rainbowSpeedPresets[0];
            }
            else if (low == "normal")
            {
                _autoWeaponRainbow = true;
                _rainbowSpeedIdx = 1;
                _weaponRainbowInterval = _rainbowSpeedPresets[1];
            }
            else
            {
                _autoWeaponRainbow = !_autoWeaponRainbow;
            }

            ShowCenterBanner(
                "AUTO WEAPON COLOR: " + (_autoWeaponRainbow ? "ON (" + _rainbowSpeedLabels[_rainbowSpeedIdx] + ")" : "OFF"),
                "Cycles all weapon tints automatically (Mk1 & Mk2)!",
                _autoWeaponRainbow ? Color.Magenta : Color.Silver,
                3.5f);
        }

        private void UpdateAutoWeaponColor(float dt)
        {
            if (!_autoWeaponRainbow) return;

            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            Weapon current = player.Weapons.Current;
            if (current == null || current.Hash == WeaponHash.Unarmed) return;

            if (current.Hash != _lastWeaponHash)
            {
                _lastWeaponHash = current.Hash;
                _weaponTintIndex = 0;
            }

            _weaponRainbowTimer += dt;
            if (_weaponRainbowTimer < _weaponRainbowInterval) return;
            _weaponRainbowTimer = 0f;

            int tintCount = Function.Call<int>(Hash.GET_WEAPON_TINT_COUNT, (uint)current.Hash);
            if (tintCount <= 1) return;

            _weaponTintIndex = (_weaponTintIndex + 1) % tintCount;
            Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, player.Handle, (uint)current.Hash, _weaponTintIndex);
        }

        #endregion

        #region Sky Names, Viewer Polls & Live Bridge Polling

        private void TriggerDemoSkyShoutouts()
        {
            string[] sampleSubs = { "Rahul Gaming", "Aarav OP", "Rohit Sharma YT", "Priya Plays", "Karan Live" };
            string subName = sampleSubs[_rng.Next(sampleSubs.Length)];
            EnqueueSkyShoutout(SkyEventType.Subscribe, subName, "THANKS FOR SUBSCRIBING!");
            EnqueueSkyShoutout(SkyEventType.Like, "Sneha_99", "LIKED THE STREAM!");
        }

        private void PollLiveEvents()
        {
            if (Game.GameTime < _nextFilePollTick) return;
            _nextFilePollTick = Game.GameTime + 250;

            if (string.IsNullOrEmpty(_eventsPath) || !File.Exists(_eventsPath)) return;

            try
            {
                string[] lines = File.ReadAllLines(_eventsPath);
                if (lines.Length <= _lastProcessedEventCount)
                {
                    if (lines.Length < _lastProcessedEventCount)
                    {
                        _lastProcessedEventCount = 0;
                    }
                    return;
                }

                for (int i = _lastProcessedEventCount; i < lines.Length; i++)
                {
                    ProcessLiveEventLine(lines[i]);
                }
                _lastProcessedEventCount = lines.Length;
            }
            catch
            {
                // Bridge may be writing simultaneously; retry next poll
            }
        }

        private void ProcessLiveEventLine(string rawLine)
        {
            if (string.IsNullOrWhiteSpace(rawLine)) return;
            string[] parts = rawLine.Split('|');
            if (parts.Length < 2) return;

            string typeStr = parts[0].Trim().ToUpperInvariant();
            string arg1 = parts[1].Trim();
            string arg2 = parts.Length >= 3 ? parts[2].Trim() : string.Empty;

            if (typeStr == "SUB" || typeStr == "SUBSCRIBE" || typeStr == "FOLLOW")
            {
                EnqueueSkyShoutout(SkyEventType.Subscribe, arg1, string.IsNullOrEmpty(arg2) ? "NEW SUBSCRIBER!" : arg2);
            }
            else if (typeStr == "LIKE")
            {
                EnqueueSkyShoutout(SkyEventType.Like, arg1, string.IsNullOrEmpty(arg2) ? "LIKED THE STREAM!" : arg2);
            }
            else if (typeStr == "SUPERCHAT" || typeStr == "GIFT" || typeStr == "MEMBER")
            {
                EnqueueSkyShoutout(SkyEventType.SuperChat, arg1, string.IsNullOrEmpty(arg2) ? "SUPERCHAT SUPPORT!" : arg2);
                TriggerSkyFirework(Game.Player.Character.Position + new Vector3(0f, 0f, 24f));
            }
            else if (typeStr == "INTERROGATE")
            {
                string mode = arg1.ToUpperInvariant();
                if (mode == "HAAN" || mode == "YES") TriggerInterrogationAnswer(InterrogationResponseType.Haan, arg2);
                else if (mode == "NAHI" || mode == "NO") TriggerInterrogationAnswer(InterrogationResponseType.Nahi, arg2);
                else if (mode == "LIE") TriggerRandomInterrogationTwist();
                else if (mode == "BRIBE") TriggerInterrogationAnswer(InterrogationResponseType.BribeOffer, arg2);
                else if (mode == "SLAP") SlapNearestTarget();
            }
            else if (typeStr == "PUNISH")
            {
                string pMode = arg1.ToUpperInvariant();
                if (pMode == "CUFF") ExecutePunishment(0);
                else if (pMode == "CAR") ExecutePunishment(1);
                else if (pMode == "TRUNK") ExecutePunishment(2);
                else if (pMode == "VAN") ExecutePunishment(3);
                else if (pMode == "TASER") ExecutePunishment(4);
                else if (pMode == "ROOF") ExecutePunishment(5);
                else if (pMode == "SLAP") ExecutePunishment(6);
                else if (pMode == "SPIN") ExecutePunishment(7);
            }
            else if (typeStr == "VOTE_PUNISH")
            {
                string pChoice = arg2.ToUpperInvariant();
                if (pChoice == "CUFF") _punishmentVotes[0]++;
                else if (pChoice == "CAR") _punishmentVotes[1]++;
                else if (pChoice == "TRUNK") _punishmentVotes[2]++;
                else if (pChoice == "VAN") _punishmentVotes[3]++;
                else if (pChoice == "TASER") _punishmentVotes[4]++;
                else if (pChoice == "ROOF") _punishmentVotes[5]++;
                else if (pChoice == "SLAP") _punishmentVotes[6]++;
                else if (pChoice == "SPIN") _punishmentVotes[7]++;
            }
            else if (typeStr == "VOTE_WAGON")
            {
                int wagonNum;
                if (int.TryParse(arg2, out wagonNum) && wagonNum >= 1 && wagonNum <= 14)
                {
                    int cur;
                    _wagonVotes.TryGetValue(wagonNum, out cur);
                    _wagonVotes[wagonNum] = cur + 1;
                    _lastWagonVoter = arg1;
                    Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                }
            }
            else if (typeStr == "VOTE_JUDGE")
            {
                string choice = arg2.ToUpperInvariant();
                if (choice == "HAAN" || choice == "ARREST" || choice == "SLAP" || choice == "YES") _judgeVotesYesOrArrest++;
                else _judgeVotesNoOrFree++;
            }
            else if (typeStr == "COMMAND")
            {
                HandleRemoteCommand(arg2, arg1);
            }
        }

        private void HandleRemoteCommand(string cmd, string actor)
        {
            string upper = cmd.ToUpperInvariant();
            if (upper == "SPAWN_TRAIN") SpawnOrFindInspectionTrain(true);
            else if (upper == "STOP_TRAIN") ToggleTrainStop();
            else if (upper == "ROADBLOCK") SpawnTrackRoadblock();
            else if (upper == "FIREWORK") TriggerSkyFirework(Game.Player.Character.Position + new Vector3(0f, 0f, 22f));
            else if (upper == "CHAOS_SPEED") SetTrainChaosSpeed(42.0f);
            else if (upper == "XRAY_SCAN") StartWagonXrayScan();
            else if (upper == "WEAPON_RAINBOW") ToggleOrConfigureWeaponRainbow(string.Empty);
            else if (upper == "FAKE_CALL") AdvanceFakePhoneCall(actor != "Streamer" ? actor : null);
            else if (upper == "BACKUP_COP") ExecutePoliceBackup(0);
            else if (upper == "BACKUP_SWAT") ExecutePoliceBackup(1);
            else if (upper == "BACKUP_NAKA") ExecutePoliceBackup(2);
            else if (upper == "BACKUP_HELI") ExecutePoliceBackup(3);
            else if (upper == "JAILBREAK")
            {
                Ped suspect = FindInterrogationCandidate();
                if (suspect != null && suspect.Exists())
                {
                    suspect.Detach();
                    suspect.Task.ClearAllImmediately();
                    suspect.Task.ReactAndFlee(Game.Player.Character);
                }
                ShowCenterBanner("CHAT JAILBREAK!", actor + " helped the suspect escape!", Color.Red, 4.0f);
            }
            else if (upper == "SIREN_SCARE")
            {
                Audio.PlaySoundFrontend("TIMER_STOP", "HUD_MINI_GAME_SOUNDSET");
                Ped target = FindInterrogationCandidate();
                if (target != null && target.Exists()) target.Task.HandsUp(12000);
                ShowCenterBanner("CHAT TRIGGERED SIREN!", actor + " scared the suspects!", Color.Cyan, 3.5f);
            }
            else if (upper == "BRIBE_OFFER")
            {
                TriggerInterrogationAnswer(InterrogationResponseType.BribeOffer, null);
            }
            else if (upper == "ADD_WANTED")
            {
                _rpCopImmunity = false;
                if (Game.Player.WantedLevel < 5) Game.Player.WantedLevel++;
                ShowCenterBanner("CHAT CALLED POLICE!", actor + " gave you +1 Wanted Star!", Color.Red, 3.5f);
            }
            else if (upper == "CLEAR_WANTED")
            {
                Game.Player.WantedLevel = 0;
                ShowCenterBanner("CHAT CLEARED COPS!", actor + " saved you from police!", Color.LimeGreen, 3.5f);
            }
            else if (upper == "CASH_RAIN")
            {
                Vector3 pPos = Game.Player.Character.Position;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 drop = pPos + Game.Player.Character.ForwardVector * 2.2f + new Vector3(i - 1, 0f, 0.5f);
                    World.CreateAmbientPickup(PickupType.MoneyPaperBag, drop, new Model("prop_money_bag_01"), 2500);
                }
                TriggerSkyFirework(pPos + new Vector3(0f, 0f, 20f));
                ShowCenterBanner("CHAT CASH RAIN!", actor + " dropped cash bags!", Color.Gold, 3.5f);
            }

            if (upper != "FAKE_CALL")
            {
                EnqueueSkyShoutout(SkyEventType.Command, actor, "TRIGGERED: " + upper);
            }
        }

        private void EnqueueSkyShoutout(SkyEventType type, string viewerName, string subtitle)
        {
            _skyShoutouts.Insert(0, new SkyShoutout
            {
                Type = type,
                ViewerName = viewerName,
                Subtitle = subtitle,
                TimeRemaining = _skyDurationSeconds,
                TotalDuration = _skyDurationSeconds
            });

            if (_skyShoutouts.Count > 3)
            {
                _skyShoutouts.RemoveAt(_skyShoutouts.Count - 1);
            }

            Audio.PlaySoundFrontend(
                type == SkyEventType.Like ? "SELECT" : "MEDAL_UP",
                type == SkyEventType.Like ? "HUD_FRONTEND_DEFAULT_SOUNDSET" : "HUD_AWARDS");

            if (_skyFireworksEnabled && (type == SkyEventType.Subscribe || type == SkyEventType.SuperChat))
            {
                Vector3 camForward = GameplayCamera.Direction;
                camForward.Z = 0f;
                if (camForward.Length() < 0.01f) camForward = Game.Player.Character.ForwardVector;
                camForward.Normalize();
                Vector3 centerFx = Game.Player.Character.Position + camForward * 24f + new Vector3(0f, 0f, 20f);
                TriggerSkyFirework(centerFx);
                TriggerSkyFirework(centerFx + new Vector3(5f, 0f, 2f));
            }
        }

        private void TriggerSkyFirework(Vector3 pos)
        {
            World.AddExplosion(pos, ExplosionType.FireWork, 3.0f, 0.2f, null, true, false);
        }

        private void UpdateAndRenderSkyShoutouts(float dt)
        {
            if (_skyShoutouts.Count == 0) return;

            for (int i = _skyShoutouts.Count - 1; i >= 0; i--)
            {
                _skyShoutouts[i].TimeRemaining -= dt;
                if (_skyShoutouts[i].TimeRemaining <= 0f)
                {
                    _skyShoutouts.RemoveAt(i);
                }
            }
            if (_skyShoutouts.Count == 0) return;

            Vector3 flatDir = GameplayCamera.Direction;
            flatDir.Z = 0f;
            if (flatDir.Length() < 0.01f) flatDir = Game.Player.Character.ForwardVector;
            flatDir.Normalize();

            Vector3 desiredSkyPos = Game.Player.Character.Position + flatDir * _skyDistance + new Vector3(0f, 0f, _skyHeight);
            if (_smoothedSkyPos == Vector3.Zero || _smoothedSkyPos.DistanceTo(desiredSkyPos) > 120f)
            {
                _smoothedSkyPos = desiredSkyPos;
            }
            else
            {
                _smoothedSkyPos = Vector3.Lerp(_smoothedSkyPos, desiredSkyPos, Math.Min(1f, dt * 4.5f));
            }

            for (int i = 0; i < _skyShoutouts.Count; i++)
            {
                SkyShoutout item = _skyShoutouts[i];
                float progress = 1.0f - (item.TimeRemaining / item.TotalDuration);
                float floatLift = progress * 2.2f;
                Vector3 slotPos = _smoothedSkyPos + new Vector3(0f, 0f, (i * 5.2f) + floatLift);

                int alpha = item.TimeRemaining < 1.2f
                    ? (int)ClampFloat((item.TimeRemaining / 1.2f) * 255f, 0f, 255f)
                    : 255;

                Color headerColor;
                string badge;
                if (item.Type == SkyEventType.Subscribe)
                {
                    badge = "* NEW SUBSCRIBER *";
                    headerColor = Color.FromArgb(alpha, 255, 215, 0);
                }
                else if (item.Type == SkyEventType.Like)
                {
                    badge = "<3 STREAM LIKE <3";
                    headerColor = Color.FromArgb(alpha, 255, 95, 175);
                }
                else if (item.Type == SkyEventType.SuperChat)
                {
                    badge = ">> SUPERCHAT <<";
                    headerColor = Color.FromArgb(alpha, 80, 255, 160);
                }
                else
                {
                    badge = "[CHAT TRIGGER]";
                    headerColor = Color.FromArgb(alpha, 120, 220, 255);
                }

                DrawWorldText3D(badge, slotPos + new Vector3(0f, 0f, 1.55f), _skyTextScale * 0.72f, headerColor);
                DrawWorldText3D(item.ViewerName.ToUpperInvariant(), slotPos, _skyTextScale * 1.15f, Color.FromArgb(alpha, 255, 255, 255));
                if (!string.IsNullOrEmpty(item.Subtitle))
                {
                    DrawWorldText3D(item.Subtitle, slotPos - new Vector3(0f, 0f, 1.35f), _skyTextScale * 0.56f, Color.FromArgb(alpha, 230, 240, 255));
                }
            }
        }

        private int GetTopVotedWagon()
        {
            int bestWagon = -1;
            int bestVotes = 0;
            foreach (KeyValuePair<int, int> kv in _wagonVotes)
            {
                if (kv.Value > bestVotes)
                {
                    bestVotes = kv.Value;
                    bestWagon = kv.Key;
                }
            }
            return bestWagon;
        }

        private void RenderViewerPollsAndStats()
        {
            if (_statTrainsChecked > 0 || _statHostagesSaved > 0 || _statInterrogations > 0)
            {
                DrawScreenText(
                    "TRAINS: " + _statTrainsChecked + "  |  SAVED: " + _statHostagesSaved + "  |  CHECKS: " + _statInterrogations,
                    0.50f,
                    0.025f,
                    0.24f,
                    Color.FromArgb(220, 225, 235, 255),
                    4,
                    true);
            }

            int topWagon = GetTopVotedWagon();
            if (topWagon > 0)
            {
                int votes = _wagonVotes[topWagon];
                float w = _verticalSafeMode ? 0.25f : 0.30f;
                Function.Call(Hash.DRAW_RECT, 0.50f, 0.215f, w, 0.036f, 10, 24, 42, 200);
                DrawScreenText(
                    "CHAT VOTE: WAGON #" + topWagon + " (" + votes + " votes) — " + _lastWagonVoter,
                    0.50f,
                    0.203f,
                    0.25f,
                    Color.Cyan,
                    4,
                    true);
            }
        }

        #endregion

        #region Vertical 9:16 Safe-Zone UI, Prompts & Main Menu

        private void ShowCenterBanner(string title, string body, Color color, float seconds)
        {
            _centerBannerTitle = title;
            _centerBannerBody = body;
            _centerBannerColor = color;
            _centerBannerTimer = seconds;
        }

        private void UpdateCenterBanner(float dt)
        {
            if (_centerBannerTimer <= 0f) return;
            _centerBannerTimer -= dt;

            float x = 0.50f;
            float y = 0.135f;
            float w = _verticalSafeMode ? 0.27f : 0.36f;

            Function.Call(Hash.DRAW_RECT, x, y, w, 0.085f, 12, 14, 22, 205);
            Function.Call(Hash.DRAW_RECT, x, y - 0.041f, w, 0.004f, _centerBannerColor.R, _centerBannerColor.G, _centerBannerColor.B, 255);

            DrawScreenText(_centerBannerTitle, x, y - 0.032f, 0.40f, _centerBannerColor, 4, true);
            DrawScreenText(_centerBannerBody, x, y + 0.005f, 0.27f, Color.White, 0, true);
        }

        private void DrawCenterPrompt(string text, Color accent)
        {
            float x = 0.50f;
            float y = 0.80f;
            float w = _verticalSafeMode ? 0.27f : 0.34f;

            Function.Call(Hash.DRAW_RECT, x, y, w, 0.042f, 10, 12, 18, 210);
            Function.Call(Hash.DRAW_RECT, x, y - 0.020f, w, 0.003f, accent.R, accent.G, accent.B, 255);
            DrawScreenText(text, x, y - 0.013f, 0.30f, Color.White, 4, true);
        }

        private void DrawDriverInspectionCard(DriverProfile profile)
        {
            float x = 0.50f;
            float y = 0.61f;
            float w = _verticalSafeMode ? 0.27f : 0.34f;
            bool hasVotes = (_judgeVotesYesOrArrest + _judgeVotesNoOrFree) > 0;
            float h = hasVotes ? 0.205f : 0.175f;

            Color badgeCol = profile.IsSuspicious ? Color.OrangeRed : Color.LimeGreen;
            Function.Call(Hash.DRAW_RECT, x, y, w, h, 12, 14, 22, 228);
            Function.Call(Hash.DRAW_RECT, x, y - (h * 0.5f), w, 0.005f, badgeCol.R, badgeCol.G, badgeCol.B, 255);

            DrawScreenText("DRIVER CHECK: " + profile.Name.ToUpperInvariant(), x, y - 0.075f, 0.35f, Color.Gold, 4, true);
            DrawScreenText(profile.PermitStatus, x, y - 0.045f, 0.37f, badgeCol, 4, true);
            DrawScreenText(profile.Reason, x, y - 0.012f, 0.26f, Color.White, 0, true);
            DrawScreenText("PgUp: HAAN  |  PgDn: NAHI  |  P: Punish Menu", x, y + 0.018f, 0.24f, Color.Yellow, 0, true);
            DrawScreenText("[1] CLEAR   [2] FINE + SLAP   [3] ARREST", x, y + 0.044f, 0.29f, Color.Cyan, 4, true);

            if (hasVotes)
            {
                DrawScreenText(
                    "CHAT POLL: ARREST/HAAN (" + _judgeVotesYesOrArrest + ") vs FREE/NAHI (" + _judgeVotesNoOrFree + ")",
                    x,
                    y + 0.072f,
                    0.24f,
                    Color.LightGreen,
                    4,
                    true);
            }
        }

        private void DrawVerticalCropGuides()
        {
            Function.Call(Hash.DRAW_RECT, 0.3418f, 0.5f, 0.002f, 1.0f, 0, 255, 255, 160);
            Function.Call(Hash.DRAW_RECT, 0.6582f, 0.5f, 0.002f, 1.0f, 0, 255, 255, 160);
            DrawScreenText("9:16 VERTICAL SAFE ZONE", 0.50f, 0.006f, 0.26f, Color.Cyan, 4, true);
        }

        private void HandleMenuInput(Keys key)
        {
            const int menuItemCount = 17;

            if (key == Keys.Up || key == Keys.NumPad8)
            {
                _menuIndex = (_menuIndex - 1 + menuItemCount) % menuItemCount;
                Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            }
            else if (key == Keys.Down || key == Keys.NumPad2)
            {
                _menuIndex = (_menuIndex + 1) % menuItemCount;
                Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            }
            else if (key == Keys.Left || key == Keys.NumPad4)
            {
                if (_menuIndex == 5) _crossingIndex = (_crossingIndex - 1 + _crossings.Count) % _crossings.Count;
                else if (_menuIndex == 6)
                {
                    _variationPresetIndex = (_variationPresetIndex - 1 + _variationPresets.Length) % _variationPresets.Length;
                    _trainVariation = _variationPresets[_variationPresetIndex];
                }
                else if (_menuIndex == 7)
                {
                    int t = ((int)_trainTheme - 1 + _themeLabels.Length) % _themeLabels.Length;
                    _trainTheme = (TrainThemePreset)t;
                }
                else if (_menuIndex == 12)
                {
                    _rainbowSpeedIdx = (_rainbowSpeedIdx - 1 + _rainbowSpeedPresets.Length) % _rainbowSpeedPresets.Length;
                    _weaponRainbowInterval = _rainbowSpeedPresets[_rainbowSpeedIdx];
                }
                Audio.PlaySoundFrontend("NAV_LEFT_RIGHT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            }
            else if (key == Keys.Right || key == Keys.NumPad6)
            {
                if (_menuIndex == 5) _crossingIndex = (_crossingIndex + 1) % _crossings.Count;
                else if (_menuIndex == 6)
                {
                    _variationPresetIndex = (_variationPresetIndex + 1) % _variationPresets.Length;
                    _trainVariation = _variationPresets[_variationPresetIndex];
                }
                else if (_menuIndex == 7)
                {
                    int t = ((int)_trainTheme + 1) % _themeLabels.Length;
                    _trainTheme = (TrainThemePreset)t;
                }
                else if (_menuIndex == 12)
                {
                    _rainbowSpeedIdx = (_rainbowSpeedIdx + 1) % _rainbowSpeedPresets.Length;
                    _weaponRainbowInterval = _rainbowSpeedPresets[_rainbowSpeedIdx];
                }
                Audio.PlaySoundFrontend("NAV_LEFT_RIGHT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            }
            else if (key == Keys.Back || key == Keys.Escape)
            {
                _menuOpen = false;
                Audio.PlaySoundFrontend("BACK", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            }
            else if (key == Keys.Enter || key == Keys.NumPad5)
            {
                ExecuteMenuItem(_menuIndex);
            }
        }

        private void ExecuteMenuItem(int idx)
        {
            Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            switch (idx)
            {
                case 0:
                    SpawnOrFindInspectionTrain(true);
                    _menuOpen = false;
                    break;
                case 1:
                    ToggleTrainStop();
                    break;
                case 2:
                    SetTrainChaosSpeed(42.0f);
                    break;
                case 3:
                    SpawnTrackRoadblock();
                    break;
                case 4:
                    StartWagonXrayScan();
                    _menuOpen = false;
                    break;
                case 5:
                    CrossingPreset preset = _crossings[_crossingIndex];
                    Game.Player.Character.Position = preset.Position;
                    Game.Player.Character.Heading = preset.Heading;
                    ShowCenterBanner("TELEPORTED!", preset.Name + " — press F6 to spawn train!", Color.Cyan, 4.0f);
                    _menuOpen = false;
                    break;
                case 6:
                    _trainVariation = _variationPresets[_variationPresetIndex];
                    SpawnOrFindInspectionTrain(true);
                    _menuOpen = false;
                    break;
                case 7:
                    int nextT = ((int)_trainTheme + 1) % _themeLabels.Length;
                    _trainTheme = (TrainThemePreset)nextT;
                    break;
                case 8:
                    _menuOpen = false;
                    OpenPicker(PickerMode.Punishment);
                    break;
                case 9:
                    _menuOpen = false;
                    OpenPicker(PickerMode.PoliceBackup);
                    break;
                case 10:
                    _menuOpen = false;
                    AdvanceFakePhoneCall(null);
                    break;
                case 11:
                    _autoSlowMoEnabled = !_autoSlowMoEnabled;
                    break;
                case 12:
                    _autoWeaponRainbow = !_autoWeaponRainbow;
                    break;
                case 13:
                    EnqueueSkyShoutout(SkyEventType.Subscribe, "ViralViewer_" + _rng.Next(10, 99), "THANKS FOR SUBSCRIBING!");
                    break;
                case 14:
                    EnqueueSkyShoutout(SkyEventType.Like, "StreamFan_" + _rng.Next(10, 99), "LIKED THE STREAM!");
                    break;
                case 15:
                    _verticalSafeMode = !_verticalSafeMode;
                    _showVerticalCropGuides = _verticalSafeMode;
                    break;
                case 16:
                    CleanupAllEntities(true);
                    _menuOpen = false;
                    break;
            }
        }

        private void DrawCustomMenu()
        {
            float x = _verticalSafeMode ? 0.50f : 0.14f;
            float w = _verticalSafeMode ? 0.27f : 0.24f;
            float startY = 0.20f;

            Function.Call(Hash.DRAW_RECT, x, startY - 0.042f, w, 0.056f, 190, 28, 36, 240);
            DrawScreenText("TRAIN CHECKING VIRAL", x, startY - 0.062f, 0.42f, Color.White, 4, true);
            DrawScreenText("9:16 MENU [F7] | /: Cmd Box", x, startY - 0.034f, 0.23f, Color.Gold, 0, true);

            string[] labels =
            {
                "Spawn Mystery Train [F6]",
                _trainStopped ? "Resume Train [J]" : "Stop / Freeze Train [J]",
                "Turbo Chaos Speed (42)",
                "Spawn Random Roadblock [K]",
                "X-Ray Scan Nearest Wagon [X]",
                "< TP: " + _crossings[_crossingIndex].Name + " >",
                "< Layout: " + _variationLabels[_variationPresetIndex] + " >",
                "< Theme: " + _themeLabels[(int)_trainTheme] + " >",
                "Open Punishment Picker [P]",
                "Open Police Backup Picker [B]",
                "Trigger Fake Phone Call [U]",
                "Auto Slow-Mo Clips: " + (_autoSlowMoEnabled ? "ON" : "OFF"),
                "< Auto Weapon Color: " + (_autoWeaponRainbow ? _rainbowSpeedLabels[_rainbowSpeedIdx] : "OFF") + " >",
                "Test Sky SUBSCRIBER [F9]",
                "Test Sky LIKE Name",
                "Vertical 9:16 Guides: " + (_showVerticalCropGuides ? "ON" : "OFF"),
                "Cleanup All Spawned Loot"
            };

            float rowH = 0.031f;
            for (int i = 0; i < labels.Length; i++)
            {
                float cy = startY + (i * rowH);
                bool selected = (i == _menuIndex);
                if (selected)
                {
                    Function.Call(Hash.DRAW_RECT, x, cy, w, rowH, 245, 245, 245, 235);
                    DrawScreenText(labels[i], x - (w * 0.45f), cy - 0.010f, 0.26f, Color.Black, 0, false);
                }
                else
                {
                    Function.Call(Hash.DRAW_RECT, x, cy, w, rowH, 16, 18, 26, 210);
                    DrawScreenText(labels[i], x - (w * 0.45f), cy - 0.010f, 0.26f, Color.White, 0, false);
                }
            }
        }

        #endregion

        #region Entity & Drawing Helpers

        private void TrackEntity(Entity ent)
        {
            if (ent != null && ent.Exists())
            {
                _spawnedEntities.Add(ent);
            }
        }

        private Ped SpawnPedSafe(string modelName, Vector3 pos, float heading)
        {
            Model m = new Model(modelName);
            if (!m.IsValid) return null;
            m.Request(800);
            if (!m.IsLoaded) return null;

            Ped p = World.CreatePed(m, pos, heading);
            m.MarkAsNoLongerNeeded();
            TrackEntity(p);
            return p;
        }

        private Vehicle SpawnVehicleSafe(string modelName, Vector3 pos, float heading)
        {
            Model m = new Model(modelName);
            if (!m.IsValid) return null;
            m.Request(1000);
            if (!m.IsLoaded) return null;

            Vehicle v = World.CreateVehicle(m, pos, heading);
            m.MarkAsNoLongerNeeded();
            TrackEntity(v);
            return v;
        }

        private Prop SpawnPropSafe(string modelName, Vector3 pos)
        {
            Model m = new Model(modelName);
            if (!m.IsValid) return null;
            m.Request(800);
            if (!m.IsLoaded) return null;

            Prop prop = World.CreateProp(m, pos, true, true);
            m.MarkAsNoLongerNeeded();
            TrackEntity(prop);
            return prop;
        }

        private void CleanupTrainOnly()
        {
            foreach (Blip b in _spawnedBlips)
            {
                if (b != null && b.Exists()) b.Delete();
            }
            _spawnedBlips.Clear();

            if (_activeTrain != null && _activeTrain.Exists())
            {
                Function.Call(Hash.DELETE_ALL_TRAINS);
            }
            _activeTrain = null;
            _wagons.Clear();
            _wagonVotes.Clear();
            _activeScan = null;
            _driverAwaitingVerdict = false;
            _driverCheckedOnThisTrain = false;
            _trainCompletionAwarded = false;
        }

        private void CleanupAllEntities(bool showBanner)
        {
            CleanupTrainOnly();
            DismissHelperPolice();
            _activeTransport = null;
            _activeBomb = null;
            _activeBubble = null;
            _interrogationTarget = null;
            _hostageEncounters.Clear();

            foreach (Entity e in _spawnedEntities)
            {
                if (e != null && e.Exists())
                {
                    e.Delete();
                }
            }
            _spawnedEntities.Clear();

            if (showBanner)
            {
                ShowCenterBanner("CLEANUP COMPLETE", "All mod trains, loot & peds cleared.", Color.Cyan, 3.0f);
            }
        }

        private static void DrawScreenText(string text, float x, float y, float scale, Color color, int font, bool centered)
        {
            Function.Call(Hash.SET_TEXT_FONT, font);
            Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
            Function.Call(Hash.SET_TEXT_COLOUR, (int)color.R, (int)color.G, (int)color.B, (int)color.A);
            Function.Call(Hash.SET_TEXT_CENTRE, centered);
            Function.Call(Hash.SET_TEXT_OUTLINE);
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
        }

        private static void DrawWorldText3D(string text, Vector3 worldPos, float scale, Color color)
        {
            Function.Call(Hash.SET_DRAW_ORIGIN, worldPos.X, worldPos.Y, worldPos.Z, 0);
            Function.Call(Hash.SET_TEXT_FONT, 4);
            Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
            Function.Call(Hash.SET_TEXT_COLOUR, (int)color.R, (int)color.G, (int)color.B, (int)color.A);
            Function.Call(Hash.SET_TEXT_CENTRE, true);
            Function.Call(Hash.SET_TEXT_OUTLINE);
            Function.Call(Hash.SET_TEXT_DROP_SHADOW);
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, 0.0f, 0.0f);
            Function.Call(Hash.CLEAR_DRAW_ORIGIN);
        }

        #endregion
    }
}
