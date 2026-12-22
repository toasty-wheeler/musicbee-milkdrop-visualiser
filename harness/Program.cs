// RetroVisPreview: runs the visualizers outside MusicBee.
//   RetroVisPreview.exe                 Now Playing window (fake track), visualizing the PC's audio  (--plain: no card)
//   RetroVisPreview.exe --npshots DIR   render the Now Playing card over visualizers at several sizes
//   RetroVisPreview.exe --synth         window, built-in test beat
//   RetroVisPreview.exe --shots DIR [W H]  render every preset off-screen to PNGs + timing
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using RetroVis;

static class Program
{
  [STAThread]
  static int Main(string[] args)
  {
    Settings.IniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RetroVisualizer.ini");
    FakeTrack();
    if (args.Length > 2 && args[0] == "--carview") return CarView.Run(args[1], args[2]);
    if (args.Length > 0 && args[0] == "--shots") return Shots(args);
    if (args.Length > 0 && args[0] == "--npshots") return NowPlayingShots(args);
    if (args.Length > 1 && args[0] == "--milkhost") return MilkHostTest(args[1], args.Length > 2 ? args[2] : null);
    if (args.Length > 1 && args[0] == "--milkprobe") return MilkProbe.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkpresets") return MilkPresetTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkpanel") return MilkPanelTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--barshot") return BarShot.Run(args[1]);
    if (args.Length > 1 && args[0] == "--listtest") return ListTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkauto") return MilkAutoTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--titleshot") { var p = new Panel { Size = new Size(960, 540) }; Engine.NowPlaying = "The Placeholder Band \u2013 Neon Skyline (Extended Night Drive Mix)"; var o = new TitleOverlay(p); typeof(TitleOverlay).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(o, null); var img = (Bitmap)typeof(TitleOverlay).GetField("image", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o); using (var bg = new Bitmap(960, 200)) { using (var g = Graphics.FromImage(bg)) { using (var lg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 960, 200), Color.FromArgb(30, 60, 140), Color.FromArgb(200, 120, 220), 0f)) g.FillRectangle(lg, 0, 0, 960, 200); g.DrawImage(img, 18, 200 - img.Height - 18); } bg.Save(args[1]); } Console.WriteLine("title " + img.Size); return 0; }

    if (args.Length > 0 && args[0] == "--divecount")
    {
      // 2.5 simulated minutes at a tiny size: packs seen, dives flown, and nothing thrown
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false);
      var plF = typeof(NightDrive).GetField("planes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
      int packs = 0, dives = 0, before = 0; bool was = false;
      for (int f = 0; f < 60 * 150; f++)
      {
        fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _);
        var l = (System.Collections.IList)plF.GetValue(e.All[7]); bool d = false;
        foreach (var pl in l) if ((int)pl.GetType().GetField("Phase").GetValue(pl) == 1) d = true;
        if (d && !was) dives++; was = d; if (l.Count > 0 && before == 0) packs++; before = l.Count;
      }
      Console.WriteLine($"area {Environment.GetEnvironmentVariable("ND_AREA")}: {packs} packs, {dives} dives");
      return 0;
    }
    if (args.Length > 1 && args[0] == "--tomcat")
    {
      // close-ups, wings swept and spread
      var e = new Engine(); e.Analyzer.Feed = new SynthFeed(); e.Select(7, 0, false); e.Render(960, 540, 1 / 60f, out _, out _, out _);
      var nd = e.All[7]; var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
      var r3 = (Raster3D)typeof(NightDrive).GetField("r3", B).GetValue(nd); var srf = (Surface)typeof(NightDrive).GetField("surface", B).GetValue(nd);
      var PT = typeof(NightDrive).GetNestedType("Plane", System.Reflection.BindingFlags.NonPublic);
      using (var bmp = new Bitmap(1920, 540))
      {
        for (int k = 0; k < 2; k++)
        {
          srf.FillRect(0, 0, srf.W, srf.H, Surface.Rgb(40, 15, 70));
          r3.Begin(srf, new V3(5, 6, -9), new V3(0, 0, 0), 0.9f, 0);
          var p = Activator.CreateInstance(PT); PT.GetField("Wings").SetValue(p, (float)k); PT.GetField("Burn").SetValue(p, k == 0 ? 0.25f : 1f);
          typeof(NightDrive).GetMethod("DrawTomcat", B).Invoke(nd, new object[] { p, new V3(0, 0, 0), 1f, 0 }); r3.Flush();
          for (int y = 0; y < srf.H; y++) for (int x = 0; x < srf.W; x++) bmp.SetPixel(k * 960 + x, y, Color.FromArgb(255, Color.FromArgb(srf.Px[y * srf.W + x])));
        }
        bmp.Save(args[1]);
      }
      return 0;
    }
    if (args.Length > 1 && args[0] == "--sealife")
    {
      // --sealife DIR: 2.5 simulated minutes of coast; how long whales and dolphins are really on screen, plus pictures; jet roll log
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7];
      bool Vis3(object d) { var c = (V3)ND.GetMethod("DolphinAt", B).Invoke(nd, new object[] { d, 0.5f }); return ((Raster3D)ND.GetField("r3", B).GetValue(nd)).ProjectVisible(c, out _, out _); }
      object G(object ob, string n) => ob.GetType().GetField(n).GetValue(ob);
      int whales = 0, wf = 0, df = 0, coast = 0, shots = 0, dshots = 0; object lastW = null; float lastShot = -9;
      for (int f = 0; f < 60 * 150; f++)
      {
        fd.T += 1 / 60.0; var px = e.Render(480, 270, 1 / 60f, out int sw, out int sh, out _);
        var r3 = (Raster3D)ND.GetField("r3", B).GetValue(nd); double ox = (double)ND.GetField("originX", B).GetValue(nd), oz = (double)ND.GetField("originZ", B).GetValue(nd);
        if (f > 60 * 15) coast++;
        var wh = ND.GetField("whale", B).GetValue(nd); bool seeW = false, seeD = false;
        if (wh != null)
        {
          if (wh != lastW) { whales++; lastW = wh; }
          float t = (float)G(wh, "T"); var P = (V3)G(wh, "P");
          if (t > 0.6f && t < 3.4f) seeW = r3.ProjectVisible(new V3(P.X - (float)ox, 9, P.Z - (float)oz), out _, out _);
        }
        foreach (var d in (System.Collections.IList)ND.GetField("dolphins", B).GetValue(nd))
          if ((bool)G(d, "Up") && (float)G(d, "T") > 0.4f && (float)G(d, "T") < 1.1f && Vis3(d)) seeD = true;
        if (seeW) wf++; if (seeD) df++;
        bool mid = seeW && (float)G(wh, "T") > 1.6f;
        if ((mid && shots < 3 || seeD && dshots < 3) && fd.T - lastShot > 2.5)
        {
          lastShot = (float)fd.T; string nm = mid ? "whale" + shots++ : "dolphin" + dshots++;
          var big = e.Render(960, 540, 0.0001f, out int bw, out int bh, out _);
          using (var bmp = new Bitmap(bw, bh)) { for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) bmp.SetPixel(x, y, Color.FromArgb(255, Color.FromArgb(big[y * bw + x]))); bmp.Save(Path.Combine(args[1], nm + ".png")); }
        }
      }
      Console.WriteLine($"{coast / 60} s of coast: {whales} whales, on screen mid-leap {wf / 60.0:0.0} s; dolphins on screen {df / 60.0:0.0} s");
      return 0;
    }
    if (args.Length > 0 && args[0] == "--jetlog")
    {
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); float h0 = 0; int done = 0;
      for (int f = 0; f < 60 * 90 && done < 2; f++)
      {
        fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _);
        foreach (var p in (System.Collections.IList)ND.GetField("planes", B).GetValue(e.All[7]))
        {
          float F(string n) => (float)p.GetType().GetField(n).GetValue(p);
          if ((int)p.GetType().GetField("Phase").GetValue(p) != 2) continue;
          float t = F("PhaseT"); if (t < 0.02f) { h0 = F("Heading"); Console.WriteLine("-- jet"); }
          if (t < 6 && (int)(t * 60 + 0.5f) % 30 == 0) Console.WriteLine($"t={t:0.0} bank={F("Bank") * 57.3:0} deg rate={F("BankV") * 57.3:0} heading={(F("Heading") - h0) * 57.3:0} height={F("Y"):0}");
          if (t > 6 && t < 6.017f) done++;
        }
      }
      return 0;
    }
    if (args.Length > 0 && args[0] == "--decklog")
    {
      // every bridge met on a long drive, and what its piers stand on
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7]; var seen = new System.Collections.Generic.HashSet<object>();
      for (int f = 0; f < 60 * 100; f++)
      {
        fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _);
        foreach (System.Collections.IEnumerable list in ((System.Collections.IDictionary)ND.GetField("decks", B).GetValue(nd)).Values)
          foreach (var d in list) if (seen.Add(d)) foreach (var an in new[] { "A", "B" })
          {
            var arm = d.GetType().GetField(an).GetValue(d); if (arm == null) continue; var wet = (bool[])arm.GetType().GetField("Wet").GetValue(arm); int c = 0; foreach (bool x in wet) if (x) c++;
            if (c > 0) Console.WriteLine($"t={f / 60.0:0} deck at {d.GetType().GetField("I").GetValue(d)}{an}: {c} piers in water, length {arm.GetType().GetField("Len").GetValue(arm):0}, end at {arm.GetType().GetField("End").GetValue(arm):0.0}");
          }
      }
      return 0;
    }
    if (args.Length > 0 && args[0] == "--wormlog")
    {
      // how often worms and buggies turn up in the desert, and how long the worm's body is on screen
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7]; int worms = 0, packs = 0, seen = 0, desert = 0; object last = null; bool had = false;
      var r3 = ND.GetField("r3", B).GetValue(nd); var proj = r3.GetType().GetMethod("Project"); var ringF = (V3[,])ND.GetField("wormRing", B).GetValue(nd);
      for (int f = 0; f < 60 * 100; f++)
      {
        fd.T += 1 / 60.0; e.Render(240, 135, 1 / 60f, out int pw, out int ph, out _);
        var wm = ND.GetField("worm", B).GetValue(nd); if (wm != null && wm != last) worms++; last = wm;
        if ((int)ND.GetMethod("Biome", B).Invoke(nd, new object[] { (long)((double)ND.GetField("carS", B).GetValue(nd) / 2) }) == 1) desert++;
        bool any = ((System.Collections.IList)ND.GetField("buggies", B).GetValue(nd)).Count > 0; if (any && !had) packs++; had = any;
        if (wm != null) for (int k = 0; k < 20; k++) { var o = new object[] { ringF[k, 1], 0f, 0f, 0f }; if ((bool)proj.Invoke(r3, o) && (float)o[1] > 0 && (float)o[1] < pw && (float)o[2] > 0 && (float)o[2] < ph && ringF[k, 1].Y > 2) { seen++; break; } }
      }
      Console.WriteLine($"{desert / 60} s of desert: {worms} worms, on screen {seen / 60.0:0.0} s; {packs} buggy packs");
      return 0;
    }
    if (args.Length > 0 && args[0] == "--peellog")
    {
      // on the coast: which way does every jet end up going, compared with the sea side?
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7];
      var from = new System.Collections.Generic.Dictionary<object, float>(); var done = new System.Collections.Generic.HashSet<object>(); int good = 0, bad = 0, show = 0;
      for (int f = 0; f < 60 * 150; f++)
      {
        fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _);
        long seg = (long)((double)ND.GetField("carS", B).GetValue(nd) / 2); if ((int)ND.GetMethod("Biome", B).Invoke(nd, new object[] { seg }) != 2) continue;
        int sea = -(int)ND.GetMethod("CliffSide", B).Invoke(nd, new object[] { seg });
        foreach (var p in (System.Collections.IList)ND.GetField("planes", B).GetValue(nd))
        {
          var T = p.GetType(); float age = (float)T.GetField("Age").GetValue(p), h = (float)T.GetField("Heading").GetValue(p), sb = (float)T.GetField("SplitBase").GetValue(p); int ph = (int)T.GetField("Phase").GetValue(p);
          if (!from.ContainsKey(p) && ph == 0) { if (age > sb - 0.1f) from[p] = h; continue; }
          float v = ph == 2 ? (float)T.GetField("Turned").GetValue(p) : from.ContainsKey(p) ? (h - from[p]) * sea : 0; float pt = (float)T.GetField("PhaseT").GetValue(p);
          if (ph == 2 ? pt > 4 : ph == 0 && age > sb + 3) if (done.Add(p)) { if (ph == 2) { show++; if ((float)T.GetField("RollSide").GetValue(p) != sea) v = -1; } if (v > 0.3f) good++; else { bad++; Console.WriteLine($"t={f / 60.0:0.0} phase {ph} age {age:0.0} turned {v:0.00} turn {T.GetField("Turn").GetValue(p)} sea {sea} seg {(seg + 290) % 650}"); } }
        }
      }
      Console.WriteLine($"jets turned out to sea: {good} ({show} of them show-offs), wrong way: {bad}");
      return 0;
    }
    if (args.Length > 0 && args[0] == "--dunelog")
    {
      // how much the vaporwave hills move: average height of the hilly cells every tenth of a second
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7]; var pos = (V3[,])ND.GetField("vPos", B).GetValue(nd); var on = (bool[,])ND.GetField("vOn", B).GetValue(nd); var hs = new System.Collections.Generic.List<double>();
      var was = new System.Collections.Generic.Dictionary<string, float>(); double ox0 = 0; int n = 0; double move = 0; var oxF = ND.GetField("originX", B); var ozF = ND.GetField("originZ", B);
      for (int f = 0; f < 60 * 26; f++)
      {
        fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _); if (f < 60 * 14 || f % 6 != 0) continue;
        double ox = (double)oxF.GetValue(nd), oz = (double)ozF.GetValue(nd); var now = new System.Collections.Generic.Dictionary<string, float>();
        for (int x = 0; x < 37; x++) for (int z = 0; z < 37; z++) if (on[x, z]) { var key = Math.Round((pos[x, z].X + ox) / 13) + "," + Math.Round((pos[x, z].Z + oz) / 13); now[key] = pos[x, z].Y; if (was.TryGetValue(key, out float y)) { move += Math.Abs(y - pos[x, z].Y); n++; } }
        was = now;
      }
      Console.WriteLine($"each point of the landscape moves {move / Math.Max(1, n) * 10:0.0} m a second on average");
      return 0;
    }
    if (args.Length > 0 && args[0] == "--pyralog")
    {
      // does any pyramid ever stand on a stretch of road that is in view with it?
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7]; var least = new System.Collections.Generic.Dictionary<object, double>();
      var carS = ND.GetField("carS", B); int secs = int.Parse(Environment.GetEnvironmentVariable("PYRA_SECS") ?? "120");
      for (int f = 0; f < 30 * secs; f++)
      {
        fd.T += 1 / 30.0; e.Render(120, 68, 1 / 30f, out _, out _, out _); if (f % 6 != 0) continue;
        long car = (long)((double)carS.GetValue(nd) / 2); var track = (System.Collections.IList)ND.GetField("track", B).GetValue(nd); long first = (long)ND.GetField("firstIndex", B).GetValue(nd);
        foreach (var p in (System.Collections.IList)ND.GetField("pyramids", B).GetValue(nd))
        {
          var T = p.GetType(); double x = (double)T.GetField("X").GetValue(p), z = (double)T.GetField("Z").GetValue(p), turn = (float)T.GetField("Turn").GetValue(p), half = (float)T.GetField("Half").GetValue(p); if (!least.ContainsKey(p)) least[p] = 999;
          for (long k = Math.Max(first, car - 60); k < Math.Min(first + track.Count, car + 210); k += 2)
          {
            var s = track[(int)(k - first)]; double dx = (double)s.GetType().GetField("X").GetValue(s) - x, dz = (double)s.GetType().GetField("Z").GetValue(s) - z;
            double a = Math.Abs(dx * Math.Cos(turn) - dz * Math.Sin(turn)), b = Math.Abs(dx * Math.Sin(turn) + dz * Math.Cos(turn));
            least[p] = Math.Min(least[p], Math.Max(a, b) - half);                    // metres from the pyramid's side to the middle of the road
          }
        }
      }
      int on = 0; double worst = 999; foreach (var v in least.Values) { if (v < 8) on++; worst = Math.Min(worst, v); }
      Console.WriteLine($"{least.Count} pyramids, {on} on or touching the road, nearest {worst:0.0} m from its middle line"); return 0;
    }
    if (args.Length > 0 && args[0] == "--racelog")
    {
      // a boost every 9 s: how many rivals does each one pass, and do the cars ever touch?
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7];
      var was = new System.Collections.Generic.Dictionary<object, bool>(); int races = 0, boosts = 0, boostsWithRival = 0, passes = 0, noBoost = 0, multi = 0, thisBoost = 0; float min = 99, closest = 99, passTime = 0; bool any = false; double since = 99; bool free = Environment.GetEnvironmentVariable("RACE_FREE") == "1";
      int secs = int.Parse(Environment.GetEnvironmentVariable("RACE_SECS") ?? "240"); var inArea = new int[3]; int level = 0, inner = 0; var began = new System.Collections.Generic.Dictionary<object, float>(); var times = new System.Collections.Generic.List<float>(); var curve = ND.GetMethod("Curvature", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); int tunnelF = 0;  for (int f = 0; f < 60 * secs; f++)
      {
        since += 1 / 60.0;
        var list = (System.Collections.IList)ND.GetField("racers", B).GetValue(nd); double cs = (double)ND.GetField("carS", B).GetValue(nd); object G(object o, string n) => o.GetType().GetField(n).GetValue(o);
        if (!free && f % 540 == 539) { ND.GetField("turboHold", B).SetValue(nd, 2.6f); boosts++; thisBoost = 0; since = 0; foreach (var r in list) if (!(bool)G(r, "Passed")) { boostsWithRival++; break; } }
        fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _);
        long sg = (long)((double)ND.GetField("carS", B).GetValue(nd) / 2); int area = (int)ND.GetMethod("Biome", B).Invoke(nd, new object[] { sg }); bool tun = (bool)ND.GetMethod("InTunnel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { sg });
        if (list.Count > 0 && !any) { races++; Console.WriteLine($"  {f / 60} s: race starts, area {area}{(tun ? " (tunnel)" : "")}"); } if (list.Count == 0 && any) Console.WriteLine($"  {f / 60} s: race over, area {area}"); any = list.Count > 0; if (any) { if (tun) tunnelF++; else inArea[area]++; }
        cs = (double)ND.GetField("carS", B).GetValue(nd); float la = (float)ND.GetField("lat", B).GetValue(nd);
        foreach (var r in list)
        {
          float gap = (float)((double)G(r, "S") - cs), sep = Math.Abs((float)G(r, "Lat") - la); bool now = (bool)G(r, "Passed"); was.TryGetValue(r, out bool w0);
          if (Math.Abs(gap) < 4.4f) { min = Math.Min(min, sep); level++; if (((float)G(r, "Lat") - la) * (float)curve.Invoke(null, new object[] { cs }) > 0) inner++; } if ((bool)G(r, "Passing") && !began.ContainsKey(r)) began[r] = f; if (now && !w0) times.Add((f - began[r]) / 60); if (!now && !(bool)G(r, "Passing")) closest = Math.Min(closest, gap);
          if (now && !w0) { passes++; if (++thisBoost > 1) multi++; if (since > 8.9) noBoost++; passTime = Math.Max(passTime, (float)since); }
          was[r] = now;
        }
      }
      times.Sort(); if (times.Count > 0) Console.WriteLine($"side by side with the rival on the inside {100 * inner / Math.Max(1, level)}% of the time; a pass takes {times[0]:0.0} to {times[times.Count - 1]:0.0} s, typically {times[times.Count / 2]:0.0} s");
      Console.WriteLine($"rivals on the road: city {inArea[0] / 60} s, vaporwave {inArea[1] / 60} s, coast {inArea[2] / 60} s, tunnels {tunnelF / 60} s");
      Console.WriteLine($"{secs} s: {races} races, {boosts} boosts ({boostsWithRival} with a rival ahead), {passes} overtakes, {multi} extra in one boost, {noBoost} without a boost; slowest {passTime:0.0} s after the boost; side by side at least {min:0.0} m apart; closest following gap {closest:0.0} m");
      return 0;
    }
    if (args.Length > 0 && args[0] == "--trucklog")
    {
      var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var ND = typeof(NightDrive);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false); var nd = e.All[7];
      var seen = new System.Collections.Generic.HashSet<object>(); float min = 99; int onc = 0;
      for (int f = 0; f < 60 * 300; f++)
      {
        fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _);
        double cs = (double)ND.GetField("carS", B).GetValue(nd); float la = (float)ND.GetField("lat", B).GetValue(nd);
        foreach (var t in (System.Collections.IList)ND.GetField("trucks", B).GetValue(nd))
        {
          double dd = (double)t.GetType().GetField("S").GetValue(t) - cs; if (Math.Abs(dd) > 4.5) continue;
          if (seen.Add(t) && (int)t.GetType().GetField("Dir").GetValue(t) < 0) onc++;
          min = Math.Min(min, Math.Abs((float)t.GetType().GetField("Lane").GetValue(t) - la));
        }
      }
      Console.WriteLine($"5 min city: {seen.Count} trucks met, {onc} oncoming, closest centre-to-centre {min:0.0} m");
      return 0;
    }
    int.TryParse(Environment.GetEnvironmentVariable("PIXELS"), out Settings.Pixels);
    if (args.Length > 6 && args[0] == "--framedump")
    {
      // --framedump DIR VIS PRESET W H SKIP: the same 12 frames every time (set ND_SEED), for --framecmp
      Analyzer.FixedStep = 1 / 60.0; Settings.Quality = 2; int W = int.Parse(args[4]), H = int.Parse(args[5]), skip = int.Parse(args[6]); Directory.CreateDirectory(args[1]);
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(int.Parse(args[2]), int.Parse(args[3]), false);
      for (int f = 0; f < skip + 12 * 50; f++)
      {
        fd.T += 1 / 60.0; bool shot = f >= skip && (f - skip) % 50 == 49;
        var px = e.Render(shot ? W : 120, shot ? H : 68, 1 / 60f, out int pw, out int ph, out _);
        if (shot) { var b = new byte[pw * ph * 4]; Buffer.BlockCopy(px, 0, b, 0, b.Length); File.WriteAllBytes(Path.Combine(args[1], $"{(f - skip) / 50:00}_{pw}x{ph}.raw"), b); }
      }
      return 0;
    }
    if (args.Length > 2 && args[0] == "--framecmp")
    {
      foreach (var p in Directory.GetFiles(args[1], "*.raw"))
      {
        byte[] a = File.ReadAllBytes(p), b = File.ReadAllBytes(Path.Combine(args[2], Path.GetFileName(p))); int diff = 0, worst = 0;
        for (int i = 0; i < a.Length; i += 4) { int m = 0; for (int c = 0; c < 3; c++) m = Math.Max(m, Math.Abs(a[i + c] - b[i + c])); if (m > 0) diff++; if (m > worst) worst = m; }
        if (diff > 0) Console.WriteLine($"{Path.GetFileName(p)}: {diff} of {a.Length / 4} pixels differ, by up to {worst}");
      }
      Console.WriteLine("compared " + Directory.GetFiles(args[1], "*.raw").Length);
      return 0;
    }
    if (args.Length > 0 && args[0] == "--ndperf")
    {
      foreach (var sz in new[] { new Size(480, 270), new Size(960, 540), new Size(1920, 1080), new Size(3840, 1080) })
      {
        var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(7, 0, false);
        var ts = new System.Collections.Generic.List<double>(); var sw = new Stopwatch();
        int.TryParse(Environment.GetEnvironmentVariable("PERF_SKIP"), out int skip); for (int f = 0; f < skip; f++) { fd.T += 1 / 60.0; e.Render(120, 68, 1 / 60f, out _, out _, out _); }   // frames to drive before timing
        for (int f = 0; f < 260; f++) { fd.T += 1 / 60.0; sw.Restart(); e.Render(sz.Width, sz.Height, 1 / 60f, out int pw, out _, out _); if (f > 60) ts.Add(sw.Elapsed.TotalMilliseconds); }
        ts.Sort(); Console.WriteLine($"{sz.Width}x{sz.Height}: median {ts[ts.Count / 2]:0.0} ms, 95% {ts[ts.Count * 95 / 100]:0.0} ms");
      }
      return 0;
    }
    if (args.Length > 5 && args[0] == "--cpu")
    {
      // --cpu W H SECS VIS FPS: how much of the whole processor it takes, paced and enlarged as on screen (QUALITY=0..2)
      int W = int.Parse(args[1]), H = int.Parse(args[2]), secs = int.Parse(args[3]), fps = int.Parse(args[5]); if (int.TryParse(Environment.GetEnvironmentVariable("QUALITY"), out int ql)) Settings.Quality = ql;
      var e = new Engine(); e.Analyzer.Feed = new SynthFeed { RealTime = true }; e.Select(int.Parse(args[4]), 0, false); var up = new Upscale(); var me = Process.GetCurrentProcess();
      using (var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) using (var g = Graphics.FromImage(bmp))
      {
        var dc = g.GetHdc(); var sw = Stopwatch.StartNew(); double next = 0, last = 0, cpu0 = 0, t0 = 0; int n = 0, pw = 0, ph = 0;
        while (sw.Elapsed.TotalSeconds < secs + 4)
        {
          double now = sw.Elapsed.TotalSeconds; float dt = (float)Math.Min(0.1, now - last); last = now;
          if (t0 == 0 && now > 4) { me.Refresh(); cpu0 = me.TotalProcessorTime.TotalSeconds; t0 = now; n = 0; }
          var px = e.Render(W, H, dt, out pw, out ph, out bool pix); int bw = pw, bh = ph;
          if (!pix && (pw != W || ph != H)) { px = up.Run(px, pw, ph, W, H); bw = W; bh = H; }
          var bi = new StretchHeader { Size = 40, W = bw, H = -bh, Planes = 1, Bits = 32 }; Gdi.SetStretchBltMode(dc, 3); Gdi.StretchDIBits(dc, 0, 0, W, H, 0, 0, bw, bh, px, ref bi, 0, 0x00CC0020);
          e.ReportFrame((sw.Elapsed.TotalSeconds - now) * 1000, fps); n++;
          next += 1.0 / fps; if (next - sw.Elapsed.TotalSeconds < -0.1) next = sw.Elapsed.TotalSeconds;
          while (next - sw.Elapsed.TotalSeconds > 0.0015) System.Threading.Thread.Sleep(1);
        }
        me.Refresh(); double t = sw.Elapsed.TotalSeconds - t0; g.ReleaseHdc(dc);
        Console.WriteLine($"{(IntPtr.Size == 8 ? 64 : 32)}-bit {e.All[int.Parse(args[4])].Name} {W}x{H} limit {fps}: {(me.TotalProcessorTime.TotalSeconds - cpu0) / t / Environment.ProcessorCount * 100:0}% of the CPU, {n / t:0} fps, drawn at {pw}x{ph}");
      }
      return 0;
    }
    if (args.Length > 4 && args[0] == "--fullperf")
    {
      // The whole frame as on screen: draw, enlarge, copy, with the resolution stepping itself down. width height seconds visualizer [old = Windows' own smooth stretch]
      int W = int.Parse(args[1]), H = int.Parse(args[2]), secs = int.Parse(args[3]); bool old = args.Length > 5 && args[5] == "old";
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(int.Parse(args[4]), 0, false);
      var up = new Upscale(); var ts = new System.Collections.Generic.List<double>(); int pw = 0, ph = 0; float dt = 1 / 60f;
      using (var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) using (var g = Graphics.FromImage(bmp))
      {
        var dc = g.GetHdc(); var all = Stopwatch.StartNew(); var sw = new Stopwatch();
        while (all.Elapsed.TotalSeconds < secs)
        {
          fd.T += dt; sw.Restart();
          var px = e.Render(W, H, dt, out pw, out ph, out _);
          int bw = pw, bh = ph; bool same = pw == W && ph == H;
          if (!same && !old) { px = up.Run(px, pw, ph, W, H); bw = W; bh = H; same = true; }
          var bi = new StretchHeader { Size = 40, W = bw, H = -bh, Planes = 1, Bits = 32 };
          Gdi.SetStretchBltMode(dc, same ? 3 : 4); Gdi.StretchDIBits(dc, 0, 0, W, H, 0, 0, bw, bh, px, ref bi, 0, 0x00CC0020);
          double ms = sw.Elapsed.TotalMilliseconds; e.ReportFrame(ms, 144); dt = (float)Math.Min(0.1, ms / 1000);
          if (all.Elapsed.TotalSeconds > secs * 0.5) ts.Add(ms);
        }
        g.ReleaseHdc(dc);
      }
      ts.Sort(); Console.WriteLine($"{(IntPtr.Size == 8 ? 64 : 32)}-bit {W}x{H} {(old ? "old" : "new")}: median {ts[ts.Count / 2]:0.0} ms ({1000 / ts[ts.Count / 2]:0} fps), 95% {ts[ts.Count * 95 / 100]:0.0} ms, drawn at {pw}x{ph}");
      return 0;
    }
    if (args.Length > 0 && args[0] == "--crperf")
    {
      // Canyon Run: frame times over a whole lap of canyon, tunnel and sea (CR_START picks where it begins); also checks that the plane fits every door
      int W = args.Length > 2 ? int.Parse(args[1]) : 1920, H = args.Length > 2 ? int.Parse(args[2]) : 1080, secs = args.Length > 3 ? int.Parse(args[3]) : 10; Settings.Quality = 2;
      var e = new Engine(); var fd = new SynthFeed(); e.Analyzer.Feed = fd; e.Select(9, 0, false); var ts = new System.Collections.Generic.List<double>(); var sw = new Stopwatch();
      for (int f = 0; f < secs * 60; f++) { fd.T += 1 / 60.0; sw.Restart(); e.Render(W, H, f % 7 == 0 ? 1 / 30f : 1 / 60f, out _, out _, out _); if (f > 20) ts.Add(sw.Elapsed.TotalMilliseconds); }
      ts.Sort(); Console.WriteLine($"{(IntPtr.Size == 8 ? 64 : 32)}-bit {W}x{H} from {Environment.GetEnvironmentVariable("CR_START")}: median {ts[ts.Count / 2]:0.0} ms, 95% {ts[ts.Count * 95 / 100]:0.0} ms, worst {ts[ts.Count - 1]:0.0}; {CanyonRun.DoorLog()}; {string.Join(" ", Array.ConvertAll(CanyonRun.Cost, c => (c / secs / 60).ToString("0.0")))}; {CanyonRun.Tris} triangles");
      return 0;
    }
    if (args.Length > 1 && args[0] == "--monshot") { var mp = new MonitorPicker(); mp.LayoutMap(); using (var b = new Bitmap(mp.Width, mp.Height)) { mp.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(args[1]); } return 0; }
    if (args.Length > 0 && args[0] == "--menutest") return MenuTest.Run();
    if (args.Length > 3 && args[0] == "--strip")
    {
      // --strip OUT.png VIS PRESET: 8 frames, one every 0.75 s, after a 3 s warm-up
      if (Environment.GetEnvironmentVariable("STRIP_HQ") == "1") Settings.Quality = 2;
      var e = new Engine(); var feed = new SynthFeed(); e.Analyzer.Feed = feed; e.Select(int.Parse(args[2]), int.Parse(args[3]), false);
      using (var sheet = new Bitmap(4 * 480, 2 * 270))
      using (var g = Graphics.FromImage(sheet))
      {
        int shot = 0;
        int warm = args.Length > 4 ? (int)(float.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) * 60) : 180;
        int every = args.Length > 5 ? (int)(float.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture) * 60) : 45;
        int.TryParse(Environment.GetEnvironmentVariable("STRIP_RACE"), out int raceShot);   // start once a rival is close; 2 = and fire the turbo
        int waitSlot = int.TryParse(Environment.GetEnvironmentVariable("STRIP_SLOT"), out int wsl) ? wsl : 0; bool waitLift = Environment.GetEnvironmentVariable("STRIP_LIFT") == "1", waitTruck = Environment.GetEnvironmentVariable("STRIP_TRUCK") == "1", waitWorm = Environment.GetEnvironmentVariable("STRIP_WORM") == "1", waitBuggy = Environment.GetEnvironmentVariable("STRIP_BUGGY") == "1", waitDive = raceShot > 0 || waitSlot > 0 || waitWorm || waitBuggy || waitTruck || waitLift || Environment.GetEnvironmentVariable("STRIP_DIVE") == "1";   // start capturing when a jet dives
        var plF = typeof(NightDrive).GetField("planes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        for (int f = 0; f < warm + 8 * every && shot < 8; f++)
        {
          feed.T += 1 / 60.0;
          if (waitDive && f == warm)
          {
            bool diving = false;
            if (raceShot > 0)
            {
              var nf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; diving = false; double cs = (double)typeof(NightDrive).GetField("carS", nf).GetValue(e.All[7]);
              foreach (var rc in (System.Collections.IList)typeof(NightDrive).GetField("racers", nf).GetValue(e.All[7])) { double gp = (double)rc.GetType().GetField("S").GetValue(rc) - cs; if (gp > 0 && gp < 16) diving = true; }
              if (diving && raceShot == 2) typeof(NightDrive).GetField("turboHold", nf).SetValue(e.All[7], 2.6f);
            }
            if (raceShot == 0) foreach (var pl in (System.Collections.IList)plF.GetValue(e.All[7])) if ((int)pl.GetType().GetField("Phase").GetValue(pl) == 1) diving = true;
            if (waitTruck)
            {
              var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; diving = false;
              foreach (var tr in (System.Collections.IList)typeof(NightDrive).GetField("trucks", BF).GetValue(e.All[7]))
              { double dd = (double)tr.GetType().GetField("S").GetValue(tr) - (double)typeof(NightDrive).GetField("carS", BF).GetValue(e.All[7]); if (dd < 95 && dd > 70) diving = true; }
            }
            if (waitWorm || waitBuggy)
            {
              var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; diving = false;
              if (waitWorm) { var wm = typeof(NightDrive).GetField("worm", BF).GetValue(e.All[7]); diving = wm != null && (float)wm.GetType().GetField("T").GetValue(wm) > 0.7f; }
              else foreach (var bg in (System.Collections.IList)typeof(NightDrive).GetField("buggies", BF).GetValue(e.All[7])) if ((float)bg.GetType().GetField("T").GetValue(bg) > 6.5f) diving = true;
            }
            if (waitSlot > 0)   // 1 bridge, 4 crossroads
            {
              var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; double cs = (double)typeof(NightDrive).GetField("carS", BF).GetValue(e.All[7]);
              diving = (int)typeof(NightDrive).GetMethod("CitySlot", BF).Invoke(e.All[7], new object[] { (long)(cs / 2) + 45 }) == waitSlot && cs > 150;
            }
            if (waitLift)
            {
              var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; double cs = (double)typeof(NightDrive).GetField("carS", BF).GetValue(e.All[7]);
              diving = (float)typeof(NightDrive).GetMethod("LiftAt", BF).Invoke(e.All[7], new object[] { (long)(cs / 2) + 25 }) > 0.1f;
              if (diving) Console.WriteLine("ramp ahead at " + cs);
            }
            if (diving) { waitDive = false; Console.WriteLine("dive found"); }
            else if (feed.T < 70) f--;
          }
          var px = e.Render(960, 540, 1 / 60f, out int sw, out int sh, out bool pix);
          if (f >= warm && (f - warm) % every == 0)
          {
            using (var bmp = new Bitmap(sw, sh, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
              var d = bmp.LockBits(new Rectangle(0, 0, sw, sh), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
              for (int y = 0; y < sh; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * sw, d.Scan0 + y * d.Stride, sw);
              bmp.UnlockBits(d);
              g.DrawImage(bmp, (shot % 4) * 480, (shot / 4) * 270, 480, 270);
              string fd = Environment.GetEnvironmentVariable("STRIP_DIR");
              if (!string.IsNullOrEmpty(fd)) using (var big = new Bitmap(bmp, 960, 540)) big.Save(Path.Combine(fd, "frame" + shot + ".png"));
            }
            shot++;
          }
        }
        sheet.Save(args[1]);
      }
      return 0;
    }
    if (args.Length > 0 && args[0] == "--planes")
    {
      var e = new Engine(); e.Analyzer.Feed = new SynthFeed(); e.Select(7, 0, false);
      var nd = (NightDrive)e.All[7];
      var fl = typeof(NightDrive).GetField("planes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
      for (int f = 0; f < 600; f++)
      {
        e.Render(960, 540, 1 / 60f, out _, out _, out _);
        if (f % 60 == 0) { var list = (System.Collections.IList)fl.GetValue(nd); Console.WriteLine($"t={f / 60}s planes={list.Count}"); }
      }
      return 0;
    }
    if (args.Length > 1 && args[0] == "--model")
    {
      var m = Model3D.Load(args[1]);
      Console.WriteLine($"triangles {m.Tris.Count}, materials {m.Materials.Count}");
      for (int i = 0; i < m.Materials.Count; i++) Console.WriteLine($"  mat {i}: tex {(m.Materials[i].Tex == null ? "none" : m.Materials[i].Tex.W + "x" + m.Materials[i].Tex.H)} color {m.Materials[i].Color:X6} tris {m.Tris.FindAll(t => t.Mat == i).Count}");
      Console.WriteLine($"bounds X {m.Min.X:F2}..{m.Max.X:F2}  Y {m.Min.Y:F2}..{m.Max.Y:F2}  Z {m.Min.Z:F2}..{m.Max.Z:F2}");
      m.Normalize(4.3f, false);
      Console.WriteLine($"normalized: X {m.Min.X:F2}..{m.Max.X:F2}  Y {m.Min.Y:F2}..{m.Max.Y:F2}  Z {m.Min.Z:F2}..{m.Max.Z:F2}");
      for (int mi = 0; mi < m.Materials.Count; mi++)
        foreach (var qx in new[] { -1, 1 }) foreach (var qz in new[] { -1, 1 })
          {
            var ts = m.Tris.FindAll(t => t.Mat == mi && Math.Sign((t.A.X + t.B.X + t.C.X) / 3 + 1e-6f) == qx && Math.Sign((t.A.Z + t.B.Z + t.C.Z) / 3 + 1e-6f) == qz);
            if (ts.Count == 0) continue;
            float x0 = 99, x1 = -99, y0 = 99, y1 = -99, z0 = 99, z1 = -99;
            foreach (var t in ts) foreach (var p in new[] { t.A, t.B, t.C }) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
            Console.WriteLine($"  mat {mi} quadrant x{qx:+0;-0} z{qz:+0;-0}: {ts.Count} tris  X {x0:F2}..{x1:F2} Y {y0:F2}..{y1:F2} Z {z0:F2}..{z1:F2}");
          }
      { var e = new Engine(); e.Analyzer.Feed = new SynthFeed(); e.Select(7, 0, false); e.Render(480, 270, 1 / 60f, out _, out _, out _); Console.WriteLine("rim triangles attached to wheels: " + NightDrive.RimTris + ", wheels straightened: " + NightDrive.Straightened + ", made round: " + NightDrive.Rounded + ", sidewalls: " + NightDrive.Sidewalls); Console.Write(NightDrive.WheelInfo()); Console.WriteLine(NightDrive.LightInfo()); }
      // body (material 0) triangles that sit inside a wheel's box: rims/hubcaps on the body texture?
      var wl = new[] { (-0.76f, -0.53f, -1.37f, -0.80f), (0.51f, 0.74f, -1.37f, -0.80f), (-0.84f, -0.50f, 1.11f, 1.67f), (0.46f, 0.84f, 1.13f, 1.68f) };
      foreach (var b in wl)
      {
        int n = m.Tris.FindAll(t => { if (t.Mat != 0) return false; var c = (t.A + t.B + t.C) * (1f / 3); return c.X >= b.Item1 - 0.05f && c.X <= b.Item2 + 0.05f && c.Z >= b.Item3 - 0.05f && c.Z <= b.Item4 + 0.05f && c.Y < 0.62f; }).Count;
        Console.WriteLine($"  body tris inside wheel box {b}: {n}");
      }
      return 0;
    }
    if (args.Length > 0 && args[0] == "--rates") { foreach (var sc in Screen.AllScreens) { var f = new Form { StartPosition = FormStartPosition.Manual, Location = sc.Bounds.Location, Size = new Size(1, 1) }; Console.WriteLine(sc.DeviceName + " " + Display.RefreshRate(f.Handle) + " Hz"); f.Dispose(); } Console.WriteLine("max " + Display.MaxRefreshRate() + " Hz"); return 0; }
    if (args.Length > 3 && args[0] == "--milkshots") return MilkShots.Run(args[1], args[2], args[3].Split('|'));
    if (args.Length > 2 && args[0] == "--milkidle") return MilkIdleTest.Run(args[1], int.Parse(args[2]), args.Length > 3 && args[3] == "lock");

    // Never fall through to the on-screen window for an option this build doesn't know.
    if (args.Length > 0 && args[0].StartsWith("--") && args[0] != "--synth" && args[0] != "--plain") { Console.WriteLine("unknown option " + args[0]); return 2; }
    Settings.Load();
    Application.EnableVisualStyles();
    var w = new VisWindow(nowPlaying: Array.IndexOf(args, "--plain") < 0);
    if (Array.IndexOf(args, "--synth") >= 0) w.Tab.UseFeed(new SynthFeed { RealTime = true });
    Engine.NowPlaying = "Preview – Retro Visualizer"; Engine.NowPlayingVersion++;
    Application.Run(w);
    return 0;
  }

  static int Shots(string[] args)
  {
    string dir = args.Length > 1 ? args[1] : "shots";
    int W = args.Length > 3 ? int.Parse(args[2]) : 960, H = args.Length > 3 ? int.Parse(args[3]) : 540;
    Directory.CreateDirectory(dir);
    Settings.AutoCycle = false; Settings.Quality = 1;
    var feed = new SynthFeed();
    var log = new System.Text.StringBuilder();
    var probe = new Engine();
    for (int vi = 0; vi < probe.All.Length; vi++)
      for (int pi = 0; pi < probe.All[vi].Presets.Length; pi++)
      {
        var e = new Engine();
        e.Analyzer.Feed = feed;
        e.Select(vi, pi, false);
        feed.T = 0;
        if (vi == 0 && pi == 0) { Engine.NowPlaying = "Test Artist – Test Song"; Engine.NowPlayingVersion++; }
        int[] px = null; int w = 0, h = 0; bool pixel = false;
        var sw = new Stopwatch(); int frames = 300;
        for (int f = 0; f < frames; f++)
        {
          feed.T += 1 / 60.0;
          if (f == 60) sw.Start();
          px = e.Render(W, H, 1 / 60f, out w, out h, out pixel);
        }
        sw.Stop();
        double ms = sw.Elapsed.TotalMilliseconds / (frames - 60);
        string name = $"{vi}_{pi}_{Safe(e.All[vi].Name)}_{Safe(e.All[vi].Presets[pi])}";
        Save(Path.Combine(dir, name + ".png"), px, w, h, pixel, W, H);
        string line = $"{e.All[vi].Name,-18} {e.All[vi].Presets[pi],-20} {w}x{h} {ms,6:F2} ms/frame  src={e.Audio.Source} bass={e.Audio.BassAtt:F2}";
        Console.WriteLine(line); log.AppendLine(line);
      }
    File.WriteAllText(Path.Combine(dir, "timing.txt"), log.ToString());
    return 0;
  }

  static readonly Stopwatch fakeClock = Stopwatch.StartNew();

  static void FakeTrack()
  {
    TrackInfo.Set("Neon Skyline (Extended Night Drive Mix)", "The Placeholder Band", "Synthetic Signals");
    var art = new Bitmap(500, 500);
    using (var g = Graphics.FromImage(art))
    {
      g.SmoothingMode = SmoothingMode.AntiAlias;
      using (var lg = new LinearGradientBrush(new Rectangle(0, 0, 500, 500), Color.FromArgb(255, 255, 90, 120), Color.FromArgb(255, 40, 20, 110), 60f))
        g.FillRectangle(lg, 0, 0, 500, 500);
      using (var sun = new SolidBrush(Color.FromArgb(255, 255, 200, 80))) g.FillEllipse(sun, 150, 110, 200, 200);
      for (int i = 0; i < 8; i++) g.FillRectangle(new SolidBrush(Color.FromArgb(255, 40, 20, 110)), 140, 220 + i * 14, 220, 4 + i);
      using (var p = new Pen(Color.FromArgb(200, 0, 255, 230), 3))
        for (int i = 0; i < 10; i++) g.DrawLine(p, 250, 330, -400 + i * 130, 500);
    }
    TrackInfo.SetArt(art);
    TrackInfo.DurationMs = () => 263000;
    TrackInfo.PositionMs = () => (int)(fakeClock.ElapsedMilliseconds % 263000) + 71000;
  }

  // Composite the card over a few visualizers at several window sizes, like the real window does.
  static int NowPlayingShots(string[] args)
  {
    string dir = args.Length > 1 ? args[1] : "shots";
    Directory.CreateDirectory(dir);
    Settings.AutoCycle = false;
    var feed = new SynthFeed();
    var sizes = new[] { new Size(960, 540), new Size(1600, 900), new Size(640, 640), new Size(420, 240) };
    var picks = new[] { (2, 0), (3, 0), (0, 0), (6, 0) };
    for (int k = 0; k < sizes.Length; k++)
    {
      var e = new Engine { SuppressTitle = true };
      e.Analyzer.Feed = feed; e.Select(picks[k].Item1, picks[k].Item2, false);
      int[] px = null; int w = 0, h = 0; bool pixel = false;
      for (int f = 0; f < 200; f++) { feed.T += 1 / 60.0; px = e.Render(sizes[k].Width, sizes[k].Height, 1 / 60f, out w, out h, out pixel); }
      var card = new NowPlayingCard();
      var sw = Stopwatch.StartNew(); card.Update(sizes[k].Width, sizes[k].Height); sw.Stop();
      System.Threading.Thread.Sleep(1100); var sw2 = Stopwatch.StartNew(); card.Update(sizes[k].Width, sizes[k].Height); sw2.Stop();
      string path = Path.Combine(dir, $"np_{k}_{sizes[k].Width}x{sizes[k].Height}.png");
      Save(path, px, w, h, pixel, sizes[k].Width, sizes[k].Height, card);
      Console.WriteLine($"{path}  card build {sw.Elapsed.TotalMilliseconds:F1} ms, progress tick {sw2.Elapsed.TotalMilliseconds:F1} ms");
    }
    return 0;
  }

  // Embeds MilkDrop 3 in an off-screen window (so nothing appears on the user's screen),
  // reports what happened, saves a PrintWindow capture, then closes it.
  static int MilkHostTest(string installDir, string shot)
  {
    Settings.MilkDropExe = Path.Combine(installDir, MilkDropHost.ExeName);
    var form = new OffscreenForm { StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(800, 450), ShowInTaskbar = false, Text = "milkhost test" };
    var host = new MilkDropHost { Dock = DockStyle.Fill };
    form.Controls.Add(host);
    int exit = 1;
    var t = new System.Windows.Forms.Timer { Interval = 1000 }; int ticks = 0; bool done = false;
    t.Tick += (s, e) =>
    {
      if (done) return;
      ticks++;
      IntPtr child = Native.FindWindowEx(host.Handle, IntPtr.Zero, "Direct3DWindowClass", null);
      if (child != IntPtr.Zero && ticks >= 8)
      {
        done = true; t.Stop();
        Native.GetWindowRect(child, out var r);
        long style = Native.GetWindowLong(child, -16) & 0xFFFFFFFFL;
        Native.GetWindowThreadProcessId(child, out uint pid);
        Console.WriteLine($"embedded: child={child} pid={pid} child-style={(style & 0x40000000) != 0} size={r.Right - r.Left}x{r.Bottom - r.Top} parent-ok={Native.GetParent(child) == host.Handle}");
        bool alive = Native.SendMessageTimeout(child, 0, IntPtr.Zero, IntPtr.Zero, 2, 3000, out IntPtr _) != IntPtr.Zero;
        Console.WriteLine("responding: " + alive + ", right-click hook active: " + MilkDropHost.HookActive);
        // resize test
        form.ClientSize = new Size(640, 360);
        Application.DoEvents(); System.Threading.Thread.Sleep(1500); Application.DoEvents();
        Native.GetWindowRect(child, out r);
        Console.WriteLine($"after resize: {r.Right - r.Left}x{r.Bottom - r.Top}");
        // Knock MilkDrop's window out the way its borderless/full-screen code does
        // (popup style, moved), still off-screen, and check the watchdog puts it back.
        Native.SetWindowLong(child, -16, unchecked((int)0x90000000) /*WS_POPUP|WS_VISIBLE*/);
        Native.SetWindowPos(child, IntPtr.Zero, -4500, -4500, 300, 200, 0x0020 | 0x0004 | 0x0010);
        for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
        Native.GetWindowRect(child, out r);
        long st2 = Native.GetWindowLong(child, -16) & 0xFFFFFFFFL;
        var want = host.RectangleToScreen(host.ClientRectangle);
        bool back = (st2 & 0x40000000) != 0 && (st2 & 0x80000000) == 0 && r.Left == want.Left && r.Top == want.Top && r.Right - r.Left == want.Width;
        Console.WriteLine($"after escape: re-embedded={back} child-style={(st2 & 0x40000000) != 0} rect={r.Left},{r.Top} {r.Right - r.Left}x{r.Bottom - r.Top} want={want}");
        if (!back) alive = false;
        if (shot != null)
        {
          using (var bmp = new Bitmap(r.Right - r.Left, r.Bottom - r.Top))
          {
            using (var g = Graphics.FromImage(bmp)) { IntPtr dc = g.GetHdc(); Native.PrintWindow(child, dc, 2); g.ReleaseHdc(dc); }
            bmp.Save(shot, ImageFormat.Png);
          }
        }
        exit = alive && Native.GetParent(child) == host.Handle ? 0 : 2;
        t.Stop(); form.Close();
      }
      else if (ticks > 40) { done = true; Console.WriteLine("timeout: no embedded MilkDrop window"); t.Stop(); form.Close(); }
    };
    form.Shown += (s, e) => t.Start();
    Application.Run(form);
    MilkDropHost.StopAll();
    Console.WriteLine("hook removed after stop: " + !MilkDropHost.HookActive);
    Console.WriteLine("settings.ini after stop:" + Environment.NewLine + File.ReadAllText(Path.Combine(installDir, "settings.ini")));
    var left = Array.FindAll(Process.GetProcessesByName("MilkDrop 3"), x => { try { return x.MainModule.FileName.StartsWith(installDir, StringComparison.OrdinalIgnoreCase); } catch { return false; } });
    Console.WriteLine("test MilkDrop processes left after close: " + left.Length);
    return exit;
  }

  sealed class OffscreenForm : Form { protected override bool ShowWithoutActivation => true; }

  static class Native
  {
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, int flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
  }

  static string Safe(string s) { foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s.Replace(' ', '-'); }

  static void Save(string path, int[] px, int w, int h, bool pixel, int W, int H, NowPlayingCard card = null)
  {
    using (var src = new Bitmap(w, h, PixelFormat.Format32bppRgb))
    {
      var d = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
      for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * w, d.Scan0 + y * d.Stride, w);
      src.UnlockBits(d);
      using (var dst = new Bitmap(W, H))
      using (var g = Graphics.FromImage(dst))
      {
        g.InterpolationMode = pixel ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(src, new Rectangle(0, 0, W, H));
        if (card?.Image != null) { g.CompositingMode = CompositingMode.SourceOver; g.DrawImage(card.Image, card.X, card.Y); }
        dst.Save(path, ImageFormat.Png);
      }
    }
  }
}

// A little synthetic track: kick drum, bassline, chord pad, hi-hats.
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
struct StretchHeader { public int Size, W, H; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important; }
static class Gdi
{
  [System.Runtime.InteropServices.DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr dc, int mode);
  [System.Runtime.InteropServices.DllImport("gdi32.dll")] public static extern int StretchDIBits(IntPtr dc, int x, int y, int w, int h, int sx, int sy, int sw, int sh, int[] px, ref StretchHeader bi, int usage, int rop);
}

sealed class SynthFeed : IAudioFeed
{
  public double T; public bool RealTime;
  public double MuteAfter = double.TryParse(Environment.GetEnvironmentVariable("STRIP_MUTE_AT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mv) ? mv : 0;
  readonly Stopwatch clock = Stopwatch.StartNew();
  readonly Random rng = new Random(1);
  const float SR = 48000;

  public bool ReadWave(float[] l, float[] r, out float sr)
  {
    sr = SR;
    double end = RealTime ? clock.Elapsed.TotalSeconds : T;
    int n = l.Length;
    for (int i = 0; i < n; i++)
    {
      double t = end - (n - i) / SR;
      double beat = t * 2.0; // 120 bpm
      double kt = (beat - Math.Floor(beat)) / 2.0;
      double kick = Math.Sin(2 * Math.PI * (50 + 80 * Math.Exp(-kt * 40)) * kt) * Math.Exp(-kt * 9);
      double bar = Math.Floor(t / 2) % 4;
      double root = new[] { 55, 65.4, 49, 73.4 }[(int)bar];
      double bass = 0.35 * Math.Sin(2 * Math.PI * root * t) * (0.6 + 0.4 * Math.Exp(-((t * 4) % 1) * 3));
      double pad = 0.12 * (Math.Sin(2 * Math.PI * root * 4 * t) + Math.Sin(2 * Math.PI * root * 5 * t) + Math.Sin(2 * Math.PI * root * 6 * t + Math.Sin(t)));
      double ht = (t * 8) % 1;
      double hat = (rng.NextDouble() * 2 - 1) * 0.15 * Math.Exp(-ht * 30);
      double lead = 0.1 * Math.Sin(2 * Math.PI * root * 8 * t * (1 + 0.003 * Math.Sin(t * 30))) * (0.5 + 0.5 * Math.Sin(t * 0.7));
      double s = kick * 0.7 + bass + pad + lead;
      if (MuteAfter > 0 && t > MuteAfter) { s = 0; hat = 0; pad = 0; }   // simulate pressing pause
      l[i] = (float)(s + hat * 0.8); r[i] = (float)(s * 0.9 + hat + pad * 0.3);
    }
    return true;
  }
}
