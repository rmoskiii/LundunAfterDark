using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G8.1c: CLIP CAPTURE (iPhone). "That was mad, save it", without screen-recording by hand.
///   CLIPS (pause menu, DISPLAY tab), off by default. Turning it on starts iOS's rolling clip buffer (ReplayKit,
///   Plugins/iOS/LundunClips.mm): iOS asks to allow screen recording, and keeps the last 15 s of the game (picture and the
///   game's own sound; never the microphone). Said no: CLIPS goes back to OFF, with a line saying why.
///   While it's buffering, a small LUNDUN AFTER DARK watermark sits at the bottom of the screen (so it's in every clip).
///   SAVE CLIP:
///     • the pause menu: the clip ENDS WHEN YOU PAUSED. The moment the player opens the pause menu, the last 15 s are
///       exported (before the menu is drawn), so a long time in the menu never pushes the action out of the clip.
///       SAVE CLIP then opens the share sheet with that file. Pauses iOS makes (the app going to the background)
///       export nothing.
///     • the incident pop-up (beside FOOTAGE and SHARE): the last 15 s up to the tap.
///   The share sheet: the video and "lundunafterdark.com #LundunAfterDark" (Save Video, TikTok, Instagram, Messages…).
///   Both modes (Story and Free Roam), like the share cards. Buffering restarts after the app comes back from the
///   background, or after iOS stops it. Clip files live in the app's temporary folder and are deleted after sharing,
///   on resume, when CLIPS goes off, and at start-up.
///   Platforms: iPhone. The Editor simulates it (no video: SAVE CLIP logs what it would export) so the menus can be
///   tested; Android and the browser: no CLIPS row, no buttons.
public class LundunClips : MonoBehaviour
{
    public static LundunClips Instance { get; private set; }

    public const float ClipSeconds = 15f;                      // Apple's maximum
    public const string ShareText = "lundunafterdark.com #LundunAfterDark";
    const string PrefKey = "lad_clips";                         // 1 = the player turned CLIPS on (and iOS allowed it)
    const string UserDeclined = "-5801";                        // RPRecordingErrorUserDeclined

    public enum State { Off, Starting, Buffering, Stopped }
    public enum Snap { None, Exporting, Ready, Failed }

    /// iPhone builds (real clips) and the Editor (simulated). Never Android or the browser.
    public static bool CanClip { get { return Application.isEditor || Application.platform == RuntimePlatform.IPhonePlayer; } }
    public static bool Wanted { get { return PlayerPrefs.GetInt(PrefKey, 0) == 1; } }

    public State Now { get; private set; }
    public Snap PauseClip { get; private set; }
    /// A clip is being saved or its share sheet is up (the pop-up stays while this is true).
    public bool Busy { get; private set; }
    /// One line for the CLIPS note (why it went off, what's happening).
    public string Message { get; private set; }

    string pausePath, popPath;
    bool sheetOpen, menuWasOpen, sheetFromPause;
    float sheetGiveUp;
    GameObject watermark;

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void LundunClips_Start();
    [DllImport("__Internal")] static extern void LundunClips_Stop();
    [DllImport("__Internal")] static extern void LundunClips_Export(string path, double seconds);
    [DllImport("__Internal")] static extern int LundunClips_IsBuffering();
    [DllImport("__Internal")] static extern void LundunClips_Share(string path, string text, float x, float y, float w, float h);
#endif

    // ------------------------------------------------------------------ lifecycle: one object for the whole run
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { if (CanClip) Ensure(); }

    public static LundunClips Ensure()
    {
        if (Instance != null) return Instance;
        GameObject g = new GameObject("LundunClips");                       // UnitySendMessage's target: keep the name
        DontDestroyOnLoad(g);
        return g.AddComponent<LundunClips>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Now = State.Off; PauseClip = Snap.None; Message = "";
        DeleteAll();                                                         // left over from a previous run
        if (Wanted) StartBuffering();
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        if (sheetOpen && !sheetFromPause) Unpause();
        DeleteAll();
    }

    // ------------------------------------------------------------------ CLIPS on / off (the pause menu's row)
    public static void SetWanted(bool on)
    {
        LundunClips c = Ensure();
        if (on)
        {
            if (c.Now == State.Buffering || c.Now == State.Starting) return;
            c.Message = Application.isEditor ? "EDITOR: simulated (no video is recorded here)" : "iPhone will ask to allow screen recording…";
            c.StartBuffering();
        }
        else
        {
            PlayerPrefs.SetInt(PrefKey, 0); PlayerPrefs.Save();
            c.Message = "";
            c.Stop();
        }
    }

    /// For the menu: ON while it's on or starting.
    public static bool ShownOn { get { return Instance != null ? (Instance.Now == State.Buffering || Instance.Now == State.Starting || (Wanted && Instance.Now == State.Stopped)) : Wanted; } }

    void StartBuffering()
    {
        Now = State.Starting;
        Log("starting the clip buffer");
#if UNITY_IOS && !UNITY_EDITOR
        try { LundunClips_Start(); } catch (Exception e) { Debug.LogException(e); OnNative("0|startfailed|exception|"); }
#else
        StartCoroutine(Simulated("started", "", "", 0.3f));
#endif
    }

    void Stop()
    {
        Now = State.Off;
        PauseClip = Snap.None;
        DeleteAll();
#if UNITY_IOS && !UNITY_EDITOR
        try { LundunClips_Stop(); } catch (Exception e) { Debug.LogException(e); }
#endif
        Log("CLIPS off: buffering stopped");
        Watermark(false);
    }

    // ------------------------------------------------------------------ from the native plugin (main thread)
    void OnNative(string msg)
    {
        try
        {
            string[] p = (msg ?? "").Split('|');
            string ev = p.Length > 1 ? p[1] : "", a = p.Length > 2 ? p[2] : "", b = p.Length > 3 ? p[3] : "";
            switch (ev)
            {
                case "started":
                    if (Now == State.Off) { Stop(); break; }                     // CLIPS went off while iOS was asking
                    Now = State.Buffering;
                    PlayerPrefs.SetInt(PrefKey, 1); PlayerPrefs.Save();
                    if (Message.StartsWith("iPhone will ask", StringComparison.Ordinal) || Message.StartsWith("Recording stopped", StringComparison.Ordinal)) Message = "";
                    Log("buffering the last " + ClipSeconds + " s");
                    break;
                case "startfailed":
                    if (a == UserDeclined || a == "unavailable" || a == "exception" || Now == State.Starting && !Wanted)
                    {
                        // said no (or it can't record at all): back to OFF, with the reason
                        Now = State.Off;
                        PlayerPrefs.SetInt(PrefKey, 0); PlayerPrefs.Save();
                        Message = a == UserDeclined ? "CLIPS is off: screen recording wasn't allowed. Turn it on to be asked again."
                                : "CLIPS is off: screen recording isn't available right now" + (a == "unavailable" ? "." : " (" + a + ").");
                    }
                    else
                    {
                        Now = State.Stopped;                                           // was on: try again later
                        Message = "Recording stopped (" + a + "). It restarts when you come back to the game.";
                    }
                    Log("couldn't start: " + a);
                    break;
                case "stopped":
                    if (Now == State.Off) break;
                    Now = State.Stopped;
                    Message = "Recording stopped by iPhone. It restarts when you come back to the game.";
                    Log("iOS stopped the buffer (" + a + ")");
                    break;
                case "stoppedbyplayer":
                    break;
                case "exported": OnExported(a, true, ""); break;
                case "exportfailed": OnExported(b, false, a); break;
                case "sheetclosed": SheetClosed(a); break;
            }
            Watermark(Now == State.Buffering);
        }
        catch (Exception e) { Debug.LogException(e); }
    }

    // ------------------------------------------------------------------ the pause menu: the clip ends when you paused
    /// LundunSettings.Open, before the menu is shown. byPlayer: false when iOS paused the game (app to background).
    public static void PauseOpened(bool byPlayer)
    {
        LundunClips c = Instance;
        if (c == null) return;
        c.DropPauseClip();
        if (!byPlayer || c.Now != State.Buffering || c.Busy) return;
        c.pausePath = c.NewPath("pause");
        c.PauseClip = Snap.Exporting;
        c.Export(c.pausePath);
    }

    /// The pause menu's SAVE CLIP is offered: a clip from this pause is being made or is ready.
    public static bool PauseButtonShown { get { return Instance != null && (Instance.PauseClip == Snap.Exporting || Instance.PauseClip == Snap.Ready || Instance.PauseClip == Snap.Failed); } }
    public static string PauseButtonLabel
    {
        get
        {
            if (Instance == null) return "";
            if (Instance.sheetOpen) return "SHARING…";
            switch (Instance.PauseClip) { case Snap.Exporting: return "SAVING…"; case Snap.Failed: return "CLIP FAILED"; default: return "SAVE CLIP"; }
        }
    }

    public static void SavePauseClip(RectTransform anchor)
    {
        LundunClips c = Instance;
        if (c == null || c.PauseClip != Snap.Ready || c.sheetOpen) return;
        c.sheetFromPause = true;
        c.OpenSheet(c.pausePath, anchor);
    }

    void DropPauseClip()
    {
        if (sheetOpen && sheetFromPause) return;
        if (pausePath != null) Delete(pausePath);
        pausePath = null;
        PauseClip = Snap.None;
    }

    // ------------------------------------------------------------------ the incident pop-up: up to the tap
    /// The pop-up's SAVE CLIP is offered.
    public static bool PopUpButtonShown { get { return Instance != null && Instance.Now == State.Buffering; } }
    public static string PopUpButtonLabel { get { return Instance != null && Instance.Busy && !Instance.sheetFromPause ? (Instance.sheetOpen ? "SHARING…" : "SAVING…") : "SAVE CLIP"; } }

    RectTransform popAnchor;
    public static void SaveNow(RectTransform anchor)
    {
        LundunClips c = Instance;
        if (c == null || c.Now != State.Buffering || c.Busy) return;
        c.Busy = true; c.sheetFromPause = false; c.popAnchor = anchor;
        c.popPath = c.NewPath("now");
        c.Export(c.popPath);
    }

    // ------------------------------------------------------------------ exporting and the share sheet
    void Export(string path)
    {
        Log("exporting the last " + ClipSeconds + " s");
#if UNITY_IOS && !UNITY_EDITOR
        try { LundunClips_Export(path, ClipSeconds); } catch (Exception e) { Debug.LogException(e); OnExported(path, false, "exception"); }
#else
        StartCoroutine(Simulated("exported", path, "", 0.4f));
#endif
    }

    void OnExported(string path, bool ok, string code)
    {
        if (path != null && path == pausePath)
        {
            PauseClip = ok ? Snap.Ready : Snap.Failed;
            if (!ok) Log("the pause clip couldn't be saved (" + code + ")");
            if (ok && !(LundunSettings.Instance != null && LundunSettings.Instance.IsOpen)) DropPauseClip();   // resumed meanwhile
            return;
        }
        if (path != null && path == popPath)
        {
            if (!ok) { Log("the clip couldn't be saved (" + code + ")"); Delete(popPath); popPath = null; Busy = false; return; }
            OpenSheet(popPath, popAnchor);
            return;
        }
        if (ok && path != null) Delete(path);                                    // nobody's waiting for it any more
    }

    // the pop-up's sheet pauses the game the way the share cards do; the pause menu's is already paused
    bool pausedHere; float before = 1f;

    void OpenSheet(string path, RectTransform anchor)
    {
        Busy = true;
        pausedHere = !sheetFromPause && Time.timeScale > 0f;
        if (pausedHere) { before = Time.timeScale; Time.timeScale = 0f; AudioListener.pause = true; }
        sheetOpen = true;
        sheetGiveUp = Time.unscaledTime + 600f;
#if UNITY_IOS && !UNITY_EDITOR
        Rect n = Normalised(anchor);
        try { LundunClips_Share(path, ShareText, n.x, n.y, n.width, n.height); } catch (Exception e) { Debug.LogException(e); SheetClosed("failed"); }
#else
        Debug.Log("[Clips] EDITOR: the share sheet would open now with a " + ClipSeconds + " s video (" + Path.GetFileName(path) + ") and \"" + ShareText + "\". No video is recorded in the Editor.");
        StartCoroutine(Simulated("sheetclosed", "cancelled", "", 0.2f));
#endif
    }

    void SheetClosed(string result)
    {
        if (!sheetOpen) return;
        sheetOpen = false;
        Log("share sheet closed (" + result + ")");
        if (!sheetFromPause) { Unpause(); if (popPath != null) StartCoroutine(DeleteLater(popPath)); popPath = null; }
        Busy = false;
        sheetFromPause = false;
    }

    void Unpause()
    {
        if (!pausedHere) return;
        pausedHere = false;
        if (LundunSettings.Instance == null || !LundunSettings.Instance.IsOpen) { Time.timeScale = before > 0f ? before : 1f; AudioListener.pause = false; }
    }

    IEnumerator DeleteLater(string path) { yield return new WaitForSecondsRealtime(5f); Delete(path); }

    void OnApplicationPause(bool paused)
    {
        if (paused) return;
        // back in the game: a sheet left behind by another app (TikTok…) is finished with; a stopped buffer restarts
        if (sheetOpen) StartCoroutine(ReleaseSoon());
        if (Wanted && Now != State.Starting && (Now == State.Stopped || !NativeBuffering())) StartBuffering();
    }

    IEnumerator ReleaseSoon() { yield return new WaitForSecondsRealtime(1.5f); if (sheetOpen) SheetClosed("returned"); }

    bool NativeBuffering()
    {
#if UNITY_IOS && !UNITY_EDITOR
        try { return LundunClips_IsBuffering() == 1; } catch { return false; }
#else
        return Now == State.Buffering;
#endif
    }

    void Update()
    {
        bool open = LundunSettings.Instance != null && LundunSettings.Instance.IsOpen;
        if (menuWasOpen && !open) DropPauseClip();                                // resumed: the pause clip goes
        menuWasOpen = open;
        if (sheetOpen && Time.unscaledTime > sheetGiveUp) SheetClosed("timeout");
    }

    // ------------------------------------------------------------------ files
    static int clipNumber;
    string Folder { get { return Path.Combine(Application.temporaryCachePath, "Clips"); } }

    string NewPath(string what)
    {
        try { Directory.CreateDirectory(Folder); } catch (Exception e) { Debug.LogException(e); }
        clipNumber++;                                                          // unique even within the same millisecond
        return Path.Combine(Folder, "lad_clip_" + what + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + clipNumber + ".mp4");
    }

    static void Delete(string path) { try { if (path != null && File.Exists(path)) File.Delete(path); } catch (Exception e) { Debug.LogException(e); } }

    void DeleteAll()
    {
        if (sheetOpen) return;
        try { if (Directory.Exists(Folder)) foreach (string f in Directory.GetFiles(Folder, "lad_clip_*")) Delete(f); } catch (Exception e) { Debug.LogException(e); }
        pausePath = null; popPath = null;
    }

    static Rect Normalised(RectTransform r)
    {
        if (r == null || Screen.width <= 0 || Screen.height <= 0) return new Rect(0.45f, 0.45f, 0.1f, 0.1f);
        Vector3[] c = new Vector3[4];
        r.GetWorldCorners(c);
        float x0 = Mathf.Min(c[0].x, c[2].x), x1 = Mathf.Max(c[0].x, c[2].x);
        float y0 = Mathf.Min(c[0].y, c[2].y), y1 = Mathf.Max(c[0].y, c[2].y);
        return new Rect(x0 / Screen.width, 1f - y1 / Screen.height, (x1 - x0) / Screen.width, (y1 - y0) / Screen.height);
    }

    // ------------------------------------------------------------------ the watermark (in every clip)
    void Watermark(bool on)
    {
        if (on && watermark == null) BuildWatermark();
        if (watermark != null && watermark.activeSelf != on) watermark.SetActive(on);
    }

    void BuildWatermark()
    {
        watermark = new GameObject("ClipsWatermark");
        watermark.transform.SetParent(transform, false);
        Canvas c = watermark.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 68;                                                  // over the HUD, under the pop-up (70) and pause (85)
        CanvasScaler sc = watermark.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
        GameObject tg = new GameObject("Mark", typeof(RectTransform));
        tg.transform.SetParent(watermark.transform, false);
        RectTransform r = (RectTransform)tg.transform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f); r.pivot = new Vector2(0.5f, 0f);
        r.anchoredPosition = new Vector2(0f, 12f); r.sizeDelta = new Vector2(760f, 40f);
        TextMeshProUGUI t = tg.AddComponent<TextMeshProUGUI>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.text = "LUNDUN AFTER DARK  <color=#FFA82E>·</color>  lundunafterdark.com";
        t.fontSize = 22f; t.fontStyle = FontStyles.Bold; t.characterSpacing = 6f; t.richText = true;
        t.color = new Color(1f, 1f, 1f, 0.42f); t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.15f; t.outlineColor = new Color32(0, 0, 0, 160);
        watermark.SetActive(false);
    }

    // ------------------------------------------------------------------ the Editor's stand-in, and logging
    IEnumerator Simulated(string ev, string a, string b, float after)
    {
        yield return new WaitForSecondsRealtime(after);
        if (simulateDecline && ev == "started") { simulateDecline = false; ev = "startfailed"; a = UserDeclined; }
        OnNative("0|" + ev + "|" + a + "|" + b);
    }

    static void Log(string s) { if (Application.isEditor || Debug.isDebugBuild) Debug.Log("[Clips] " + s); }

    bool simulateDecline;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [ContextMenu("Test (Editor): next CLIPS ON is declined")] void TestDecline() { simulateDecline = true; Log("the next CLIPS ON will be declined (Editor only)"); }
    [ContextMenu("Test: iOS stops the buffer")] void TestStopped() { OnNative("0|stopped|-5807|"); }
    [ContextMenu("Test: coming back to the game")] void TestResume() { OnApplicationPause(false); }
#endif
}
