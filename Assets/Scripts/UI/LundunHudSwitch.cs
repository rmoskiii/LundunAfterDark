using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// G9b: one switch for the whole HUD. Hide(owner) hides every on-screen canvas (minimap, ammo, money, the controls,
/// prompts, buttons: the scene's and the ones made in code, including any that appear while it's hidden); Show(owner)
/// brings back exactly those. Several owners can hide at once (the title screen, a cinematic); it comes back when the
/// last one shows. A canvas with a LundunHudSwitch.Keep on it (or a parent) is never hidden: the title screen's own,
/// the character screen, Settings opened from the title. A scene load starts clean.
public static class LundunHudSwitch
{
    /// Never hidden by the switch.
    public class Keep : MonoBehaviour { }

    static readonly HashSet<object> owners = new HashSet<object>();
    static readonly List<Canvas> hidden = new List<Canvas>();
    static Runner runner;

    public static bool Hidden { get { return owners.Count > 0; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => { owners.Clear(); hidden.Clear(); };
    }

    public static void Hide(object owner)
    {
        if (owner == null) return;
        owners.Add(owner);
        if (runner == null) runner = new GameObject("LundunHudSwitch").AddComponent<Runner>();
        Sweep();
    }

    public static void Show(object owner)
    {
        if (owner == null || !owners.Remove(owner) || owners.Count > 0) return;
        foreach (Canvas c in hidden) if (c != null && c.GetComponentInParent<Keep>(true) == null) c.enabled = true;
        hidden.Clear();
    }

    /// Hides what's showing now (called again while hidden, for canvases made since).
    public static void Sweep()
    {
        if (!Hidden) return;
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || !c.enabled || c.renderMode == RenderMode.WorldSpace) continue;
            if (c.GetComponentInParent<Keep>(true) != null) continue;
            c.enabled = false;
            hidden.Add(c);
        }
    }

    /// Lets a kept canvas go back to being hidden (Settings closing over the title screen).
    public static void Release(Canvas c)
    {
        if (c == null) return;
        Keep k = c.GetComponent<Keep>();
        if (k != null) Object.Destroy(k);
        if (Hidden && c.enabled) { c.enabled = false; hidden.Add(c); }
    }

    /// Keeps a canvas showing while the HUD's hidden (and shows it now).
    public static void Hold(Canvas c)
    {
        if (c == null) return;
        if (c.GetComponent<Keep>() == null) c.gameObject.AddComponent<Keep>();
        c.enabled = true;
    }

    class Runner : MonoBehaviour
    {
        float next;
        void Awake() { DontDestroyOnLoad(gameObject); }
        void LateUpdate()
        {
            if (!Hidden || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;
            Sweep();
        }
    }
}
