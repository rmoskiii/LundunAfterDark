#!/usr/bin/env python3
"""Lundun After Dark: make the voice files with ElevenLabs (text to speech API).

Reads lines.csv (every line: where its file goes, which role says it, the words) and voices.json (which ElevenLabs
voice plays each role, and its settings), and saves one MP3 per line straight into the Unity project, named exactly as
the game expects (e.g. Assets/Resources/Barks/PANIC_F1_A.mp3, Assets/Resources/Radio/Feed/Openers/All_units.mp3).

Needs only Python 3 (no installs). Optional: ffmpeg (brew install ffmpeg) for --trim.
Your API key is read from the ELEVENLABS_API_KEY environment variable and never written anywhere.

  export ELEVENLABS_API_KEY=...                     (paste your key; this terminal window only)
  python3 make_audio.py --project ~/path/to/LundunAfterDark --role F1 --limit 3      (try 3 lines first)
  python3 make_audio.py --project ~/path/to/LundunAfterDark --only barks             (all 104 people's lines)
  python3 make_audio.py --project ~/path/to/LundunAfterDark --only feed --trim       (the police dispatcher)
  python3 make_audio.py --project ~/path/to/LundunAfterDark --file Barks/PANIC_F1_A --force   (redo one line)
  python3 make_audio.py --project ~/path/to/LundunAfterDark --only dogs --trim       (G8.7a: dog sounds, ElevenLabs
                                                                                      Sound Effects; the key needs that permission)

Files that already exist are skipped (so you can stop and carry on), unless --force.
"""
import argparse, csv, json, os, shutil, subprocess, sys, time, urllib.request, urllib.error

API = "https://api.elevenlabs.io/v1/text-to-speech/{voice}?output_format=mp3_44100_128"
SFX_API = "https://api.elevenlabs.io/v1/sound-generation?output_format=mp3_44100_128"     # G8.7a: role SFX rows
HERE = os.path.dirname(os.path.abspath(__file__))
GROUPS = {"barks": "Barks/", "radio": "Radio/LundunTalk/", "talk": "Radio/LundunTalk/", "idents": ("Radio/Southside/", "Radio/Blockwork/"),
          "feed": "Radio/Feed/", "dogs": "Sfx/Dogs/", "all": ""}


def load():
    with open(os.path.join(HERE, "lines.csv"), newline="", encoding="utf-8") as f:
        lines = list(csv.DictReader(f))
    with open(os.path.join(HERE, "voices.json"), encoding="utf-8") as f:
        voices = json.load(f)
    return lines, voices


def say_as(text, table):
    for k, v in table.items():
        if not k.startswith("_"):
            text = text.replace(k, v)
    return text


def body(line, role, table):
    text = say_as(line["text"], table)
    if role.get("tags") and line["direction"]:
        text = "[" + line["direction"].split(";")[0].strip() + "] " + text       # an audio tag: how to say it (not spoken)
    b = {"text": text, "model_id": role.get("model", "eleven_multilingual_v2")}
    vs = {k: role[k] for k in ("stability", "similarity_boost", "style", "use_speaker_boost", "speed") if k in role}
    if vs:
        b["voice_settings"] = vs
    if line.get("previous_text"):
        b["previous_text"] = say_as(line["previous_text"], table)
    if line.get("next_text"):
        b["next_text"] = say_as(line["next_text"], table)
    return b


def call(voice_id, payload, key, url=None):
    req = urllib.request.Request((url or API).format(voice=voice_id), data=json.dumps(payload).encode("utf-8"), method="POST",
                                 headers={"xi-api-key": key, "Content-Type": "application/json", "Accept": "audio/mpeg"})
    for attempt in range(5):
        try:
            with urllib.request.urlopen(req, timeout=120) as r:
                return r.read()
        except urllib.error.HTTPError as e:
            msg = e.read().decode("utf-8", "replace")[:400]
            if e.code in (429, 500, 502, 503, 504) and attempt < 4:
                time.sleep(3 * (attempt + 1)); continue
            raise SystemExit("ElevenLabs said %d: %s" % (e.code, msg))
        except urllib.error.URLError as e:
            if attempt < 4:
                time.sleep(3 * (attempt + 1)); continue
            raise SystemExit("Couldn't reach ElevenLabs: %s" % e)


def trim(path):
    """Cut the silence before and after the words; mono, 44.1 kHz, 128 kbps. Needs ffmpeg."""
    tmp = path + ".tmp.mp3"
    f = ("silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.04,areverse,"
         "silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.08,areverse")
    r = subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", path, "-af", f, "-ac", "1", "-ar", "44100", "-b:a", "128k", tmp])
    if r.returncode == 0 and os.path.getsize(tmp) > 1000:
        os.replace(tmp, path)
    elif os.path.exists(tmp):
        os.remove(tmp)


def main():
    ap = argparse.ArgumentParser(description="Make Lundun After Dark's voice files with ElevenLabs.")
    ap.add_argument("--project", required=True, help="the Unity project folder (the one with Assets in it)")
    ap.add_argument("--only", choices=sorted(GROUPS), default="all", help="which set: barks, talk, idents, feed or all")
    ap.add_argument("--role", help="only this role (M1, F2, NEWS, DISPATCH...)")
    ap.add_argument("--file", help="only this line (e.g. Barks/PANIC_F1_A)")
    ap.add_argument("--limit", type=int, default=0, help="stop after this many new files (try 3 first)")
    ap.add_argument("--force", action="store_true", help="make the file again even if it exists (a retake)")
    ap.add_argument("--trim", action="store_true", help="cut leading/trailing silence with ffmpeg (recommended for radio and feed)")
    ap.add_argument("--dry-run", action="store_true", help="show what would be made and the character count; call nothing")
    ap.add_argument("--yes", action="store_true", help="don't ask before starting")
    ap.add_argument("--api-url", help=argparse.SUPPRESS)                        # testing only
    a = ap.parse_args()

    lines, voices = load()
    roles, table = voices["roles"], voices.get("say_as", {})
    res = os.path.join(os.path.expanduser(a.project), "Assets", "Resources")
    if not os.path.isdir(res):
        raise SystemExit("No Assets/Resources folder in %s: --project must be the Unity project folder." % a.project)
    pre = GROUPS[a.only]
    todo = []
    for l in lines:
        if pre and not l["file"].startswith(pre):
            continue
        if a.role and l["role"] != a.role:
            continue
        if a.file and l["file"] != a.file:
            continue
        out = os.path.join(res, *l["file"].split("/")) + ".mp3"
        if os.path.exists(out) and not a.force:
            continue
        todo.append((l, out))
    if a.limit:
        todo = todo[:a.limit]
    missing = sorted({l["role"] for l, _ in todo if l["role"] != "SFX" and not roles.get(l["role"], {}).get("voice_id")})
    chars = sum(len(say_as(l["text"], table)) for l, _ in todo if l["role"] != "SFX")
    sfx = sum(1 for l, _ in todo if l["role"] == "SFX")
    if sfx:
        print("%d of them are sound effects (ElevenLabs Sound Effects, billed by the sound, not by characters)." % sfx)
    print("%d file(s) to make, about %d characters." % (len(todo), chars))
    if missing:
        raise SystemExit("No voice_id in voices.json for: %s. Paste the Voice IDs first." % ", ".join(missing))
    if a.dry_run or not todo:
        for l, out in todo[:400]:
            print("  " + l["file"] + ".mp3  [" + l["role"] + "]  " + l["text"])
        return
    key = os.environ.get("ELEVENLABS_API_KEY", "").strip()
    if not key:
        raise SystemExit("Set your API key first: export ELEVENLABS_API_KEY=...  (ElevenLabs > Developers > API Keys)")
    if a.trim and not shutil.which("ffmpeg"):
        raise SystemExit("--trim needs ffmpeg (brew install ffmpeg), or leave --trim off.")
    if not a.yes and input("Go ahead? [y/N] ").strip().lower() != "y":
        return
    for i, (l, out) in enumerate(todo, 1):
        os.makedirs(os.path.dirname(out), exist_ok=True)
        if l["role"] == "SFX":                                                 # a sound effect: the text describes it
            payload = {"text": l["text"], "prompt_influence": 0.55}
            if l["direction"].strip():
                payload["duration_seconds"] = float(l["direction"])
            audio = call("", payload, key, a.api_url or SFX_API)
        else:
            role = roles[l["role"]]
            audio = call(role["voice_id"], body(l, role, table), key, a.api_url)
        with open(out, "wb") as f:
            f.write(audio)
        if a.trim:
            trim(out)
        print("[%d/%d] %s.mp3" % (i, len(todo), l["file"]))
    print("Done. Switch to Unity: it imports the new files by itself.")


if __name__ == "__main__":
    main()
