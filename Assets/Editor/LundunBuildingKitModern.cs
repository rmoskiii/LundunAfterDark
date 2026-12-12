// G8.8a Pass 1: modern London in the building kit. Pure C# like the rest of the kit (testable outside Unity).
//   NewBuild     8–14 storey brick new-builds (buff, red-brown or charcoal brick), floor-to-ceiling windows with Juliet
//                rails, loggias or projecting glass balconies, cladding (bronze or zinc) on set-back top floors with a
//                roof terrace; a glass ground floor (residents' lobby, a café, the bike and bin stores). Massing varies:
//                one slab, two blocks of different heights and bricks, or a taller corner block at a junction.
//   ResiTower    22–35 storey residential towers on a two-storey podium: all glass with balconies, pale panels with
//                winter gardens at the corners, or brick below and glass above; a lit crown and a red light on top.
//   CouncilTower 14–22 storey council towers standing in their own open ground: the 60s precast ones (like Gilmore's)
//                or refurbished in new cladding with coloured panels and glazed balconies.
// Where (Modernise, after the plot's normal choice, from its own random stream so nothing else moves):
//   Knightsbury  about 30% of its buildings: ~45% of the houses, some shop plots on main roads (never Brompton Road), not Kingsmere;: new-builds mostly, the bigger plots
//                towers and council towers; more on the main roads
//   Gilmore      a share of the deck and maisonette blocks become towers (the estate had one)
//   Peckam/Brixtun a few new-builds on the terraced streets; Canary Quay offices and Peninsula towers: some residential towers
// Every plot keeps its place, footprint and front, so missions, spawn points, police stations and the minimap don't move.
using System;
using System.Collections.Generic;

namespace LundunGreybox
{
    public static partial class Generator
    {
        public const string KitMatC = "Bld_Kit_C";
        /// G8.8a: switch the modern buildings off (the plots go back to what they were).
        public static bool UseModern = true;

        static int ModernSeed(BuildingInfo b) { return (int)(KHash((int)Math.Round(b.c.x * 10) - 31337, (int)Math.Round(b.c.z * 10) + 271828) & 0x7FFFFFFF); }

        /// After the plot's own choice: does it become a modern building? (Its own random stream: KitSeed's is untouched.)
        static void Modernise(BuildingInfo b, KitPlan p, string cls, bool onRoad)
        {
            if (!UseModern || b == lagosBld || (ExpansionMode && ExpansionArea == "KINGSMERE")) return;
            Random mr = new Random(ModernSeed(b));
            double g = mr.NextDouble(), g2 = mr.NextDouble();
            bool main = onRoad && (cls == "arterial" || cls == "main");
            switch (b.district)
            {
                case "D_KNIGHT":
                    if (!(p.type == KitType.Stucco || p.type == KitType.Mansion || p.type == KitType.Georgian)) return;
                    if (p.mixed && KnightShopRoads.Contains(p.road)) return;             // the high street keeps its shops
                    // houses often; shop plots on the main roads sometimes (a new-build has its own café and lobby downstairs)
                    if (g >= (p.mixed ? (main ? 0.3 : 0.2) : main ? 0.62 : onRoad ? 0.46 : 0.42)) return;
                    p.mixed = false;
                    if (p.W >= 22 && p.D >= 18 && g2 < 0.2) p.type = KitType.ResiTower;
                    else if (p.W >= 16 && p.D >= 14 && g2 < 0.34) p.type = KitType.CouncilTower;
                    else p.type = KitType.NewBuild;
                    break;
                case "D_GILMOR":
                    if ((p.type == KitType.Deck || p.type == KitType.Maisonette) && p.W >= 18 && p.D >= 12 && g < 0.13) p.type = KitType.CouncilTower;
                    break;
                case "D_PECKAM":
                    if ((p.type == KitType.Terrace || p.type == KitType.Infill) && p.W >= 12 && g < (main ? 0.12 : 0.06)) p.type = KitType.NewBuild;
                    break;
                case "D_CANARY":
                    if (p.type == KitType.Office && p.W >= 20 && p.D >= 16 && g < 0.2) p.type = KitType.ResiTower;
                    else if (p.type == KitType.Warehouse && p.W >= 14 && g < 0.07) p.type = KitType.NewBuild;
                    break;
                case "D_CANARY_PEN":
                    if (p.type == KitType.Tower && g < 0.3) p.type = KitType.ResiTower;
                    break;
            }
        }

        // ---------------------------------------------------------- G8.8a Pass 2: the towers, for the game
        /// One residential tower, as the game needs it (lobby door, the shaft, the floors, the balconies, the roof).
        /// Written to Assets/Resources/LundunTowers.json by the city's build (menu 21), read by LundunTowers at runtime.
        public class TowerRec
        {
            public string district;
            public double cx, cz, rx, rz, nx, nz;              // the shaft's centre on the ground; its right and front axes
            public double tw, td;                              // the shaft's width and depth
            public double doorX, doorZ;                        // the lobby door (middle of the plot's front, on the ground)
            public double baseTop, fh, top, roof;              // where the shaft starts, storey height, its top, the roof lid
            public int floors, skin;
            public bool balconies;                             // stacks of glass balconies on the front
            public double stackS;                              // the right-hand front stack, across from the centre
        }
        public static readonly List<TowerRec> ModernTowers = new List<TowerRec>();
        static string curDistrict = "";

        static string F(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        /// Called at the end of the city's kit build (not the expansions'): the towers, as JSON, for the game.
        static void WriteTowers()
        {
            if (ExpansionMode) return;
            try
            {
                if (!System.IO.Directory.Exists("Assets")) return;                   // not inside a Unity project (the test harness)
                System.IO.Directory.CreateDirectory("Assets/Resources");
                var sb = new System.Text.StringBuilder("{\n  \"towers\": [\n");
                for (int i = 0; i < ModernTowers.Count; i++)
                {
                    TowerRec t = ModernTowers[i];
                    sb.Append("    {\"district\":\"").Append(t.district).Append("\",\"cx\":").Append(F(t.cx)).Append(",\"cz\":").Append(F(t.cz))
                      .Append(",\"rx\":").Append(F(t.rx)).Append(",\"rz\":").Append(F(t.rz)).Append(",\"nx\":").Append(F(t.nx)).Append(",\"nz\":").Append(F(t.nz))
                      .Append(",\"tw\":").Append(F(t.tw)).Append(",\"td\":").Append(F(t.td)).Append(",\"doorX\":").Append(F(t.doorX)).Append(",\"doorZ\":").Append(F(t.doorZ))
                      .Append(",\"baseTop\":").Append(F(t.baseTop)).Append(",\"fh\":").Append(F(t.fh)).Append(",\"top\":").Append(F(t.top)).Append(",\"roof\":").Append(F(t.roof))
                      .Append(",\"floors\":").Append(t.floors).Append(",\"skin\":").Append(t.skin).Append(",\"balconies\":").Append(t.balconies ? "true" : "false")
                      .Append(",\"stackS\":").Append(F(t.stackS)).Append("}").Append(i + 1 < ModernTowers.Count ? ",\n" : "\n");
                }
                sb.Append("  ]\n}\n");
                System.IO.File.WriteAllText("Assets/Resources/LundunTowers.json", sb.ToString());
            }
            catch (Exception) { }
        }

        partial class Kit
        {
            public MeshData C;                                     // G8.8a: atlas C (modern London)

            /// Units across a sub-rectangle's four sides (s0..s1 along the front, d0..d1 inwards).
            void RectRing(int atlas, int row, double s0, double s1, double d0, double d1, int k, double y0, double y1)
            {
                Units(atlas, row, P(s0, d0), P(s1, d0), Front, y0, y1, k);
                Units(atlas, row, P(s1, d0), P(s1, d1), Right, y0, y1, k + 3);
                Units(atlas, row, P(s1, d1), P(s0, d1), Back, y0, y1, k + 5);
                Units(atlas, row, P(s0, d1), P(s0, d0), Left, y0, y1, k + 7);
            }

            void RectPlain(int atlas, int row, double s0, double s1, double d0, double d1, double y0, double y1, bool front = true)
            {
                if (front) Plain(atlas, row, P(s0, d0), P(s1, d0), Front, y0, y1);
                Plain(atlas, row, P(s1, d0), P(s1, d1), Right, y0, y1);
                Plain(atlas, row, P(s1, d1), P(s0, d1), Back, y0, y1);
                Plain(atlas, row, P(s0, d1), P(s0, d0), Left, y0, y1);
            }

            /// The flat roof between an outer and an inner rectangle (a terrace round a set-back storey).
            void RectTerrace(double s0, double s1, double d0, double d1, double i, double y)
            {
                FlatRoof(1, s0, s1, d0, d0 + i, y);
                FlatRoof(1, s0, s1, d1 - i, d1, y);
                FlatRoof(1, s0, s0 + i, d0 + i, d1 - i, y);
                FlatRoof(1, s1 - i, s1, d0 + i, d1 - i, y);
            }

            /// A glass balustrade along the edge of a terrace.
            void GlassEdge(double s0, double s1, double d0, double d1, double y)
            {
                Face(2, KitArt.C_GlassBalcony, P(s0, d0), P(s1, d0), Front, y, y + 1.1, 0, s1 - s0);
                Face(2, KitArt.C_GlassBalcony, P(s1, d0), P(s1, d1), Right, y, y + 1.1, 0, d1 - d0);
                Face(2, KitArt.C_GlassBalcony, P(s1, d1), P(s0, d1), Back, y, y + 1.1, 0, s1 - s0);
                Face(2, KitArt.C_GlassBalcony, P(s0, d1), P(s0, d0), Left, y, y + 1.1, 0, d1 - d0);
            }

            /// A projecting glass balcony: a slab and glass on three sides. back = on the rear wall.
            void GlassBalcony(double s, double halfW, double y, bool back, double dFace)
            {
                double dep = 1.5;
                double d0 = back ? dFace : dFace - dep, d1 = back ? dFace + dep : dFace;
                V2 o = back ? Back : Front;
                double dOut = back ? d1 : d0;
                Face(2, KitArt.C_GlassBalcony, P(s - halfW, dOut), P(s + halfW, dOut), o, y, y + 1.1, Pick(6) * 5.333, 2 * halfW);
                Face(2, KitArt.C_GlassBalcony, P(s - halfW, d0), P(s - halfW, d1), Left, y, y + 1.1, 0, dep);
                Face(2, KitArt.C_GlassBalcony, P(s + halfW, d0), P(s + halfW, d1), Right, y, y + 1.1, 0, dep);
                Swatch(1, KitArt.S_LightGrey, P(s - halfW, d0), P(s + halfW, d0), P(s + halfW, d1), P(s - halfW, d1), y, y, y, y, 0, 1, 0);
                Swatch(1, KitArt.S_PaleConc, P(s - halfW, d0), P(s + halfW, d0), P(s + halfW, d1), P(s - halfW, d1), y - 0.22, y - 0.22, y - 0.22, y - 0.22, 0, -1, 0);
                Swatch(1, KitArt.S_PaleConc, P(s - halfW, dOut), P(s + halfW, dOut), P(s + halfW, dOut), P(s - halfW, dOut), y - 0.22, y - 0.22, y, y, o.x, 0, o.z);
            }

            // ---------------------------------------------------------- new-builds
            public void NewBuild()
            {
                Random fr = rv ?? new Random(1);
                double gf = 4.5, fh = 3.15;
                int[] bricks = { KitArt.C_NewBuff, KitArt.C_NewRed, KitArt.C_NewGrey };
                int bi = fr.Next(3);
                int floors = 7 + fr.Next(6);                                  // 8–13 storeys with the ground floor
                if (W < 14) floors = Math.Min(floors, 7);
                int form = fr.Next(3);
                if (form == 2 && !p.nearJunction) form = 0;
                int clad = fr.Next(2) == 0 ? KitArt.C_CladBronze : KitArt.C_CladZinc;
                int topN = 1 + fr.Next(2);
                bool loggias = bi != 2 && fr.NextDouble() < 0.5;

                // the ground floor all along the front; plain brick round the back and sides
                Units(2, KitArt.C_NewGf, P(-W / 2, 0), P(W / 2, 0), Front, 0, gf, Pick(4));
                RectPlain(2, KitArt.C_PlainGrey, -W / 2, W / 2, 0, D, 0, gf, false);
                double canopyW = Math.Min(W * 0.4, 8);
                LBox(1, -canopyW / 2, canopyW / 2, -Math.Min(1.8, Math.Max(0.5, Room)), 0, gf - 0.55, gf - 0.3, -1, KitArt.S_DarkGrey, KitArt.S_DarkGrey);

                double top;
                if (form == 1 && W >= 22)
                {
                    // two blocks: different heights and bricks, side by side
                    double split = -W / 2 + Math.Round(W * (0.5 + fr.NextDouble() * 0.15));
                    int other = bricks[(bi + 1 + fr.Next(2)) % 3];
                    int f2 = Math.Max(4, floors - 2 - fr.Next(3));
                    double tA = Mass(-W / 2, split, floors, bricks[bi], loggias, clad, topN, gf, fh, 0, gf + f2 * fh, fr);
                    double tB = Mass(split, W / 2, f2, other, false, clad, 1, gf, fh, gf + floors * fh, 0, fr);
                    top = Math.Max(tA, tB);
                }
                else if (form == 2 && W >= 18)
                {
                    // a taller corner block (charcoal brick) at the junction end
                    double cw = Math.Max(8, Math.Round(W * 0.38));
                    bool left = fr.Next(2) == 0;
                    double c0 = left ? -W / 2 : W / 2 - cw, c1 = left ? -W / 2 + cw : W / 2;
                    double r0 = left ? c1 : -W / 2, r1 = left ? W / 2 : c0;
                    int fc = floors + 3;
                    double tR = Mass(r0, r1, floors, bricks[bi], loggias, clad, topN, gf, fh, left ? gf + fc * fh : 0, left ? 0 : gf + fc * fh, fr);
                    double tC = Mass(c0, c1, fc, KitArt.C_NewGrey, false, KitArt.C_CladBronze, 1, gf, fh, left ? 0 : gf + floors * fh, left ? gf + floors * fh : 0, fr);
                    top = Math.Max(tR, tC);
                }
                else top = Mass(-W / 2, W / 2, floors, bricks[bi], loggias, clad, topN, gf, fh, 0, 0, fr);
                Top(top);
            }

            /// One block of a new-build, s0..s1 across the whole depth: brick storeys, then topN set-back cladding storeys
            /// with a terrace round them. leftFrom / rightFrom: draw that side wall only from this height up (a taller
            /// neighbour hides it below). Returns the top.
            double Mass(double s0, double s1, int floors, int brick, bool loggias, int clad, int topN, double gf, double fh,
                        double leftFrom, double rightFrom, Random fr)
            {
                int front = !loggias ? brick : brick == KitArt.C_NewRed ? KitArt.C_LoggiaRed : KitArt.C_LoggiaBuff;
                int plain = brick == KitArt.C_NewBuff ? KitArt.C_PlainBuff : brick == KitArt.C_NewRed ? KitArt.C_PlainRed : KitArt.C_PlainGrey;
                int bodyN = Math.Max(2, floors - topN);
                double setb = 1.6;
                bool balconies = !loggias && fr.NextDouble() < 0.7;
                bool frontBalc = balconies && Room >= 1.4;
                for (int f = 0; f < bodyN; f++)
                {
                    double y0 = gf + f * fh, y1 = y0 + fh;
                    Units(2, front, P(s0, 0), P(s1, 0), Front, y0, y1, Pick(10));
                    Units(2, brick, P(s1, D), P(s0, D), Back, y0, y1, Pick(10));
                    if (y1 > rightFrom) Units(2, brick, P(s1, 0), P(s1, D), Right, Math.Max(y0, rightFrom), y1, Pick(10));
                    if (y1 > leftFrom) Units(2, brick, P(s0, D), P(s0, 0), Left, Math.Max(y0, leftFrom), y1, Pick(10));
                }
                double eB = gf + bodyN * fh;
                // projecting glass balconies, stacked in every other bay (on the back if there's no room over the pavement)
                if (balconies)
                {
                    double bay = 3.2;
                    int n = Math.Max(1, (int)Math.Round((s1 - s0) / bay));
                    double sc = (s1 - s0) / (n * bay);
                    int ph = fr.Next(2);
                    for (int i = 0; i < n; i++)
                    {
                        if ((i + ph) % 2 != 0) continue;
                        double bc = s0 + (i + 0.5) * bay * sc;
                        if (bc - 1.3 < s0 + 0.3 || bc + 1.3 > s1 - 0.3) continue;
                        for (int f = 1; f < bodyN; f++) GlassBalcony(bc, 1.3, gf + f * fh, !frontBalc, frontBalc ? 0 : D);
                    }
                }
                // the cladding on top, set back behind a terrace with a glass balustrade
                double i0 = setb;
                bool roomForTop = (s1 - s0) - 2 * i0 > 5 && D - 2 * i0 > 5;
                double top = eB;
                if (roomForTop && topN > 0)
                {
                    RectTerrace(s0, s1, 0, D, i0, eB);
                    GlassEdge(s0 + 0.1, s1 - 0.1, 0.1, D - 0.1, eB);
                    for (int f = 0; f < topN; f++) RectRing(2, clad, s0 + i0, s1 - i0, i0, D - i0, Pick(20), eB + f * fh, eB + (f + 1) * fh);
                    top = eB + topN * fh;
                    FlatRoof(1, s0 + i0, s1 - i0, i0, D - i0, top);
                    Parapet(2, s0 + i0, s1 - i0, i0, D - i0, top, 0.5, plain, plain, KitArt.S_DarkGrey);
                    RoofClutter(1, s0 + i0 + 1, s1 - i0 - 1, i0 + 1, D - i0 - 1, top);
                }
                else
                {
                    FlatRoof(1, s0, s1, 0, D, eB);
                    Parapet(2, s0, s1, 0, D, eB, 0.9, plain, plain, KitArt.S_DarkGrey);
                    RoofClutter(1, s0 + 1, s1 - 1, 1, D - 1, eB);
                }
                return top;
            }

            // ---------------------------------------------------------- residential towers
            public void ResiTower()
            {
                Random fr = rv ?? new Random(1);
                double gf = 4.5, fh = 3.15;
                // the tower stands on a two-storey podium covering the plot; a slim shaft, centred
                double tw = Math.Min(W - 4, 26), td = Math.Min(D - 4, 24);
                if (tw < 14 || td < 12) { tw = W; td = D; }
                double ts0 = -tw / 2, ts1 = tw / 2, td0 = (D - td) / 2, td1 = td0 + td;
                bool podium = tw < W - 1 || td < D - 1;
                Units(2, KitArt.C_NewGf, P(-W / 2, 0), P(W / 2, 0), Front, 0, gf, Pick(4));
                RectPlain(2, KitArt.C_PlainGrey, -W / 2, W / 2, 0, D, 0, gf, false);
                double canopyW = Math.Min(W * 0.4, 10);
                LBox(1, -canopyW / 2, canopyW / 2, -Math.Min(2.4, Math.Max(0.6, Room)), 0, gf - 0.55, gf - 0.25, -1, KitArt.S_DarkGrey, KitArt.S_DarkGrey);
                double baseTop = gf;
                if (podium)
                {
                    RectRing(2, KitArt.C_NewGrey, -W / 2, W / 2, 0, D, Pick(10), gf, gf + fh);
                    baseTop = gf + fh;
                    // the podium's roof garden round the tower, a glass edge
                    FlatRoof(1, -W / 2, W / 2, 0, td0, baseTop);
                    FlatRoof(1, -W / 2, W / 2, td1, D, baseTop);
                    FlatRoof(1, -W / 2, ts0, td0, td1, baseTop);
                    FlatRoof(1, ts1, W / 2, td0, td1, baseTop);
                    GlassEdge(-W / 2 + 0.1, W / 2 - 0.1, 0.1, D - 0.1, baseTop);
                }
                int floors = 20 + fr.Next(14);
                int skin = fr.Next(3);
                double y = baseTop;
                for (int f = 0; f < floors; f++)
                {
                    double y0 = y + f * fh, y1 = y0 + fh;
                    if (skin == 0) RectRing(2, KitArt.C_ResiGlass, ts0, ts1, td0, td1, Pick(20), y0, y1);
                    else if (skin == 1)
                    {
                        // pale panels, winter gardens down the corners
                        foreach (int side in new[] { 0, 1, 2, 3 }) CornerGardens(side, ts0, ts1, td0, td1, y0, y1);
                    }
                    else RectRing(2, f < floors / 2 ? KitArt.C_NewRed : KitArt.C_ResiGlass, ts0, ts1, td0, td1, Pick(20), y0, y1);
                }
                // balconies: two stacks on the front and two on the back (glass towers); every floor
                if (skin != 1)
                {
                    foreach (double bs in new[] { ts0 + tw * 0.22, ts1 - tw * 0.22 })
                        for (int f = 1; f < floors; f++)
                        {
                            if (podium || Room >= 1.6) GlassBalcony(bs, 1.6, y + f * fh, false, td0);
                            GlassBalcony(-bs, 1.6, y + f * fh, true, td1);
                        }
                }
                double e = y + floors * fh;
                // the crown: a lit set-back top, a steel frame round it, plant and a red light
                RectRing(1, KitArt.B_Lobby, ts0 + 1.2, ts1 - 1.2, td0 + 1.2, td1 - 1.2, Pick(4), e, e + 4.8);
                RectTerrace(ts0, ts1, td0, td1, 1.2, e);
                LBox(1, ts0 - 0.3, ts1 + 0.3, td0 - 0.3, td1 + 0.3, e + 4.8, e + 5.4, -1, KitArt.S_Steel, KitArt.S_Galv);
                double top = e + 5.4;
                if (spots != null)
                {
                    V2[] q = { P(ts0, td0), P(ts1, td0), P(ts1, td1), P(ts0, td1) };
                    for (int i = 0; i < 4; i++) spots.crowns.Add(new CrownSpot { a = q[i], b = q[(i + 1) % 4], o = Out(q[i], q[(i + 1) % 4]), y = e + 5.4 });
                    spots.roofs.Add(new RoofSpot { c = P(0, D / 2), f = p.r, hl = tw / 2 - 1, hw = td / 2 - 1, y = top, tower = true });
                }
                Light(P(0, D / 2), top + 0.4);
                Top(top);
                // G8.8a Pass 2: for the game (lobby, lift, flat, roof)
                V2 tc = P(0, (td0 + td1) / 2), door = P(0, 0);
                ModernTowers.Add(new TowerRec
                {
                    district = curDistrict, cx = tc.x, cz = tc.z, rx = p.r.x, rz = p.r.z, nx = p.n.x, nz = p.n.z, tw = tw, td = td,
                    doorX = door.x, doorZ = door.z, baseTop = baseTop, fh = fh, top = e, roof = top, floors = floors, skin = skin,
                    balconies = skin != 1 && (podium || Room >= 1.6), stackS = ts1 - tw * 0.22,
                });
            }

            /// One face of a panel tower storey: winter gardens in the two corner bays, pale panels between.
            void CornerGardens(int side, double s0, double s1, double d0, double d1, double y0, double y1)
            {
                V2 a, b, o;
                switch (side)
                {
                    case 0: a = P(s0, d0); b = P(s1, d0); o = Front; break;
                    case 1: a = P(s1, d0); b = P(s1, d1); o = Right; break;
                    case 2: a = P(s1, d1); b = P(s0, d1); o = Back; break;
                    default: a = P(s0, d1); b = P(s0, d0); o = Left; break;
                }
                double L = V2.Dist(a, b), g = 3.2;
                if (L < 3 * g) { Units(2, KitArt.C_ResiPanel, a, b, o, y0, y1, Pick(10)); return; }
                V2 dir = (b - a) * (1.0 / L);
                Face(2, KitArt.C_WinterGarden, a, a + dir * g, o, y0, y1, Pick(10) * 3.2, g);
                Units(2, KitArt.C_ResiPanel, a + dir * g, b - dir * g, o, y0, y1, Pick(10));
                Face(2, KitArt.C_WinterGarden, b - dir * g, b, o, y0, y1, Pick(10) * 3.2, g);
            }

            // ---------------------------------------------------------- council towers
            public void CouncilTower()
            {
                Random fr = rv ?? new Random(1);
                double gfH = 3.0, fh = 2.9;
                bool refurb = fr.NextDouble() < 0.55;
                int atlas = refurb ? 2 : 1;
                int row = refurb ? (fr.Next(2) == 0 ? KitArt.C_Council : KitArt.C_CouncilB) : (fr.Next(2) == 0 ? KitArt.B_TowerUp : KitArt.B_TowerUpB);
                int floors = 13 + fr.Next(9);
                // a slab or a point block in its own open ground, centred on the plot
                double tw = Math.Min(W - 2, fr.NextDouble() < 0.5 ? 20 : 28), td = Math.Min(D - 2, 16);
                if (tw < 12) tw = W; if (td < 10) td = D;
                double s0 = -tw / 2, s1 = tw / 2, d0 = (D - td) / 2, d1 = d0 + td;
                RectRing(1, KitArt.B_EstGf, s0, s1, d0, d1, Pick(6), 0, gfH);
                for (int f = 0; f < floors; f++) RectRing(atlas, row, s0, s1, d0, d1, Pick(8), gfH + f * fh, gfH + (f + 1) * fh);
                double e = gfH + floors * fh;
                Parapet(1, s0, s1, d0, d1, e, 0.9, KitArt.B_Concrete, KitArt.B_Concrete, KitArt.S_Concrete);
                FlatRoof(1, s0, s1, d0, d1, e);
                double cx = 3, cz = 2;
                Units(1, KitArt.B_Concrete, P(-cx, D / 2 - cz), P(cx, D / 2 - cz), Front, e, e + 3.2, 0);
                Units(1, KitArt.B_Concrete, P(cx, D / 2 - cz), P(cx, D / 2 + cz), Right, e, e + 3.2, 0);
                Units(1, KitArt.B_Concrete, P(cx, D / 2 + cz), P(-cx, D / 2 + cz), Back, e, e + 3.2, 0);
                Units(1, KitArt.B_Concrete, P(-cx, D / 2 + cz), P(-cx, D / 2 - cz), Left, e, e + 3.2, 0);
                FlatRoof(1, -cx, cx, D / 2 - cz, D / 2 + cz, e + 3.2);                         // lift motor room
                LBox(1, -3, 3, d0 - 2.2, d0, gfH - 0.35, gfH - 0.05, -1, KitArt.S_Concrete, KitArt.S_Bitumen);   // entrance canopy
                if (spots != null) spots.roofs.Add(new RoofSpot { c = P(0, D / 2), f = p.r, hl = tw / 2 - 1, hw = td / 2 - 1, y = e, tower = true });
                Light(P(0, D / 2), e + 3.6);
                Top(e + 3.2);
            }
        }
    }
}
