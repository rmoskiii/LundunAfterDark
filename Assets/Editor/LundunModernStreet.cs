// G8.8a Pass 3: modern London on the streets. Added at the very end of the dressing (Lundun → 13, which Lundun → 21 runs),
// with its own random numbers, so nothing that was already placed moves.
//   EV chargers      kerbside charging posts (white, green glow ring, a little screen) and chargers built into lamp
//                    posts: thick in Knightsbury and Canary Quay, a few in Peckam and Gilmore
//   ZEZ cameras      "Zero Emission Zone" camera poles on the main roads (two cameras, a green sign). A few have been
//                    cut down and lie on the pavement, a few have a bin bag over the cameras
//   e-scooters       dockless hire scooters and e-bikes (ZIPR, VOLTA, SKOOT) in clumps by the stations, the shops and
//                    the corners; about a quarter knocked over
//   parcel lockers   PARCELPOD banks outside the corner shops and pharmacies
//   bus shelters     a lit advert in the end panel of every shelter (six made-up campaigns, both sides)
//   hoardings        "LUXURY APARTMENTS COMING SOON" in front of warehouses and yards in Peckam, Gilmore and
//                    Knightsbury and along the roads by the cranes, now and then tagged
//   coffee           more shops are coffee shops now (see CoffeeFor, called by DressShopFronts); they and the cafés get
//                    tables, chairs and a chalk A-board outside where the pavement is wide enough
//   delivery bikes   e-bikes with a delivery box on the back (SCOFF, GRUBR, DASHA) parked outside the takeaways
// Everything goes into the dressing's three existing materials and 100 m blocks. Bigger things get colliders (chargers,
// camera poles, lockers, hoardings); the scooters, bikes and tables don't, so cars aren't stopped dead by them.
using System;
using System.Collections.Generic;

namespace LundunGreybox
{
    public static partial class Generator
    {
        static Random msrng;
        static readonly List<double[]> shelterSpots = new List<double[]>();     // x, z, fx, fz of each bus shelter (DressBusStops)
        static readonly List<V2> craneSpots = new List<V2>();                   // each crane's base (DressCranes)
        static readonly string[][] Hire = { new[] { "ZIPR", "e0197d" }, new[] { "VOLTA", "f26b1d" }, new[] { "SKOOT", "1e6bff" } };
        static readonly string[][] Couriers = { new[] { "SCOFF", "12a4a0" }, new[] { "GRUBR", "ff8a00" }, new[] { "DASHA", "e8173a" } };
        static readonly string[][] CoffeeShops = {
            new[] { "GRIND & CO COFFEE", "1a1a1a", "f2e6d0" }, new[] { "OAT & ABOUT COFFEE", "e9e2d0", "2f4a3a" },
            new[] { "BEAN THERE COFFEE", "6b3e26", "f6ead6" }, new[] { "SMALL BATCH ROASTERS", "f4f1ea", "1d1d1b" },
            new[] { "THE DAILY ROAST", "24383a", "f0d9a8" }, new[] { "BREW LDN COFFEE", "c94f2c", "ffffff" } };
        static readonly string[][] ShelterAds = {
            new[] { "ZIPR", "SCOOT THE CITY", "£1 TO UNLOCK", "e0197d", "2a0a1c", "ffffff" },
            new[] { "SCOFF", "HUNGRY?", "AT YOUR DOOR IN 20", "12a4a0", "06302e", "ffffff" },
            new[] { "THE AURELIA", "LUXURY LIVING", "KNIGHTSBURY SW3", "0f2340", "c9a24a", "ffffff" },
            new[] { "VOLTA EV", "SILENT. FAST.", "CHARGE ON ANY STREET", "f26b1d", "1a1a1a", "ffffff" },
            new[] { "LUNDUN LAGER", "PROPERLY COLD", "SINCE 1891", "f5c518", "1a1a1a", "1a1a1a" },
            new[] { "OAT & ABOUT", "OAT FLAT WHITE", "NOW £4.60", "e9e2d0", "2f4a3a", "2f4a3a" } };
        static readonly string[][] Developers = {
            new[] { "THE FOUNDRY", "1, 2 & 3 BED · FROM £725,000", "1b2a3a", "c9a24a" },
            new[] { "RYE YARDS", "CO-LIVING · CO-WORKING · CO-OFFEE", "2b2b2b", "ff6a3d" },
            new[] { "ASHCOMBE PLACE", "PENTHOUSES FROM £2.4M", "14342b", "e9dfc3" },
            new[] { "THE WORKS SE15", "LOFT-STYLE LIVING", "3a1f2b", "f2c14e" } };

        // ------------------------------------------------------------------ coffee shops (called by DressShopFronts: no random numbers)
        /// Some shops are coffee shops now: Canary 1 in 3, Knightsbury 1 in 4, Peckam 1 in 7, Gilmore 1 in 12 (by where
        /// the unit is, so the same units every build). Never a shop the story or a walk-in needs.
        static string[] CoffeeFor(string[] rolled, V2 uc, string dist)
        {
            string n = rolled[0];
            foreach (string keep in new[] { "CHICKEN", "CLUCK", "TASTY BIRD", "OFF LICENCE", "WINES", "FOOD & WINE", "FADEZ", "LAGOS", "PLANTAIN" })
                if (n.Contains(keep)) return rolled;
            int every = dist == "D_CANARY" ? 3 : dist == "D_KNIGHT" ? 4 : dist == "D_PECKAM" ? 7 : 12;
            uint h = Hash(uc);
            if (h % (uint)every != 0) return rolled;
            return CoffeeShops[(h / 7) % (uint)CoffeeShops.Length];
        }

        static uint Hash(V2 p)
        {
            unchecked
            {
                uint h = (uint)(int)Math.Round(p.x * 10) * 73856093u ^ (uint)(int)Math.Round(p.z * 10) * 19349663u;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h;
            }
        }

        // ------------------------------------------------------------------ atlas additions (appended)
        static void ModernStreetAtlas(DressAtlas a)
        {
            int x, y;
            // the coffee shops' fascias: like DressAtlas.Sign, but in the shelves' unused ends (the atlas is nearly full)
            foreach (string[] s in CoffeeShops)
            {
                int w = 320, h = 44;
                if (!a.AllocTail("shop_" + s[0], w, h, out x, out y)) continue;
                Col bg = Col.Hex(s[1]), fg = Col.Hex(s[2]);
                a.Fill(x, y, w, h, bg);
                a.Fill(x, y + h - h / 8, w, h / 8, fg); a.Fill(x, y, w, h / 10, fg);
                a.Text(s[0], x + h / 6, y + h / 10, w - h / 3, h - h / 4, fg, 0.5, DressAtlas.Align.Centre);
            }
            foreach (var kv in new Dictionary<string, string> {
                { "ms_evbody", "e8eae8" }, { "ms_evdark", "2a2e31" }, { "ms_evgreen", "35f08a" }, { "ms_evscreen", "3a7bff" },
                { "ms_cam", "eeeeea" }, { "ms_lens", "0c0d0f" }, { "ms_pole", "3a3d40" }, { "ms_tyre", "151515" }, { "ms_alloy", "9aa0a4" },
                { "ms_lockerbody", "3a3f45" }, { "ms_ply", "c7a873" }, { "ms_tabletop", "d9d4c7" }, { "ms_chair", "2b2b2b" },
                { "ms_seat", "1f1f1f" }, { "ms_hoardframe", "1d1f22" }, { "ms_stump", "6b6e70" } })
                if (a.AllocTail(kv.Key, 8, 8, out x, out y)) a.Fill(x, y, 8, 8, Col.Hex(kv.Value));
            // a bike wheel for the cutout material: tyre, rim, hub and spokes, see-through between
            if (a.AllocTail("ms_wheel", 32, 32, out x, out y))
            {
                Col tyre = Col.Hex("141414"), rim = Col.Hex("8f9497");
                for (int i = 0; i < 32; i++)
                    for (int j = 0; j < 32; j++)
                    {
                        double dx = i - 15.5, dy = j - 15.5, r = Math.Sqrt(dx * dx + dy * dy);
                        if (r > 12.5 && r < 15.6) a.Put(x + i, y + j, tyre, 1);
                        else if (r > 11.5 && r <= 12.5) a.Put(x + i, y + j, rim, 1);
                        else if (r < 2.6) a.Put(x + i, y + j, rim, 1);
                        else if (r < 11.5)
                        {
                            double ang = Math.Atan2(dy, dx) * 8 / Math.PI;                 // 16 spokes
                            if (Math.Abs(ang - Math.Round(ang)) * r < 0.45) a.Put(x + i, y + j, rim.Scale(0.85), 1);
                        }
                    }
            }
            foreach (string[] h in Hire) if (a.AllocTail("ms_hire_" + h[0], 8, 8, out x, out y)) a.Fill(x, y, 8, 8, Col.Hex(h[1]));
            foreach (string[] c in Couriers)
            {
                if (a.AllocTail("ms_courier_" + c[0], 8, 8, out x, out y)) a.Fill(x, y, 8, 8, Col.Hex(c[1]));
                if (a.AllocTail("ms_box_" + c[0], 40, 40, out x, out y))
                {
                    a.Fill(x, y, 40, 40, Col.Hex(c[1]));
                    a.Frame(x, y, 40, 40, 2, Col.Hex(c[1]).Scale(0.7));
                    a.Text(c[0], x + 3, y + 13, 34, 14, Col.Hex("ffffff"), 0.5, DressAtlas.Align.Centre);
                }
            }
            // the ZEZ sign: a green ring with a Z, then ZERO EMISSION ZONE / CAMERAS IN USE
            if (a.AllocTail("ms_zez", 44, 66, out x, out y))
            {
                a.Fill(x, y, 44, 66, Col.Hex("f4f4f0"));
                Col green = Col.Hex("12a150");
                for (int i = 0; i < 44; i++)
                    for (int j = 0; j < 30; j++)
                    {
                        double dx = i - 21.5, dy = j - 14.5, r = Math.Sqrt(dx * dx + dy * dy);
                        if (r > 10 && r < 13.5) a.Put(x + i, y + 35 + j, green, 1);
                    }
                a.Text("Z", x + 14, y + 43, 16, 14, green, 0.6, DressAtlas.Align.Centre);
                a.Text("ZERO EMISSION", x + 2, y + 24, 40, 8, Col.Hex("111111"), 0.45, DressAtlas.Align.Centre);
                a.Text("ZONE", x + 2, y + 15, 40, 8, Col.Hex("111111"), 0.5, DressAtlas.Align.Centre);
                a.Fill(x, y, 44, 12, green);
                a.Text("CAMERAS IN USE", x + 2, y + 2, 40, 8, Col.Hex("ffffff"), 0.45, DressAtlas.Align.Centre);
            }
            // PARCELPOD: an orange band with the name over a grid of little doors
            if (a.AllocTail("ms_lockerfront", 64, 72, out x, out y))
            {
                a.Fill(x, y, 64, 72, Col.Hex("2c3035"));
                Col door = Col.Hex("c9ccce"), edge = Col.Hex("8d9295");
                int[] rows = { 7, 9, 9, 12, 12 };
                int yy = y + 3;
                foreach (int rh in rows)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        if (yy > y + 20 && yy < y + 42 && c == 1) continue;           // the screen goes here
                        a.Fill(x + 3 + c * 15, yy, 13, rh, door);
                        a.Frame(x + 3 + c * 15, yy, 13, rh, 1, edge);
                    }
                    yy += rh + 1;
                }
                a.Fill(x + 18, y + 24, 13, 15, Col.Hex("1c4f9c"));
                a.Fill(x, y + 59, 64, 13, Col.Hex("ff7a1a"));
                a.Text("PARCELPOD", x + 3, y + 61, 58, 9, Col.Hex("ffffff"), 0.5, DressAtlas.Align.Centre);
            }
            // a chalk A-board
            if (a.AllocTail("ms_aboard", 32, 48, out x, out y))
            {
                a.Fill(x, y, 32, 48, Col.Hex("6b4a2b"));
                a.Fill(x + 2, y + 2, 28, 44, Col.Hex("1f2421"));
                a.Text("COFFEE", x + 3, y + 34, 26, 8, Col.Hex("f2f0e6"), 0.45, DressAtlas.Align.Centre);
                a.Text("FLAT WHITE", x + 3, y + 21, 26, 7, Col.Hex("f2c14e"), 0.4, DressAtlas.Align.Centre);
                a.Text("£4.20", x + 3, y + 6, 26, 8, Col.Hex("f2f0e6"), 0.45, DressAtlas.Align.Centre);
            }
            // the shelter adverts (portrait)
            for (int i = 0; i < ShelterAds.Length; i++)
            {
                string[] d = ShelterAds[i];
                if (!a.AllocTail("ms_ad_" + i, 60, 100, out x, out y)) continue;
                Col bg = Col.Hex(d[3]), band = Col.Hex(d[4]), fg = Col.Hex(d[5]);
                a.FillV(x, y, 60, 100, bg.Scale(0.8), bg);
                a.Fill(x, y, 60, 22, band);
                a.Text(d[0], x + 4, y + 70, 52, 20, fg, 0.55, DressAtlas.Align.Centre);
                a.Text(d[1], x + 4, y + 50, 52, 12, fg, 0.5, DressAtlas.Align.Centre);
                for (int k = 0; k < 3; k++) a.Seg(x + 9 + k * 17, y + 28, x + 19 + k * 17, y + 44, 2.5, fg.Lerp(bg, 0.5));
                a.Text(d[2], x + 3, y + 6, 54, 10, band.Lerp(fg, 0.9), 0.45, DressAtlas.Align.Centre);
            }
            // the hoardings: a sky, a glass tower drawn in, the development's name and the tagline
            for (int i = 0; i < Developers.Length; i++)
            {
                string[] d = Developers[i];
                if (!a.AllocTail("ms_hoard_" + i, 176, 44, out x, out y)) continue;
                Col bg = Col.Hex(d[2]), acc = Col.Hex(d[3]);
                a.FillV(x, y, 176, 44, bg, bg.Lerp(Col.Hex("8fb3d9"), 0.45));
                for (int t = 0; t < 3; t++)
                {
                    int tx = x + 122 + t * 17, th = 20 + t * 8;
                    a.Fill(tx, y + 4, 14, th, Col.Hex("9fc3e0").Lerp(bg, 0.25 + t * 0.1));
                    for (int r = y + 6; r < y + 4 + th; r += 4) a.Fill(tx, r, 14, 1, Col.Hex("dbe9f5"));
                }
                a.Fill(x, y, 176, 4, acc);
                a.Text("LUXURY APARTMENTS", x + 5, y + 29, 112, 10, Col.Hex("ffffff"), 0.45, DressAtlas.Align.Left);
                a.Text("COMING SOON", x + 5, y + 18, 84, 9, acc, 0.5, DressAtlas.Align.Left);
                a.Text(d[0] + " · " + d[1], x + 5, y + 7, 114, 7, Col.Hex("ffffff"), 0.4, DressAtlas.Align.Left);
            }
        }

        // ------------------------------------------------------------------ the pass
        static void DressModernStreet()
        {
            msrng = new Random(7474);
            hireScooters.Clear();
            int t0;
            t0 = Tris(); int ev = EvChargers(); D.Count("triangles: EV chargers", Tris() - t0);
            t0 = Tris(); int zez = ZezCameras(); D.Count("triangles: ZEZ cameras", Tris() - t0);
            t0 = Tris(); int ads = ShelterAdverts(); D.Count("triangles: shelter adverts", Tris() - t0);
            t0 = Tris(); int hoard = Hoardings(); D.Count("triangles: hoardings", Tris() - t0);
            t0 = Tris(); int cafe = CoffeeOutside(); D.Count("triangles: coffee seating", Tris() - t0);
            t0 = Tris(); int pods = ParcelLockers(); D.Count("triangles: parcel lockers", Tris() - t0);
            t0 = Tris(); int bikes = DeliveryBikes(); D.Count("triangles: delivery bikes", Tris() - t0);
            t0 = Tris(); int scoot = Scooters(); D.Count("triangles: e-scooters and e-bikes", Tris() - t0);
            WriteScooters();
            if (D.log != null) D.log.Add("  atlas after Pass 3: " + A.UsedHeight + " rows used; tails " + A.TailReport());
            if (D.log != null)
                D.log.Add(string.Format("  modern street: {0} EV chargers, {1} ZEZ cameras, {2} shelter adverts, {3} hoardings, {4} coffee terraces, {5} parcel lockers, {6} delivery bikes, {7} scooters and e-bikes",
                    ev, zez, ads, hoard, cafe, pods, bikes, scoot));
        }

        /// Somewhere to stand in front of a shop: off every carriageway, outside the buildings, on dry land.
        static bool OffRoad(V2 p)
        {
            foreach (RoadInfo ri in roads.Values) if (ri.cls != "bridge" && ri.line.DistanceTo(p) < ri.w / 2 + 0.4) return false;
            return !InBox(p) && !InBuilding(p, 0.05) && river.DistanceTo(p) > WallOuter + 2;
        }

        /// On a pavement (any road's): between the kerb and the back of the pavement, not on a carriageway.
        static bool OnAnyPavement(V2 p, double margin)
        {
            bool on = false;
            foreach (RoadInfo ri in roads.Values)
            {
                if (ri.cls == "bridge") continue;
                double d = ri.line.DistanceTo(p);
                if (d < ri.w / 2 + 0.2) return false;                       // on a road
                if (ri.pave > 0 && d > ri.w / 2 + margin && d < ri.w / 2 + ri.pave - margin) on = true;
            }
            return on && !InBox(p) && river.DistanceTo(p) > WallOuter + 2;
        }

        // ------------------------------------------------------------------ EV chargers
        static int EvChargers()
        {
            int posts = 0, lamps = 0;
            int capPosts = Brix ? 25 : Kingsmere ? 10 : 150, capLamps = Brix ? 15 : Kingsmere ? 0 : 110;
            List<string> ids = new List<string>(roads.Keys); ids.Sort();
            foreach (string id in ids)
            {
                RoadInfo ri = roads[id];
                if ((ri.cls != "street" && ri.cls != "main") || ri.pave < 1.6) continue;
                for (int side = 1; side >= -1; side -= 2)
                {
                    List<double[]> ok = Stretches(ri, side, 12, 20);
                    for (double ch = 15 + msrng.NextDouble() * 30; ch < ri.line.Length - 10; ch += 35 + msrng.NextDouble() * 40)
                    {
                        if (posts >= capPosts) break;
                        if (!Inside(ch, ok, 4)) continue;
                        V2 dir; V2 lc = ri.line.At(ch, out dir);
                        V2 left = dir.Left * side;
                        V2 p = lc + left * (ri.w / 2 + 0.45);
                        string d = District(p);
                        double want = d == "D_KNIGHT" ? 0.85 : d == "D_CANARY" || d == "D_CANARY_PEN" ? 0.6 : d == "D_PECKAM" ? 0.2 : d == "D_GILMOR" ? 0.12 : 0.25;
                        if (msrng.NextDouble() > want) continue;
                        if (!OnClearPavement(p, ri, 0.9)) continue;
                        EvPost(p, left * -1);
                        Claim(p, 0.9);
                        posts++;
                        if (msrng.NextDouble() < 0.35)                       // the next bay's charger too
                        {
                            V2 q = p + dir * 5.5;
                            if (Free(q, 0.9) && OnClearPavement(q, ri, 0.9)) { EvPost(q, left * -1); Claim(q, 0.9); posts++; }
                        }
                    }
                }
            }
            // chargers built into lamp posts (Knightsbury's and Canary's streets, Brixtun's)
            foreach (LampInfo l in lampList)
            {
                if (lamps >= capLamps) break;
                V2 p = new V2(l.x, l.z);
                string d = District(p);
                double want = d == "D_KNIGHT" ? 0.3 : d == "D_CANARY" ? 0.18 : Brix ? 0.08 : 0;
                if (msrng.NextDouble() > want) continue;
                // which way the road is
                RoadInfo best = null; double bd = 9;
                foreach (RoadInfo ri in roads.Values) { if (ri.cls == "bridge") continue; double dd = ri.line.DistanceTo(p); if (dd < bd) { bd = dd; best = ri; } }
                if (best == null) continue;
                V2 toRoad = (ClosestOn(best, p) - p).Norm;
                double y = l.y > 0.01 ? l.y : PaveY;
                V2 c = p + toRoad * 0.16;
                SBox(mSolid, c, toRoad.Left, 0.11, 0.07, y + 0.75, y + 1.25, S("ms_evbody"));
                SBox(mGlow, c + toRoad * 0.075, toRoad.Left, 0.04, 0.005, y + 1.05, y + 1.15, S("ms_evgreen"));
                lamps++;
                D.Count("EV chargers (lamp posts)");
            }
            return posts + lamps;
        }

        /// A kerbside charging post facing the road (n points at the road).
        static void EvPost(V2 p, V2 n)
        {
            V2 t = n.Left;
            double y = PaveY;
            SBox(mSolid, p, t, 0.15, 0.1, y, y + 0.06, S("ms_evdark"));
            SBox(mSolid, p, t, 0.13, 0.08, y + 0.06, y + 1.3, S("ms_evbody"));
            SBox(mSolid, p, t, 0.15, 0.1, y + 1.3, y + 1.36, S("ms_evdark"));
            VQuad(mGlow, p + n * 0.085 - t * 0.07, p + n * 0.085 + t * 0.07, y + 0.95, y + 1.12, S("ms_evscreen"), n);
            foreach (int s in new[] { -1, 1 })                                  // the green rings down each side
                VQuad(mGlow, p + t * (s * 0.135) - n * 0.06, p + t * (s * 0.135) + n * 0.06, y + 0.25, y + 1.22, S("ms_evgreen"), t * s);
            SBox(mSolid, p + n * 0.11 + t * 0.05, t, 0.04, 0.03, y + 0.55, y + 0.75, S("ms_evdark"));     // the cable holster
            Collider("EvCharger", p, t, 0.3, 0.2, y, y + 1.36);
            D.Count("EV chargers (posts)");
        }

        // ------------------------------------------------------------------ ZEZ cameras
        static int ZezCameras()
        {
            if (Kingsmere) return 0;
            int made = 0, cap = Brix ? 10 : 60;
            List<string> ids = new List<string>(roads.Keys); ids.Sort();
            foreach (string id in ids)
            {
                RoadInfo ri = roads[id];
                if ((ri.cls != "arterial" && ri.cls != "ring" && ri.cls != "main") || ri.pave < 1.6) continue;
                int side = msrng.Next(2) == 0 ? 1 : -1;
                List<double[]> okL = Stretches(ri, 1, 15, 20), okR = Stretches(ri, -1, 15, 20);
                for (double ch = 40 + msrng.NextDouble() * 120; ch < ri.line.Length - 20 && made < cap; ch += 170 + msrng.NextDouble() * 110)
                {
                    side = -side;
                    for (int tries = 0; tries < 4; tries++)
                    {
                        double c2 = ch + tries * 9;
                        if (!Inside(c2, side > 0 ? okL : okR, 4)) continue;
                        V2 dir; V2 lc = ri.line.At(c2, out dir);
                        V2 left = dir.Left * side;
                        V2 p = lc + left * (ri.w / 2 + 0.5);
                        if (!OnClearPavement(p, ri, 1.2)) continue;
                        double r = msrng.NextDouble();
                        if (r < 0.12) ZezCutDown(p, dir, left * -1);
                        else ZezPole(p, dir, left * -1, r < 0.18);
                        Claim(p, 1.2);
                        made++;
                        break;
                    }
                }
            }
            return made;
        }

        /// A camera pole at the kerb: an arm out over the road edge, a camera each way along the road, the sign below.
        static void ZezPole(V2 p, V2 along, V2 n, bool bagged)
        {
            double y = PaveY;
            Cyl(mSolid, p, 0.07, y, y + 4.3, 6, S("ms_pole"));
            SBox(mSolid, p + n * 0.3, n, 0.36, 0.05, y + 3.95, y + 4.05, S("ms_pole"));
            V2 head = p + n * 0.55;
            UVRect body = bagged ? S("bag") : S("ms_cam");
            foreach (int s in new[] { -1, 1 })
            {
                V2 cc = head + along * (s * 0.2);
                SBox(mSolid, cc, along, 0.2, 0.1, y + 3.7, y + 3.95, body);
                if (!bagged) VQuad(mSolid, cc + along * (s * 0.205) - n * 0.07, cc + along * (s * 0.205) + n * 0.07, y + 3.76, y + 3.89, S("ms_lens"), along * s);
            }
            if (bagged) SBox(mSolid, head, along, 0.48, 0.16, y + 3.6, y + 4.05, S("bag"));          // a bin bag over the lot
            SBox(mSolid, p, along, 0.02, 0.24, y + 2.4, y + 3.2, S("ms_pole"));
            foreach (int s in new[] { -1, 1 })
                VQuad(mSolid, p + along * (s * 0.025) - n * 0.22, p + along * (s * 0.025) + n * 0.22, y + 2.42, y + 3.18, S("ms_zez"), along * s);
            Collider("ZezPole", p, along, 0.16, 0.16, y, y + 4.3);
            D.Count(bagged ? "ZEZ cameras (bagged)" : "ZEZ cameras");
        }

        /// Cut down in the night: a stump at the kerb, the pole lying along the pavement, the cameras at its end.
        static void ZezCutDown(V2 p, V2 along, V2 n)
        {
            double y = PaveY;
            Cyl(mSolid, p, 0.07, y, y + 0.45, 6, S("ms_stump"));
            int way = msrng.Next(2) == 0 ? 1 : -1;
            V2 f = along * way;
            V2 mid = p - n * 0.25 + f * 2.1;
            SBox(mSolid, mid, f, 1.9, 0.07, y, y + 0.14, S("ms_pole"));
            V2 head = mid + f * 1.95;
            SBox(mSolid, head + n * 0.15, f.Left, 0.2, 0.1, y, y + 0.22, S("ms_cam"));
            SBox(mSolid, head - n * 0.2, f.Left, 0.2, 0.1, y, y + 0.22, S("ms_cam"));
            V2 sign = mid - f * 0.6;
            HQuad(mSolid, sign, f, 0.4, 0.22, y + 0.15, S("ms_zez"));
            Collider("ZezStump", p, along, 0.16, 0.16, y, y + 0.45);
            D.Count("ZEZ cameras (cut down)");
        }

        // ------------------------------------------------------------------ bus shelter adverts
        static int ShelterAdverts()
        {
            int made = 0;
            foreach (double[] s in shelterSpots)
            {
                V2 c = new V2(s[0], s[1]), f = new V2(s[2], s[3]).Norm;
                V2 right = new V2(f.z, -f.x);                               // the prefab's +X (its ad panel is at x = 1.85)
                UVRect art = S("ms_ad_" + (made % ShelterAds.Length));
                double y = PaveY;
                VQuad(mGlow, c + right * 1.778 - f * 0.55, c + right * 1.778 + f * 0.55, y + 0.3, y + 2.1, art, right * -1);
                VQuad(mGlow, c + right * 1.922 - f * 0.55, c + right * 1.922 + f * 0.55, y + 0.3, y + 2.1, S("ms_ad_" + ((made + 3) % ShelterAds.Length)), right);
                made++;
                D.Count("bus shelter adverts");
            }
            return made;
        }

        // ------------------------------------------------------------------ hoardings
        static int Hoardings()
        {
            if (Kingsmere) return 0;
            int made = 0, cap = Brix ? 4 : 16;
            // in front of warehouses and garage yards that face a road
            foreach (BuildingInfo b in blds)
            {
                if (made >= cap) break;
                KitPlan p = KitPlanFor(b);
                if (p == null || (p.type != KitType.Warehouse && p.type != KitType.Garages)) continue;
                if (b.district == "D_CANARY_PEN") continue;
                if (msrng.NextDouble() > (b.district == "D_CANARY" ? 0.22 : 0.5)) continue;
                V2 face = p.c + p.n * (p.D / 2 + 0.45);
                double L = Math.Min(p.W - 1.0, 24);
                if (L < 6) continue;
                if (Hoarding(face, p.r, p.n, L, b)) made++;
            }
            // along the road by each crane
            foreach (V2 site in craneSpots)
            {
                if (made >= cap) break;
                RoadInfo best = null; double bd = 40;
                foreach (RoadInfo ri in roads.Values) { if (ri.cls == "bridge" || ri.pave <= 0) continue; double dd = ri.line.DistanceTo(site); if (dd < bd) { bd = dd; best = ri; } }
                if (best == null) continue;
                V2 on = ClosestOn(best, site), out1 = (site - on).Norm;
                V2 c = on + out1 * (best.w / 2 + best.pave + 0.3);
                if (Hoarding(c, out1.Left, out1 * -1, 14, null)) made++;
            }
            return made;
        }

        /// A plywood-printed hoarding centred on c, along t, its picture facing n (the street). Only where the whole run
        /// is off the roads and out of the buildings; panels of 4 m, now and then one tagged.
        static bool Hoarding(V2 c, V2 t, V2 n, double L, BuildingInfo self)
        {
            t = t.Norm; n = n.Norm;
            for (double s = -L / 2; s <= L / 2 + 0.01; s += 2)
            {
                V2 q = c + t * s;
                if (InBox(q) || !Free(q, 0.6) || river.DistanceTo(q) < WallOuter + 2) return false;
                foreach (BuildingInfo o in blds)
                {
                    if (o == self) continue;
                    V2 f = o.dir.Norm, d = q - o.c;
                    if (Math.Abs(V2.Dot(d, f)) < o.len / 2 + 0.1 && Math.Abs(V2.Dot(d, f.Left)) < o.dep / 2 + 0.1) return false;
                }
                foreach (RoadInfo ri in roads.Values) if (ri.cls != "bridge" && ri.line.DistanceTo(q) < ri.w / 2 + 0.4) return false;
            }
            double y = PaveY, h = 2.4;
            int dev = msrng.Next(Developers.Length);
            int panels = Math.Max(1, (int)Math.Round(L / 4));
            double pw = L / panels;
            SBox(mSolid, c - n * 0.06, t, L / 2, 0.04, y, y + h, S("ms_ply"));
            SBox(mSolid, c, t, L / 2, 0.02, y + h, y + h + 0.08, S("ms_hoardframe"));
            for (int i = 0; i < panels; i++)
            {
                V2 a = c + t * (-L / 2 + pw * i), b = a + t * pw;
                VQuad(mSolid, a - n * 0.015, b - n * 0.015, y + 0.15, y + h - 0.05, S("ms_hoard_" + dev), n);
                if (msrng.NextDouble() < 0.25)
                {
                    int tag = msrng.Next(AreaTags.Length);
                    V2 ta = a + t * (pw * 0.15), tb = a + t * (pw * 0.85);
                    VQuad(mCut, ta, tb, y + 0.3, y + 1.6, S("tag_" + tag), n);
                }
            }
            for (int i = 0; i <= panels; i++) SBox(mSolid, c + t * (-L / 2 + pw * i) - n * 0.12, t, 0.05, 0.08, y, y + h, S("ms_hoardframe"));
            Collider("Hoarding", c - n * 0.06, t, L, 0.2, y, y + h);
            for (double s = -L / 2; s <= L / 2 + 0.01; s += 2) Claim(c + t * s, 0.8);
            D.Count("hoardings");
            return true;
        }

        // ------------------------------------------------------------------ coffee outside
        static int CoffeeOutside()
        {
            int made = 0, cap = Brix ? 10 : Kingsmere ? 6 : 45;
            foreach (ShopFrontInfo s in D.shopFronts)
            {
                if (made >= cap) break;
                if (s.shut || ShopWindowArt.Kind(s.name) != 4) continue;
                if (msrng.NextDouble() > 0.7) continue;
                V2 c = new V2(s.x, s.z), n = new V2(s.nx, s.nz).Norm, t = n.Left;
                V2 mid = c + n * 1.25 - t * (s.w * 0.15);
                bool ok = true;
                foreach (V2 q in new[] { mid, mid + t * 1.0, mid - t * 1.0, mid + n * 0.5 })
                    if (!OffRoad(q) || !Free(q, 0.5)) ok = false;
                if (!ok) continue;
                double y = PaveY;
                int tables = s.w > 6 ? 2 : 1;
                for (int i = 0; i < tables; i++)
                {
                    V2 tc = mid + t * ((i - (tables - 1) * 0.5) * 1.8);
                    Cyl(mSolid, tc, 0.025, y, y + 0.72, 4, S("ms_chair"), false);
                    Cyl(mSolid, tc, 0.3, y + 0.72, y + 0.75, 8, S("ms_tabletop"));
                    foreach (int sd in new[] { -1, 1 })
                    {
                        V2 ch = tc + t * (sd * 0.55);
                        SBox(mSolid, ch, t, 0.2, 0.2, y + 0.42, y + 0.46, S("ms_chair"));
                        SBox(mSolid, ch + t * (sd * 0.18), t, 0.02, 0.2, y + 0.46, y + 0.85, S("ms_chair"));
                        SBox(mSolid, ch, t, 0.16, 0.015, y, y + 0.42, S("ms_chair"));        // legs, seen side on
                    }
                }
                // the A-board, by the door end
                V2 ab = c + n * 0.9 + t * (s.w / 2 - 0.9);
                if (Free(ab, 0.4) && OffRoad(ab))
                {
                    foreach (int sd in new[] { -1, 1 })
                        VQuad(mSolid, ab + n * (sd * 0.13) - t * 0.25, ab + n * (sd * 0.13) + t * 0.25, y, y + 0.8, S("ms_aboard"), n * sd);
                    SBox(mSolid, ab, t, 0.26, 0.13, y + 0.8, y + 0.83, S("wood"));
                }
                foreach (V2 q in new[] { mid, mid + t * 1.0, mid - t * 1.0 }) Claim(q, 0.8);
                made++;
                D.Count("coffee terraces");
            }
            return made;
        }

        // ------------------------------------------------------------------ parcel lockers
        static int ParcelLockers()
        {
            int made = 0, cap = Brix ? 6 : Kingsmere ? 0 : 28;
            foreach (ShopFrontInfo s in D.shopFronts)
            {
                if (made >= cap) break;
                if (s.shut || s.w < 5) continue;
                int k = ShopWindowArt.Kind(s.name);
                bool fits = k == 0 || s.name.Contains("PHARMACY");
                if (!fits || msrng.NextDouble() > 0.3) continue;
                V2 c = new V2(s.x, s.z), n = new V2(s.nx, s.nz).Norm, t = n.Left;
                double hw = s.w / 2 - 0.25;
                V2 lc = c - t * (hw - 1.05) + n * 0.42;                       // against the window, away from the door
                if (!Free(lc, 0.9) || !OffRoad(lc + n * 0.5)) continue;
                double y = PaveY;
                SBox(mSolid, lc, t, 0.92, 0.32, y, y + 0.08, S("ms_evdark"));
                SBox(mSolid, lc, t, 0.9, 0.3, y + 0.08, y + 2.0, S("ms_lockerbody"));
                SBox(mSolid, lc, t, 0.95, 0.38, y + 2.0, y + 2.06, S("ms_evdark"));
                VQuad(mSolid, lc + n * 0.305 - t * 0.88, lc + n * 0.305 + t * 0.88, y + 0.1, y + 1.98, S("ms_lockerfront"), n);
                Collider("ParcelLocker", lc, t, 1.84, 0.64, y, y + 2.06);
                Claim(lc, 1.1);
                made++;
                D.Count("parcel lockers");
            }
            return made;
        }

        // ------------------------------------------------------------------ delivery e-bikes outside the takeaways
        static int DeliveryBikes()
        {
            int made = 0, cap = Brix ? 8 : Kingsmere ? 0 : 35;
            foreach (ShopFrontInfo s in D.shopFronts)
            {
                if (made >= cap) break;
                if (s.shut || ShopWindowArt.Kind(s.name) != 1 || msrng.NextDouble() > 0.35) continue;
                V2 c = new V2(s.x, s.z), n = new V2(s.nx, s.nz).Norm, t = n.Left;
                int count = msrng.NextDouble() < 0.3 ? 2 : 1;
                for (int i = 0; i < count; i++)
                {
                    V2 bc = c + n * 1.5 + t * (-s.w * 0.2 + i * 0.75);
                    if (!Free(bc, 0.6) || !OffRoad(bc)) continue;
                    string[] who = Couriers[msrng.Next(Couriers.Length)];
                    EBike(bc, t * (msrng.Next(2) == 0 ? 1 : -1), S("ms_evdark"), who[0]);
                    Claim(bc, 0.7);
                    made++;
                    D.Count("delivery bikes");
                }
            }
            return made;
        }

        // ------------------------------------------------------------------ dockless scooters and e-bikes
        static int Scooters()
        {
            int made = 0, clumps = 0, cap = Brix ? 10 : Kingsmere ? 4 : 42;
            List<V2[]> spots = new List<V2[]>();                            // where, which way the row runs
            foreach (StationInfo st in D.stations)
            {
                double yr = st.yaw * Math.PI / 180;
                V2 f = new V2(Math.Sin(yr), Math.Cos(yr));
                spots.Add(new[] { new V2(st.x, st.z) + f.Left * 7, f });
                spots.Add(new[] { new V2(st.x, st.z) - f.Left * 7, f });
            }
            foreach (ShopFrontInfo s in D.shopFronts)
                if (!s.shut && msrng.NextDouble() < 0.09)
                {
                    V2 n = new V2(s.nx, s.nz).Norm;
                    spots.Add(new[] { new V2(s.x, s.z) + n * 2.2, n.Left });
                }
            foreach (V2[] sp in spots)
            {
                if (clumps >= cap) break;
                V2 c = sp[0], along = sp[1].Norm, across = along.Left;
                if (!OffRoad(c) || !Free(c, 1.0)) continue;
                int n = 2 + msrng.Next(5);
                string[] brand = Hire[msrng.Next(Hire.Length)];
                int put = 0;
                for (int i = 0; i < n; i++)
                {
                    V2 q = c + along * ((i - (n - 1) * 0.5) * 0.7) + across * ((msrng.NextDouble() - 0.5) * 0.3);
                    if (!OffRoad(q) || !Free(q, 0.35)) continue;
                    V2 facing = across * (msrng.Next(2) == 0 ? 1 : -1);
                    double yaw = (msrng.NextDouble() - 0.5) * 0.5;                   // not quite in a line
                    facing = new V2(facing.x * Math.Cos(yaw) - facing.z * Math.Sin(yaw), facing.x * Math.Sin(yaw) + facing.z * Math.Cos(yaw));
                    if (msrng.NextDouble() < 0.25) brand = Hire[msrng.Next(Hire.Length)];
                    if (msrng.NextDouble() < 0.3) EBike(q, facing, S("ms_hire_" + brand[0]), null);
                    else HireScooter(q, facing, Array.IndexOf(Hire, brand), msrng.NextDouble() < 0.25);
                    put++;
                }
                if (put == 0) continue;
                Claim(c, 1.8);
                made += put; clumps++;
            }
            D.Count("scooter clumps", clumps);
            return made;
        }

        /// A hire scooter facing f (on its stand, or knocked over). Since the ridable scooters (G8.8a Pass 4) these
        /// aren't part of the dressing meshes: each one is recorded, written to Resources (ScooterFile) and spawned
        /// as a real scooter near James by LundunScooters.
        static void HireScooter(V2 c, V2 f, int brand, bool fallen)
        {
            f = f.Norm;
            hireScooters.Add(new[] { c.x, c.z, f.x, f.z, brand, fallen ? 1 : 0 });
            D.Count(fallen ? "e-scooters (knocked over)" : "e-scooters");
        }

        static readonly List<double[]> hireScooters = new List<double[]>();
        static string ScooterFile { get { return Brix ? "LundunScooters_Brixtun" : Kingsmere ? "LundunScooters_Kingsmere" : "LundunScooters_City"; } }

        /// The scooters for this map, as Assets/Resources/LundunScooters_<map>.json (the game reads it with JsonUtility).
        static void WriteScooters()
        {
            try
            {
                if (!System.IO.Directory.Exists("Assets")) return;
                System.IO.Directory.CreateDirectory("Assets/Resources");
                var sb = new System.Text.StringBuilder("{\n  \"scooters\": [\n");
                for (int i = 0; i < hireScooters.Count; i++)
                {
                    double[] h = hireScooters[i];
                    sb.Append("    {\"x\":").Append(F(h[0])).Append(",\"z\":").Append(F(h[1])).Append(",\"fx\":").Append(F(h[2])).Append(",\"fz\":").Append(F(h[3]))
                      .Append(",\"brand\":").Append((int)h[4]).Append(",\"fallen\":").Append(h[5] > 0 ? "true" : "false").Append("}")
                      .Append(i + 1 < hireScooters.Count ? ",\n" : "\n");
                }
                sb.Append("  ]\n}\n");
                System.IO.File.WriteAllText("Assets/Resources/" + ScooterFile + ".json", sb.ToString());
            }
            catch (Exception) { }
        }

        /// An e-bike facing f: a hire bike (a basket in the brand's colour), or a courier's (dark, a big box on the rack).
        static void EBike(V2 c, V2 f, UVRect frame, string courier)
        {
            f = f.Norm; V2 l = f.Left;
            double y = PaveY;
            foreach (int w in new[] { -1, 1 })                                               // the wheels: a picture each side
            {
                V2 wc = c + f * (w * 0.52);
                VQuad(mCut, wc - f * 0.33 + l * 0.02, wc + f * 0.33 + l * 0.02, y, y + 0.66, S("ms_wheel"), l);
                VQuad(mCut, wc - f * 0.33 - l * 0.02, wc + f * 0.33 - l * 0.02, y, y + 0.66, S("ms_wheel"), l * -1);
            }
            SBox(mSolid, c, f, 0.5, 0.035, y + 0.5, y + 0.56, frame);                       // top tube
            SBox(mSolid, c + f * 0.1, f, 0.25, 0.04, y + 0.25, y + 0.33, frame);            // battery / down tube
            SBox(mSolid, c - f * 0.25, f, 0.03, 0.03, y + 0.33, y + 0.85, frame);           // seat post
            SBox(mSolid, c - f * 0.27, f, 0.13, 0.07, y + 0.85, y + 0.9, S("ms_seat"));
            SBox(mSolid, c + f * 0.45, f, 0.03, 0.03, y + 0.56, y + 0.98, frame);           // stem
            SBox(mSolid, c + f * 0.45, l, 0.3, 0.02, y + 0.96, y + 1.0, S("ms_tyre"));
            if (courier == null)
            {
                SBox(mSolid, c + f * 0.7, f, 0.15, 0.18, y + 0.75, y + 0.95, frame);       // the basket
                D.Count("dockless e-bikes");
                return;
            }
            V2 bc = c - f * 0.55;
            SBox(mSolid, bc, f, 0.22, 0.2, y + 0.68, y + 0.72, S("ms_evdark"));             // rack
            SBox(mSolid, bc, f, 0.23, 0.23, y + 0.72, y + 1.18, S("ms_courier_" + courier), true);
            foreach (V2 side in new[] { l, l * -1, f * -1 })
                VQuad(mSolid, bc + side * 0.232 - side.Left * 0.21, bc + side * 0.232 + side.Left * 0.21, y + 0.74, y + 1.16, S("ms_box_" + courier), side);
        }
    }
}
