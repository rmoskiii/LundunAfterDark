using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G8.8a Pass 2: what the walk-in places share (the tower lobbies and flat, the off-licences, the barber): one prompt
/// button (like the pubs'), a small menu of choices, a fade to black, and moving James. Each place makes its own.
public class LundunWalkIn
{
    readonly GameObject root, button, menu;
    readonly Image back, fade;
    readonly TextMeshProUGUI label, menuTitle;
    readonly RectTransform menuList;
    Action onPress;
    readonly MonoBehaviour host;
    public bool MenuOpen { get { return menu.activeSelf; } }

    public static readonly Color Red = new Color(0.32f, 0.05f, 0.06f, 0.92f), Blue = new Color(0.12f, 0.16f, 0.29f, 0.92f),
        Grey = new Color(0.2f, 0.2f, 0.22f, 0.92f), Gold = new Color(0.55f, 0.36f, 0.06f, 0.92f), Green = new Color(0.08f, 0.32f, 0.18f, 0.92f);

    public LundunWalkIn(MonoBehaviour owner, string name, int order)
    {
        host = owner;
        root = new GameObject(name + "UI", typeof(RectTransform));
        root.transform.SetParent(owner.transform, false);
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        CanvasScaler sc = root.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        button = Pill(root.transform, "Prompt", new Vector2(0f, 230f), new Vector2(520f, 120f), out back, out label, () => { if (onPress != null) onPress(); });
        button.SetActive(false);

        // the menu: a column of choices, bottom centre, a title above
        menu = new GameObject("Menu", typeof(RectTransform));
        menu.transform.SetParent(root.transform, false);
        RectTransform mr = (RectTransform)menu.transform;
        mr.anchorMin = mr.anchorMax = new Vector2(0.5f, 0f); mr.pivot = new Vector2(0.5f, 0f);
        mr.anchoredPosition = new Vector2(0f, 150f); mr.sizeDelta = new Vector2(620f, 700f);
        GameObject tg = new GameObject("Title", typeof(RectTransform));
        tg.transform.SetParent(menu.transform, false);
        RectTransform tr = (RectTransform)tg.transform;
        tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(0.5f, 1f);
        tr.anchoredPosition = Vector2.zero; tr.sizeDelta = new Vector2(0f, 70f);
        menuTitle = Text(tg, 34f);
        GameObject lg = new GameObject("List", typeof(RectTransform));
        lg.transform.SetParent(menu.transform, false);
        menuList = (RectTransform)lg.transform;
        menuList.anchorMin = Vector2.zero; menuList.anchorMax = new Vector2(1f, 1f); menuList.offsetMin = Vector2.zero; menuList.offsetMax = new Vector2(0f, -76f);
        menu.SetActive(false);

        GameObject fg = new GameObject("Fade", typeof(RectTransform));
        fg.transform.SetParent(root.transform, false);
        RectTransform fr = (RectTransform)fg.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
        fade = fg.AddComponent<Image>(); fade.color = new Color(0f, 0f, 0f, 0f);
        fg.SetActive(false);
    }

    // ------------------------------------------------------------------ the prompt
    public void Prompt(string title, string sub, Color colour, Action press)
    {
        label.text = title + (string.IsNullOrEmpty(sub) ? "" : "\n<size=60%>" + sub + "</size>");
        back.color = colour;
        onPress = press;
        if (!button.activeSelf) button.SetActive(true);
    }

    public void NoPrompt() { if (button.activeSelf) button.SetActive(false); onPress = null; }

    // ------------------------------------------------------------------ the menu
    public class Choice { public string title, sub; public Color colour; public Action pick; public bool off; }

    public void ShowMenu(string title, List<Choice> choices)
    {
        for (int i = menuList.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(menuList.GetChild(i).gameObject);
        menuTitle.text = title;
        float y = 0f;
        for (int i = choices.Count - 1; i >= 0; i--)
        {
            Choice c = choices[i];
            Image b; TextMeshProUGUI t;
            GameObject g = Pill(menuList, "Choice", new Vector2(0f, y), new Vector2(600f, 96f), out b, out t, () =>
            {
                if (c.off) { LundunHaptics.Light(); return; }
                HideMenu();
                LundunHaptics.Light();
                if (c.pick != null) c.pick();
            });
            RectTransform r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f); r.pivot = new Vector2(0.5f, 0f);
            t.text = c.title + (string.IsNullOrEmpty(c.sub) ? "" : "\n<size=58%>" + c.sub + "</size>");
            t.fontSize = 32;
            b.color = c.off ? Grey : c.colour;
            y += 106f;
        }
        menu.SetActive(true);
        NoPrompt();
    }

    public void HideMenu() { if (menu.activeSelf) menu.SetActive(false); }

    // ------------------------------------------------------------------ fading and moving
    public IEnumerator Fade(float to)
    {
        fade.gameObject.SetActive(true);
        float from = fade.color.a;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f)
        {
            fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t));
            yield return null;
        }
        fade.color = new Color(0f, 0f, 0f, to);
        if (to <= 0f) fade.gameObject.SetActive(false);
    }

    /// James to a spot (the character controller off while he's moved, so he isn't pushed back).
    public static void Place(Vector3 at, Quaternion rot)
    {
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || ph.Body == null) return;
        CharacterController cc = ph.Body.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        ph.Body.SetPositionAndRotation(at, rot);
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
    }

    /// On foot, alive, not in a cutscene, a car or on a bike.
    public static bool CanUse()
    {
        PlayerHealth ph = PlayerHealth.Instance;
        return ph != null && !ph.IsDead && ph.OnFoot && !VehicleSystem.Locked && !(LundunBikes.Instance != null && LundunBikes.Instance.Riding)
               && !(LundunSettings.Instance != null && LundunSettings.Instance.IsOpen);
    }

    /// Story's missions and the police come first.
    public static string Blocked()
    {
        if (LundunMissions.Running) return "not now";
        if (WantedSystem.Instance != null && WantedSystem.Instance.Stars > 0) return "not with the police after you";
        return null;
    }

    public static void Toast(string s) { if (LundunNavigation.Instance != null) LundunNavigation.Instance.ShowToast(s); }

    // ------------------------------------------------------------------ bits
    static GameObject Pill(Transform parent, string name, Vector2 pos, Vector2 size, out Image im, out TextMeshProUGUI t, Action click)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        im = g.AddComponent<Image>();
        if (LundunHudArt.Pill != null) { im.sprite = LundunHudArt.Pill; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 0.8f; }
        Button b = g.AddComponent<Button>(); b.targetGraphic = im;
        b.onClick.AddListener(() => click());
        RectTransform rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        GameObject tg = new GameObject("Text", typeof(RectTransform));
        tg.transform.SetParent(g.transform, false);
        RectTransform trt = (RectTransform)tg.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        t = Text(tg, 38f);
        return g;
    }

    static TextMeshProUGUI Text(GameObject g, float size)
    {
        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = Color.white;
        t.fontStyle = FontStyles.Bold; t.raycastTarget = false; t.richText = true;
        return t;
    }

    // ------------------------------------------------------------------ rooms (shared helpers)
    /// A person standing still where they're put (no wandering, no NavMesh).
    public static GameObject Person(Vector3 at, float yaw, List<GameObject> keep)
    {
        LundunPopulation pop = LundunPopulation.Instance;
        if (pop == null) return null;
        GameObject g = pop.NewPerson(null);
        if (g == null) return null;
        NPCBrain b = g.GetComponent<NPCBrain>(); if (b != null) b.enabled = false;
        UnityEngine.AI.NavMeshAgent a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (a != null) a.enabled = false;
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        g.SetActive(true);
        foreach (Animator an in g.GetComponentsInChildren<Animator>(true)) an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (keep != null) keep.Add(g);
        return g;
    }

    public static void Solid(GameObject room, Vector3 c, Vector3 size)
    {
        BoxCollider b = room.AddComponent<BoxCollider>();
        b.center = c; b.size = size;
    }

    public static void Lamp(Transform parent, Vector3 at, float range, float intensity, Color colour)
    {
        GameObject lg = new GameObject("RoomLight");
        lg.transform.SetParent(parent, false);
        lg.transform.localPosition = at;
        Light li = lg.AddComponent<Light>();
        li.type = LightType.Point; li.range = range; li.intensity = intensity; li.color = colour; li.shadows = LightShadows.None;
    }

    public static void Words(Transform parent, string text, Vector3 at, float yaw, Vector2 box, float size, Color colour)
    {
        GameObject g = new GameObject("Words");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        TextMeshPro t = g.AddComponent<TextMeshPro>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.text = text; t.fontSize = size; t.color = colour; t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.Normal;
        t.rectTransform.sizeDelta = box;
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Material glass;
    /// Clear, slightly tinted window glass (the flat's floor-to-ceiling windows).
    public static Material Glass()
    {
        if (glass != null) return glass;
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        glass = new Material(s != null ? s : Shader.Find("Unlit/Transparent")) { name = "WalkInGlass" };
        Color c = new Color(0.55f, 0.68f, 0.75f, 0.12f);
        if (glass.HasProperty("_BaseColor")) glass.SetColor("_BaseColor", c);
        glass.color = c;
        if (glass.HasProperty("_Surface"))
        {
            glass.SetFloat("_Surface", 1f); glass.SetFloat("_Blend", 0f);
            glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        if (glass.HasProperty("_Cull")) glass.SetFloat("_Cull", 0f);
        return glass;
    }
}
