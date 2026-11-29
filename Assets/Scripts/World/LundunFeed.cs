using System;
using System.Collections.Generic;
using UnityEngine;

/// G8.4b: LUNDUN FEED. The city's gossip about James's chaos: posts from invented accounts with 2–4 comments in London
/// slang, written as original templates (funny, never cruel; no real people, brands or places outside the game's own).
/// It keeps NO list of its own (the G8.0 rule): every post is made, when the FEED page is opened, from this mode's
/// incident history (LundunIncidents.History, newest first). So:
///   • Story and Free Roam have separate feeds (G8.0 keeps separate histories), both session-only like G8.0
///   • a post only ever comes from a SETTLED record (never VOID, MERGED or HELD: no failed mission attempts), and not
///     from a mission's own scripted wanted level
///   • the same incident always reads the same: its words are picked by a seed from the incident's id
/// Which incidents make a post: police chases (any end) at 1★ or more, WASTED and BUSTED, carjackings, crashes at
/// 18 m/s or more (or any crash a bystander filmed, G8.4a), and street incidents with shots, a death or two or more
/// crimes. Pictures: the incident's CCTV still (G8.1b) when it has one; otherwise "phone footage" when bystanders
/// filmed it (G8.4a's "filmed" note). SHARE on a post shares that incident's card (G8.1a), when it has one.
public static class LundunFeed
{
    public class Comment { public string handle, text; }

    public class Post
    {
        public string id, handle, text, when, tag;
        public Color tagColour;
        public int filmed;
        public Texture still;
        public bool shareable;
        public readonly List<Comment> comments = new List<Comment>();
    }

    public const float BigCrash = 18f;
    public const int MaxPosts = 25;

    /// Session count of posts the player has seen, per mode (the FEED tab shows how many are new).
    static readonly int[] seen = new int[2];

    // ------------------------------------------------------------------ which incidents
    public static bool Worthy(LundunIncident r, int filmed)
    {
        if (r == null || !LundunIncidents.Eligible(r) || r.scripted) return false;      // settled only; not a mission's own wanted level
        switch (r.kind)
        {
            case LundunIncidentKind.Chase: return r.peakStars >= 1 && r.end != LundunIncidentEnd.Abandoned && r.end != LundunIncidentEnd.Mission;
            case LundunIncidentKind.Wasted:
            case LundunIncidentKind.Busted:
            case LundunIncidentKind.Carjack: return true;
            case LundunIncidentKind.Crash: return r.maxImpact >= BigCrash || filmed > 0;
            case LundunIncidentKind.Street: return r.shots > 0 || r.kills > 0 || r.crimes >= 2;
        }
        return false;
    }

    static int Filmed(LundunIncident r)
    {
        object o;
        if (r != null && LundunIncidents.TryGetSettled(r.id, "filmed", out o) && o is int) return (int)o;
        return 0;
    }

    /// This mode's feed, newest first (at most 25).
    public static List<Post> Posts()
    {
        List<Post> l = new List<Post>();
        foreach (LundunIncident r in LundunIncidents.History)
        {
            int f = Filmed(r);
            if (!Worthy(r, f)) continue;
            l.Add(Make(r, f));
            if (l.Count >= MaxPosts) break;
        }
        return l;
    }

    public static int Count()
    {
        int n = 0;
        foreach (LundunIncident r in LundunIncidents.History) if (Worthy(r, Filmed(r))) n++;
        return Mathf.Min(n, MaxPosts);
    }

    static int Mode { get { return LundunGame.IsStory ? 1 : 0; } }
    /// Posts that weren't there the last time the FEED page was open (this mode, this session).
    public static int Unseen { get { return Mathf.Max(0, Count() - seen[Mode]); } }
    public static void MarkSeen() { seen[Mode] = Count(); }

    // ------------------------------------------------------------------ one post
    public enum Topic { Escaped, Busted, Wasted, Crash, Carjack, Shots, Fight }

    public static Topic TopicOf(LundunIncident r)
    {
        switch (r.kind)
        {
            case LundunIncidentKind.Wasted: return Topic.Wasted;
            case LundunIncidentKind.Busted: return Topic.Busted;
            case LundunIncidentKind.Crash: return Topic.Crash;
            case LundunIncidentKind.Carjack: return Topic.Carjack;
            case LundunIncidentKind.Street: return r.shots > 0 || r.kills > 0 ? Topic.Shots : Topic.Fight;
        }
        if (r.end == LundunIncidentEnd.Wasted) return Topic.Wasted;
        if (r.end == LundunIncidentEnd.Busted) return Topic.Busted;
        return Topic.Escaped;
    }

    public static Post Make(LundunIncident r, int filmed)
    {
        System.Random rng = new System.Random(Seed(r.id));
        Topic t = TopicOf(r);
        Post p = new Post { id = r.id, filmed = filmed };
        p.handle = Handle(rng);
        p.text = Fill(Pick(rng, PostLines[(int)t]), r);
        p.when = Ago(r.endReal ?? r.startReal);
        p.tag = t == Topic.Escaped ? "ESCAPED" : t == Topic.Busted ? "BUSTED" : t == Topic.Wasted ? "WASTED" : t == Topic.Crash ? "CRASH" : t == Topic.Carjack ? "CARJACKING" : t == Topic.Shots ? "SHOTS FIRED" : "FIGHT";
        p.tagColour = t == Topic.Wasted ? new Color(0.9f, 0.25f, 0.2f) : t == Topic.Busted ? new Color(0.35f, 0.6f, 1f) : new Color(1f, 0.66f, 0.18f);
        object o;
        if (LundunIncidents.TryGetSettled(r.id, "still", out o) && o is LundunCctvStill) p.still = ((LundunCctvStill)o).Texture;
        p.shareable = LundunShareCard.Eligible(r);
        int n = 2 + rng.Next(3);                                                     // 2–4 comments
        List<string> pool = new List<string>(CommentLines[(int)t]);
        pool.AddRange(Anywhere);
        if (filmed > 0) pool.AddRange(Filming);
        for (int i = 0; i < n && pool.Count > 0; i++)
        {
            int k = rng.Next(pool.Count);
            p.comments.Add(new Comment { handle = Handle(rng), text = Fill(pool[k], r) });
            pool.RemoveAt(k);                                                       // no comment twice on one post
        }
        return p;
    }

    public static int Seed(string id)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (char c in id ?? "") { h ^= c; h *= 16777619; }
            return (int)(h & 0x7FFFFFFF);
        }
    }

    static string Pick(System.Random rng, string[] a) { return a[rng.Next(a.Length)]; }

    /// {district} {street} {stars} {mins} {cops} {ride} {when}
    public static string Fill(string s, LundunIncident r)
    {
        string district = !string.IsNullOrEmpty(r.endDistrict) ? r.endDistrict : !string.IsNullOrEmpty(r.startDistrict) ? r.startDistrict : "the ends";
        string street = !string.IsNullOrEmpty(r.endStreet) ? r.endStreet : !string.IsNullOrEmpty(r.startStreet) ? r.startStreet : "the high road";
        int mins = Mathf.Max(1, Mathf.RoundToInt(r.Duration / 60f));
        string ride = string.IsNullOrEmpty(r.vehicle) ? "on foot" : "in a " + r.vehicle.ToLowerInvariant();
        bool night = r.startHour >= 0f && (r.startHour >= 20f || r.startHour < 5f);
        return s.Replace("{district}", district).Replace("{street}", street)
                .Replace("{stars}", Mathf.Clamp(r.peakStars, 1, 5) + "★")
                .Replace("{mins}", mins == 1 ? "a minute" : mins + " minutes")
                .Replace("{cops}", Mathf.Max(2, r.policeCars).ToString())
                .Replace("{ride}", ride)
                .Replace("{when}", night ? "at this time of night" : "in broad daylight");
    }

    /// "just now", "4m", "2h", "yesterday" from the record's real time ("yyyy-MM-dd HH:mm").
    public static string Ago(string real)
    {
        DateTime t;
        if (string.IsNullOrEmpty(real) || !DateTime.TryParseExact(real, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t)) return "";
        TimeSpan d = DateTime.Now - t;
        if (d.TotalMinutes < 1.5) return "just now";
        if (d.TotalMinutes < 60) return Mathf.FloorToInt((float)d.TotalMinutes) + "m";
        if (d.TotalHours < 24) return Mathf.FloorToInt((float)d.TotalHours) + "h";
        return d.TotalDays < 2 ? "yesterday" : Mathf.FloorToInt((float)d.TotalDays) + "d";
    }

    // ------------------------------------------------------------------ invented accounts
    static readonly string[] HandleFront = { "night", "south", "east", "north", "west", "bus", "corner", "rainy", "chicken", "estate", "pigeon", "tube", "fox", "kebab", "late", "big", "lil", "real", "its", "auntie" };
    static readonly string[] HandleBack = { "bus", "side", "shop", "watcher", "critic", "runner", "talks", "views", "dan", "jade", "kemi", "tunde", "priya", "macca", "shaz", "dee", "ty", "lola", "reece", "mo" };

    static string Handle(System.Random rng)
    {
        string a = HandleFront[rng.Next(HandleFront.Length)], b = HandleBack[rng.Next(HandleBack.Length)];
        switch (rng.Next(4))
        {
            case 0: return "@" + a + "_" + b;
            case 1: return "@" + a + b + rng.Next(2, 99);
            case 2: return "@" + b + "." + a;
            default: return "@" + a + b;
        }
    }

    // ------------------------------------------------------------------ the words (original; London slang; never cruel)
    // index = (int)Topic
    static readonly string[][] PostLines =
    {
        new[] {   // Escaped
            "Police chase through {district} just now. {stars} and he LOST them. How??",
            "Helicopter over {district} for {mins} and they still didn't get him",
            "{cops} police cars down {street} and the guy just vanished",
            "Man did a whole lap of {district} with the feds behind him and got away. Unreal",
            "Sirens everywhere in {district}, chase went on {mins}. Last I saw he was {ride} and gone",
            "Whoever was in that chase through {district}, they're long gone now",
            "Police cars everywhere in {district} and nobody in the back of any of them",
            "{mins} of sirens round {street} and they came away with nothing",
        },
        new[] {   // Busted
            "Police finally boxed someone in on {street}. {mins} of chaos, over",
            "Caught. {stars} chase ends in {district}",
            "Old bill got their man on {street}. Whole road blocked off",
            "Arrest on {street} after a chase round {district}. Cuffs on, done",
            "Chase through {district} ends with someone face down on {street}",
            "{stars} chase and it ends outside the chicken shop on {street}. Classic",
            "Police blocked off {street} and that was that. Game over for someone",
        },
        new[] {   // Wasted
            "Chase through {district} ended badly. Ambulances on {street} now",
            "Whatever was going on in {district} is over. Paramedics on scene",
            "Road closed on {street}. Something serious went down",
            "Loads of blue lights on {street}. Hope everyone's alright",
            "Avoid {street} for a bit. Police and ambulance everywhere",
        },
        new[] {   // Crash
            "Massive crash on {street}, {district}. That car's in bits",
            "Just heard the loudest bang on {street}. Someone's had a nightmare",
            "Crash on {street} {when}. How do you even manage that",
            "Car vs {street}. {street} won",
            "Someone's just parked in a wall on {street}",
            "Glass all over {street}. Mind your tyres",
            "Big smash in {district}. Traffic going nowhere on {street}",
        },
        new[] {   // Carjack
            "Someone just got pulled out their car on {street}",
            "Carjacking in {district} {when}. Lock your doors man",
            "Bloke took someone's car on {street} like it was his. Driver's just stood there",
            "Saw a car get taken outside the shops on {street}. Mad",
            "Guy got his car nicked at the lights on {street}. Didn't even put up a fight",
            "Car taken right in front of everyone on {street}. {district} is wild",
        },
        new[] {   // Shots
            "Gunshots in {district}?? Stay inside people",
            "Heard shots near {street}. Everyone running",
            "Police all over {district} after shots on {street}. Avoid the area",
            "Was that gunshots or a car backfiring on {street}? Everyone's acting like it was gunshots",
            "Shots in {district} {when}. Not the one",
        },
        new[] {   // Fight
            "Fight kicked off on {street}",
            "Bare shouting on {street} then it went off",
            "Scuffle outside the shops on {street}. Police on the way",
            "Two grown men fighting on {street} over nothing probably",
            "Someone just got clipped on {street}. Everyone's filming obviously",
        },
    };

    static readonly string[][] CommentLines =
    {
        new[] { "the feds were NOT ready", "he lost them like it was nothing", "{stars} and still got away??", "bro had half the police in {district} on him", "they'll catch him eventually. maybe", "that's a film, not a chase", "the helicopter man's having a bad day", "he knows the back roads, you can tell", "pure film ting", "the getaway was too clean" },
        new[] { "caught in 4K", "should've took the night bus", "the old bill always win in the end", "bro's getting his one phone call", "and that's how you end up on the news", "he had a good run tbf", "the cuffs came out quick", "not the way he planned his day" },
        new[] { "that's a hospital trip", "hope they're alright fr", "nah that was always ending one way", "stay safe out there people", "that road's cursed", "proper scary stuff" },
        new[] { "insurance company crying rn", "who taught him to drive", "the lamppost had family bruv", "that car's a write-off", "the parking was ambitious", "my nan drives better and she's 84", "that bus lane was not for you bro", "the speed bumps tried to warn him" },
        new[] { "lock your doors people", "man just took the car and left", "the driver's face tho", "taxi prices got him desperate", "this is why I take the bus", "the confidence is mad", "imagine coming out the shop and your car's gone" },
        new[] { "stay inside everyone", "this is why I don't go out", "{district} is not the one today", "praying everyone's ok", "doors locked, curtains shut", "heard it from three streets away" },
        new[] { "it's always {street}", "someone call someone", "over what tho", "keep your head down round there", "over a parking space probably", "both of them lost tbh" },
    };

    static readonly string[] Anywhere =
    {
        "only in {district} man", "nah this city is mad", "I was literally just there", "this is why I don't leave the house",
        "sending this to the group chat", "can someone explain what I just saw", "sirens all night, can't sleep",
        "London never sleeps fr", "my mum's gonna ask me about this", "every day something new in {district}",
        "and they wonder why rent is so high round here", "this city has no chill", "I need to move to the countryside",
        "the group chat is going off", "my cousin lives on that road", "{district} stays undefeated", "lowkey the most exciting thing this week",
        "bro woke up and chose chaos", "can't make this up", "the night bus will have stories tonight",
    };

    static readonly string[] Filming =
    {
        "who's filming this bruv", "whoever filmed this deserves a raise", "the camera work is actually decent", "everyone just got their phones out lol",
        "the cameraman never misses", "there's definitely a video of this somewhere", "the person filming is braver than me",
    };
}
