"""
GTA V Viral Train Checking - Live Stream Sky, Interrogation, Police & Viewer Poll Bridge
Zero external dependencies (Python 3 standard library only).

Connects YouTube Live, Streamer.bot, TikFinity, or a moderator/phone dashboard
to GTA V's scripts\\TrainCheckingEvents.txt.
"""

import argparse
from collections import deque
from datetime import datetime
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
import re
import threading
import time
import urllib.error
import urllib.parse
import urllib.request

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
DEFAULT_CONFIG_PATH = os.path.join(BASE_DIR, "bridge_config.json")
DEFAULT_EVENTS_PATH = os.path.abspath(os.path.join(BASE_DIR, "..", "dist", "scripts", "TrainCheckingEvents.txt"))


def load_config(config_path):
    cfg = {
        "port": 8765,
        "events_file": DEFAULT_EVENTS_PATH,
        "youtube_api_key": "",
        "youtube_video_id": "",
        "enable_like_counter": True,
        "enable_chat_commands": True,
        "enable_viewer_chaos": True,
    }
    if os.path.exists(config_path):
        try:
            with open(config_path, "r", encoding="utf-8") as f:
                loaded = json.load(f)
            cfg.update(loaded)
        except Exception:
            pass
    return cfg


def save_config(config_path, cfg):
    with open(config_path, "w", encoding="utf-8") as f:
        json.dump(cfg, f, indent=2)


def sanitize_field(value, max_len=56):
    clean = re.sub(r"[\r\n|]+", " ", str(value or "")).strip()
    return clean[:max_len]


def extract_video_id(raw):
    raw = (raw or "").strip()
    if not raw:
        return ""
    patterns = [
        r"[?&]v=([A-Za-z0-9_-]{11})",
        r"youtu\.be/([A-Za-z0-9_-]{11})",
        r"youtube\.com/live/([A-Za-z0-9_-]{11})",
        r"^([A-Za-z0-9_-]{11})$",
    ]
    for pat in patterns:
        m = re.search(pat, raw)
        if m:
            return m.group(1)
    return raw


class BridgeState:
    def __init__(self, config_path, cfg):
        self.config_path = config_path
        self.cfg = cfg
        self.lock = threading.Lock()
        self.history = deque(maxlen=40)
        self.yt_running = False
        self.yt_status = "Idle"
        self.yt_last_likes = None
        self.yt_thread = None

    def append_event(self, ev_type, name, message=""):
        ev_type = sanitize_field(ev_type, 20).upper() or "LIKE"
        name = sanitize_field(name, 36) or "Viewer"
        message = sanitize_field(message, 64)

        line = f"{ev_type}|{name}|{message}\n"
        events_file = self.cfg.get("events_file") or DEFAULT_EVENTS_PATH

        with self.lock:
            parent = os.path.dirname(os.path.abspath(events_file))
            if parent and not os.path.exists(parent):
                os.makedirs(parent, exist_ok=True)
            with open(events_file, "a", encoding="utf-8") as f:
                f.write(line)

            entry = {
                "time": datetime.now().strftime("%H:%M:%S"),
                "type": ev_type,
                "name": name,
                "message": message,
            }
            self.history.appendleft(entry)
            return entry

    def clear_events_file(self):
        events_file = self.cfg.get("events_file") or DEFAULT_EVENTS_PATH
        with self.lock:
            parent = os.path.dirname(os.path.abspath(events_file))
            if parent and not os.path.exists(parent):
                os.makedirs(parent, exist_ok=True)
            with open(events_file, "w", encoding="utf-8") as f:
                f.write("")

    def start_youtube_watcher(self):
        with self.lock:
            if self.yt_running:
                return
            self.yt_running = True
            self.yt_last_likes = None
            self.yt_status = "Connecting to YouTube..."
            self.yt_thread = threading.Thread(target=self._youtube_loop, daemon=True)
            self.yt_thread.start()

    def stop_youtube_watcher(self):
        with self.lock:
            self.yt_running = False
            self.yt_status = "Stopped"

    def _youtube_get_json(self, url):
        req = urllib.request.Request(url, headers={"User-Agent": "GTA5TrainCheckingBridge/1.2"})
        with urllib.request.urlopen(req, timeout=10) as resp:
            return json.loads(resp.read().decode("utf-8"))

    def _handle_chat_command(self, author, author_id, text, now, user_cooldowns):
        cmd = text.split()[0].lower()

        # Wagon votes (!1 .. !9 or !wagon 3)
        m_wagon = re.match(r"^!([1-9])$", cmd)
        if m_wagon:
            self.append_event("VOTE_WAGON", author, m_wagon.group(1))
            return

        if cmd == "!wagon":
            parts = text.split()
            if len(parts) >= 2 and parts[1].isdigit() and 1 <= int(parts[1]) <= 14:
                self.append_event("VOTE_WAGON", author, parts[1])
            return

        # Punishment votes (!cuff, !car, !trunk, !van, !taser, !roof, !slap, !spin)
        if cmd in ("!cuff", "!car", "!trunk", "!van", "!taser", "!roof", "!slap", "!spin"):
            self.append_event("VOTE_PUNISH", author, cmd.lstrip("!").upper())
            return

        # Judge / Interrogation votes (!haan, !nahi, !arrest, !free)
        if cmd in ("!haan", "!yes", "!arrest", "!jail", "!nahi", "!no", "!free"):
            self.append_event("VOTE_JUDGE", author, cmd.lstrip("!").upper())
            return

        # Cooldown-protected sky & chaos commands
        last_cd = user_cooldowns.get(author_id, 0.0)
        if now - last_cd < 18.0:
            return

        if cmd == "!like":
            user_cooldowns[author_id] = now
            self.append_event("LIKE", author, "LIKED THE STREAM!")
        elif cmd == "!sub":
            user_cooldowns[author_id] = now
            self.append_event("SUB", author, "SUBSCRIBED!")
        elif self.cfg.get("enable_viewer_chaos", True):
            chaos_map = {
                "!roadblock": "ROADBLOCK",
                "!train": "SPAWN_TRAIN",
                "!firework": "FIREWORK",
                "!siren": "SIREN_SCARE",
                "!bribe": "BRIBE_OFFER",
                "!wanted": "ADD_WANTED",
                "!clearcops": "CLEAR_WANTED",
                "!money": "CASH_RAIN",
                "!backup": "BACKUP_COP",
                "!jailbreak": "JAILBREAK",
                "!scan": "XRAY_SCAN",
                "!rainbow": "WEAPON_RAINBOW",
            }
            if cmd in chaos_map:
                user_cooldowns[author_id] = now
                self.append_event("COMMAND", author, chaos_map[cmd])

    def _youtube_loop(self):
        api_key = (self.cfg.get("youtube_api_key") or "").strip()
        video_id = extract_video_id(self.cfg.get("youtube_video_id") or "")
        if not api_key or not video_id:
            with self.lock:
                self.yt_status = "Missing YouTube API key or Video ID"
                self.yt_running = False
            return

        live_chat_id = None
        next_page_token = None
        seen_ids = deque(maxlen=400)
        user_cooldowns = {}
        last_stats_poll = 0.0

        try:
            meta_url = (
                "https://www.googleapis.com/youtube/v3/videos?"
                + urllib.parse.urlencode(
                    {
                        "part": "liveStreamingDetails,statistics",
                        "id": video_id,
                        "key": api_key,
                    }
                )
            )
            meta = self._youtube_get_json(meta_url)
            items = meta.get("items") or []
            if not items:
                with self.lock:
                    self.yt_status = f"Video {video_id} not found"
                    self.yt_running = False
                return

            details = items[0].get("liveStreamingDetails") or {}
            stats = items[0].get("statistics") or {}
            live_chat_id = details.get("activeLiveChatId")
            if "likeCount" in stats:
                self.yt_last_likes = int(stats["likeCount"])

            with self.lock:
                self.yt_status = f"Watching {video_id} (Likes={self.yt_last_likes}, Chat={'ON' if live_chat_id else 'N/A'})"
        except Exception as exc:
            with self.lock:
                self.yt_status = f"YouTube connect error: {exc}"
                self.yt_running = False
            return

        while self.yt_running:
            sleep_sec = 5.0
            now = time.time()

            if self.cfg.get("enable_like_counter", True) and (now - last_stats_poll >= 10.0):
                last_stats_poll = now
                try:
                    stats_url = (
                        "https://www.googleapis.com/youtube/v3/videos?"
                        + urllib.parse.urlencode({"part": "statistics", "id": video_id, "key": api_key})
                    )
                    res = self._youtube_get_json(stats_url)
                    items = res.get("items") or []
                    if items:
                        like_str = (items[0].get("statistics") or {}).get("likeCount")
                        if like_str is not None:
                            new_likes = int(like_str)
                            if self.yt_last_likes is not None and new_likes > self.yt_last_likes:
                                diff = new_likes - self.yt_last_likes
                                label = "NEW LIKE!" if diff == 1 else f"+{diff} LIKES!"
                                self.append_event("LIKE", label, f"Total Likes: {new_likes}")
                            self.yt_last_likes = new_likes
                except Exception as exc:
                    with self.lock:
                        self.yt_status = f"Stats poll warning: {exc}"

            if live_chat_id:
                try:
                    params = {
                        "liveChatId": live_chat_id,
                        "part": "snippet,authorDetails",
                        "key": api_key,
                    }
                    if next_page_token:
                        params["pageToken"] = next_page_token
                    chat_url = "https://www.googleapis.com/youtube/v3/liveChat/messages?" + urllib.parse.urlencode(params)
                    chat = self._youtube_get_json(chat_url)
                    next_page_token = chat.get("nextPageToken")
                    poll_ms = int(chat.get("pollingIntervalMillis") or 5000)
                    sleep_sec = max(3.5, min(15.0, poll_ms / 1000.0))

                    for item in chat.get("items") or []:
                        msg_id = item.get("id")
                        if not msg_id or msg_id in seen_ids:
                            continue
                        seen_ids.append(msg_id)

                        snippet = item.get("snippet") or {}
                        author = (item.get("authorDetails") or {}).get("displayName") or "Viewer"
                        author_id = (item.get("authorDetails") or {}).get("channelId") or author
                        msg_type = snippet.get("type") or ""
                        text = (snippet.get("displayMessage") or "").strip()

                        if msg_type == "superChatEvent":
                            sc = snippet.get("superChatDetails") or {}
                            amount = sc.get("amountDisplayString") or "SuperChat"
                            self.append_event("SUPERCHAT", author, f"{amount} {sc.get('userComment', '')}")
                        elif msg_type in ("newSponsorEvent", "memberMilestoneChatEvent", "membershipGiftingEvent"):
                            self.append_event("SUB", author, "WELCOME NEW MEMBER!")
                        elif self.cfg.get("enable_chat_commands", True) and text.startswith("!"):
                            self._handle_chat_command(author, author_id, text, now, user_cooldowns)

                    with self.lock:
                        self.yt_status = f"Live OK ({video_id}) | Likes: {self.yt_last_likes}"
                except urllib.error.HTTPError as exc:
                    with self.lock:
                        self.yt_status = f"YouTube HTTP {exc.code}: check API key/quota"
                    sleep_sec = 10.0
                except Exception as exc:
                    with self.lock:
                        self.yt_status = f"Chat poll error: {exc}"
                    sleep_sec = 8.0

            time.sleep(sleep_sec)


HTML_PAGE = r"""<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>GTA V Train Checking — Sky, Haan/Nahi &amp; Police Bridge</title>
  <style>
    :root {
      --bg: #0c101b;
      --card: #151b2c;
      --border: #26314d;
      --text: #eef2ff;
      --muted: #93a3c7;
      --gold: #fbbf24;
      --pink: #ec4899;
      --green: #10b981;
      --blue: #38bdf8;
      --red: #ef4444;
    }
    * { box-sizing: border-box; font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif; }
    body { margin: 0; padding: 18px; background: var(--bg); color: var(--text); }
    .wrap { max-width: 1080px; margin: 0 auto; display: grid; gap: 14px; }
    .card { background: var(--card); border: 1px solid var(--border); border-radius: 14px; padding: 16px; }
    h1 { margin: 0 0 6px; font-size: 21px; color: var(--gold); }
    h2 { margin: 0 0 10px; font-size: 15px; color: var(--blue); }
    p, label, small { color: var(--muted); font-size: 13px; }
    .grid2 { display: grid; grid-template-columns: repeat(auto-fit, minmax(300px, 1fr)); gap: 14px; }
    input[type=text], input[type=password] {
      width: 100%; padding: 9px 11px; border-radius: 8px; border: 1px solid var(--border);
      background: #0b0f19; color: var(--text); margin-top: 4px; margin-bottom: 10px;
    }
    .row { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 6px; }
    button {
      border: 0; border-radius: 8px; padding: 9px 13px; font-weight: 700; cursor: pointer;
      color: #090c14; transition: transform 0.08s ease;
    }
    button:active { transform: scale(0.97); }
    .btn-sub { background: var(--gold); }
    .btn-like { background: var(--pink); color: #fff; }
    .btn-sc { background: var(--green); color: #051b11; }
    .btn-cmd { background: var(--blue); }
    .btn-danger { background: var(--red); color: #fff; }
    .btn-muted { background: #334155; color: #fff; }
    .log { max-height: 200px; overflow-y: auto; font-family: Consolas, monospace; font-size: 12px; background: #090d16; padding: 10px; border-radius: 8px; border: 1px solid var(--border); }
    .log div { padding: 3px 0; border-bottom: 1px solid #172033; }
    code { background: #090d16; padding: 2px 6px; border-radius: 4px; color: var(--gold); }
  </style>
</head>
<body>
<div class="wrap">
  <div class="card">
    <h1>GTA V Train Checking — Viral Moderator &amp; Live Bridge</h1>
    <p>Trigger <strong>Haan / Nahi</strong> nodding replies, <strong>Fake Police Chief Calls</strong>, <strong>Punishments</strong>, <strong>Police Backup</strong>, and <strong>Sky Subscriber/Like Names</strong> in real time.</p>
  </div>

  <div class="grid2">
    <div class="card">
      <h2>1. Haan / Nahi Interrogation &amp; Fake Call</h2>
      <label>Custom NPC Reply (or Fake Caller Name when pressing Call)</label>
      <input id="replyLine" type="text" placeholder="e.g. Haan sir! / DIG Sahab" />
      <div class="row">
        <button class="btn-sc" onclick="sendInterrogate('HAAN')">&#128077; HAAN (Nod Yes)</button>
        <button class="btn-danger" onclick="sendInterrogate('NAHI')">&#128078; NAHI (Shake No)</button>
        <button class="btn-sub" onclick="sendInterrogate('LIE')">Lie Detector</button>
        <button class="btn-cmd" onclick="sendInterrogate('BRIBE')">Bribe Offer</button>
        <button class="btn-muted" onclick="sendInterrogate('SLAP')">Slap</button>
        <button class="btn-like" onclick="sendFakeCall()">&#128222; Trigger Fake Call</button>
      </div>
    </div>

    <div class="card">
      <h2>2. Instant Sky Name Shoutout</h2>
      <label>Viewer Name</label>
      <input id="viewerName" type="text" placeholder="e.g. Rahul Gaming" value="Rahul Gaming" />
      <label>Subtitle / Amount (Optional)</label>
      <input id="viewerMsg" type="text" placeholder="e.g. Welcome to Squad!" />
      <div class="row">
        <button class="btn-sub" onclick="sendEvent('SUB')">&#9733; Sky SUBSCRIBER</button>
        <button class="btn-like" onclick="sendEvent('LIKE')">&#9829; Sky LIKE</button>
        <button class="btn-sc" onclick="sendEvent('SUPERCHAT')">&#128142; SuperChat + Firework</button>
      </div>
    </div>
  </div>

  <div class="grid2">
    <div class="card">
      <h2>3. Punishments &amp; Helper Police Spawns</h2>
      <p><strong>Punishments:</strong></p>
      <div class="row">
        <button class="btn-cmd" onclick="sendPunish('CUFF')">Kneel &amp; Cuff</button>
        <button class="btn-cmd" onclick="sendPunish('CAR')">Police Car</button>
        <button class="btn-sub" onclick="sendPunish('TRUNK')">Car Trunk</button>
        <button class="btn-cmd" onclick="sendPunish('VAN')">Jail Van</button>
        <button class="btn-sub" onclick="sendPunish('TASER')">Taser</button>
        <button class="btn-danger" onclick="sendPunish('ROOF')">Train Roof!</button>
        <button class="btn-sc" onclick="sendPunish('SPIN')">Spin Mystery Saza!</button>
      </div>
      <p style="margin-top:10px"><strong>Helper Police &amp; Train Chaos:</strong></p>
      <div class="row">
        <button class="btn-sc" onclick="sendCmd('BACKUP_COP')">+ Cop Partner</button>
        <button class="btn-sc" onclick="sendCmd('BACKUP_SWAT')">+ SWAT Squad</button>
        <button class="btn-cmd" onclick="sendCmd('BACKUP_NAKA')">Railway Naka</button>
        <button class="btn-cmd" onclick="sendCmd('BACKUP_HELI')">Police Chopper</button>
        <button class="btn-sub" onclick="sendCmd('XRAY_SCAN')">X-Ray Scan</button>
        <button class="btn-like" onclick="sendCmd('WEAPON_RAINBOW')">Weapon Rainbow</button>
        <button class="btn-danger" onclick="sendCmd('ROADBLOCK')">Roadblock</button>
      </div>
    </div>

    <div class="card">
      <h2>4. GTA V Path &amp; YouTube Live Watcher</h2>
      <label>Full Path to <code>TrainCheckingEvents.txt</code> in GTA V <code>scripts</code> folder</label>
      <input id="eventsFile" type="text" />
      <label>YouTube Live URL or Video ID</label>
      <input id="ytVideo" type="text" placeholder="https://youtube.com/live/..." />
      <label>YouTube Data API v3 Key</label>
      <input id="ytKey" type="password" placeholder="AIza..." />
      <div class="row">
        <label><input id="ytLikes" type="checkbox" checked /> Track Live Likes</label>
        <label><input id="ytChat" type="checkbox" checked /> Chat Polls (<code>!1..9</code>, <code>!cuff/!van/!roof</code>, <code>!haan/!nahi</code>)</label>
        <label><input id="ytChaos" type="checkbox" checked /> Allow Chaos (<code>!backup</code>, <code>!jailbreak</code>, <code>!siren</code>)</label>
      </div>
      <div class="row" style="margin-top:8px">
        <button class="btn-cmd" onclick="saveSettings()">Save Settings</button>
        <button class="btn-sc" onclick="startYt()">Start YouTube</button>
        <button class="btn-danger" onclick="stopYt()">Stop</button>
        <button class="btn-muted" onclick="clearQueue()">Clear Queue</button>
      </div>
      <p id="ytStatus" style="margin-top:8px; color: var(--gold);">Status: Idle</p>
      <small>Webhook URL (Streamer.bot / TikFinity): <code id="webhookUrl"></code></small>
    </div>
  </div>

  <div class="card">
    <h2>Live Event Log</h2>
    <div id="log" class="log"></div>
  </div>
</div>

<script>
document.getElementById('webhookUrl').textContent = window.location.origin + '/api/event';

async function refresh() {
  const res = await fetch('/api/status');
  const data = await res.json();
  if (document.activeElement.id !== 'eventsFile') document.getElementById('eventsFile').value = data.config.events_file || '';
  if (document.activeElement.id !== 'ytVideo') document.getElementById('ytVideo').value = data.config.youtube_video_id || '';
  if (document.activeElement.id !== 'ytKey') document.getElementById('ytKey').value = data.config.youtube_api_key || '';
  document.getElementById('ytLikes').checked = !!data.config.enable_like_counter;
  document.getElementById('ytChat').checked = !!data.config.enable_chat_commands;
  document.getElementById('ytChaos').checked = !!data.config.enable_viewer_chaos;
  document.getElementById('ytStatus').textContent = 'Status: ' + data.yt_status;

  const logEl = document.getElementById('log');
  logEl.innerHTML = (data.history || []).map(e =>
    `<div>[${e.time}] <strong>${escapeHtml(e.type)}</strong> — ${escapeHtml(e.name)} <span style="color:#93a3c7">${escapeHtml(e.message)}</span></div>`
  ).join('') || '<div>No events sent yet.</div>';
}

function escapeHtml(s) {
  return String(s || '').replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
}

async function postEvent(payload) {
  await fetch('/api/event', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload)
  });
  refresh();
}

function sendEvent(type) {
  postEvent({
    type,
    name: document.getElementById('viewerName').value || 'Viewer',
    message: document.getElementById('viewerMsg').value || ''
  });
}

function sendInterrogate(mode) {
  postEvent({
    type: 'INTERROGATE',
    name: mode,
    message: document.getElementById('replyLine').value || ''
  });
}

function sendFakeCall() {
  const caller = document.getElementById('replyLine').value || 'Streamer';
  postEvent({ type: 'COMMAND', name: caller, message: 'FAKE_CALL' });
}

function sendPunish(mode) {
  postEvent({ type: 'PUNISH', name: mode, message: '' });
}

function sendCmd(cmd) {
  postEvent({ type: 'COMMAND', name: 'Streamer', message: cmd });
}

async function saveSettings() {
  await fetch('/api/config', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      events_file: document.getElementById('eventsFile').value,
      youtube_video_id: document.getElementById('ytVideo').value,
      youtube_api_key: document.getElementById('ytKey').value,
      enable_like_counter: document.getElementById('ytLikes').checked,
      enable_chat_commands: document.getElementById('ytChat').checked,
      enable_viewer_chaos: document.getElementById('ytChaos').checked
    })
  });
  refresh();
}

async function startYt() {
  await saveSettings();
  await fetch('/api/youtube/start', { method: 'POST' });
  refresh();
}

async function stopYt() {
  await fetch('/api/youtube/stop', { method: 'POST' });
  refresh();
}

async function clearQueue() {
  await fetch('/api/clear', { method: 'POST' });
  refresh();
}

refresh();
setInterval(refresh, 2500);
</script>
</body>
</html>
"""


def make_handler(state):
    class Handler(BaseHTTPRequestHandler):
        def log_message(self, format, *args):
            pass

        def _send_json(self, code, obj):
            body = json.dumps(obj).encode("utf-8")
            self.send_response(code)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def _read_json_body(self):
            length = int(self.headers.get("Content-Length") or 0)
            if length <= 0:
                return {}
            raw = self.rfile.read(length).decode("utf-8", errors="ignore")
            try:
                return json.loads(raw)
            except Exception:
                parsed = urllib.parse.parse_qs(raw)
                return {k: v[0] for k, v in parsed.items() if v}

        def do_GET(self):
            parsed = urllib.parse.urlparse(self.path)
            if parsed.path == "/":
                body = HTML_PAGE.encode("utf-8")
                self.send_response(200)
                self.send_header("Content-Type", "text/html; charset=utf-8")
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)
                return

            if parsed.path == "/api/status":
                with state.lock:
                    payload = {
                        "config": dict(state.cfg),
                        "yt_status": state.yt_status,
                        "yt_running": state.yt_running,
                        "history": list(state.history),
                    }
                self._send_json(200, payload)
                return

            if parsed.path == "/api/event":
                qs = urllib.parse.parse_qs(parsed.query)
                ev_type = (qs.get("type") or ["LIKE"])[0]
                name = (qs.get("name") or qs.get("user") or ["Viewer"])[0]
                message = (qs.get("message") or qs.get("msg") or [""])[0]
                entry = state.append_event(ev_type, name, message)
                self._send_json(200, {"ok": True, "event": entry})
                return

            self._send_json(404, {"error": "Not found"})

        def do_POST(self):
            parsed = urllib.parse.urlparse(self.path)
            if parsed.path == "/api/event":
                data = self._read_json_body()
                qs = urllib.parse.parse_qs(parsed.query)
                ev_type = data.get("type") or (qs.get("type") or ["LIKE"])[0]
                name = data.get("name") or data.get("user") or (qs.get("name") or ["Viewer"])[0]
                message = data.get("message") or data.get("msg") or (qs.get("message") or [""])[0]
                entry = state.append_event(ev_type, name, message)
                self._send_json(200, {"ok": True, "event": entry})
                return

            if parsed.path == "/api/config":
                data = self._read_json_body()
                with state.lock:
                    for k in (
                        "events_file",
                        "youtube_api_key",
                        "youtube_video_id",
                        "enable_like_counter",
                        "enable_chat_commands",
                        "enable_viewer_chaos",
                    ):
                        if k in data:
                            state.cfg[k] = data[k]
                    save_config(state.config_path, state.cfg)
                self._send_json(200, {"ok": True})
                return

            if parsed.path == "/api/youtube/start":
                state.start_youtube_watcher()
                self._send_json(200, {"ok": True})
                return

            if parsed.path == "/api/youtube/stop":
                state.stop_youtube_watcher()
                self._send_json(200, {"ok": True})
                return

            if parsed.path == "/api/clear":
                state.clear_events_file()
                self._send_json(200, {"ok": True})
                return

            self._send_json(404, {"error": "Not found"})

    return Handler


def main():
    parser = argparse.ArgumentParser(description="GTA V Train Checking Sky & Stream Bridge")
    parser.add_argument("--port", type=int, default=0, help="HTTP server port (default 8765)")
    parser.add_argument("--events-file", default="", help="Path to GTA V scripts/TrainCheckingEvents.txt")
    args = parser.parse_args()

    cfg = load_config(DEFAULT_CONFIG_PATH)
    if args.port > 0:
        cfg["port"] = args.port
    if args.events_file:
        cfg["events_file"] = args.events_file
    save_config(DEFAULT_CONFIG_PATH, cfg)

    state = BridgeState(DEFAULT_CONFIG_PATH, cfg)
    port = int(cfg.get("port", 8765))
    server = ThreadingHTTPServer(("127.0.0.1", port), make_handler(state))
    print(f"GTA V Train Checking Sky Bridge running at http://127.0.0.1:{port}")
    print(f"Writing events to: {cfg['events_file']}")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nStopping bridge...")
        state.stop_youtube_watcher()
        server.server_close()


if __name__ == "__main__":
    main()
