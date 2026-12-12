using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G8.4b: the pause menu's FEED tab (both modes; each mode has its own feed, from its own incident history). Newest post
/// first; each post: the account and how long ago, what happened (FEED tag), the CCTV still or "phone footage" when
/// there is one, how many people filmed it, SHARE (the incident's card, G8.1a) when it has one, then 2–4 comments.
/// Scrolls when it's long. The tab reads "FEED 3" while there are posts you haven't seen this session.
public partial class LundunSettings
{
    private GameObject feedTab;
    private RectTransform feedList;
    private TextMeshProUGUI feedNote, feedTabLabel;
    private ScrollRect feedScroll;

    const float FeedPad = 18f;

    void BuildFeed(RectTransform panel)
    {
        feedTab = Rect("FeedTab", panel).gameObject; Stretch((RectTransform)feedTab.transform);
        RectTransform ft = (RectTransform)feedTab.transform;
        TextMeshProUGUI title = Text(ft, "LUNDUN FEED", 30, Accent);
        title.characterSpacing = 10f; title.fontStyle = FontStyles.Bold;
        Top(title.rectTransform, -180f, 44f);
        RectTransform view = Rect("View", ft);
        view.anchorMin = new Vector2(0f, 0f); view.anchorMax = new Vector2(1f, 1f);
        view.offsetMin = new Vector2(40f, 210f); view.offsetMax = new Vector2(-40f, -232f);
        view.gameObject.AddComponent<RectMask2D>();
        Image catcher = view.gameObject.AddComponent<Image>(); catcher.color = new Color(0f, 0f, 0f, 0.001f);
        feedList = Rect("List", view);
        feedList.anchorMin = new Vector2(0f, 1f); feedList.anchorMax = new Vector2(1f, 1f); feedList.pivot = new Vector2(0.5f, 1f);
        feedList.anchoredPosition = Vector2.zero; feedList.sizeDelta = new Vector2(0f, 100f);
        feedScroll = view.gameObject.AddComponent<ScrollRect>();
        feedScroll.content = feedList; feedScroll.horizontal = false; feedScroll.vertical = true; feedScroll.movementType = ScrollRect.MovementType.Clamped;
        feedScroll.scrollSensitivity = 30f; feedScroll.viewport = view;
        feedNote = Text(ft, "", 21, Dim);
        feedNote.alignment = TextAlignmentOptions.Center; feedNote.textWrappingMode = TextWrappingModes.Normal;
        RectTransform nr = feedNote.rectTransform;
        nr.anchorMin = nr.anchorMax = new Vector2(0.5f, 0f); nr.pivot = new Vector2(0.5f, 0f);
        nr.anchoredPosition = new Vector2(0f, 152f); nr.sizeDelta = new Vector2(880f, 52f);
        Transform tabT = panel.Find("Tab_FEED");
        if (tabT != null) feedTabLabel = tabT.GetComponentInChildren<TextMeshProUGUI>();
        feedTab.SetActive(false);
    }

    /// The tab's label: "FEED" or "FEED 3" (new posts this session). Called while the menu is open.
    /// G8.8a Pass 2: straight to the FEED (the TV in James's flat).
    public void OpenFeed() { Open(); if (IsOpen) SetTab(6); }

    void FeedTabLabel()
    {
        if (feedTabLabel == null) return;
        int n = (feedTab != null && feedTab.activeSelf) ? 0 : LundunFeed.Unseen;
        string want = n > 0 ? "FEED <color=#FFA82E>" + n + "</color>" : "FEED";
        if (feedTabLabel.text != want) { feedTabLabel.richText = true; feedTabLabel.text = want; }
    }

    void RefreshFeed()
    {
        if (feedList == null) return;
        for (int i = feedList.childCount - 1; i >= 0; i--) Destroy(feedList.GetChild(i).gameObject);
        System.Collections.Generic.List<LundunFeed.Post> posts = LundunFeed.Posts();
        float width = ((RectTransform)feedList.parent).rect.width;
        if (width < 100f) width = 920f;
        float y = 0f;
        foreach (LundunFeed.Post p in posts) y -= FeedCard(p, y, width) + 14f;
        feedList.sizeDelta = new Vector2(0f, Mathf.Max(100f, -y));
        feedList.anchoredPosition = Vector2.zero;
        feedNote.text = posts.Count == 0
            ? "Nothing yet. Give the city something to talk about: police chases, big crashes, carjackings."
            : "Lundun's talking. Posts come from what happened this session" + (LundunGame.IsStory ? " in the story." : " in Free Roam.");
        LundunFeed.MarkSeen();
        FeedTabLabel();
    }

    /// One post. Returns its height.
    float FeedCard(LundunFeed.Post p, float y, float width)
    {
        float inner = width - FeedPad * 2f;
        RectTransform card = Rect("Post_" + p.id, feedList);
        card.anchorMin = new Vector2(0f, 1f); card.anchorMax = new Vector2(1f, 1f); card.pivot = new Vector2(0.5f, 1f);
        Image bg = card.gameObject.AddComponent<Image>();
        bg.sprite = LundunHudArt.Pill; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 2.4f;
        bg.color = new Color(1f, 1f, 1f, 0.06f);

        float cy = -FeedPad;
        // the account, how long ago, and the tag
        TextMeshProUGUI who = Text(card, "<b>" + p.handle + "</b>  <color=#FFFFFF88>· " + p.when + "</color>", 22, Accent);
        who.richText = true; who.alignment = TextAlignmentOptions.MidlineLeft;
        Place(who.rectTransform, FeedPad, cy, inner * 0.7f, 32f);
        TextMeshProUGUI tag = Text(card, p.tag, 18, p.tagColour);
        tag.alignment = TextAlignmentOptions.MidlineRight; tag.characterSpacing = 6f; tag.fontStyle = FontStyles.Bold;
        Place(tag.rectTransform, FeedPad + inner * 0.5f, cy, inner * 0.5f, 32f);
        cy -= 38f;

        // what happened
        TextMeshProUGUI body = Text(card, p.text, 25, Color.white);
        body.alignment = TextAlignmentOptions.TopLeft; body.textWrappingMode = TextWrappingModes.Normal;
        float bh = Mathf.Ceil(body.GetPreferredValues(p.text, inner, 0f).y) + 4f;
        Place(body.rectTransform, FeedPad, cy, inner, bh);
        cy -= bh + 10f;

        // the picture (CCTV still, or phone footage), filmed by, SHARE
        bool pic = p.still != null || p.filmed > 0;
        float rowH = pic ? 180f : (p.filmed > 0 || p.shareable ? 56f : 0f);
        if (pic)
        {
            RectTransform frame = Rect("Picture", card);
            Place(frame, FeedPad, cy, 320f, 180f);
            Image fb = frame.gameObject.AddComponent<Image>(); fb.color = new Color(0f, 0f, 0f, 0.85f); fb.raycastTarget = false;
            if (p.still != null)
            {
                RectTransform ri = Rect("Still", frame); Stretch(ri);
                RawImage raw = ri.gameObject.AddComponent<RawImage>(); raw.texture = p.still; raw.raycastTarget = false;
                TextMeshProUGUI cam = Text(frame, "CCTV", 16, new Color(1f, 1f, 1f, 0.85f));
                cam.alignment = TextAlignmentOptions.TopLeft; cam.characterSpacing = 4f;
                Place(cam.rectTransform, 8f, -6f, 120f, 22f);
            }
            else
            {
                RectTransform play = Img(frame, LundunHudArt.Gas, new Color(1f, 1f, 1f, 0.85f), 64f);   // a triangle, turned to "play"
                play.anchorMin = play.anchorMax = new Vector2(0.5f, 0.5f); play.anchoredPosition = new Vector2(0f, 14f);
                play.localRotation = Quaternion.Euler(0f, 0f, -90f);
                TextMeshProUGUI ph = Text(frame, "PHONE FOOTAGE", 18, new Color(1f, 1f, 1f, 0.8f));
                ph.characterSpacing = 4f;
                Place(ph.rectTransform, 0f, -138f, 320f, 30f);
            }
        }
        float sideX = FeedPad + (pic ? 340f : 0f);
        if (p.filmed > 0)
        {
            TextMeshProUGUI fl = Text(card, "Filmed by " + p.filmed + (p.filmed == 1 ? " person" : " people") + " nearby", 21, Dim);
            fl.alignment = TextAlignmentOptions.MidlineLeft;
            Place(fl.rectTransform, sideX, cy - (pic ? 8f : 4f), inner - (sideX - FeedPad) - 220f, 40f);
        }
        if (p.shareable)
        {
            RectTransform sb = Rect("Share", card);
            sb.anchorMin = sb.anchorMax = new Vector2(1f, 1f); sb.pivot = new Vector2(1f, 1f);
            sb.anchoredPosition = new Vector2(-FeedPad, cy - (pic ? 120f : 0f)); sb.sizeDelta = new Vector2(200f, 56f);
            Image si = sb.gameObject.AddComponent<Image>();
            si.sprite = LundunHudArt.Pill; si.type = Image.Type.Sliced; si.pixelsPerUnitMultiplier = 0.67f; si.color = Ink;
            Button b = sb.gameObject.AddComponent<Button>(); b.targetGraphic = si;
            string id = p.id;
            b.onClick.AddListener(() => { LundunShareCard.Share(id, sb); LundunHaptics.Light(); });
            sb.gameObject.AddComponent<LundunPressFX>();
            TextMeshProUGUI sl = LundunCctvClips.ShareLabel(sb); sl.text = "SHARE"; sl.fontSize = 22f;
        }
        if (rowH > 0f) cy -= rowH + 12f;

        // comments
        foreach (LundunFeed.Comment c in p.comments)
        {
            string line = "<color=#FFA82E>" + c.handle + "</color>  " + c.text;
            TextMeshProUGUI ct = Text(card, line, 20, new Color(1f, 1f, 1f, 0.78f));
            ct.richText = true; ct.alignment = TextAlignmentOptions.TopLeft; ct.textWrappingMode = TextWrappingModes.Normal;
            float ch = Mathf.Ceil(ct.GetPreferredValues(line, inner - 24f, 0f).y) + 2f;
            Place(ct.rectTransform, FeedPad + 24f, cy, inner - 24f, ch);
            cy -= ch + 6f;
        }
        float h = -cy + FeedPad - 6f;
        card.anchoredPosition = new Vector2(0f, y); card.sizeDelta = new Vector2(0f, h);
        return h;
    }

    static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
    }
}
