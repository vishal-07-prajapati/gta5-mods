# GTA V Viral "Train Checking" Vertical Stream Setup

A complete GTA V Story Mode mod + live-stream interactive bridge designed for **9:16 Vertical Streaming** (YouTube Shorts Live, Instagram Reels Live, TikTok Live) on **both GTA V Legacy and GTA V Enhanced**.

Everything inside the same script includes **multiple randomized variants and selectable modes** so every train check, driver stop, interrogation, roadblock, phone call, and punishment plays out differently on every stream.

---

## 1. Project Files & Installation

| File | Purpose |
|---|---|
| `dist/scripts/TrainCheckingViral.dll` | Compiled ScriptHookVDotNet v3 mod (no `NativeUI.dll` conflicts; works alongside Menyoo & NativeUI) |
| `dist/scripts/TrainCheckingConfig.ini` | Hotkeys, vertical safe-zone toggles, sky text settings, weapon rainbow & custom Indian addon vehicle names |
| `dist/scripts/TrainCheckingEvents.txt` | Event queue read by GTA V for sky names, remote Haan/Nahi answers, calls, and chat votes |
| `dist/scripts/TrainCheckingSounds/` | Drop your downloaded/recorded **human voice clips** (`haan_*.mp3/.wav`, `naa_*.mp3`, `nahi_*.mp3`, `slap_*.mp3`) here; if empty, uses GTA V's real human NPC voice (`GENERIC_YES` / `GENERIC_NO`) with zero music/beeps |
| `src/TrainCheckingViral.3.cs` | Full C# source code (can be used instead of the `.dll` if you prefer loose `.3.cs` script loading) |
| `bridge/live_bridge.py` & `StartLiveBridge.bat` | Local web dashboard + YouTube Live / Streamer.bot / TikFinity webhook bridge (`http://127.0.0.1:8765`) |

### Install on GTA V Legacy
1. Make sure your GTA V Legacy folder already has `ScriptHookV.dll` + `dinput8.dll` and `ScriptHookVDotNet.asi` + `ScriptHookVDotNet3.dll` (v3.6+).
2. Copy everything inside `dist\scripts\` (`TrainCheckingViral.dll`, `TrainCheckingConfig.ini`, `TrainCheckingEvents.txt`, and `TrainCheckingSounds\`) into `<Your GTA V Legacy Folder>\scripts\`.

### Install on GTA V Enhanced (2025/2026 PC Edition)
1. Make sure your GTA V Enhanced folder uses **ScriptHookV (Enhanced build)** and **ScriptHookVDotNet Enhanced (SHVDNE)** (`ScriptHookVDotNet.asi` + `ScriptHookVDotNet3.dll` + `MinHook.x64.dll`), plus `.NET Framework 4.8` and VC++ 2019 x64 Redistributable.
2. Copy everything inside `dist\scripts\` (including `TrainCheckingSounds\`) into `<Your GTA V Enhanced Folder>\scripts\`.

> **Important:** Copy **either** `TrainCheckingViral.dll` **or** `src\TrainCheckingViral.3.cs` into `scripts\` — never both at once, or the script loads twice.

---

## 2. Core Hotkeys (No NumPad Required)

All defaults avoid clashing with **Menyoo (`F8`)** and **SHVDN Console (`F4`)**, and can be remapped in `TrainCheckingConfig.ini`.

| Key | Action |
|---|---|
| **`/`** | **Open Quick Keyword Command Box** (type short keywords like `spin`, `cuff`, `van`, `roof`, `naka`, `mode chaos`, `call dig`) |
| `F7` | Open / Close **9:16 Vertical-Safe Main Menu** (includes Theme, Layout & Crossing selectors) |
| `F6` | Spawn a fresh **Mystery Inspection Freight Train** on the nearest track |
| `J` | **Stop / Freeze** train at checkpoint (press again to resume) |
| `X` | **X-Ray Scan** nearest unchecked wagon (2.6s suspense scan before opening!) |
| `E` | **Check Driver** at Locomotive, **Bust Open Wagon**, or **Defuse Bomb** |
| `P` | Open **On-Screen Punishment Picker** (8 options including Spin Wheel!) |
| `B` | Open **On-Screen Police Backup Picker** (Partner, SWAT, Naka, Chopper, Cop Immunity) |
| `U` | **Fake Phone Call** (Incoming ringtone + rotating caller script -> Answer with phone in hand -> End Call) |
| `PageUp` | **HAAN!** — NPC faces you, varies YES nod gestures, **speaks + plays Haan chime/custom sound**, and shows Hinglish reply |
| `PageDown` | **NAHI!** — NPC faces you, varies NO head-shake/shrug gestures, **speaks + plays Naa buzzer/custom sound**, and shows Hinglish reply |
| `Insert` | **Random Interrogation Twist** — Rolls Truth, Lie Detected, Bribe Offer, or Suspect Fleeing! |
| `Delete` | **Thappad / Ragdoll Slap** nearest suspect (with Slow-Mo!) |
| `K` | Spawn a **Random Track Roadblock** (4 rotating themes: Police Naka, Monster Tankers, 50Cr Supercars, Bus & Tractor!) |
| `F9` | Offline test: trigger a **Sky Subscriber + Sky Like** banner + double firework |
| `F10` | Toggle **9:16 Vertical Safe-Zone Framing Lines** for OBS setup |

---

## 3. Quick Command Box (`/`) — Short Keywords

Press **`/`** (game controls pause safely while typing; press `Tab` to autocomplete, `Enter` to run, `Esc` to cancel):

| Keyword | What it does |
|---|---|
| `train` / `stop` / `turbo` | Spawn train / freeze train / set chaos speed 42 |
| `mode random|kidnap|cars|chaos|funny` | Switch Train Loot Theme so every train matches your stream mood! |
| `scan` / `block` | Run X-Ray scanner on nearest wagon / spawn random themed roadblock |
| `tp sandy` / `tp mesa` / `tp paleto` / `tp yard` | Teleport directly to a railway crossing |
| `punish` / `spin` | Open Punishment Picker / spin **Random Mystery Saza** immediately |
| `cuff` / `car` / `trunk` / `van` | Kneel & Cuff / Load Police Car / Stuff Trunk / Call Jail Van (`policet`) |
| `taser` / `roof` / `slap` | Taser shock / throw suspect onto **Train Roof** / ragdoll slap |
| `backup` / `cop` / `swat` / `naka` / `heli` | Open Police Picker / Partner / SWAT / Naka Checkpoint / Police Chopper |
| `imm` / `dismiss` | Toggle RP Cop Immunity (cops ignore your raid shots) / dismiss backup |
| `call` / `call DIG Sahab` | Trigger Fake Incoming Call with rotating dramatic caller lines |
| `haan <text>` / `nahi <text>` | Make nearest NPC nod YES or shake NO with custom Hinglish text |
| `lie` / `bribe` / `slow` | Random Interrogation Twist / Bribe Offer / 2.5s Slow-Mo clip mode |
| `rainbow` / `tint` / `tint fast` | Toggle **Auto Weapon Color Change** (cycles all Mk1 & Mk2 weapon tints; `slow`, `normal`, or `fast`) |
| `sub <name>` / `like <name>` | Display viewer name in the sky + fireworks |
| `clean` | Remove all spawned trains, loot, helper cops & peds |

---

## 4. Varied Outcomes Every Time (12 Scenarios + Sub-Variants)

### Train Themes (`F7` Menu or `/mode <theme>`)
Switch anytime between **All Random**, **Kidnap & Rescue Focus**, **Supercars & Gold Focus**, **Chaos & Monsters Focus**, or **Funny & Troll Focus**.

### 12 Wagon Scenarios (Each with Randomized Variants!)
1. **Kidnapped Hostages (3 Sub-Variants)** — VIPs + Cartel kidnappers, **Kidnapped Police Officer**, or **Clowns holding Tourists** (`+$25,000` + sky firework on rescue).
2. **Hidden Ride Jackpot (4 Pools)** — Supercars (`t20`, `zentorno`, `adder`, `scramjet`, `vigilante`, `krieger`), Heavy SUVs (`dubsta2`, `kamacho`, `insurgent`, `nightshark`), Superbikes (`bati`, `oppressor`, `shotaro`), plus your `CustomAddonVehicles=` from `TrainCheckingConfig.ini` (e.g., `thar,scorpio,fortuner`).
3. **Military Smuggling** — Randomly spawns `buzzard`, `savage`, `valkyrie`, `insurgent`, `halftrack`, `apc`, or `rhino` + mercenaries.
4. **Gold & Black Money Vault** — Randomized 3–6 cash bags + crates + armored guards.
5. **Ticking Bomb Trap** — Randomized 8s–13s countdown (`[E]` to defuse for `$15k–$30k`).
6. **Crazy Ambush (5 Enemy Squads)** — Randomly spawns **Killer Clowns**, **Aliens (`s_m_m_movalien_01`)**, **Bigfoot/Sasquatch (`ig_orleans`)**, **Prison Escapees**, or **Cartel Gangsters**.
7. **Funny Troll Scam (4 Variants)** — **Cow + Faggio**, **Mountain Lion + Golf Cart**, **Chop + Tractor**, or **Pug + BMX**.
8. **Undercover SWAT Sting** — Rogue SWAT team waiting inside.
9. **VIP Armored Kuruma + Weapon Drop** — Armored Kuruma + Special Carbine.
10. **VIP Rescue / Billionaire** — Randomly either grateful VIP (`+$35,000`!) or rogue bodyguards.
11. **Illegal Gun Armory** — Random **Heavy Sniper**, **Minigun**, **RPG**, or **Special Carbine** pickup + gunrunners.
12. **Lucky Party Wagon** — Full Health & Armor + Cash Rain + Double Sky Fireworks!

### 8 Driver Personas & Reactions
Checking the locomotive driver (`E`) varies both paperwork (`Valid`, `Expired`, `Drunk`, `Escaped Prisoner`, `Armed Smuggler`, `Minister VIP Pass`, `Bribe King`, `Nervous Rookie`) and behavior (surrenders, flees on foot, shoots, or begs with a bribe!).

### On-Screen Punishment Picker (`P`) — 8 Choices
1. Kneel & Handcuff Pose
2. Put Inside Police Car
3. Stuff Inside Car Trunk
4. Call Jail Transport Van (`policet`)
5. Taser Shock!
6. Throw on Train Roof! (*"Train ke chhat pe bhejo!"*)
7. Heavy Challan + Thappad (Slap)
8. **RANDOM MYSTERY SAZA! (Spin Wheel)**

---

## 5. Live Stream Sky Names & Viewer Chat Integration

1. Double-click `bridge\StartLiveBridge.bat` to open **`http://127.0.0.1:8765`**.
2. Set the full path to `TrainCheckingEvents.txt` inside your GTA V `scripts\` folder and click **Save Settings**.
3. **Sky Names**:
   - **YouTube Live Auto-Watcher**: Paste Live URL/ID + YouTube Data API v3 Key for SuperChats, New Memberships, Total Like milestones, and chat commands.
   - **Streamer.bot**: Send GET/POST to `http://127.0.0.1:8765/api/event?type=sub&name=%user%` for Public Subscribers.
   - **TikFinity (TikTok Live)**: Send webhooks to `http://127.0.0.1:8765/api/event?type=like&name={nickname}`.

### Viewer YouTube Chat Commands
- **Wagon Vote**: `!1` .. `!9` or `!wagon 3` (cyan **`CHAT PICK!`** marker)
- **Punishment Vote**: `!cuff`, `!car`, `!trunk`, `!van`, `!taser`, `!roof`, `!slap`, `!spin`
- **Verdict Poll**: `!haan`, `!nahi`, `!arrest`, `!free`
- **Sky Shoutouts**: `!like`, `!sub` (18s cooldown per user)
- **Chaos & Helper Commands** (toggleable in dashboard): `!backup`, `!jailbreak`, `!scan`, `!rainbow`, `!siren`, `!bribe`, `!wanted`, `!clearcops`, `!money`, `!roadblock`, `!train`, `!firework`

---

## 6. OBS Studio 9:16 Vertical Framing

1. Set OBS **Settings -> Video** Canvas & Output to **`1080x1920`** (or use **Aitum Vertical** plugin alongside `1920x1080`).
2. Add **Game Capture** (GTA V), **Transform -> Fit to Height**, and center-crop the middle 9:16 slice.
3. Press **`F10`** in-game to verify everything sits inside the cyan phone lines, then press **`F10`** again to hide lines before going live.
