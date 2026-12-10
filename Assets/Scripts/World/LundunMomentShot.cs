using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// G8.5b: a picture of the moment, for share cards with no CCTV footage. When a shareable record closes (a chase that
/// ended ESCAPED / BY TRAIN / RESPRAYED / WASTED / BUSTED, or a WASTED / BUSTED with no chase: the same ones G8.1b cuts
/// footage for), the game camera's view is drawn once more, without the HUD, into a small picture (768×432) and
/// attached to the record as "shot". LundunShareCard uses the CCTV still first, then this, then
/// Resources/ShareFallback (drop the website's image there), then the plain branded backdrop.
/// Only the last few pictures are kept (KeepShots); older ones are freed and their cards fall back. Session only,
/// nothing saved to disk. Both modes.
public class LundunMomentShot : MonoBehaviour
{
    public static LundunMomentShot Instance { get; private set; }

    const int W = 768, H = 432;
    const int KeepShots = 6;                    // about 1.3 MB each
    static readonly Queue<RenderTexture> kept = new Queue<RenderTexture>();
    int myMode;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstLoad()
    {
        SceneManager.sceneLoaded += (s, m) => Ensure();
        Ensure();
    }

    static void Ensure()
    {
        if (FindAnyObjectByType<VehicleSystem>() == null) return;
        if (FindAnyObjectByType<LundunMomentShot>() != null) return;
        new GameObject("LundunMomentShot").AddComponent<LundunMomentShot>();
    }

    void Awake() { Instance = this; myMode = LundunGame.IsStory ? 1 : 0; }
    void OnEnable() { LundunIncidents.Closed += OnClosed; }
    void OnDisable() { LundunIncidents.Closed -= OnClosed; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    static bool Wanted(LundunIncident r)
    {
        if (r.kind == LundunIncidentKind.Wasted || r.kind == LundunIncidentKind.Busted) return true;
        if (r.kind != LundunIncidentKind.Chase) return false;
        return r.end == LundunIncidentEnd.Escaped || r.end == LundunIncidentEnd.EscapedByTrain || r.end == LundunIncidentEnd.Resprayed
            || r.end == LundunIncidentEnd.Wasted || r.end == LundunIncidentEnd.Busted;
    }

    void OnClosed(LundunIncident r)
    {
        try
        {
            if (r == null || r.mode != myMode) return;
            if (r.status == LundunIncidentStatus.Merged || r.status == LundunIncidentStatus.Void) return;
            if (!Wanted(r)) return;
            StartCoroutine(Take(r.id));
        }
        catch (System.Exception e) { Debug.LogException(e); }
    }

    IEnumerator Take(string id)
    {
        Camera main = Camera.main;
        if (main == null) yield break;
        RenderTexture work = null, shot = null;
        Camera eye = null;
        bool ok = false;
        try
        {
            work = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { name = "MomentWork" };
            work.Create();
            eye = new GameObject("MomentShotCamera").AddComponent<Camera>();
            eye.CopyFrom(main);
            int ui = LayerMask.NameToLayer("UI");
            if (ui >= 0) eye.cullingMask &= ~(1 << ui);
            eye.targetTexture = work;
            eye.depth = main.depth - 1f;
            UniversalAdditionalCameraData md = main.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData ed = eye.GetUniversalAdditionalCameraData();
            if (md != null && ed != null)
            {
                ed.renderPostProcessing = md.renderPostProcessing;
                ed.antialiasing = md.antialiasing;
                ed.renderShadows = md.renderShadows;
            }
            eye.enabled = true;
            ok = true;
        }
        catch (System.Exception e) { Debug.LogException(e); }

        if (ok) yield return new WaitForEndOfFrame();                       // drawn with this frame

        try
        {
            if (ok && eye != null)
            {
                shot = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { name = "MomentShot" };
                shot.Create();
                Graphics.Blit(work, shot);
            }
        }
        catch (System.Exception e) { Debug.LogException(e); if (shot != null) { shot.Release(); Destroy(shot); shot = null; } }
        if (eye != null) { eye.enabled = false; eye.targetTexture = null; Destroy(eye.gameObject); }
        if (work != null) { work.Release(); Destroy(work); }
        if (shot == null) yield break;

        RenderTexture mine = shot;
        if (!LundunIncidents.Attach(id, "shot", mine, () => Free(mine))) yield break;   // (Attach frees it if the record's gone)
        kept.Enqueue(mine);
        while (kept.Count > KeepShots) Free(kept.Dequeue());
    }

    static void Free(RenderTexture rt)
    {
        if (rt == null) return;
        rt.Release();
        Destroy(rt);
    }
}
