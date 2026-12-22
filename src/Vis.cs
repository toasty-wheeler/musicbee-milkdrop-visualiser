using System;

namespace RetroVis
{
  public abstract class Vis
  {
    public abstract string Name { get; }
    public abstract string[] Presets { get; }
    public int Preset;
    protected Random Rng = new Random();

    // Pixelated visualizers are drawn at a fixed low resolution and scaled up with hard edges.
    public virtual bool Pixelated => false;
    // Width of the fixed render resolution for pixelated ones (height follows the window aspect).
    public virtual int FixedWidth => 0;

    // Same, but given as about how many lines (0 = use FixedWidth); every pixel becomes a whole or half number of screen pixels.
    public virtual int FixedLines => 0;

    // Drawn at the window's own resolution (as far as the CPU keeps up) instead of a small picture scaled up.
    public virtual bool Sharp => false;
    // The picture size changed while this visualizer was running.
    public virtual void Resized(Surface s) => Start(s);

    // Called when this visualizer is shown, or its preset or size changes.
    public virtual void Start(Surface s) { }
    public abstract void Render(Surface s, AudioData a, float dt);

    protected static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    protected static float Lerp(float a, float b, float t) => a + (b - a) * t;
    protected static float Sin(float x) => (float)Math.Sin(x);
    protected static float Cos(float x) => (float)Math.Cos(x);
  }

  public static class VisCatalog
  {
    public static Vis[] Create() => new Vis[]
    {
      new ClassicAnalyzer(),
      new BarsAndWaves(),
      new PlasmaDrop(),
      new AmbientSwirl(),
      new KaleidoCell(),
      new Alchemist(),
      new StarScope(),
      new NightDrive(),
      new KelpRun(),
      new CanyonRun(),
    };
  }
}
