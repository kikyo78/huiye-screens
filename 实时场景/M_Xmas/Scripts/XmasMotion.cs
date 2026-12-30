using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>What moves in the music box, in play mode only (check frames come from Blender's files and never see it):
/// the two skaters round the lake, Santa's flight every one or two minutes, the fire's flicker, the winding key and the cylinder.
/// Every pose is the model's rest pose plus the change along the exported paths (motion.json, Blender coordinates),
/// so nothing depends on the models' pivots or on which axis glTF mirrored. Disabling puts everything back.</summary>
[DefaultExecutionOrder(-10)]   // before XmasView draws (LateUpdate)
public class XmasMotion : MonoBehaviour
{
    public XmasView view;
    [Tooltip("motion.json in XmasView's data (Resources/XmasData in a player)")] public string data = "motion.json";
    [Tooltip("Seconds per lap round the lake (both skaters: same angular speed, they never meet)")] public float lap = 40;
    [Tooltip("Santa: first flight after this many seconds, then a pause of (min, max) seconds between flights")] public float santaFirst = 10; public Vector2 santaGap = new(60, 120); public bool santaOn = true;
    [Tooltip("Fire flicker: (amount 0..1, speed)")] public Vector2 flicker = new(.35f, 1);
    public string[] fireMats = { "火焰", "炉光" }, fireLights = { "灶火光", "炉火光", "烛光" };
    [Tooltip("The kitchen stove's flames: emission x this (URP lights the stove less than Blender did; its light stays as it is)")] public string stove = "灶台"; public float stoveBoost = 1.35f;
    [Tooltip("Falling snow: flakes in the box, emitted evenly over the screen's columns (the box stands corner-on: emitted over its floor the sides of the screen got none); m/s, flake size m")]
    public int snowCount = 380; public float snowFall = .28f, snowInset = .05f; public Vector2 snowSize = new(.02f, .032f);
    [Tooltip("Degrees per second: the winding key (about its Blender local X), the cylinder (about its Blender local Z)")] public float keySpeed = -4, drumSpeed = 10;
    [Tooltip("Shooting stars (XmasAscii draws them on plain sky cells only: the tower, the firs and Santa hide them): on, mean seconds between two, tail (cells), speed (px/s), seconds one burns (at most 1.3: Santa shows 1.4 s after his start)")]
    public bool meteorOn = true; public float meteorGap = 25, meteorTail = 7, meteorSpeed = 480, meteorLife = 1.1f;
    [Header("房间里的人 (play mode)")]
    [Tooltip("The people in the tower's rooms walk to a spot and back in 转盘's space (they turn with it): walkTo in Blender metres from where they stand, eased, walkPause s at each end, facing the way they go")]
    public bool walkOn = true; public float walkPause = 4, walkSpeed = .22f;   // s, m/s (the figures are about 1:2.5 of a person)
    public string[] walkers = { "主妇", "厨师" };
    public Vector2[] walkTo = { new(-.014f, .763f), new(.29f, -.99f) };   // 主妇: table -> the dining room's free right end; 厨师: stove -> 备餐台
    public float[] walkFront = { -130, -118 };   // the way each faces at rest, Blender degrees from +X (face 230 / 242)
    public Vector2[] walkFeet = { new(-.312f, 9.635f), new(-.419f, 11.196f) };   // the point between the feet (Blender x, y) each turns round (the cook's origin is 3 cm off it)
    Transform[] walkT = new Transform[0];
    [Tooltip("Where they start (cooler px x0, y0, x1, y1): the sky right of the tower over the firs, clear of the moon's halo (x < 750) and Santa's route (x < 975); degrees below the horizontal (under 23 the tail draws as -); the share flying left")]
    public Vector4 meteorArea = new(1300, 0, 2100, 90); public Vector2 meteorAngle = new(24, 38); [Range(0, 1)] public float meteorLeft = .75f;
    [Tooltip("Side screen (camera C): sky snow over the readings: share of cells holding a flake at 380 flakes (calibrate on ShotSide), x skyAmount (0 none)")] public float skyShare = .0085f, skyAmount = 1;
    struct SkyFlake { public float x, y, u, sp; public byte lv; }   // column, row (cells), crossfade draw, speed, letter level 0..15
    SkyFlake[] skyF; readonly System.Random skyRnd = new(1913);   // its own random: the box's snow keeps its draw

#pragma warning disable 0649   // filled by JsonUtility
    [Serializable] class Path { public string name; public float[] pos, tan; }
    [Serializable] class Flight { public string name; public float dt, restT; public float[] pos, tan; }
    [Serializable] class Data { public Path[] skaters; public Flight santa; }
#pragma warning restore 0649
    struct Rest { public Transform t; public Vector3 pos, lpos, pivot; public Quaternion rot, local, prot; }
    class Fire { public Renderer r; public int[] subs; public Color[] baseC; public string prop; public float seed; }

    Data d; Matrix4x4 b2u; Quaternion faceFix = Quaternion.identity;   // Blender directions -> Unity's
    readonly Dictionary<Transform, Rest> rests = new(); Transform[] skaters; Transform santa, key, drum;
    readonly List<Fire> fires = new(); readonly List<(Light l, float i, float seed)> lights = new(); MaterialPropertyBlock mpb;
    double nextFlight, flightStart = -1; System.Random rnd = new(1225); bool held;
    double nextMeteor = -1, meteorAt = -1; Vector2 mFrom, mDir; readonly System.Random mrnd = new(1993);   // its own random: Santa's gaps and the snow keep their sequences
    ParticleSystem snow; Vector4[] cols; int colsFor; double snowDebt, fireClock; bool snowFilled;   // per screen column: the box top's segment (Blender x0, y0, x1, y1)

    void OnEnable()
    {
        if (!Application.isPlaying || !view || !view.world) return;
        try { d = JsonUtility.FromJson<Data>(view.Text(data)); } catch (Exception e) { Debug.LogWarning($"XmasMotion: {data}: {e.Message}"); d = null; }
        b2u = view.toBlender.transpose;   // orthogonal: its inverse
        faceFix = Quaternion.Inverse(Quaternion.LookRotation(U(Vector3.up), U(Vector3.forward)));   // a model's local Blender +Y (front) and +Z (up) onto LookRotation's +Z and +Y
        var all = view.world.GetComponentsInChildren<Transform>(true); Transform Find(string n) => all.FirstOrDefault(t => t.name == n);
        void Keep(Transform t)   // the glb's pose, once: a later enable must not take a parked Santa for it
        {
            if (!t || rests.ContainsKey(t)) return;
            var pv = t.localPosition; if (t.parent && t.TryGetComponent(out Renderer rr)) pv = t.parent.InverseTransformPoint(rr.bounds.center);   // turn round the figure's middle, not its pivot
            rests[t] = new Rest { t = t, pos = t.position, rot = t.rotation, local = t.localRotation, lpos = t.localPosition, pivot = pv, prot = t.parent ? t.parent.rotation : Quaternion.identity };
        }
        skaters = d?.skaters?.Select(p => Find(p.name)).ToArray() ?? new Transform[0]; foreach (var t in skaters) Keep(t);
        santa = d?.santa != null ? Find(d.santa.name) : null; Keep(santa); key = Find("发条钥匙"); drum = Find("音乐滚筒"); Keep(key); Keep(drum);
        walkT = walkers.Select(Find).ToArray(); foreach (var t in walkT) Keep(t);
        for (int k = 0; k < walkT.Length && k < walkFeet.Length; k++)   // turn round the feet, not the bounds' middle
        {
            var t = walkT[k]; if (!t || !t.parent) continue;
            var r = rests[t]; var lp = t.parent.InverseTransformPoint(view.world.position + b2u.MultiplyVector(new Vector3(walkFeet[k].x, walkFeet[k].y, 0)));
            lp.y = r.lpos.y; r.pivot = lp; rests[t] = r;
        }
        string miss = string.Join(", ", new[] { santa ? null : "santa", key ? null : "发条钥匙", drum ? null : "音乐滚筒" }.Concat(skaters.Select((t, i) => t ? null : d.skaters[i].name)).Concat(walkT.Select((t, i) => t ? null : walkers[i])).Where(s => s != null));
        if (miss.Length > 0) Debug.LogWarning($"XmasMotion: not found under {view.world.name}: {miss}");
        // the fires: the materials' emission per sub-mesh, and the point lights; each fire mesh flickers with its nearest fire light
        mpb ??= new MaterialPropertyBlock(); fires.Clear(); lights.Clear();
        foreach (var l in view.world.GetComponentsInChildren<Light>(true))
            if (fireLights.Contains(l.name) || (l.transform.parent && fireLights.Contains(l.transform.parent.name))) lights.Add((l, l.intensity, lights.Count * 7.31f + 3));
        foreach (var r in view.world.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterials; var subs = Enumerable.Range(0, m.Length).Where(i => m[i] && fireMats.Contains(m[i].name.Replace(" (Instance)", ""))).ToArray(); if (subs.Length == 0) continue;
            string prop = m[subs[0]].HasProperty("emissiveFactor") ? "emissiveFactor" : "_EmissionColor";   // glTFast's shader graphs, or URP Lit
            var c = r.bounds.center; float seed = lights.Count > 0 ? lights.OrderBy(x => (x.l.transform.position - c).sqrMagnitude).First().seed : 0;
            float boost = r.name == stove ? stoveBoost : 1;
            fires.Add(new Fire { r = r, subs = subs, baseC = subs.Select(i => (m[i].HasProperty(prop) ? m[i].GetColor(prop) : Color.black) * boost).ToArray(), prop = prop, seed = seed });
        }
        nextFlight = Time.timeAsDouble + santaFirst; flightStart = -1; Park(); held = false;
        snow = view.world.GetComponentInChildren<ParticleSystem>(true); cols = null; snowFilled = false; snowDebt = 0;
    }
    void OnDisable() => Hold();
    /// <summary>Everything back at rest (the animation is off, check mode, or disabled).</summary>
    void Hold()
    {
        if (view) { view.flame = 1; view.meteorLook = Vector2.zero; }
        meteorAt = -1;
        if (view && view.Sky != null) Array.Clear(view.Sky.bytes, 0, view.Sky.bytes.Length);   // no frozen sky snow at rest
        foreach (var r in rests.Values) if (r.t) r.t.SetLocalPositionAndRotation(r.lpos, r.local);   // local: the walkers' parent 转盘 may have been turned (the others have still parents: the same)
        foreach (var f in fires) if (f.r) foreach (int i in f.subs) f.r.SetPropertyBlock(null, i);
        foreach (var (l, i, _) in lights) if (l) l.intensity = i;
        Park();   // at rest Santa is out of the picture, as in the approved still
    }
    Vector3 B(float[] a, int i) => new(a[3 * i], a[3 * i + 1], a[3 * i + 2]);
    Vector3 U(Vector3 b) => b2u.MultiplyVector(b);
    Rest RestOf(Transform t) => rests[t];   // no allocation per frame

    void Update()
    {
        if (!view) return;
        if (view.check || !view.animate) { if (!held) { Hold(); held = true; } return; }
        if (held) { held = false; if (flightStart < 0) Park(); }
        double tm = Time.timeAsDouble; fireClock += Time.deltaTime * flicker.y;
        // skaters: the same angular speed from where they stand now (sample 0); their local +Y (Blender) along the path's tangent, +Z up
        // (absolute: in the glb they stand facing outwards, not along the path)
        for (int k = 0; d != null && k < skaters.Length; k++)
        {
            var s = skaters[k]; if (!s) continue; var p = d.skaters[k]; int n = p.pos.Length / 3;
            double u = tm / Math.Max(lap, 1) * n; u -= Math.Floor(u / n) * n; int i0 = (int)u % n, i1 = (i0 + 1) % n; float f = (float)(u - Math.Floor(u));
            var r = RestOf(s); Vector3 pos = Vector3.Lerp(B(p.pos, i0), B(p.pos, i1), f), tan = Vector3.Lerp(B(p.tan, i0), B(p.tan, i1), f);
            var dir = Flat(U(tan)); var face = dir.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(dir, Vector3.up) * faceFix : r.rot;
            s.SetPositionAndRotation(r.pos + U(pos - B(p.pos, 0)), face);
        }
        // Santa: parked at the path's start (wholly off the screen) between flights
        if (santa && d?.santa != null)
        {
            if (flightStart < 0 && tm >= nextFlight) { if (santaOn) flightStart = tm; else nextFlight = tm + 1; }
            if (flightStart >= 0)
            {
                var fl = d.santa; int n = fl.pos.Length / 3; float ft = (float)(tm - flightStart) / fl.dt;
                if (ft >= n - 1) { nextFlight = flightStart + santaGap.x + rnd.NextDouble() * Math.Max(0, santaGap.y - santaGap.x); flightStart = -1; Park(); }   // start to start: one flight every 60-120 s
                else Pose((int)ft, ft - (int)ft);
            }
        }
        // shooting stars: never while Santa is out
        if (nextMeteor < 0) nextMeteor = tm + meteorGap * (.5 + mrnd.NextDouble());
        if (meteorAt < 0 && tm >= nextMeteor)
        {
            if (meteorOn && flightStart < 0)
            {
                float a = Mathf.Lerp(meteorAngle.x, meteorAngle.y, (float)mrnd.NextDouble()) * Mathf.Deg2Rad; bool left = mrnd.NextDouble() < meteorLeft;
                mFrom = new Vector2(Mathf.Lerp(meteorArea.x, meteorArea.z, (float)mrnd.NextDouble()), Mathf.Lerp(meteorArea.y, meteorArea.w, (float)mrnd.NextDouble()));
                mDir = new Vector2(left ? -Mathf.Cos(a) : Mathf.Cos(a), Mathf.Sin(a));   // screen y down: falling
                meteorAt = tm;
            }
            else nextMeteor = tm + 3;
        }
        if (meteorAt >= 0)
        {
            float age = (float)(tm - meteorAt), life = Mathf.Clamp(meteorLife, .3f, 1.3f);
            if (age >= life || !meteorOn) { meteorAt = -1; view.meteorLook = Vector2.zero; nextMeteor = tm + meteorGap * (.5 + mrnd.NextDouble()); }
            else { Vector2 went = mDir * (meteorSpeed * age), h = mFrom + went; view.meteor = new Vector4(h.x, h.y, mDir.x, mDir.y); view.meteorLook = new Vector2(Mathf.Min(meteorTail, new Vector2(went.x / 8, went.y / 18).magnitude), Mathf.Clamp01(age / .08f) * Mathf.Clamp01((life - age) / .3f)); }
        }
        // the key and the cylinder (glTF keeps local axes as it keeps world ones: Blender's local X, Z -> b2u)
        if (key) key.localRotation = RestOf(key).local * Quaternion.AngleAxis(-(float)(keySpeed * tm % 360), U(Vector3.right));   // minus: U mirrors, so the turn is in Blender's sense
        if (drum) drum.localRotation = RestOf(drum).local * Quaternion.AngleAxis(-(float)(drumSpeed * tm % 360), U(Vector3.forward));
        for (int k = 0; k < walkT.Length; k++) Walk(k, tm);   // the people in the rooms
        // fire: two octaves of Perlin noise per fire, the mesh's emission and its light together
        foreach (var f in fires)
        {
            if (!f.r) continue; float g = Flame(fireClock, f.seed);
            for (int j = 0; j < f.subs.Length; j++) { f.r.GetPropertyBlock(mpb, f.subs[j]); mpb.SetColor(f.prop, f.baseC[j] * g); f.r.SetPropertyBlock(mpb, f.subs[j]); }
        }
        float fs = 0; int fn = 0; foreach (var (l, i, seed) in lights) { float g = Flame(fireClock, seed); fs += g; fn++; if (l) l.intensity = i * (1 + .4f * (g - 1)); }   // the 3D lights flicker gently (strong flicker makes the room letters jump)
        Snow();
        SkySnow();
        view.flame = fn > 0 ? Mathf.Max(.2f, 1 + 2.5f * (fs / fn - 1)) : 1;   // the warm glow of the rooms carries the flicker (the mean of the fires, made larger)
    }
    /// <summary>A person in the tower's rooms: rest -> pause -> to walkTo (eased) -> pause -> back, turning to face its way. In 转盘's own space (XmasView's turn carries it).</summary>
    void Walk(int k, double tm)
    {
        var t = walkT[k]; if (!t) return; var r = RestOf(t);
        if (!walkOn || k >= walkTo.Length) { t.SetLocalPositionAndRotation(r.lpos, r.local); return; }
        Vector2 to = walkTo[k]; float a = Mathf.Max(walkPause, 0), w = Mathf.Max(1, to.magnitude / Mathf.Max(walkSpeed, .05f)), turnT = Mathf.Min(.6f, w / 3), cyc = 2 * (a + w);
        float u = (float)((tm / cyc + .37 * k) % 1 * cyc);   // seconds into this walker's cycle; the second starts later
        float go = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg - (k < walkFront.Length ? walkFront[k] : 0), back = go + 180, s, face;   // degrees added to its rest facing (Blender's sense)
        if (u < a) { s = 0; face = 0; }
        else if (u < a + w) { float f = (u - a) / w; s = f * f * (3 - 2 * f); face = Mathf.LerpAngle(0, go, (u - a) / turnT); }
        else if (u < 2 * a + w) { s = 1; face = go; }
        else { float e = u - 2 * a - w, f = e / w; s = 1 - f * f * (3 - 2 * f); face = e < turnT ? Mathf.LerpAngle(go, back, e / turnT) : w - e < turnT ? Mathf.LerpAngle(0, back, (w - e) / turnT) : back; }
        var ip = Quaternion.Inverse(r.prot); var q = ip * Quaternion.AngleAxis(-face, Vector3.up) * r.prot;   // Blender about +Z = Unity about -Y; in 转盘's space (prot: its rest rotation)
        t.SetLocalPositionAndRotation(r.pivot + q * (r.lpos - r.pivot) + ip * U(new Vector3(to.x, to.y, 0) * s), q * r.local);   // assumes 转盘 unscaled (a glTF empty)
    }
    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    /// <summary>The falling snow: flakes start on the box's top, at points spread evenly over the screen's columns (a column's vertical plane through the eye cuts the top in a segment;
    /// a point on it is taken at random), and fall straight down (the particle system's velocity); the first frame fills the whole box at random heights.</summary>
    void Snow()
    {
        if (!snow || !view.eye) return;
        Vector3 lo = view.snowMin + Vector3.one * snowInset, hi = view.snowMax - Vector3.one * snowInset; lo.z = view.snowMin.z; float fallTime = Mathf.Max(.1f, (hi.z - lo.z) / snowFall);
        if (view.ViewVersion != colsFor) { cols = null; colsFor = view.ViewVersion; }   // the eye moved: the snow's columns again
        if (cols == null)
        {
            var toB = view.toBlender; Vector3 e = toB.MultiplyVector(view.eye.transform.position - view.world.position); var l = new List<Vector4>();
            for (int i = 0; i < 160; i++)
            {
                var d = toB.MultiplyVector(view.eye.ViewportPointToRay(new Vector3((i + .5f) / 160, .5f, 0)).direction); var h = new Vector2(d.x, d.y).normalized; float s0 = -1e9f, s1 = 1e9f;
                for (int a = 0; a < 2; a++) { float o = a == 0 ? e.x : e.y, dd = a == 0 ? h.x : h.y, mn = a == 0 ? lo.x : lo.y, mx = a == 0 ? hi.x : hi.y; if (Mathf.Abs(dd) < 1e-6f) { if (o < mn || o > mx) s1 = -1e9f; continue; } float p = (mn - o) / dd, q = (mx - o) / dd; s0 = Mathf.Max(s0, Mathf.Min(p, q)); s1 = Mathf.Min(s1, Mathf.Max(p, q)); }
                if (s1 > s0) l.Add(new Vector4(e.x + h.x * s0, e.y + h.y * s0, e.x + h.x * s1, e.y + h.y * s1));
            }
            cols = l.ToArray(); if (cols.Length == 0) { snow = null; return; }
        }
        int n; if (!snowFilled) { n = snowCount; snowFilled = true; snow.Clear(); } else { snowDebt += snowCount / fallTime * Time.deltaTime; n = (int)snowDebt; snowDebt -= n; }
        bool fill = n == snowCount && snow.particleCount == 0;
        for (int k = 0; k < n; k++)
        {
            var c = cols[rnd.Next(cols.Length)]; float t = (float)rnd.NextDouble(), z = fill ? Mathf.Lerp(lo.z, hi.z, (float)rnd.NextDouble()) : hi.z, r = (float)rnd.NextDouble();
            var p = view.world.position + U(new Vector3(Mathf.Lerp(c.x, c.z, t), Mathf.Lerp(c.y, c.w, t), z));
            snow.Emit(new ParticleSystem.EmitParams { position = p, applyShapeToPosition = false, startLifetime = 1.15f * (z - lo.z) / snowFall + .1f, startSize = Mathf.Lerp(snowSize.x, snowSize.y, (float)rnd.NextDouble()), startColor = new Color(r, r, r, 1) }, 1);
        }
    }
    /// <summary>The side screen's sky snow (XmasView.Sky, play only): flakes on camera C's cell grid falling at the box snow's speed seen at the tower; the box's own flakes make way in the sky band and beside the readings.</summary>
    void SkySnow()
    {
        var s = view.Sky; if (s == null) return;
        Buffer.BlockCopy(s.drop, 0, s.bytes, 0, s.bytes.Length);
        if (view.noSnow != null) foreach (var q in view.noSnow)
        {
            int c0 = Mathf.Max(0, Mathf.FloorToInt(q.xMin / 8)), c1 = Mathf.Min(s.cols - 1, Mathf.CeilToInt(q.xMax / 8) - 1), r0 = Mathf.Max(0, Mathf.FloorToInt((q.yMin - s.y0) / 18)), r1 = Mathf.Min(s.rows - 1, Mathf.CeilToInt((q.yMax - s.y0) / 18) - 1);
            for (int r = r0; r <= r1; r++) for (int c = c0; c <= c1; c++) s.bytes[((s.rows - 1 - r) * s.cols + c) * 2] = 17;   // beside a reading: no snow letter at all
        }
        int n = skyAmount <= 0 ? 0 : Mathf.RoundToInt(s.cols * s.end * skyShare * snowCount / 380f * skyAmount);
        if (skyF == null || skyF.Length != n) { skyF = new SkyFlake[n]; for (int i = 0; i < n; i++) skyF[i] = NewSky(s, true); }
        float v = snowFall * s.rowsPerMetre * Time.deltaTime;   // rows: the box's fall seen through C at the tower (~3.3 rows/s)
        for (int i = 0; i < n; i++)
        {
            var f = skyF[i]; f.y += v * f.sp; if (f.y >= s.end) f = NewSky(s, false); skyF[i] = f;
            int c = Mathf.Clamp((int)f.x, 0, s.cols - 1), r = Mathf.FloorToInt(f.y); if (r < 0) continue;
            int k = ((s.rows - 1 - r) * s.cols + c) * 2; if (s.bytes[k] == 17 || f.u < s.keep[r]) continue;   // crossfade: shown with chance 1 - w*p, so the density stays even
            s.bytes[k + 1] = (byte)(1 + f.lv);
        }
    }
    SkyFlake NewSky(XmasView.SkyCells s, bool anywhere) => new SkyFlake { x = (float)skyRnd.NextDouble() * s.cols, y = anywhere ? (float)skyRnd.NextDouble() * s.end : -(float)skyRnd.NextDouble() * 2, u = (float)skyRnd.NextDouble(), sp = .9f + .2f * (float)skyRnd.NextDouble(), lv = (byte)skyRnd.Next(16) };
    float Flame(double tm, float seed)   // each octave's input wraps at Perlin's period 256, so days of uptime neither lose precision nor jump
    {
        float a = (Mathf.PerlinNoise((float)(tm * 2.1 % 256), seed) - .5f) * 2, b = (Mathf.PerlinNoise((float)(tm * 7.3 % 256), seed + 17) - .5f) * 2;   // tm: the flicker's own clock (speed already in it)
        return Mathf.Max(.2f, 1 + flicker.x * (.65f * a + .35f * b));
    }
    void Park() { if (santa && d?.santa != null) Pose(0, 0); }
    void Pose(int i, float f)
    {
        var fl = d.santa; int n = fl.pos.Length / 3, i1 = Mathf.Min(i + 1, n - 1), ir = Mathf.RoundToInt(fl.restT / fl.dt); var r = RestOf(santa);
        Vector3 pos = Vector3.Lerp(B(fl.pos, i), B(fl.pos, i1), f), tan = Vector3.Lerp(B(fl.tan, i), B(fl.tan, i1), f).normalized;
        santa.SetPositionAndRotation(r.pos + U(pos - B(fl.pos, ir)), Quaternion.FromToRotation(U(B(fl.tan, ir)), U(tan)) * r.rot);
    }
    /// <summary>Starts Santa's flight now (for testing from the inspector's context menu).</summary>
    [ContextMenu("Santa now")] public void SantaNow() { flightStart = -1; nextFlight = Time.timeAsDouble; }
    /// <summary>A shooting star now (it waits while Santa flies).</summary>
    [ContextMenu("Meteor now")] public void MeteorNow() { meteorAt = -1; nextMeteor = Time.timeAsDouble; }
}
