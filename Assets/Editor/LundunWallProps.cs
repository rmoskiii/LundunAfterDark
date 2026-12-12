// G8.6a Pass 2 (B3b, B4): wall and roof props, and tower cranes. Added at the very end of the dressing (Lundun → 13,
// which Lundun → 21 runs), with their own random numbers, so nothing that was already placed moves.
//   walls     satellite dishes, air-con units, burglar-alarm boxes, window boxes, To Let / For Sale boards (made-up
//             agents), boarded-up windows, downpipes on side and back walls. Each on the building types that would
//             have it, placed on the kit's real windows (Generator.KitSpotsFor) and kept clear of doors, CCTV, shop
//             fronts and scaffolding. Above head height (the boards too), so no colliders.
//   roofs     water tanks, plant rooms, air-con condensers, vents and roof rails on flat roofs; TV aerials on chimneys.
//   cranes    London tower cranes by the tall buildings: 2 on the Peninsula, 1 at Canary Quay, 1 by Knightsbury Circus
//             (and 1 in Brixtun when its expansion is dressed). Lattice from the cutout material, red aircraft lights
//             from the glow material (no real lights), a collider on the mast.
// Everything goes into the dressing's existing three materials and 100 m blocks. With the plain boxes (Lundun → 21b)
// there are no kit spots, so none of the wall or roof props appear; the cranes don't need the kit.
using System;
using System.Collections.Generic;

namespace LundunGreybox
{
    public static partial class Generator
    {
        static Random wrng, trng;
        // How thickly the props are spread, and the most of each one in one dressing run. The city, Brixtun and Kingsmere
        // are dressed separately and the budget (about +60k triangles, about 4 MB) is for all three together.
        const double Dense = 0.22;
        const double CapK = 1.0;
        static int Cap(int n) { return (int)Math.Round(n * CapK); }
        static readonly Dictionary<string, int> propTris = new Dictionary<string, int>();
        static int Tris() { return (mSolid.tri.Count + mCut.tri.Count + mGlow.tri.Count) / 3; }
        static void Book(string what, int before) { int c; propTris.TryGetValue(what, out c); propTris[what] = c + Tris() - before; }
        static readonly HashSet<KitPlan> scaffolded = new HashSet<KitPlan>();      // filled by Scaffold (L3)
        static readonly string[] Agents = { "HADDOW & PRIDE", "ORCHARD & VALE", "BRAMLEY GREEN", "QUILL & STONE", "LARKSPUR HOMES", "MERIDIAN MOVES" };

        // ------------------------------------------------------------------ atlas additions (appended: nothing earlier moves)
        static void WallPropsAtlas(DressAtlas a)
        {
            // all in the unused ends of the atlas's shelves (AllocTail), so the atlas stays the same size
            int x, y;
            foreach (var kv in new Dictionary<string, string> {
                { "wp_dish", "e6e6e2" }, { "wp_dishback", "8f9294" }, { "wp_ac", "cfd1cf" }, { "wp_grille", "3e4245" },
                { "wp_alarmblue", "1f5fbf" }, { "wp_alarmred", "c8202a" }, { "wp_alarmyellow", "eec21c" }, { "wp_alarmwhite", "eeeeea" },
                { "wp_trough", "3b2a20" }, { "wp_terracotta", "a4522f" }, { "wp_foliage", "3d6b2c" }, { "wp_flowerpink", "d9467a" },
                { "wp_flowerred", "c8202a" }, { "wp_flowerwhite", "f2f0e8" }, { "wp_ply", "b48d5c" }, { "wp_pipe", "1e1f21" },
                { "wp_tank", "9aa0a2" }, { "wp_plant", "b3b6b5" }, { "wp_vent", "7f8589" }, { "wp_rail", "c9ccc9" },
                { "wp_craneyellow", "e8b400" }, { "wp_cab", "efeee8" }, { "wp_cabglass", "2a3a48" }, { "wp_weight", "8d8a84" },
                { "wp_redlight", "ff2414" } })
                if (a.AllocTail(kv.Key, 16, 16, out x, out y)) a.Fill(x, y, 16, 16, Col.Hex(kv.Value));
            foreach (string ag in Agents)
            {
                TailSign(a, "wp_let_" + ag, "TO LET", ag, Col.Hex("ffffff"), Col.Hex("1b2766"), Col.Hex("c8202a"));
                TailSign(a, "wp_sale_" + ag, "FOR SALE", ag, Col.Hex("1b2766"), Col.Hex("ffffff"), Col.Hex("eec21c"));
            }
            // crane lattice: chords round the edge, a zig-zag of diagonals, transparent between (cutout material)
            if (a.AllocTail("wp_lattice", 48, 48, out x, out y))
            {
                Col c = Col.Hex("e8b400");
                for (int i = 0; i < 48; i++)
                    for (int j = 0; j < 48; j++)
                    {
                        bool chord = i < 3 || i >= 45 || j < 2 || j >= 46;
                        int d1 = Math.Abs(i - j), d2 = Math.Abs(i - (47 - j));
                        bool brace = j < 24 ? d1 < 2 : d2 < 2;
                        if (chord || brace) a.Put(x + i, y + j, chord ? c : c.Scale(0.85), 1);
                    }
            }
            // G8.6a Pass 3: a helipad (yellow ring, white H on dark grey)
            if (a.AllocTail("wp_helipad", 64, 64, out x, out y))
            {
                Col bg = Col.Hex("3a3d40"), ring = Col.Hex("eec21c"), hcol = Col.Hex("f2f2ee");
                for (int i = 0; i < 64; i++)
                    for (int j = 0; j < 64; j++)
                    {
                        double dx = i - 31.5, dy = j - 31.5, r = Math.Sqrt(dx * dx + dy * dy);
                        Col c = bg;
                        if (r > 25 && r < 29) c = ring;
                        bool hh = (Math.Abs(dx + 9) < 3 || Math.Abs(dx - 9) < 3) && Math.Abs(dy) < 14 || Math.Abs(dy) < 2.5 && Math.Abs(dx) < 10;
                        if (hh) c = hcol;
                        a.Put(x + i, y + j, c, 1);
                    }
            }
            // G8.6a Pass 3 swatches (appended after everything Pass 2 put in the atlas)
            foreach (var kv in new Dictionary<string, string> { { "wp_ledwhite", "dfeaff" }, { "wp_bmu", "d9dbd6" } })
                if (a.AllocTail(kv.Key, 16, 16, out x, out y)) a.Fill(x, y, 16, 16, Col.Hex(kv.Value));
        }

        /// An estate agent's board: what it is in big letters, the agent's name under it.
        static void TailSign(DressAtlas a, string name, string what, string agent, Col bg, Col fg, Col band)
        {
            int x, y;
            if (!a.AllocTail(name, 96, 72, out x, out y)) return;
            a.Fill(x, y, 96, 72, bg);
            a.Fill(x, y + 62, 96, 10, band);
            a.Text(what, x + 6, y + 30, 84, 28, fg, 0.5, DressAtlas.Align.Centre);
            a.Text(agent, x + 4, y + 8, 88, 16, fg, 0.42, DressAtlas.Align.Centre);
        }

        // ------------------------------------------------------------------ the pass
        static void DressWallProps()
        {
            wrng = new Random(6262);
            trng = new Random(6363);                    // G8.6a Pass 3: tower tops have their own numbers, so Pass 2's props don't move
            propTris.Clear();
            int dishes = 0, acs = 0, alarms = 0, boxes = 0, boards = 0, boarded = 0, pipes = 0, roof = 0, aerials = 0;
            foreach (BuildingInfo b in blds)
            {
                KitSpots s = KitSpotsFor(b);
                KitPlan p = KitPlanFor(b);
                if (s == null || p == null) continue;
                bool scaff = scaffolded.Contains(p);
                KitType t = p.type;
                bool knight = t == KitType.Stucco || t == KitType.Georgian || t == KitType.Mansion;
                bool estate = t == KitType.Deck || t == KitType.Maisonette || t == KitType.EstParade || t == KitType.EstTower;
                bool house = t == KitType.Terrace || t == KitType.Infill || knight;
                List<double[]> taken = new List<double[]>();       // x, y, z, r of everything put on this building

                // windows by wall and storey (so a prop can look for wall space beside a window)
                foreach (WinSpot w in s.windows)
                {
                    if (w.k == 'D') continue;
                    bool upper = w.storeyY > 1.0;
                    if (!upper && !estate) continue;
                    if (w.front && scaff) continue;
                    double r = wrng.NextDouble();
                    // boarded-up windows: the estates, a few in Peckam
                    double pBoard = estate ? 0.012 : (t == KitType.Terrace || t == KitType.Parade) && b.district == "D_PECKAM" ? 0.004 : 0; pBoard *= Dense;
                    if (r < pBoard && boarded < Cap(60)) { { int t0 = Tris(); bool ok = Boarded(w); Book("boarded windows", t0); if (ok) { boarded++; continue; } } }
                    if (!upper) continue;
                    r = wrng.NextDouble();
                    // window boxes: Knightsbury's first floors, now and then a Peckam terrace
                    double pBox = w.front && w.sill && w.storeyY < 5 ? (knight ? 0.38 : t == KitType.Terrace ? 0.06 : 0) : 0; pBox *= Dense;
                    if (r < pBox && boxes < Cap(320) && Clear(taken, Mid(w, 0.2), 0.6)) { { int t0 = Tris(); WindowBox(w); Book("window boxes", t0); Take(taken, Mid(w, 0.2), 0.6); boxes++; continue; } }
                    r -= pBox;
                    // satellite dishes beside a window (high), mostly Peckam and the estates, few in Knightsbury
                    double pDish = estate ? 0.06 : t == KitType.Terrace || t == KitType.Parade || t == KitType.Infill || t == KitType.Pub ? 0.045 : knight ? 0.006 : t == KitType.Warehouse ? 0.01 : 0; pDish *= Dense;
                    if (!w.front) pDish *= 1.6;
                    if (r < pDish && dishes < Cap(450))
                    {
                        int side = wrng.Next(2) == 0 ? -1 : 1;
                        double[] q;
                        if (Beside(s, w, side, 0.75, w.y1 - 0.25, out q) && Clear(taken, q, 3.0)) { { int t0 = Tris(); Dish(q, w.o, side); Take(taken, q, 3.0); dishes++; Book("satellite dishes", t0); } }
                        continue;
                    }
                    r -= pDish;
                    // air-con units under a window: parades' and warehouses' backs and sides, the estates' shops, offices
                    double pAc = !w.front && (t == KitType.Parade || t == KitType.Warehouse || t == KitType.EstParade || t == KitType.Pub) ? 0.12 : w.front && t == KitType.Warehouse ? 0.03 : 0; pAc *= Dense;
                    if (r < pAc && acs < Cap(360))
                    {
                        double[] q = Mid(w, -0.62);
                        if (Clear(taken, q, 1.2)) { { int t0 = Tris(); AirCon(q, w.o, (w.b - w.a).Norm); Take(taken, q, 1.2); acs++; Book("air-con units", t0); } }
                        continue;
                    }
                }

                // burglar-alarm boxes: one on the front of a house, beside a first-floor window
                if ((house || t == KitType.Pub) && !scaff)
                {
                    int want = t == KitType.Terrace || t == KitType.Stucco || t == KitType.Georgian ? Math.Max(1, (int)Math.Round(p.W / 7.0)) : 1;
                    for (int i = 0; i < want && alarms < Cap(260); i++)
                    {
                        if (wrng.NextDouble() > 0.42 * Dense) continue;
                        WinSpot w = PickWindow(s, true, 2.0, 6.5);
                        double[] q;
                        if (w != null && Beside(s, w, wrng.Next(2) == 0 ? -1 : 1, 0.55, w.y1 - 0.1, out q) && Clear(taken, q, 1.0)) { { int t0 = Tris(); Alarm(q, w.o); Take(taken, q, 1.0); alarms++; Book("alarm boxes", t0); } }
                    }
                }

                // To Let / For Sale boards: now and then on a terrace or stucco house (Knightsbury mostly selling, Peckam letting)
                if ((t == KitType.Terrace || t == KitType.Stucco || t == KitType.Georgian) && !scaff && boards < Cap(40) && wrng.NextDouble() < 0.22 * Dense)
                {
                    WinSpot w = PickWindow(s, true, 2.0, 6.5);
                    double[] q;
                    int sd = wrng.Next(2) == 0 ? -1 : 1;
                    if (w != null && (Beside(s, w, sd, 0.3, w.y1, out q, 0.25) || Beside(s, w, -sd, 0.3, w.y1, out q, 0.25)) && Clear(taken, q, 1.4))
                    {
                        bool sale = knight ? wrng.NextDouble() < 0.7 : wrng.NextDouble() < 0.25;
                        int t0 = Tris();
                        AgentBoard(q, w.o, (w.b - w.a).Norm, (sale ? "wp_sale_" : "wp_let_") + Agents[wrng.Next(Agents.Length)]);
                        Book("agents' boards", t0);
                        Take(taken, q, 1.4); boards++;
                    }
                }

                // downpipes on the side and back walls
                foreach (WallSpot ws in s.walls)
                {
                    if (ws.front || pipes >= Cap(320)) continue;
                    if (wrng.NextDouble() > (estate ? 0.55 : 0.42) * Dense) continue;
                    double L = V2.Dist(ws.a, ws.b);
                    double at = wrng.NextDouble() < 0.5 ? 0.45 : L - 0.45;
                    V2 base0 = ws.a + (ws.b - ws.a).Norm * at + ws.o * 0.09;
                    if (!Clear(taken, new[] { base0.x, (ws.y0 + ws.y1) / 2, base0.z }, 0.8)) continue;
                    { int t0 = Tris(); Downpipe(base0, ws.o, ws.y0, ws.y1); Book("downpipes", t0); }
                    pipes++;
                }

                // flat roofs: tanks, plant rooms, condensers, vents, rails (not the towers: they get theirs below)
                if (t != KitType.Tower && t != KitType.Garages)
                    foreach (RoofSpot rf in s.roofs)
                    {
                        if (rf.hl < 2.6 || rf.hw < 2.6 || roof >= Cap(850) || wrng.NextDouble() > Dense) continue;
                        { int t0 = Tris(); roof += RoofProps(rf, t, estate); Book("roof props", t0); }
                    }

                // TV aerials on the chimneys of houses
                if (house || t == KitType.Pub)
                    foreach (double[] ch in s.chimneys)
                    {
                        if (aerials >= Cap(180) || wrng.NextDouble() > 0.3 * Dense) continue;
                        { int t0 = Tris(); Aerial(new V2(ch[0], ch[1]), ch[2]); Book("aerials", t0); }
                        aerials++;
                    }
            }
            D.Count("wall props: satellite dishes", dishes); D.Count("wall props: air-con units", acs); D.Count("wall props: alarm boxes", alarms);
            D.Count("wall props: window boxes", boxes); D.Count("wall props: agents' boards", boards); D.Count("wall props: boarded windows", boarded);
            // G8.6a Pass 3: tower tops, after everything above so none of it moves
            foreach (BuildingInfo b in blds)
            {
                KitSpots s = KitSpotsFor(b);
                KitPlan p = KitPlanFor(b);
                if (s == null || p == null) continue;
                KitType t = p.type;
                // G8.6a Pass 3: towers — red aircraft lights, the lit crown line, and on the top roof a window-cleaning
                // cradle and sometimes a helipad (the Peninsula's big roofs)
                if (t == KitType.Tower || t == KitType.EstTower)
                {
                    int t0 = Tris();
                    foreach (double[] l in s.lights) SBox(mGlow, new V2(l[0], l[2]), p.r, 0.3, 0.3, l[1] - 0.3, l[1] + 0.3, S("wp_redlight"), true);
                    foreach (CrownSpot c in s.crowns) VQuad(mGlow, c.a + c.o * 0.03, c.b + c.o * 0.03, c.y - 0.35, c.y - 0.05, S("wp_ledwhite"), c.o);
                    RoofSpot best = null;
                    foreach (RoofSpot rf in s.roofs) if (rf.hl >= 4 && rf.hw >= 4 && (best == null || rf.y > best.y + 0.01)) best = rf;
                    if (best != null && t == KitType.Tower) TowerRoof(best, b.district == "D_CANARY_PEN");
                    Book("tower tops", t0);
                }
            }
            foreach (var kv in propTris) D.Count("triangles: " + kv.Key, kv.Value);
            D.Count("wall props: downpipes", pipes); D.Count("roof props", roof); D.Count("roof props: aerials", aerials);
        }

        // ------------------------------------------------------------------ placing
        static double[] Mid(WinSpot w, double dy) { V2 m = (w.a + w.b) * 0.5; return new[] { m.x, w.y0 + dy, m.z }; }
        static bool Clear(List<double[]> taken, double[] q, double r)
        {
            foreach (double[] o in taken) { double dx = o[0] - q[0], dy = o[1] - q[1], dz = o[2] - q[2], rr = o[3] + r; if (dx * dx + dy * dy * 0.5 + dz * dz < rr * rr * 0.25) return false; }
            if (D != null)
                foreach (CctvInfo c in D.cctv) { double dx = c.x - q[0], dy = c.y - q[1], dz = c.z - q[2]; if (dx * dx + dz * dz < 1.44 && Math.Abs(dy) < 1.6) return false; }
            return true;
        }
        static void Take(List<double[]> taken, double[] q, double r) { taken.Add(new[] { q[0], q[1], q[2], r }); }

        /// Wall space beside window w (side -1 left, +1 right as seen from outside): a point `gap` metres past its edge at
        /// height y, if no other opening on that wall is within 0.55 m of it. q = x, y, z on the wall face.
        static bool Beside(KitSpots s, WinSpot w, int side, double gap, double y, out double[] q, double clear = 0.45)
        {
            V2 along = (w.b - w.a).Norm;
            V2 at = side > 0 ? w.b + along * gap : w.a - along * gap;
            q = new[] { at.x, y, at.z };
            foreach (WinSpot o in s.windows)
            {
                if (o == w || V2.Dot(o.o, w.o) < 0.99 || Math.Abs(V2.Dot(o.a - w.a, w.o)) > 0.05) continue;      // itself, another wall
                double s0 = V2.Dot(o.a - at, along), s1 = V2.Dot(o.b - at, along);
                double lo = Math.Min(s0, s1) - clear, hi = Math.Max(s0, s1) + clear;
                if (lo < 0 && hi > 0 && y > o.y0 - 0.6 && y < o.y1 + 0.6) return false;
            }
            // still on the wall? (not past a corner): some window of this wall reaches as far
            double far = 0;
            foreach (WinSpot o in s.windows)
                if (V2.Dot(o.o, w.o) > 0.99 && Math.Abs(V2.Dot(o.a - w.a, w.o)) < 0.05)
                    far = Math.Max(far, Math.Max(side * V2.Dot(o.a - w.a, along), side * V2.Dot(o.b - w.a, along)));
            return side * V2.Dot(at - w.a, along) <= far + 0.5;
        }

        /// A random front window between heights lo and hi (or null).
        static WinSpot PickWindow(KitSpots s, bool front, double lo, double hi)
        {
            List<WinSpot> c = new List<WinSpot>();
            foreach (WinSpot w in s.windows) if (w.k != 'D' && w.front == front && w.storeyY >= lo && w.storeyY < hi) c.Add(w);
            return c.Count == 0 ? null : c[wrng.Next(c.Count)];
        }

        // ------------------------------------------------------------------ the props
        static void Dish(double[] q, V2 o, int side)
        {
            V2 c = new V2(q[0], q[2]);
            double y = q[1];
            // bracket out from the wall, then the dish facing out and a little up, turned towards the side
            Beam(mSolid, new Vec(c.x, y, c.z), new Vec(c.x + o.x * 0.4, y, c.z + o.z * 0.4), 0.025, S("wp_dishback"));     // the bracket
            double yaw = side * (0.35 + wrng.NextDouble() * 0.35);
            V2 f = new V2(o.x * Math.Cos(yaw) - o.z * Math.Sin(yaw), o.x * Math.Sin(yaw) + o.z * Math.Cos(yaw)).Norm;
            double tilt = 0.32;
            Vec n = new Vec(f.x * Math.Cos(tilt), Math.Sin(tilt), f.z * Math.Cos(tilt));
            Vec ctr = new Vec(c.x + o.x * 0.42, y + 0.02, c.z + o.z * 0.42);
            double r = 0.3 + wrng.NextDouble() * 0.12;
            Disc(mSolid, ctr, n, r, 6, 0.07, S("wp_dish"), S("wp_dishback"));
            // the arm and the receiver
            Vec tip = ctr + n * (r * 1.05) + new Vec(0, -r * 0.35, 0);
            Beam(mSolid, ctr + new Vec(0, -r * 0.8, 0), tip, 0.018, S("wp_dishback"));                       // the arm and receiver
        }

        static void AirCon(double[] q, V2 o, V2 along)
        {
            V2 c = new V2(q[0], q[2]) + o * 0.2;
            double y = q[1];
            SBox(mSolid, c, along, 0.42, 0.17, y - 0.3, y + 0.3, S("wp_ac"), true);
            VQuad(mSolid, c + o * 0.172 - along * 0.32, c + o * 0.172 + along * 0.32, y - 0.24, y + 0.24, S("wp_grille"), o);
        }

        static void Alarm(double[] q, V2 o)
        {
            string[] cols = { "wp_alarmblue", "wp_alarmred", "wp_alarmyellow", "wp_alarmwhite" };
            V2 c = new V2(q[0], q[2]) + o * 0.05;
            V2 along = o.Left;
            SBox(mSolid, c, along, 0.15, 0.05, q[1] - 0.2, q[1] + 0.2, S(cols[wrng.Next(cols.Length)]), true);
            SBox(mSolid, c + o * 0.04, along, 0.1, 0.02, q[1] + 0.05, q[1] + 0.16, S("wp_alarmwhite"), true);
        }

        static void WindowBox(WinSpot w)
        {
            V2 along = (w.b - w.a).Norm, m = (w.a + w.b) * 0.5;
            double hl = V2.Dist(w.a, w.b) / 2 + 0.04, y = w.y0;
            V2 c = m + w.o * 0.16;
            SBox(mSolid, c, along, hl, 0.12, y - 0.06, y + 0.14, S(wrng.Next(3) == 0 ? "wp_terracotta" : "wp_trough"), true);
            SBox(mSolid, c, along, hl - 0.03, 0.1, y + 0.14, y + 0.3 + wrng.NextDouble() * 0.06, S("wp_foliage"));
            string[] fl = { "wp_flowerpink", "wp_flowerred", "wp_flowerwhite" };
            if (wrng.NextDouble() < 0.5) SBox(mSolid, c + w.o * 0.03, along, hl - 0.12, 0.07, y + 0.26, y + 0.36, S(fl[wrng.Next(fl.Length)]));
        }

        static bool Boarded(WinSpot w)
        {
            V2 along = (w.b - w.a).Norm;
            V2 a = w.a - along * 0.05 + w.o * 0.035, b = w.b + along * 0.05 + w.o * 0.035;
            if (w.y1 - w.y0 < 0.6 || V2.Dist(a, b) < 0.5) return false;
            VQuad(mSolid, a, b, w.y0 - 0.05, w.y1 + 0.05, S("wp_ply"), w.o);
            return true;
        }

        static void AgentBoard(double[] q, V2 o, V2 along, string sign)
        {
            V2 c = new V2(q[0], q[2]);
            double y = q[1];
            SBox(mSolid, c + o * 0.3, o, 0.3, 0.02, y - 0.04, y + 0.02, S("wp_pipe"));                   // the bracket
            V2 bc = c + o * 0.55;
            UVRect r = A[sign];
            // the board stands out from the wall: one picture each way along the street
            VQuad(mSolid, bc - o * 0.32 + along * 0.01, bc + o * 0.32 + along * 0.01, y - 0.48, y, r, along);
            VQuad(mSolid, bc + o * 0.32 - along * 0.01, bc - o * 0.32 - along * 0.01, y - 0.48, y, r, along * -1);
        }

        static void Downpipe(V2 at, V2 o, double y0, double y1)
        {
            V2 along = o.Left;
            SBox(mSolid, at, along, 0.05, 0.05, y0 + 0.05, y1 - 0.25, S("wp_pipe"));
            SBox(mSolid, at, along, 0.13, 0.09, y1 - 0.45, y1 - 0.2, S("wp_pipe"));                     // the hopper head
        }

        static int RoofProps(RoofSpot rf, KitType t, bool estate)
        {
            bool office = t == KitType.Office || t == KitType.Warehouse;
            double area = rf.hl * rf.hw * 4;
            int want = Math.Max(1, Math.Min(5, (int)(area / 140) + (wrng.NextDouble() < 0.5 ? 1 : 0)));
            V2 f = rf.f.Norm, l = f.Left;
            List<double[]> placed = new List<double[]>();
            int made = 0;
            for (int i = 0; i < want * 3 && made < want; i++)
            {
                double kind = wrng.NextDouble();
                double hl, hw, h;
                if (kind < (estate || office ? 0.25 : 0.1)) { hl = 1.6 + wrng.NextDouble(); hw = 1.1; h = 1.8; }          // water tank
                else if (kind < 0.45 && area > 250) { hl = 2.5 + wrng.NextDouble() * 1.5; hw = 1.8 + wrng.NextDouble(); h = 2.6; }   // plant room
                else if (kind < 0.8) { hl = 0.55; hw = 0.45; h = 0.9; }                                                   // condenser
                else { hl = 0.2; hw = 0.2; h = 0.7; }                                                                      // vent
                double ms = rf.hl - hl - 1.0, md = rf.hw - hw - 1.0;
                if (ms < 0 || md < 0) continue;
                double s = (wrng.NextDouble() * 2 - 1) * ms, d = (wrng.NextDouble() * 2 - 1) * md;
                bool hit = false;
                foreach (double[] o in placed) if (Math.Abs(o[0] - s) < o[2] + hl + 0.6 && Math.Abs(o[1] - d) < o[3] + hw + 0.6) hit = true;
                if (hit) continue;
                placed.Add(new[] { s, d, hl, hw });
                V2 c = rf.c + f * s + l * d;
                double y = rf.y;
                if (h > 2.5) { SBox(mSolid, c, f, hl, hw, y, y + h, S("wp_plant")); VQuad(mSolid, c + l * (hw + 0.01) - f * 0.45, c + l * (hw + 0.01) + f * 0.45, y, y + 2.0, S("wp_grille"), l); }
                else if (h > 1.5) { SBox(mSolid, c, f, hl - 0.1, hw - 0.1, y, y + 0.5, S("wp_vent")); SBox(mSolid, c, f, hl, hw, y + 0.5, y + h, S("wp_tank")); }
                else if (h > 0.8)
                {
                    SBox(mSolid, c, f, hl, hw, y, y + h, S("wp_ac"));
                    List<P3> fan = new List<P3>();
                    for (int k = 0; k < 6; k++) { double an = k * Math.PI / 3; fan.Add(new P3(c + new V2(Math.Sin(an), Math.Cos(an)) * 0.3, y + h + 0.01, S("wp_grille").Cu, S("wp_grille").Cv)); }
                    mSolid.FanUp(fan);
                }
                else Cyl(mSolid, c, 0.16, y, y + h, 4, S("wp_vent"));
                made++;
            }
            // a safety rail round the edge of some office and estate roofs
            if ((office || estate) && wrng.NextDouble() < 0.18)
            {
                double ys = rf.y + 1.05, ins = 0.45;
                V2[] cr = { rf.c - f * (rf.hl - ins) - l * (rf.hw - ins), rf.c + f * (rf.hl - ins) - l * (rf.hw - ins), rf.c + f * (rf.hl - ins) + l * (rf.hw - ins), rf.c - f * (rf.hl - ins) + l * (rf.hw - ins) };
                for (int i = 0; i < 4; i++)
                {
                    V2 a = cr[i], b = cr[(i + 1) % 4];
                    SBox(mSolid, (a + b) * 0.5, b - a, V2.Dist(a, b) / 2, 0.025, ys - 0.05, ys, S("wp_rail"));
                    SBox(mSolid, a, b - a, 0.025, 0.025, rf.y, ys, S("wp_rail"));
                }
            }
            return made;
        }

        /// G8.6a Pass 3: a window-cleaning cradle on rails along the roof's long side; on some big Peninsula roofs a helipad.
        static void TowerRoof(RoofSpot rf, bool peninsula)
        {
            V2 f = rf.f.Norm, l = f.Left;
            double y = rf.y;
            bool pad = peninsula && rf.hl > 9 && rf.hw > 9 && trng.NextDouble() < 0.35;
            if (pad)
            {
                double r = Math.Min(7.5, Math.Min(rf.hl, rf.hw) - 1.5);
                V2 c = rf.c;
                SBox(mSolid, c, f, r + 0.3, r + 0.3, y, y + 0.5, S("wp_weight"));             // the deck
                UVRect u = A["wp_helipad"];
                V2 a0 = c - f * r - l * r, a1 = c + f * r - l * r, a2 = c + f * r + l * r, a3 = c - f * r + l * r;
                mSolid.Quad(new P3(a0, y + 0.52, u.u0, u.v0), new P3(a1, y + 0.52, u.u1, u.v0), new P3(a2, y + 0.52, u.u1, u.v1), new P3(a3, y + 0.52, u.u0, u.v1), 0, 1, 0);
                return;
            }
            // rails along the long side, the cradle's carriage and its arm
            double rl = Math.Max(2, rf.hl - 1.2), side = rf.hw - 1.0;
            foreach (int e in new[] { -1, 1 }) SBox(mSolid, rf.c + l * (side - 0.8 + e * 0.6), f, rl, 0.06, y, y + 0.18, S("wp_rail"));
            double at = (trng.NextDouble() * 2 - 1) * (rl - 2);
            V2 cc = rf.c + l * (side - 0.8) + f * at;
            SBox(mSolid, cc, f, 1.4, 1.0, y + 0.18, y + 2.4, S("wp_bmu"), true);
            Beam(mSolid, new Vec(cc.x, y + 2.2, cc.z), new Vec(cc.x + l.x * 4.2, y + 3.0, cc.z + l.z * 4.2), 0.12, S("wp_bmu"));
            Beam(mSolid, new Vec(cc.x + l.x * 4.2, y + 3.0, cc.z + l.z * 4.2), new Vec(cc.x + l.x * 4.2, y + 1.6, cc.z + l.z * 4.2), 0.02, S("wp_pipe"));
        }

        static void Aerial(V2 c, double y)
        {
            UVRect g = S("wp_dishback");
            Beam(mSolid, new Vec(c.x, y, c.z), new Vec(c.x, y + 2.3, c.z), 0.018, g);
            double yaw = wrng.NextDouble() * Math.PI;
            V2 f = new V2(Math.Sin(yaw), Math.Cos(yaw)), l = f.Left;
            Vec b0 = new Vec(c.x - f.x * 0.3, y + 2.06, c.z - f.z * 0.3), b1 = new Vec(c.x + f.x * 0.8, y + 2.06, c.z + f.z * 0.8);
            Beam(mSolid, b0, b1, 0.012, g);                                                                   // the boom
            foreach (double e in new[] { 0.0, 0.6 })
            {
                Vec m = new Vec(c.x + f.x * e, y + 2.06, c.z + f.z * e), d = new Vec(l.x * 0.26, 0, l.z * 0.26);
                Beam(mSolid, m - d, m + d, 0.008, g);                                                         // the elements
            }
        }

        // ------------------------------------------------------------------ cranes (B4b)
        static void DressCranes()
        {
            Random cr = new Random(6161);
            List<string[]> plan = new List<string[]>();            // district, how many
            if (Brix) plan.Add(new[] { "*", "1" });
            else if (!ExpansionMode) { plan.Add(new[] { "D_CANARY_PEN", "2" }); plan.Add(new[] { "D_CANARY", "1" }); plan.Add(new[] { "D_KNIGHT", "1" }); }
            int made = 0;
            List<V2> sites = new List<V2>();
            foreach (string[] want in plan)
            {
                // the tallest buildings of the district, tallest first: a crane goes up beside one of them
                List<BuildingInfo> tall = new List<BuildingInfo>();
                foreach (BuildingInfo b in blds) if (want[0] == "*" || b.district == want[0]) tall.Add(b);
                tall.Sort((x, y) => y.h.CompareTo(x.h));
                int need = int.Parse(want[1]);
                foreach (BuildingInfo b in tall)
                {
                    if (need == 0) break;
                    V2 site;
                    if (!CraneSite(b, sites, out site)) continue;
                    double top = 0;
                    foreach (BuildingInfo o in blds) if (V2.Dist(o.c, site) < 75) { KitSpots ks = KitSpotsFor(o); top = Math.Max(top, Math.Max(o.h, ks != null ? ks.top : 0)); }
                    double jib = Math.Max(34, top + 14);
                    double yaw = cr.NextDouble() * Math.PI * 2;
                    int t0 = Tris();
                    Crane(site, new V2(Math.Sin(yaw), Math.Cos(yaw)), jib, 38 + cr.Next(10));
                    D.Count("triangles: cranes", Tris() - t0);
                    sites.Add(site); craneSpots.Add(site); need--; made++;
                    D.Count("tower cranes");
                    if (D.log != null) D.log.Add(string.Format("  crane at {0:F0}, {1:F0} ({2}), jib at {3:F0} m", site.x, site.z, b.district, jib));
                }
            }
        }

        /// Open ground beside building b for a crane's base: off the roads and pavements, out of the river and the parks,
        /// clear of every building and of everything already placed. Searched on a 3 m grid, nearest first.
        static bool CraneSite(BuildingInfo b, List<V2> others, out V2 site)
        {
            site = b.c;
            V2 f = b.dir.Norm, l = f.Left;
            List<V2> cand = new List<V2>();
            for (double dx = -45; dx <= 45; dx += 3)
                for (double dz = -45; dz <= 45; dz += 3) cand.Add(b.c + new V2(dx, dz));
            cand.Sort((x, y) => V2.Dist(x, b.c).CompareTo(V2.Dist(y, b.c)));
            foreach (V2 q in cand)
            {
                bool ok = true;
                foreach (V2 o in others) if (V2.Dist(o, q) < 120) ok = false;
                if (!ok) continue;
                if (!Free(q, 4.5)) continue;
                foreach (BuildingInfo o in blds)
                {
                    V2 d = q - o.c; V2 of = o.dir.Norm;
                    double ex = Math.Abs(V2.Dot(d, of)) - o.len / 2, ez = Math.Abs(V2.Dot(d, of.Left)) - o.dep / 2;
                    if (Math.Max(ex, ez) < 3.5) { ok = false; break; }
                }
                if (!ok) continue;
                foreach (RoadInfo ri in roads.Values)
                    if (ri.line.DistanceTo(q) < ri.w / 2 + Math.Max(ri.pave, ri.verge) + 3.5) { ok = false; break; }
                if (!ok) continue;
                if (river != null && W.river != null && river.DistanceTo(q) < W.river.width / 2 + 12) continue;
                if (W.parks != null) foreach (LwPoly pk in W.parks) if (InPoly(q, Pts(pk.polygon))) { ok = false; break; }
                if (!ok) continue;
                if (gcell != null) { byte g = GAt(q); if (g == GLawn || g == GPath || g == GTrack) continue; }
                site = q;
                return true;
            }
            return false;
        }

        static void Crane(V2 c, V2 dir, double jibY, double jibLen)
        {
            UVRect lat = S("wp_lattice"), yel = S("wp_craneyellow");
            V2 l = dir.Left;
            const double hm = 0.85, sec = 3.2;          // mast half width, section height
            // base: a concrete pad and four footings
            SBox(mSolid, c, dir, 2.6, 2.6, 0, 0.45, S("wp_weight"));
            foreach (int a in new[] { -1, 1 }) foreach (int bb in new[] { -1, 1 }) SBox(mSolid, c + dir * (a * hm) + l * (bb * hm), dir, 0.25, 0.25, 0.45, 1.1, yel);
            // the mast: four lattice faces per section
            V2[] cr = { c - dir * hm - l * hm, c + dir * hm - l * hm, c + dir * hm + l * hm, c - dir * hm + l * hm };
            double y = 1.1, top = jibY - 1.2;
            while (y < top - 0.01)
            {
                double y1 = Math.Min(top, y + sec);
                for (int i = 0; i < 4; i++) LatQuad(new Vec(cr[i].x, y, cr[i].z), new Vec(cr[(i + 1) % 4].x, y, cr[(i + 1) % 4].z), new Vec(cr[(i + 1) % 4].x, y1, cr[(i + 1) % 4].z), new Vec(cr[i].x, y1, cr[i].z), lat);
                y = y1;
            }
            // slewing platform and the cab
            SBox(mSolid, c, dir, 1.3, 1.3, top, top + 1.2, yel);
            V2 cab = c + l * 1.9 + dir * 0.6;
            SBox(mSolid, cab, dir, 1.0, 0.75, top - 0.4, top + 1.8, S("wp_cab"), true);
            VQuad(mSolid, cab + dir * 1.01 - l * 0.6, cab + dir * 1.01 + l * 0.6, top + 0.4, top + 1.6, S("wp_cabglass"), dir);
            // the jib (triangular lattice) out along dir, the counter-jib back the other way
            double y0 = jibY, apexH = 1.6, hw = 0.6;
            for (double s = 0; s < jibLen - 0.01; s += sec)
            {
                double s1 = Math.Min(jibLen, s + sec);
                V2 a0 = c + dir * s, a1 = c + dir * s1;
                Vec bl0 = V3(a0 - l * hw, y0), br0 = V3(a0 + l * hw, y0), bl1 = V3(a1 - l * hw, y0), br1 = V3(a1 + l * hw, y0);
                Vec t0 = V3(a0, y0 + apexH), t1 = V3(a1, y0 + apexH);
                LatQuad(bl0, bl1, t1, t0, lat); LatQuad(br0, br1, t1, t0, lat); LatQuad(bl0, bl1, br1, br0, lat);
            }
            double cj = jibLen * 0.3;
            for (double s = 0; s < cj - 0.01; s += sec)
            {
                double s1 = Math.Min(cj, s + sec);
                V2 a0 = c - dir * s, a1 = c - dir * s1;
                LatQuad(V3(a0 - l * 0.9, y0), V3(a1 - l * 0.9, y0), V3(a1 + l * 0.9, y0), V3(a0 + l * 0.9, y0), lat);
                LatQuad(V3(a0 - l * 0.9, y0), V3(a1 - l * 0.9, y0), V3(a1 - l * 0.9, y0 + 0.9), V3(a0 - l * 0.9, y0 + 0.9), lat);
                LatQuad(V3(a0 + l * 0.9, y0), V3(a1 + l * 0.9, y0), V3(a1 + l * 0.9, y0 + 0.9), V3(a0 + l * 0.9, y0 + 0.9), lat);
            }
            for (int i = 0; i < 3; i++) SBox(mSolid, c - dir * (cj - 1.0 - i * 1.3), l, 1.0, 0.55, y0 - 2.2, y0 + 0.2, S("wp_weight"), true);
            // the tower head and its ties to the jib and counter-jib
            Vec apex = V3(c, y0 + 7.5);
            for (int i = 0; i < 4; i++) mCut.Tri(new P3(cr[i].x, y0, cr[i].z, lat.u0, lat.v0), new P3(cr[(i + 1) % 4].x, y0, cr[(i + 1) % 4].z, lat.u1, lat.v0), new P3(apex.x, apex.y, apex.z, lat.Cu, lat.v1), (cr[i] + cr[(i + 1) % 4] - c * 2).x, 0.3, (cr[i] + cr[(i + 1) % 4] - c * 2).z);
            Beam(mSolid, apex, V3(c + dir * (jibLen * 0.62), y0 + apexH), 0.035, yel);
            Beam(mSolid, apex, V3(c - dir * cj, y0 + 0.9), 0.035, yel);
            // trolley, rope and hook
            V2 tr = c + dir * (jibLen * (0.45 + 0.2 * wrng.NextDouble()));
            SBox(mSolid, tr, dir, 0.8, 0.55, y0 - 0.5, y0 - 0.05, yel);
            double hook = Math.Max(10, y0 * (0.45 + 0.3 * wrng.NextDouble()));
            Beam(mSolid, V3(tr, y0 - 0.5), V3(tr, hook + 0.6), 0.02, S("wp_pipe"));
            SBox(mSolid, tr, dir, 0.25, 0.18, hook, hook + 0.6, yel, true);
            // red aircraft lights: jib tip, counter-jib end, tower head (glow only)
            foreach (Vec q in new[] { V3(c + dir * jibLen, y0 + apexH + 0.2), V3(c - dir * cj, y0 + 1.2), V3(c, y0 + 7.7) })
                SBox(mGlow, new V2(q.x, q.z), dir, 0.4, 0.4, q.y - 0.4, q.y + 0.4, S("wp_redlight"), true);       // big enough to read from across the city
            Collider("Crane", c, dir, hm * 2 + 0.3, hm * 2 + 0.3, 0, top + 1.2);
            Collider("CraneBase", c, dir, 5.2, 5.2, 0, 0.45);
            Claim(c, 4.5);
        }

        static Vec V3(V2 p, double y) { return new Vec(p.x, y, p.z); }

        /// A lattice panel (cutout, both sides): a → b along the bottom, d → c along the top.
        static void LatQuad(Vec a, Vec b, Vec c, Vec d, UVRect r)
        {
            Vec n = Vec.Cross(b - a, d - a);
            mCut.Quad(new P3(a.x, a.y, a.z, r.u0, r.v0), new P3(b.x, b.y, b.z, r.u1, r.v0), new P3(c.x, c.y, c.z, r.u1, r.v1), new P3(d.x, d.y, d.z, r.u0, r.v1), n.x, n.y, n.z);
        }

        // ------------------------------------------------------------------ 3D helpers
        struct Vec
        {
            public double x, y, z;
            public Vec(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
            public static Vec operator +(Vec a, Vec b) { return new Vec(a.x + b.x, a.y + b.y, a.z + b.z); }
            public static Vec operator -(Vec a, Vec b) { return new Vec(a.x - b.x, a.y - b.y, a.z - b.z); }
            public static Vec operator *(Vec a, double k) { return new Vec(a.x * k, a.y * k, a.z * k); }
            public static Vec Cross(Vec a, Vec b) { return new Vec(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
            public double Len { get { return Math.Sqrt(x * x + y * y + z * z); } }
            public Vec Norm { get { double l = Len; return l < 1e-9 ? new Vec(0, 1, 0) : this * (1 / l); } }
        }

        /// A square bar from a to b (four sides), one colour.
        static void Beam(MeshData m, Vec a, Vec b, double r, UVRect sw)
        {
            Vec d = (b - a).Norm;
            Vec u = Math.Abs(d.y) > 0.9 ? Vec.Cross(d, new Vec(1, 0, 0)).Norm : Vec.Cross(d, new Vec(0, 1, 0)).Norm;
            Vec v = Vec.Cross(d, u).Norm;
            Vec[] off = { u * r + v * r, u * -r + v * r, u * -r + v * -r, u * r + v * -r };
            for (int i = 0; i < 4; i++)
            {
                Vec o0 = off[i], o1 = off[(i + 1) % 4], n = (o0 + o1).Norm;
                Vec p0 = a + o0, p1 = a + o1, p2 = b + o1, p3 = b + o0;
                m.Quad(new P3(p0.x, p0.y, p0.z, sw.Cu, sw.Cv), new P3(p1.x, p1.y, p1.z, sw.Cu, sw.Cv), new P3(p2.x, p2.y, p2.z, sw.Cu, sw.Cv), new P3(p3.x, p3.y, p3.z, sw.Cu, sw.Cv), n.x, n.y, n.z);
            }
        }

        /// A shallow dish: rim of n points round c (facing nrm), its centre sunk by `depth`; front and back.
        static void Disc(MeshData m, Vec c, Vec nrm, double r, int n, double depth, UVRect front, UVRect back)
        {
            nrm = nrm.Norm;
            Vec u = Math.Abs(nrm.y) > 0.9 ? Vec.Cross(nrm, new Vec(1, 0, 0)).Norm : Vec.Cross(nrm, new Vec(0, 1, 0)).Norm;
            Vec v = Vec.Cross(nrm, u).Norm;
            Vec mid = c - nrm * depth;
            for (int i = 0; i < n; i++)
            {
                double a0 = i * Math.PI * 2 / n, a1 = (i + 1) * Math.PI * 2 / n;
                Vec p0 = c + u * (Math.Cos(a0) * r) + v * (Math.Sin(a0) * r), p1 = c + u * (Math.Cos(a1) * r) + v * (Math.Sin(a1) * r);
                m.Tri(new P3(mid.x, mid.y, mid.z, front.Cu, front.Cv), new P3(p0.x, p0.y, p0.z, front.Cu, front.Cv), new P3(p1.x, p1.y, p1.z, front.Cu, front.Cv), nrm.x, nrm.y, nrm.z);
                Vec bm = mid - nrm * 0.01;
                m.Tri(new P3(bm.x, bm.y, bm.z, back.Cu, back.Cv), new P3(p0.x, p0.y, p0.z, back.Cu, back.Cv), new P3(p1.x, p1.y, p1.z, back.Cu, back.Cv), -nrm.x, -nrm.y, -nrm.z);
            }
        }
    }
}
