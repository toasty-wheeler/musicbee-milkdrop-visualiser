using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Web.Script.Serialization;

namespace RetroVis
{
  // A small triangle model: positions, UVs and per-triangle material (texture or flat colour).
  // Loads glTF 2.0 (.gltf + .bin or .glb, optionally inside a .zip as Sketchfab ships it) and
  // OBJ + MTL. Only what low-poly game assets need: triangles, one UV set, base colour texture.
  public sealed class Model3D
  {
    public sealed class Texture { public int[] Px; public int W, H; }
    public struct Tri { public V3 A, B, C; public float Au, Av, Bu, Bv, Cu, Cv; public int Mat; }
    public sealed class Material { public Texture Tex; public int Color = 0xB0B0B0; }

    public readonly List<Tri> Tris = new List<Tri>();
    public readonly List<Material> Materials = new List<Material>();
    public V3 Min, Max;

    // ---------------- loading ----------------
    public static Model3D Load(string path)
    {
      string ext = Path.GetExtension(path).ToLowerInvariant();
      if (ext == ".zip") return LoadZip(path);
      var files = new DirFiles(Path.GetDirectoryName(path));
      return LoadFrom(Path.GetFileName(path), files);
    }

    static Model3D LoadZip(string zipPath) => LoadZip(new ZipFiles(File.ReadAllBytes(zipPath)), Path.GetFileName(zipPath));

    // A .glb held in memory (e.g. embedded in the plugin DLL).
    public static Model3D LoadGlbBytes(byte[] glb)
    {
      var m = new Model3D();
      m.LoadGlb(glb, new DirFiles(""), "");
      m.Bounds();
      return m;
    }

    // A zipped model held in memory.
    public static Model3D LoadZipBytes(byte[] zip) => LoadZip(new ZipFiles(zip), "embedded model");

    static Model3D LoadZip(ZipFiles files, string what)
    {
      string zipPath = what;
      string main = files.Find(".glb") ?? files.Find(".gltf") ?? files.Find(".obj");
      if (main == null) throw new InvalidDataException("no .glb, .gltf or .obj in " + Path.GetFileName(zipPath));
      return LoadFrom(main, files);
    }

    static Model3D LoadFrom(string name, IFiles files)
    {
      var m = new Model3D();
      string ext = Path.GetExtension(name).ToLowerInvariant();
      if (ext == ".glb") m.LoadGlb(files.Read(name), files, DirOf(name));
      else if (ext == ".gltf") m.LoadGltf(Encoding.UTF8.GetString(files.Read(name)), null, files, DirOf(name));
      else if (ext == ".obj") m.LoadObj(Encoding.UTF8.GetString(files.Read(name)), files, DirOf(name));
      else throw new InvalidDataException("unsupported model type " + ext);
      m.Bounds();
      return m;
    }

    static string DirOf(string name) { int i = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\')); return i < 0 ? "" : name.Substring(0, i + 1); }

    public void Bounds()
    {
      if (Tris.Count == 0) throw new InvalidDataException("model has no triangles");
      Min = new V3(float.MaxValue, float.MaxValue, float.MaxValue); Max = new V3(float.MinValue, float.MinValue, float.MinValue);
      foreach (var t in Tris) foreach (var p in new[] { t.A, t.B, t.C })
        {
          Min = new V3(Math.Min(Min.X, p.X), Math.Min(Min.Y, p.Y), Math.Min(Min.Z, p.Z));
          Max = new V3(Math.Max(Max.X, p.X), Math.Max(Max.Y, p.Y), Math.Max(Max.Z, p.Z));
        }
    }

    // Recentre on the ground, make the longest horizontal axis Z (forward), scale to `length`.
    public void Normalize(float length, bool flipForward, int yawQuarterTurns = 0)
    {
      float sx = Max.X - Min.X, sz = Max.Z - Min.Z;
      bool swap = sx > sz;                                 // length runs along X: rotate 90°
      float cx = (Min.X + Max.X) / 2, cz = (Min.Z + Max.Z) / 2;
      float k = length / Math.Max(1e-4f, Math.Max(sx, sz));
      int q = ((swap ? 1 : 0) + yawQuarterTurns + (flipForward ? 2 : 0)) & 3;
      V3 F(V3 p)
      {
        float x = p.X - cx, y = p.Y - Min.Y, z = p.Z - cz;
        for (int i = 0; i < q; i++) { float t = x; x = -z; z = t; }
        return new V3(x * k, y * k, z * k);
      }
      for (int i = 0; i < Tris.Count; i++) { var t = Tris[i]; t.A = F(t.A); t.B = F(t.B); t.C = F(t.C); Tris[i] = t; }
      Bounds();
    }

    // ---------------- glTF ----------------
    void LoadGlb(byte[] glb, IFiles files, string dir)
    {
      if (glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != 0x46546C67) throw new InvalidDataException("not a GLB file");
      int off = 12; string json = null; byte[] bin = null;
      while (off + 8 <= glb.Length)
      {
        int len = BitConverter.ToInt32(glb, off); uint type = BitConverter.ToUInt32(glb, off + 4);
        if (type == 0x4E4F534A) json = Encoding.UTF8.GetString(glb, off + 8, len);
        else if (type == 0x004E4942) { bin = new byte[len]; Buffer.BlockCopy(glb, off + 8, bin, 0, len); }
        off += 8 + len;
      }
      LoadGltf(json, bin, files, dir);
    }

    void LoadGltf(string json, byte[] glbBin, IFiles files, string dir)
    {
      var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
      var root = (Dictionary<string, object>)js.DeserializeObject(json);
      var buffers = new List<byte[]>();
      foreach (Dictionary<string, object> b in Arr(root, "buffers"))
        buffers.Add(b.ContainsKey("uri") ? ReadUri((string)b["uri"], files, dir) : glbBin);
      var views = Arr(root, "bufferViews"); var accessors = Arr(root, "accessors");

      byte[] ViewBytes(int vi, out int stride)
      {
        var v = (Dictionary<string, object>)views[vi];
        var buf = buffers[Int(v, "buffer")]; int o = Int(v, "byteOffset"), l = Int(v, "byteLength");
        stride = Int(v, "byteStride");
        var r = new byte[l]; Buffer.BlockCopy(buf, o, r, 0, l); return r;
      }
      float[] Floats(int ai, int comps)
      {
        var a = (Dictionary<string, object>)accessors[ai];
        int count = Int(a, "count"), ct = Int(a, "componentType"); bool norm = a.ContainsKey("normalized") && (bool)a["normalized"];
        var data = ViewBytes(Int(a, "bufferView"), out int stride);
        int ofs = Int(a, "byteOffset"), cs = ct == 5126 ? 4 : ct == 5123 || ct == 5122 ? 2 : 1;
        if (stride == 0) stride = cs * comps;
        var r = new float[count * comps];
        for (int i = 0; i < count; i++)
          for (int c = 0; c < comps; c++)
          {
            int p = ofs + i * stride + c * cs; float f;
            switch (ct)
            {
              case 5126: f = BitConverter.ToSingle(data, p); break;
              case 5123: f = BitConverter.ToUInt16(data, p); if (norm) f /= 65535f; break;
              case 5122: f = BitConverter.ToInt16(data, p); if (norm) f /= 32767f; break;
              case 5121: f = data[p]; if (norm) f /= 255f; break;
              default: f = (sbyte)data[p]; if (norm) f /= 127f; break;
            }
            r[i * comps + c] = f;
          }
        return r;
      }
      int[] Indices(int ai)
      {
        var a = (Dictionary<string, object>)accessors[ai];
        int count = Int(a, "count"), ct = Int(a, "componentType");
        var data = ViewBytes(Int(a, "bufferView"), out _); int ofs = Int(a, "byteOffset");
        var r = new int[count];
        for (int i = 0; i < count; i++)
          r[i] = ct == 5125 ? (int)BitConverter.ToUInt32(data, ofs + i * 4) : ct == 5123 ? BitConverter.ToUInt16(data, ofs + i * 2) : data[ofs + i];
        return r;
      }

      // textures
      var images = Arr(root, "images"); var textures = Arr(root, "textures");
      var imgCache = new Dictionary<int, Texture>();
      Texture Img(int ti)
      {
        int src = Int((Dictionary<string, object>)textures[ti], "source");
        if (imgCache.TryGetValue(src, out var t)) return t;
        var im = (Dictionary<string, object>)images[src]; byte[] bytes;
        if (im.ContainsKey("uri")) bytes = ReadUri((string)im["uri"], files, dir);
        else { bytes = ViewBytes(Int(im, "bufferView"), out _); }
        return imgCache[src] = Decode(bytes);
      }
      // materials
      int matBase = Materials.Count;
      foreach (Dictionary<string, object> mat in Arr(root, "materials"))
      {
        var m = new Material();
        if (mat.ContainsKey("pbrMetallicRoughness"))
        {
          var pbr = (Dictionary<string, object>)mat["pbrMetallicRoughness"];
          if (pbr.ContainsKey("baseColorTexture")) try { m.Tex = Img(Int((Dictionary<string, object>)pbr["baseColorTexture"], "index")); } catch { }
          if (pbr.ContainsKey("baseColorFactor"))
          {
            var f = (object[])pbr["baseColorFactor"];
            m.Color = Surface.Rgbf(Num(f[0]), Num(f[1]), Num(f[2]));
          }
        }
        // older Sketchfab exports: KHR_materials_pbrSpecularGlossiness (diffuseTexture / diffuseFactor)
        if (m.Tex == null && mat.ContainsKey("extensions") && ((Dictionary<string, object>)mat["extensions"]).TryGetValue("KHR_materials_pbrSpecularGlossiness", out var sgo))
        {
          var sg = (Dictionary<string, object>)sgo;
          if (sg.ContainsKey("diffuseTexture")) try { m.Tex = Img(Int((Dictionary<string, object>)sg["diffuseTexture"], "index")); } catch { }
          if (sg.ContainsKey("diffuseFactor")) { var f = (object[])sg["diffuseFactor"]; m.Color = Surface.Rgbf(Num(f[0]), Num(f[1]), Num(f[2])); }
        }
        Materials.Add(m);
      }
      if (Materials.Count == matBase) Materials.Add(new Material());

      // meshes, placed by the node hierarchy
      var meshes = Arr(root, "meshes"); var nodes = Arr(root, "nodes");
      void Node(int ni, float[] parent)
      {
        var n = (Dictionary<string, object>)nodes[ni];
        var m = Mul(parent, LocalMatrix(n));
        if (n.ContainsKey("mesh"))
          foreach (Dictionary<string, object> prim in (object[])((Dictionary<string, object>)meshes[Int(n, "mesh")])["primitives"])
          {
            if (prim.ContainsKey("mode") && Int(prim, "mode") != 4) continue;    // triangles only
            var at = (Dictionary<string, object>)prim["attributes"];
            var pos = Floats(Int(at, "POSITION"), 3);
            var uv = at.ContainsKey("TEXCOORD_0") ? Floats(Int(at, "TEXCOORD_0"), 2) : null;
            int vc = pos.Length / 3;
            var idx = prim.ContainsKey("indices") ? Indices(Int(prim, "indices")) : Seq(vc);
            int mat = prim.ContainsKey("material") ? matBase + Int(prim, "material") : matBase;
            for (int i = 0; i + 2 < idx.Length; i += 3)
            {
              var t = new Tri { Mat = mat, A = Xf(m, pos, idx[i]), B = Xf(m, pos, idx[i + 1]), C = Xf(m, pos, idx[i + 2]) };
              if (uv != null) { t.Au = uv[idx[i] * 2]; t.Av = uv[idx[i] * 2 + 1]; t.Bu = uv[idx[i + 1] * 2]; t.Bv = uv[idx[i + 1] * 2 + 1]; t.Cu = uv[idx[i + 2] * 2]; t.Cv = uv[idx[i + 2] * 2 + 1]; }
              Tris.Add(t);
            }
          }
        if (n.ContainsKey("children")) foreach (var c in (object[])n["children"]) Node(Convert.ToInt32(c), m);
      }
      var scenes = Arr(root, "scenes");
      int si = root.ContainsKey("scene") ? Int(root, "scene") : 0;
      var ident = new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };
      if (scenes.Length > si) foreach (var n in (object[])((Dictionary<string, object>)scenes[si])["nodes"]) Node(Convert.ToInt32(n), ident);
      else for (int i = 0; i < nodes.Length; i++) Node(i, ident);
    }

    static int[] Seq(int n) { var r = new int[n]; for (int i = 0; i < n; i++) r[i] = i; return r; }
    static object[] Arr(Dictionary<string, object> d, string k) => d.ContainsKey(k) ? (object[])d[k] : new object[0];
    static int Int(Dictionary<string, object> d, string k) => d.ContainsKey(k) ? Convert.ToInt32(d[k]) : 0;
    static float Num(object o) => Convert.ToSingle(o, CultureInfo.InvariantCulture);

    static V3 Xf(float[] m, float[] pos, int i)
    {
      float x = pos[i * 3], y = pos[i * 3 + 1], z = pos[i * 3 + 2];
      return new V3(m[0] * x + m[4] * y + m[8] * z + m[12], m[1] * x + m[5] * y + m[9] * z + m[13], m[2] * x + m[6] * y + m[10] * z + m[14]);
    }

    // column-major 4x4, like glTF
    static float[] LocalMatrix(Dictionary<string, object> n)
    {
      if (n.ContainsKey("matrix")) { var a = (object[])n["matrix"]; var r = new float[16]; for (int i = 0; i < 16; i++) r[i] = Num(a[i]); return r; }
      float tx = 0, ty = 0, tz = 0, qx = 0, qy = 0, qz = 0, qw = 1, sx = 1, sy = 1, sz = 1;
      if (n.ContainsKey("translation")) { var a = (object[])n["translation"]; tx = Num(a[0]); ty = Num(a[1]); tz = Num(a[2]); }
      if (n.ContainsKey("rotation")) { var a = (object[])n["rotation"]; qx = Num(a[0]); qy = Num(a[1]); qz = Num(a[2]); qw = Num(a[3]); }
      if (n.ContainsKey("scale")) { var a = (object[])n["scale"]; sx = Num(a[0]); sy = Num(a[1]); sz = Num(a[2]); }
      float xx = qx * qx, yy = qy * qy, zz = qz * qz, xy = qx * qy, xz = qx * qz, yz = qy * qz, wx = qw * qx, wy = qw * qy, wz = qw * qz;
      return new[]
      {
        (1 - 2 * (yy + zz)) * sx, 2 * (xy + wz) * sx, 2 * (xz - wy) * sx, 0,
        2 * (xy - wz) * sy, (1 - 2 * (xx + zz)) * sy, 2 * (yz + wx) * sy, 0,
        2 * (xz + wy) * sz, 2 * (yz - wx) * sz, (1 - 2 * (xx + yy)) * sz, 0,
        tx, ty, tz, 1
      };
    }

    static float[] Mul(float[] a, float[] b)
    {
      var r = new float[16];
      for (int c = 0; c < 4; c++) for (int rr = 0; rr < 4; rr++) { float s = 0; for (int k = 0; k < 4; k++) s += a[k * 4 + rr] * b[c * 4 + k]; r[c * 4 + rr] = s; }
      return r;
    }

    static byte[] ReadUri(string uri, IFiles files, string dir)
    {
      if (uri.StartsWith("data:")) { int c = uri.IndexOf(','); return Convert.FromBase64String(uri.Substring(c + 1)); }
      return files.Read(dir + Uri.UnescapeDataString(uri));
    }

    // ---------------- OBJ ----------------
    void LoadObj(string text, IFiles files, string dir)
    {
      var v = new List<V3>(); var vt = new List<float[]>();
      var matIndex = new Dictionary<string, int>(); int cur = -1;
      foreach (var raw in text.Split('\n'))
      {
        var line = raw.Trim(); if (line.Length == 0 || line[0] == '#') continue;
        var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        switch (p[0])
        {
          case "v": v.Add(new V3(F(p[1]), F(p[2]), F(p[3]))); break;
          case "vt": vt.Add(new[] { F(p[1]), p.Length > 2 ? 1 - F(p[2]) : 0 }); break;   // OBJ V is bottom-up
          case "mtllib": try { LoadMtl(Encoding.UTF8.GetString(files.Read(dir + line.Substring(7).Trim())), files, dir, matIndex); } catch { } break;
          case "usemtl": { string n = line.Substring(7).Trim(); if (!matIndex.TryGetValue(n, out cur)) { Materials.Add(new Material()); cur = matIndex[n] = Materials.Count - 1; } } break;
          case "f":
            if (cur < 0) { Materials.Add(new Material()); cur = Materials.Count - 1; }
            int[] vi = new int[p.Length - 1], ti = new int[p.Length - 1];
            for (int i = 1; i < p.Length; i++)
            {
              var s = p[i].Split('/');
              vi[i - 1] = Idx(s[0], v.Count); ti[i - 1] = s.Length > 1 && s[1].Length > 0 ? Idx(s[1], vt.Count) : -1;
            }
            for (int i = 1; i + 1 < vi.Length; i++)       // triangle fan for quads/n-gons
            {
              var t = new Tri { Mat = cur, A = v[vi[0]], B = v[vi[i]], C = v[vi[i + 1]] };
              if (ti[0] >= 0 && ti[i] >= 0 && ti[i + 1] >= 0)
              { t.Au = vt[ti[0]][0]; t.Av = vt[ti[0]][1]; t.Bu = vt[ti[i]][0]; t.Bv = vt[ti[i]][1]; t.Cu = vt[ti[i + 1]][0]; t.Cv = vt[ti[i + 1]][1]; }
              Tris.Add(t);
            }
            break;
        }
      }
    }

    void LoadMtl(string text, IFiles files, string dir, Dictionary<string, int> index)
    {
      Material m = null;
      foreach (var raw in text.Split('\n'))
      {
        var line = raw.Trim(); var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length == 0) continue;
        if (p[0] == "newmtl") { m = new Material(); Materials.Add(m); index[line.Substring(7).Trim()] = Materials.Count - 1; }
        else if (m != null && p[0] == "Kd" && p.Length >= 4) m.Color = Surface.Rgbf(F(p[1]), F(p[2]), F(p[3]));
        else if (m != null && p[0] == "map_Kd") try { m.Tex = Decode(files.Read(dir + p[p.Length - 1])); } catch { }
      }
    }

    static int Idx(string s, int count) { int i = int.Parse(s, CultureInfo.InvariantCulture); return i < 0 ? count + i : i - 1; }
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    static Texture Decode(byte[] bytes)
    {
      using (var ms = new MemoryStream(bytes))
      using (var img = Image.FromStream(ms))
      using (var bmp = new Bitmap(img))
      {
        var t = new Texture { W = bmp.Width, H = bmp.Height, Px = new int[bmp.Width * bmp.Height] };
        var d = bmp.LockBits(new Rectangle(0, 0, t.W, t.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        for (int y = 0; y < t.H; y++) System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, t.Px, y * t.W, t.W);
        bmp.UnlockBits(d);
        return t;
      }
    }

    // ---------------- file sources ----------------
    interface IFiles { byte[] Read(string name); }
    sealed class DirFiles : IFiles
    {
      readonly string dir; public DirFiles(string d) { dir = d ?? ""; }
      public byte[] Read(string name)
      {
        string p = Path.Combine(dir, name.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(p)) return File.ReadAllBytes(p);
        string alt = Path.Combine(dir, Path.GetFileName(name));          // textures often sit next to the model
        return File.ReadAllBytes(alt);
      }
    }
    sealed class ZipFiles : IFiles
    {
      readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
      public ZipFiles(byte[] zip)
      {
        using (var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
          foreach (var e in z.Entries)
          {
            if (e.Length == 0 || e.Length > 64 << 20) continue;
            using (var s = e.Open()) using (var ms = new MemoryStream()) { s.CopyTo(ms); files[e.FullName.Replace('\\', '/')] = ms.ToArray(); }
          }
      }
      public string Find(string ext) { foreach (var k in files.Keys) if (k.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return k; return null; }
      public byte[] Read(string name)
      {
        name = name.Replace('\\', '/');
        if (files.TryGetValue(name, out var b)) return b;
        string leaf = name.Substring(name.LastIndexOf('/') + 1);
        foreach (var kv in files) if (kv.Key.EndsWith("/" + leaf, StringComparison.OrdinalIgnoreCase) || kv.Key.Equals(leaf, StringComparison.OrdinalIgnoreCase)) return kv.Value;
        throw new FileNotFoundException(name);
      }
    }
  }
}
