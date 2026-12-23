using System;

namespace RetroVis
{
  // The steam trains: two armoured engines, one streamlined with a bullet nose and one great lamp, one with tall smoke deflectors
  // and two lamps, and what they pull. All in metres: x across, y up from the rails, z forward; an engine's buffers are just ahead of z = 0.
  public sealed partial class CanyonRun
  {
    const int Red = 4, Steel = 5, Pale = 6, Plank = 7, Tarp = 8; const float CarLong = 11.5f;
    sealed class Loco { public Mesh Body, Tender; public float WheelR, Crank; public float[] Wheels; public V3 RodPaint; public V3[] Lamps; public float Piston; }
    static Loco[] locos; static Mesh[] wagons;

    static void Slab(Forge g, int m, float x0, float x1, float y0, float y1, float z0, float z1) => g.Block(m, (x0 + x1) / 2, y0, (x1 - x0) / 2, z0, z1, y1, (x1 - x0) / 2, z0, z1);
    static void Wheel(Forge g, float z, float r, float x = 0.98f)
    {
      foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 12; i++) { V3 P(int k, float q, float o) => new V3(s * o, r + Sin(k * 0.5236f) * q, z + Cos(k * 0.5236f) * q); var n = new V3(s, 0, 0); g.Tri(DarkArmor, P(i, 0, x), P(i, r * 0.86f, x), P(i + 1, r * 0.86f, x), n); g.Quad(Steel, P(i, r * 0.84f, x + 0.05f), P(i, r, x + 0.05f), P(i + 1, r, x + 0.05f), P(i + 1, r * 0.84f, x + 0.05f), n); }
    }
    static void Slits(Forge g, float x, float y, float z0, float z1, int n) { foreach (int s in new[] { -1, 1 }) for (int i = 0; i < n; i++) { float a = Lerp(z0, z1, (i + 0.2f) / n), b = Lerp(z0, z1, (i + 0.8f) / n); g.Quad(Lit, new V3(s * x, y - 0.07f, a), new V3(s * x, y + 0.07f, a), new V3(s * x, y + 0.07f, b), new V3(s * x, y - 0.07f, b), new V3(s, 0, 0)); } }
    // A gun turret: a six-sided house on a ring, with two barrels.
    static void Turret(Forge g, float y, float z, float size)
    {
      Slab(g, DarkArmor, -size * 0.8f, size * 0.8f, y, y + 0.12f, z - size * 0.8f, z + size * 0.8f); g.Block(Armor, 0, y + 0.12f, size * 0.95f, z - size, z + size, y + 0.12f + size * 0.75f, size * 0.6f, z - size * 0.75f, z + size * 0.35f);
      foreach (int s in new[] { -1, 1 }) { Slab(g, Steel, s * size * 0.32f - 0.07f, s * size * 0.32f + 0.07f, y + size * 0.42f, y + size * 0.42f + 0.14f, z + size * 0.5f, z + size * 2.5f); Slab(g, DarkArmor, s * size * 0.32f - 0.1f, s * size * 0.32f + 0.1f, y + size * 0.42f - 0.03f, y + size * 0.42f + 0.17f, z + size * 2.4f, z + size * 2.65f); }
    }
    static void Buffers(Forge g, float z, float y, bool front)
    {
      foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 8; i++) { V3 P(int k, float r, float d) => new V3(s * 0.88f + Cos(k * 0.7854f) * r, y + Sin(k * 0.7854f) * r, z + (front ? d : -d)); var o = new V3(Cos((i + 0.5f) * 0.7854f), Sin((i + 0.5f) * 0.7854f), 0); g.Quad(Steel, P(i, 0.09f, 0), P(i + 1, 0.09f, 0), P(i + 1, 0.09f, 0.34f), P(i, 0.09f, 0.34f), o); g.Tri(Steel, P(i, 0, 0.36f), P(i, 0.25f, 0.34f), P(i + 1, 0.25f, 0.34f), new V3(0, 0, front ? 1 : -1)); }
      Slab(g, DarkArmor, -0.12f, 0.12f, y - 0.12f, y + 0.12f, front ? z : z - 0.35f, front ? z + 0.35f : z);
    }
    static void Bands(Forge g, float r, float y, float[] at) { foreach (float z in at) g.Lathe(new[] { new[] { z + 0.06f, r, r, y }, new[] { z - 0.06f, r, r, y } }, 14, 0, (i, j) => Steel); }

    static Loco Gloria()
    {
      // after New Zealand's streamlined J 1211
      var g = new Forge(); const float By = 3.0f; g.Lathe(new[] { new[] { 0.42f, 0.46f, 0.46f, By }, new[] { 0.10f, 0.80f, 0.80f, By }, new[] { -0.45f, 1.10f, 1.10f, By }, new[] { -1.15f, 1.29f, 1.29f, By }, new[] { -1.9f, 1.34f, 1.34f, By }, new[] { -9.3f, 1.34f, 1.34f, By } }, 14, 0, (i, j) => i > 2 && j % 7 == 3 ? DarkArmor : Armor);
      g.Eye(new V3(0, By, 0.44f), new V3(0, 0, 1), 0.38f, 0.10f); Bands(g, 1.37f, By, new[] { -1.2f, -3.2f, -5.2f, -7.2f });
      // the casing along the top, with its two grilles
      g.Block(Armor, 0, 4.02f, 0.98f, -9.3f, -0.75f, 5.05f, 0.62f, -9.3f, -1.55f); foreach (int s in new[] { -1, 1 }) { V3 P(float x, float u) => new V3(s * Lerp(x, x * 0.72f, u), 4.02f + 1.03f * u, -0.75f - 0.8f * u) + new V3(0, 0.02f, 0.03f); g.Quad(DarkArmor, P(0.08f, 0.35f), P(0.86f, 0.35f), P(0.86f, 0.88f), P(0.08f, 0.88f), new V3(0, 0.6f, 1)); for (int k = 0; k < 3; k++) g.Quad(Steel, P(0.08f, 0.42f + k * 0.16f), P(0.86f, 0.42f + k * 0.16f), P(0.86f, 0.46f + k * 0.16f), P(0.08f, 0.46f + k * 0.16f), new V3(0, 0.6f, 1)); g.Quad(Pale, new V3(s * 0.86f, 4.42f, -2.3f), new V3(s * 0.80f, 4.62f, -2.3f), new V3(s * 0.80f, 4.62f, -3.3f), new V3(s * 0.86f, 4.42f, -3.3f), new V3(s, 0.2f, 0)); }
      // shields over the front end, the red beam and the cowcatcher
      foreach (int s in new[] { -1, 1 }) { g.Block(Armor, s * 1.12f, 1.55f, 0.38f, -2.0f, 0.95f, 2.95f, 0.26f, -2.0f, 0.10f, s * 1.18f); Slab(g, Steel, s * 1.12f - 0.03f, s * 1.12f + 0.03f, 2.95f, 3.05f, -1.9f, 0.05f); }
      Slab(g, DarkArmor, -0.75f, 0.75f, 1.55f, 1.85f, -1.2f, 0.9f); g.Block(Red, 0, 1.0f, 1.5f, 0.75f, 1.02f, 1.55f, 1.5f, 0.75f, 1.02f); g.Quad(Pale, new V3(-0.36f, 1.16f, 1.03f), new V3(0.36f, 1.16f, 1.03f), new V3(0.36f, 1.42f, 1.03f), new V3(-0.36f, 1.42f, 1.03f), new V3(0, 0, 1)); Slab(g, Steel, -0.14f, 0.14f, 0.98f, 1.24f, 1.0f, 1.38f);
      for (int k = -5; k <= 5; k++) { float x = k * 0.26f; g.Quad(Steel, new V3(x - 0.07f, 0.95f, 1.0f), new V3(x + 0.07f, 0.95f, 1.0f), new V3(x * 0.9f + 0.07f, 0.14f, 1.62f - 0.05f * Math.Abs(k)), new V3(x * 0.9f - 0.07f, 0.14f, 1.62f - 0.05f * Math.Abs(k)), new V3(0, 0.3f, 1)); } g.Quad(DarkArmor, new V3(-1.4f, 0.95f, 0.95f), new V3(1.4f, 0.95f, 0.95f), new V3(1.25f, 0.12f, 1.3f), new V3(-1.25f, 0.12f, 1.3f), new V3(0, 0.3f, 1));
      // running boards over a skirt of armour, cylinders, wheels
      Slab(g, DarkArmor, -1.52f, 1.52f, 1.95f, 2.07f, -9.4f, -2.0f); Slab(g, DarkArmor, -0.7f, 0.7f, 0.65f, 1.95f, -12.8f, 0.7f); foreach (int s in new[] { -1, 1 }) { g.Block(Armor, s * 1.50f, 1.55f, 0.05f, -9.4f, -3.9f, 1.97f, 0.05f, -9.4f, -3.9f); for (int k = 0; k < 2; k++) g.Lathe(new[] { new[] { -2.0f, 0.05f, 0.05f, 0.95f + k * 0.62f }, new[] { -2.05f, 0.33f, 0.33f, 0.95f + k * 0.62f }, new[] { -3.6f, 0.33f, 0.33f, 0.95f + k * 0.62f } }, 8, 0, (i, j) => i == 0 ? Steel : Armor, s * 1.22f); }
      foreach (float z in new[] { -0.7f, -2.3f, -11.0f, -12.3f }) Wheel(g, z, 0.42f, 0.9f); var at = new[] { -4.7f, -6.25f, -7.8f, -9.35f }; foreach (float z in at) Wheel(g, z, 0.74f);
      Cab(g, 4.55f); return new Loco { Body = Paint(g, new V3(0.17f, 0.18f, 0.21f)), Tender = Tender(true), WheelR = 0.74f, Crank = 0.33f, Wheels = at, Piston = -3.6f, RodPaint = new V3(0.62f, 0.63f, 0.66f), Lamps = new[] { new V3(0, By, 0.62f) } };
    }
    static Loco Kriegslok()
    {
      // after the German class 50
      var g = new Forge(); const float By = 3.0f; g.Lathe(new[] { new[] { -0.28f, 0.02f, 0.02f, By }, new[] { -0.34f, 0.62f, 0.62f, By }, new[] { -0.50f, 0.98f, 0.98f, By }, new[] { -0.62f, 1.02f, 1.02f, By }, new[] { -0.66f, 1.16f, 1.16f, By }, new[] { -9.3f, 1.18f, 1.18f, By } }, 14, 0, (i, j) => i == 3 ? Steel : i == 4 && j % 7 == 3 ? DarkArmor : Armor); Bands(g, 1.21f, By, new[] { -2.9f, -4.7f, -6.5f, -8.3f });
      for (int k = 0; k < 2; k++) { float c = k == 0 ? 0.26f : 0.04f, h = k == 0 ? 0.04f : 0.26f; g.Quad(Trim, new V3(-c, By - h, -0.24f), new V3(c, By - h, -0.24f), new V3(c, By + h, -0.24f), new V3(-c, By + h, -0.24f), new V3(0, 0, 1)); } g.Quad(Pale, new V3(-0.55f, 2.42f, -0.30f), new V3(0.55f, 2.42f, -0.30f), new V3(0.55f, 2.62f, -0.30f), new V3(-0.55f, 2.62f, -0.30f), new V3(0, 0, 1));
      // the tall plates that lift the smoke
      foreach (int s in new[] { -1, 1 }) { V3 P(float y, float z, float o) => new V3(s * (1.46f - 0.10f * Clamp((y - 3.4f) / 1.1f, 0, 1) + o), y, z); foreach (float o in new[] { 0.03f, -0.03f }) { var n = new V3(s * Math.Sign(o), 0, 0); g.Quad(Armor, P(2.05f, 0.45f, o), P(2.05f, -2.7f, o), P(3.5f, -2.7f, o), P(3.5f, 0.45f, o), n); g.Quad(Armor, P(3.5f, 0.45f, o), P(3.5f, -2.7f, o), P(4.5f, -2.5f, o), P(4.5f, 0.10f, o), n); } g.Quad(Steel, P(2.05f, 0.45f, 0.03f), P(2.05f, 0.45f, -0.03f), P(3.5f, 0.45f, -0.03f), P(3.5f, 0.45f, 0.03f), new V3(0, 0, 1)); g.Quad(Steel, P(3.5f, 0.45f, 0.03f), P(3.5f, 0.45f, -0.03f), P(4.5f, 0.10f, -0.03f), P(4.5f, 0.10f, 0.03f), new V3(0, 0.3f, 1)); }
      // chimney, domes, bell
      g.Block(DarkArmor, 0, 4.05f, 0.42f, -2.5f, -1.7f, 4.95f, 0.36f, -2.46f, -1.74f); Slab(g, Steel, -0.43f, 0.43f, 4.9f, 5.02f, -2.53f, -1.67f); foreach (float z in new[] { -4.0f, -5.8f, -7.4f }) g.Block(Armor, 0, 4.0f, 0.55f, z - 0.65f, z + 0.65f, 4.72f, 0.32f, z - 0.42f, z + 0.42f); g.Block(Trim, 0, 4.15f, 0.16f, -1.15f, -0.85f, 4.5f, 0.07f, -1.07f, -0.93f);
      // front platform with its lamps, the red beam with buffers, slanting boards at the side
      g.Block(DarkArmor, 0, 1.55f, 1.35f, -0.9f, 0.75f, 1.72f, 1.35f, -0.9f, 0.75f); g.Block(Red, 0, 1.0f, 1.45f, 0.62f, 0.86f, 1.55f, 1.45f, 0.62f, 0.86f); g.Quad(Pale, new V3(-0.24f, 1.18f, 0.87f), new V3(0.24f, 1.18f, 0.87f), new V3(0.24f, 1.34f, 0.87f), new V3(-0.24f, 1.34f, 0.87f), new V3(0, 0, 1)); Buffers(g, 0.86f, 1.26f, true);
      foreach (int s in new[] { -1, 1 })
      {
        g.Eye(new V3(s * 1.0f, 1.98f, 0.80f), new V3(0, 0, 1), 0.19f, 0.06f); Slab(g, Steel, s * 1.0f - 0.2f, s * 1.0f + 0.2f, 1.76f, 2.2f, 0.4f, 0.78f);
        foreach (float d in new[] { 0f, -0.12f }) g.Quad(DarkArmor, new V3(s * 0.95f, 1.70f + d, 0.6f), new V3(s * 1.5f, 1.70f + d, 0.6f), new V3(s * 1.5f, 2.2f + d, -2.6f), new V3(s * 0.95f, 2.2f + d, -2.6f), new V3(0, d == 0 ? 1 : -1, 0)); g.Quad(Steel, new V3(s * 1.5f, 1.58f, 0.6f), new V3(s * 1.5f, 1.70f, 0.6f), new V3(s * 1.5f, 2.2f, -2.6f), new V3(s * 1.5f, 2.08f, -2.6f), new V3(s, 0, 0));
        g.Block(Armor, s * 1.24f, 0.55f, 0.32f, -3.0f, -1.55f, 1.70f, 0.28f, -2.9f, -1.65f); g.Lathe(new[] { new[] { -1.38f, 0.02f, 0.02f, 0.98f }, new[] { -1.42f, 0.27f, 0.27f, 0.98f }, new[] { -3.1f, 0.27f, 0.27f, 0.98f } }, 8, 0, (i, j) => Steel, s * 1.24f); g.Block(Armor, s * 1.50f, 1.75f, 0.05f, -9.4f, -3.4f, 2.2f, 0.05f, -9.4f, -3.4f);
      }
      Slab(g, DarkArmor, -1.52f, 1.52f, 2.08f, 2.2f, -9.4f, -2.6f); Slab(g, DarkArmor, -0.7f, 0.7f, 0.65f, 2.0f, -12.8f, 0.6f); Wheel(g, -0.35f, 0.43f, 0.92f); foreach (float z in new[] { -11.3f, -12.4f }) Wheel(g, z, 0.40f, 0.9f); var at = new[] { -3.85f, -5.25f, -6.65f, -8.05f, -9.45f }; foreach (float z in at) Wheel(g, z, 0.68f);
      Cab(g, 4.4f); return new Loco { Body = Paint(g, new V3(0.21f, 0.24f, 0.23f)), Tender = Tender(false), WheelR = 0.68f, Crank = 0.30f, Wheels = at, Piston = -3.0f, RodPaint = new V3(1.0f, 0.74f, 0.34f), Lamps = new[] { new V3(-1, 1.98f, 1.35f), new V3(1, 1.98f, 1.35f) } };
    }
    static void Cab(Forge g, float top)
    {
      Slab(g, Armor, -1.5f, 1.5f, 1.35f, 2.9f, -12.9f, -9.4f); g.Block(Armor, 0, 2.9f, 1.5f, -12.9f, -9.4f, top, 1.25f, -12.9f, -9.55f); g.Block(DarkArmor, 0, top, 1.38f, -13.4f, -9.3f, top + 0.32f, 0.75f, -13.2f, -9.5f); foreach (int s in new[] { -1, 1 }) { V3 P(float y, float z) => new V3(s * (Lerp(1.5f, 1.25f, (y - 2.9f) / (top - 2.9f)) + 0.03f), y, z); foreach (float z in new[] { -10.2f, -11.7f }) { g.Quad(Lit, P(3.25f, z), P(3.6f, z), P(3.6f, z - 0.8f), P(3.25f, z - 0.8f), new V3(s, 0.1f, 0)); g.Quad(Steel, P(3.6f, z + 0.1f), P(3.7f, z + 0.1f), P(3.7f, z - 0.9f), P(3.6f, z - 0.9f), new V3(s, 0.1f, 0)); } foreach (float z in new[] { -9.7f, -12.75f }) Slab(g, Steel, s * 1.52f - 0.02f, s * 1.52f + 0.02f, 1.35f, 2.9f, z - 0.08f, z + 0.08f); }
    }
    static Mesh Tender(bool smooth)
    {
      var g = new Forge(); Slab(g, DarkArmor, -1.3f, 1.3f, 0.75f, 1.2f, -20.3f, -13.9f); g.Block(Armor, 0, 1.2f, 1.5f, -20.2f, -14.0f, smooth ? 3.3f : 3.0f, smooth ? 1.42f : 1.5f, -20.2f, -14.0f); g.Block(DarkArmor, 0, smooth ? 3.3f : 3.0f, 1.2f, -18.0f, -14.3f, smooth ? 3.75f : 3.7f, 0.6f, -17.4f, -14.9f);
      if (!smooth) foreach (int s in new[] { -1, 1 }) g.Block(Armor, s * 1.45f, 3.0f, 0.05f, -18.1f, -14.1f, 3.6f, 0.05f, -18.1f, -14.1f, s * 1.3f); Turret(g, smooth ? 3.3f : 3.0f, -19.2f, 0.62f);
      foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 5; k++) Slab(g, Steel, s * 1.51f - 0.02f, s * 1.51f + 0.02f, 1.2f, 2.95f, -14.5f - k * 1.35f, -14.4f - k * 1.35f); foreach (float z in new[] { -14.9f, -16.2f, -18.1f, -19.4f }) Wheel(g, z, 0.45f, 0.95f); return Paint(g, smooth ? new V3(0.17f, 0.18f, 0.21f) : new V3(0.21f, 0.24f, 0.23f));
    }
    static Mesh Paint(Forge g, V3 main)
    {
      var m = g.Done(0.16f); m.Tex = new SkyTex[] { plate, panel, null, null, plate, null, null, wood, null };
      m.Col = new[] { main * 1.5f, main * 0.85f, new V3(1, 1, 1), new V3(0.95f, 0.68f, 0.28f), new V3(1.05f, 0.13f, 0.09f), new V3(0.42f, 0.42f, 0.44f), new V3(0.95f, 0.94f, 0.88f), new V3(0.62f, 0.44f, 0.28f), new V3(0.20f, 0.22f, 0.13f) }; return m;
    }

    // The wagons, each centred on z = 0: gun car, armoured van, tank car, coal wagon, flat car with crates, command car.
    static void BuildTrains()
    {
      if (locos != null) return; var made = new Mesh[6]; var olive = new V3(0.13f, 0.15f, 0.095f); var grey = new V3(0.17f, 0.19f, 0.22f); var rust = new V3(0.27f, 0.13f, 0.085f);
      for (int kind = 0; kind < made.Length; kind++)
      {
        var g = new Forge(); Slab(g, DarkArmor, -1.25f, 1.25f, 0.85f, 1.2f, -5.3f, 5.3f); foreach (float z in new[] { -4.3f, -3.1f, 3.1f, 4.3f }) Wheel(g, z, 0.45f, 0.92f); foreach (int e in new[] { -1, 1 }) Slab(g, Steel, -0.12f, 0.12f, 0.9f, 1.1f, e > 0 ? 5.3f : -5.8f, e > 0 ? 5.8f : -5.3f);
        void Ribs(float x, float y0, float y1, int n) { foreach (int s in new[] { -1, 1 }) for (int i = 0; i <= n; i++) { float z = -5.1f + 10.2f * i / n; Slab(g, Steel, s * x - 0.04f, s * x + 0.04f, y0, y1, z - 0.07f, z + 0.07f); } }
        if (kind == 0)
        {
          g.Block(Armor, 0, 0.55f, 1.55f, -5.2f, 5.2f, 2.35f, 1.5f, -5.2f, 5.2f); g.Block(Armor, 0, 2.35f, 1.5f, -5.2f, 5.2f, 3.05f, 1.05f, -4.7f, 4.7f); Ribs(1.54f, 0.6f, 2.3f, 6); Slits(g, 1.56f, 1.95f, -4.6f, 4.6f, 7); Turret(g, 3.05f, 2.7f, 0.95f); Turret(g, 3.05f, -2.9f, 0.95f); g.Block(DarkArmor, 0, 3.05f, 0.5f, -0.7f, 0.5f, 3.55f, 0.35f, -0.55f, 0.35f);
        }
        else if (kind == 1)
        {
          Slab(g, Armor, -1.5f, 1.5f, 1.2f, 3.3f, -5.2f, 5.2f); g.Block(DarkArmor, 0, 3.3f, 1.55f, -5.3f, 5.3f, 3.95f, 0.8f, -5.3f, 5.3f); Ribs(1.52f, 1.2f, 3.3f, 5); foreach (int s in new[] { -1, 1 }) Slab(g, DarkArmor, s * 1.55f - 0.03f, s * 1.55f + 0.03f, 1.3f, 3.1f, -0.95f, 0.95f); Slits(g, 1.53f, 2.85f, -4.7f, -1.3f, 2); Slits(g, 1.53f, 2.85f, 1.3f, 4.7f, 2);
        }
        else if (kind == 2)
        {
          g.Lathe(new[] { new[] { 5.05f, 0.05f, 0.05f, 2.45f }, new[] { 4.85f, 0.85f, 0.85f, 2.45f }, new[] { 4.45f, 1.22f, 1.22f, 2.45f }, new[] { -4.45f, 1.22f, 1.22f, 2.45f }, new[] { -4.85f, 0.85f, 0.85f, 2.45f }, new[] { -5.05f, 0.05f, 0.05f, 2.45f } }, 12, 0, (i, j) => i == 2 ? Armor : DarkArmor); Bands(g, 1.25f, 2.45f, new[] { -3.6f, -1.2f, 1.2f, 3.6f }); g.Block(DarkArmor, 0, 3.55f, 0.5f, -0.5f, 0.5f, 4.05f, 0.42f, -0.42f, 0.42f); Slab(g, Steel, -0.35f, 0.35f, 3.64f, 3.7f, -4.3f, 4.3f); foreach (int s in new[] { -1, 1 }) { g.Block(Red, s * 1.235f, 2.30f, 0.02f, -3.4f, 3.4f, 2.60f, 0.02f, -3.4f, 3.4f); g.Block(DarkArmor, s * 1.0f, 1.2f, 0.12f, -4.6f, 4.6f, 1.75f, 0.12f, -4.6f, 4.6f); }
        }
        else if (kind == 3)
        {
          foreach (int s in new[] { -1, 1 }) { g.Block(Armor, s * 1.2f, 1.2f, 0.06f, -4.7f, 4.7f, 3.1f, 0.06f, -5.2f, 5.2f, s * 1.48f); } foreach (int e in new[] { -1, 1 }) g.Quad(Armor, new V3(-1.2f, 1.2f, e * 4.7f), new V3(1.2f, 1.2f, e * 4.7f), new V3(1.5f, 3.1f, e * 5.2f), new V3(-1.5f, 3.1f, e * 5.2f), new V3(0, 0, e)); Ribs(1.45f, 2.3f, 3.15f, 6);
          for (int i = 0; i < 6; i++) { float z0 = -5 + i * 1.667f, z1 = z0 + 1.667f, h0 = i == 0 ? 2.8f : 3.2f + 0.45f * ((i * 7) % 3) / 2, h1 = i == 5 ? 2.8f : 3.2f + 0.45f * ((i * 7 + 7) % 3) / 2; foreach (int s in new[] { -1, 1 }) g.Quad(DarkArmor, new V3(s * 1.42f, 2.85f, z0), new V3(s * 1.42f, 2.85f, z1), new V3(0, h1 + 0.3f, z1), new V3(0, h0 + 0.3f, z0), new V3(s, 1, 0)); }
        }
        else if (kind == 4)
        {
          Slab(g, Plank, -1.45f, 1.45f, 1.2f, 1.35f, -5.2f, 5.2f); Slab(g, Plank, -1.2f, 1.2f, 1.35f, 3.1f, 2.5f, 4.8f); foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { 2.6f, 3.65f, 4.7f }) Slab(g, Steel, s * 1.22f - 0.03f, s * 1.22f + 0.03f, 1.35f, 3.1f, z - 0.08f, z + 0.08f); Slab(g, Plank, -1.05f, 0.2f, 1.35f, 2.4f, 0.6f, 2.1f);
          // a tank under its covers
          foreach (int s in new[] { -1, 1 }) g.Block(DarkArmor, s * 1.1f, 1.35f, 0.28f, -4.8f, -0.4f, 2.0f, 0.28f, -5.0f, -0.2f); g.Block(Tarp, 0, 1.7f, 1.0f, -4.9f, -0.3f, 2.5f, 0.9f, -4.6f, -0.9f); g.Block(Tarp, 0, 2.5f, 0.75f, -4.0f, -1.8f, 3.2f, 0.5f, -3.7f, -2.2f); Slab(g, Steel, -0.08f, 0.08f, 2.75f, 2.92f, -2.0f, 1.2f);
        }
        else
        {
          Slab(g, Armor, -1.5f, 1.5f, 1.0f, 3.0f, -5.2f, 5.2f); g.Block(Armor, 0, 3.0f, 1.5f, -5.2f, 5.2f, 3.6f, 1.1f, -5.0f, 5.0f); g.Block(Armor, 0, 3.6f, 0.95f, -1.2f, 1.6f, 4.5f, 0.75f, -1.0f, 1.3f); g.Block(DarkArmor, 0, 4.5f, 0.9f, -1.2f, 1.5f, 4.65f, 0.6f, -1.0f, 1.2f); Slits(g, 0.89f, 4.15f, -0.9f, 1.2f, 2); Slits(g, 1.53f, 2.3f, -4.6f, 4.6f, 5); Ribs(1.52f, 1.0f, 3.0f, 4); Turret(g, 3.6f, -3.4f, 0.75f); Slab(g, Steel, -0.04f, 0.04f, 4.65f, 6.2f, 0.9f, 0.98f); g.Quad(Red, new V3(-1.5f, 1.0f, -5.22f), new V3(1.5f, 1.0f, -5.22f), new V3(1.5f, 1.4f, -5.22f), new V3(-1.5f, 1.4f, -5.22f), new V3(0, 0, -1));
        }
        made[kind] = Paint(g, kind == 2 ? grey * 1.25f : kind == 3 ? rust : kind == 1 ? olive * 1.1f : kind == 4 ? grey : olive);
      }
      wagons = made; locos = new[] { Gloria(), Kriegslok() };
    }
    static readonly int[] consist = { 0, 1, 2, 4, 1, 0, 3, 2, 1, 4 };

    // A train whose engine's front is at `at` along the line P (along, up, across). kind: which engine; run: how far it has rolled; dusk: how much light there is at a place.
    void Steam(int kind, float at, int cars, float Y, double run, Func<float, float, float, V3> line, Func<float, float> dusk = null, float size = 1)
    {
      BuildTrains(); var e = locos[kind & 1]; V3 P(float x, float y, float d) => line(at + (x - at) * size, Y + (y - Y) * size, d * size); run /= size;
      // one stiff body, sitting on the line by its two ends; its own z = 0 is at `zero`
      void Body(Mesh m, float back, float front, float zero)
      {
        var a = P(at + back, Y, 0); var b = P(at + front, Y, 0); var mid = (a + b) * 0.5f; float half = (front - back) / 2 * size; if (!ras.Sees(mid + Up * 2, half + 3 * size)) return; var f = (b - a).Norm(); var side = P(at + (back + front) / 2, Y, 1) - P(at + (back + front) / 2, Y, 0); var r = (side - f * V3.Dot(side, f)).Norm(); var u = V3.Cross(f, r); if (u.Y < 0) u = u * -1;
        float day = dusk == null ? 1 : dusk((back + front) / 2 * size); var h = (sunDir - (mid - eye).Norm()).Norm(); glowPaint = new V3(1.5f, 1.15f, 0.62f) * (0.75f + 0.55f * kick);
        DrawMesh(m, mid + f * ((zero - (back + front) / 2) * size), r, u, f, size, n => { float s = Math.Max(0, V3.Dot(n, h)); s *= s; s *= s; s *= s; return (Light(n) + look.Sun * (1.3f * s) + look.Sky * (0.35f * Math.Max(0, n.Y))) * day; }, 0);
      }
      Body(e.Body, -13, 0.5f, 0); Body(e.Tender, -20.2f, -14, 0); for (int k = 0; k < cars; k++) { float c = -21.2f - CarLong * (k + 0.5f) + 0.5f; Body(wagons[k == cars - 1 ? 5 : consist[(k + (kind & 1) * 5) % consist.Length]], c - 4, c + 4, c); }

      // the rods, going round with the wheels
      if ((P(at - 6, Y, 0) - eye).Length() > 330) return; float lit = dusk == null ? 1 : dusk(-6), turn = -(float)(run / e.WheelR % (Math.PI * 2)); int last = e.Wheels.Length - 1, drive = last / 2 + 1; var paint = e.RodPaint * lit;
      foreach (int s in new[] { -1, 1 })
      {
        float a = turn + (s > 0 ? 1.5708f : 0), cy = e.WheelR + e.Crank * Sin(a), cz = e.Crank * Cos(a), x = s * 1.12f, reach = 2.4f; Beam(P(at + e.Wheels[last] + cz - 0.15f, Y + cy, x), P(at + e.Wheels[0] + cz + 0.15f, Y + cy, x), 0.07f, 0.16f, null, paint, 5);
        float zc = e.Wheels[drive] + cz, zh = zc + (float)Math.Sqrt(Math.Max(0.1f, (e.Wheels[drive] - e.Piston) * (e.Wheels[drive] - e.Piston) * 0.72f - (cy - 0.98f) * (cy - 0.98f))); Beam(P(at + zc, Y + cy, s * 1.22f), P(at + zh, Y + 0.98f, s * 1.22f), 0.08f, 0.18f, null, paint, 5); Beam(P(at + zh - 0.1f, Y + 0.98f, s * 1.24f), P(at + e.Piston, Y + 0.98f, s * 1.24f), 0.09f, 0.09f, null, paint * 1.1f, 5);
        foreach (float z in e.Wheels) { V3 W(float q, float o) => P(at + z + Cos(a + o) * q, Y + e.WheelR + Sin(a + o) * q, s * 1.03f); float q0 = e.WheelR * 0.84f; Beam(W(q0, 0), W(-q0, 0), 0.05f, 0.09f, null, new V3(0.40f, 0.40f, 0.42f) * lit, 5); Beam(W(q0, 1.5708f), W(-q0, 1.5708f), 0.09f, 0.05f, null, new V3(0.40f, 0.40f, 0.42f) * lit, 5); }
      }
    }
  }
}
