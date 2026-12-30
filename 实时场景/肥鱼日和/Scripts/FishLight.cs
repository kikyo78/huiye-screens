using System;
using DaFeiYu;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>房间的光。钟点表（Data~/FishLight.json，搭世界时存成 Resources/FishLight.json）+ 天气 → 太阳、天光、台灯、屏幕、走廊、灯带、液晶屏的强弱和颜色；
/// 按这些权重把各层烘焙合成一张光照贴图、一张反射图、一组 SH（权重变了才合成）。Push 在每次 Render 前把全局量写好，灯的开关和 RenderSettings 由 FishView.RenderWith 负责设和还原。</summary>
public class FishLight : MonoBehaviour
{
    // ---------------- 钟点表 ----------------
    /// <summary>一个钟点。太阳、月亮的方向不在这里，在 RoomKeys 的 sunPath、moonPath。颜色是 sRGB 十六进制，后面的数是强度（线性）。back：窗外四张图（日、夕阳、夜、阴）。her / herFill：太阳、环境光在她身上再乘多少（赛璐璐的暗部要比房间亮一点，不然是一块死蓝）；props：没进光照贴图的道具（台灯、绿萝、电饭煲、米）的环境光乘多少。edge：她被太阳勾出来的窄边（染成 edgeColor），gloss：头发亮丝和发梢浅蓝加多少，key：窗 / 灯在金属、釉面、缎子上的亮条有多亮。</summary>
    [Serializable] public class Key
    {
        public float h; public string sun = "#FFFFFF"; public float sunP; public string sky = "#FFFFFF"; public float skyP; public string fill = "#FFFFFF"; public float fillP;
        public float lamp, screen, hall, led, lcd; public float[] back = { 1, 0, 0, 0 }; public string view = "#FFFFFF"; public float viewP = 1; public float leaf = 1, her = 1, herFill = 1, props = 1, rim, ev, glow = 1, refl = 1, edge, gloss = .6f, key = 3, tile = 1, skyEdge, bounce = 1, pot = 1; public int moon;   // tile：瓷砖墙的环境光乘多少（和米分开管）；pot：电饭煲那一组（电饭煲、碗、饭勺、勺子，厨房 2 号点位）的环境光在 props 之外再乘多少，夜里把机身压下去、米不跟着暗（12-25 复看）；书桌不用；skyEdge：她没晒到太阳的地方，窗外天光勾的冷边多重；moon：1 = 这一行的「太阳」是月亮，走 moonPath。bounce：太阳弹到墙上的那份再乘多少
    }
    [Serializable] public class RoomKeys
    {
        public Key[] keys = new Key[0];
        /// <summary>太阳、月亮一天怎么走：钟点、方位（从窗的法线往拱门墙 / 瓷砖墙偏几度）、仰角，三个一组，中间直线插（不用缓动：缓动会让太阳在每个钟点停一下）。过了午夜接着往上加（25 = 01:00）。</summary>
        public float[] sunPath = { 0, 30, 35, 24, 30, 35 }, moonPath = { 0, 30, 35, 24, 30, 35 }, leafDepth = { 1.6f, 4 }, leafSize = { 4, 7.8f }, leafAt = { 0, 0 }; public float leafBlur = .3f, soft = .011f, contact = .9f, sunBounce = .5f;   // leafDepth、leafSize：窗外两层枝叶各离窗多远、一张图铺多宽（FishLeaf 图是照这两组数画的，gen_leaf_M4b3.py），leafAt 整张挪一挪；soft：每走 1 BU 窗格影子糊开多少；sunBounce：棂子和叶子漏下来的平均比例，乘在太阳的间接光上；contact：补光那层把贴地的缝再压深多少（FishMix）
    }
    [Serializable] public class Table { public RoomKeys desk = new(), kitchen = new(); public string lampColor = "#FFC58A", screenColor = "#DCE8FF", ledColor = "#FFD2A0", ledNight = "", ledWashNight = "", lcdColor = "#8FB4FF", edgeColor = "#FFE2BC", skyEdgeColor = "#B9D2F4"; public float[] hallDay = { 1.6f, 1, .45f }, hallNight = { 2, .85f, .2f }, stairDay = { .5f, .5f, .5f }, stairNight = { 3, 1.8f, .8f }, lcdDay = { 1, 1, 1 }, lcdNight = { 1, 1, 1 }, ledTopAt = { 3.4888f, -1.75f, .9f }; public float ledWash, ledWashLen = .35f, ledBake = 1, ledTop = .1f, lampPower = 3, screenLight = .04f, screenGlow = 1, ledPower = 1, lcdPower = 1, lcdLight = .1f, nightLamp = .1f, idleScreen = .35f, herLed = 1; }   // ledNight：天黑以后灯带往这个颜色插（按窗外夜那张图的比例；白天、白天下雨开灯带都不变），空 = 不变。ledTopAt：灯带（米盒托底下，朝下发光）在哪：发光面多高、前后位置 z、沿 x 的半长；ledTop 那份直照只给它以下、面朝它的地方（FishRoom.hlsl 的 topLight）。ledWash、ledWashLen：灯带正下方瓷砖墙上那一片多亮（乘灯带的光）、往下多远暗到 1/e（FishRoom.hlsl 的 ledWash），0 = 没有。ledWashNight：天黑以后（夕阳也算）墙上那一片（和绿萝叶子吃的那份）单独往这个颜色插，空 = 跟灯带一个颜色（12-25 复看：灯带下第一排砖红通道顶满了、暖不上去，只减蓝不加红；米、烘焙层、灯带本身不跟着变）。ledBake：烘好的灯带层（墙、台面、点位 SH）再乘多少，灯带本身、topLight、ledWash 不跟着变。nightLamp：她睡下以后台灯留多少；idleScreen：她在桌前但没在干活时小屏留几成；herLed：夜里她在厨房时灯带至少多亮；stairDay、stairNight：楼梯间顶上漏下来的光，白天乘窗外的天光，夜里乘走廊灯

    // ---------------- 烘好的层（FishSetup 从清单填） ----------------
    [Serializable] public class Baked
    {
        public string room; public string[] layer = new string[0]; public Texture2D[] lm = new Texture2D[0], rf = new Texture2D[0]; public float[] sh = new float[0]; public Vector3[] points = new Vector3[0]; public int herPoints = 3; public Vector3 lo, hi, refl; public float[] sunAz = new float[0]; public Vector4[] posts = new Vector4[0];   // posts：立在台面上不动的东西（x、z、底半径、多深），贴地一圈压暗
        public int Index(string n) => Array.IndexOf(layer, n);
    }
    /// <summary>窗洞：太阳、月光、天光只从这里进来。数来自 layout_*.json 的 sun_window（同一份也给烘焙用），换窗只改那里。u：书桌 = x、厨房 = z；v = y；plane：窗墙内表面在哪；glassU、glassV：玻璃的净格子，每两个数一段；sash：窗扇从内表面后面多深到多深；veil、veilLight：纱帘挡到 u 多少、帘后剩多少光。</summary>
    [Serializable] public class Window { public float plane, wall, u0, v0, veil = -99, veilLight = 1; public float[] glassU = new float[0], glassV = new float[0]; public Vector2 cell = Vector2.one, sash; public int cols = 1, rows = 1; public Vector2 Size => new(cell.x * cols, cell.y * rows); }
    public Baked desk = new(), kitchen = new(); public Window deskWindow = new(), kitchenWindow = new(); public TextAsset table; public Shader mixer; public Texture2D leaf; public Light deskLamp, deskScreen, kitchenLcd, deskSun, kitchenSun;
    [Tooltip("窗墙那一侧的法线（指向屋里）、太阳往哪边偏：房间局部")] public Vector3 deskWindowN = Vector3.forward, deskSide = Vector3.left, kitchenWindowN = Vector3.right, kitchenSide = Vector3.back;

    // ---------------- 运行时 ----------------
    /// <summary>固定钟点（出图、测试用），−1：跟 FishView.hourOverride 或真实时钟。</summary>
    [NonSerialized] public float fixedHour = -1;
    /// <summary>固定天气（测试用）：云量、雨量，−1 = 用 WeatherReadings。</summary>
    [NonSerialized] public float fixedCloud = -1, fixedRain = -1;
    public float leafShade = 1;   // 书桌的叶影浓淡（面板），0 = 没有
    public bool sway = true; [NonSerialized] public double fixedWind = -1;   // 固定的风相位（出图可重复）
    public Table T { get { if (tab == null) Load(); return tab; } } Table tab;
    /// <summary>现在这一刻一个房间的光（钟点插值 + 天气之后）。</summary>
    public struct State
    {
        public float hour, cloud, rain; public Vector3 sunDir; public Color sun, sky, fill, view; public float lamp, screen, hall, led, lcd, leaf, her, herFill, props, rim, ev, glow, refl, az, el, edge, gloss, key, tile, skyEdge, bounce, pot; public bool moon; public Vector4 back;   // 颜色已经是线性 × 强度；sunDir：光往哪走（房间局部）
    }
    public State Desk { get; private set; } public State Kitchen { get; private set; }
    const int MaxLayers = 16, Slots = 8;   // 一间屋最多多少层；一次最多混几层（别的层权重都是 0：太阳的几个位置里同时只用相邻两个）
    sealed class Mixed { public RenderTexture lm, rf; public Vector4[] w = new Vector4[MaxLayers], last; public readonly Vector4[] sh = new Vector4[42]; public SphericalHarmonicsL2[] pts; public Vector3 props; }   // props：x 道具的环境光倍数、y 往灰里带多少、z 厨房 2 号点位（电饭煲那一组）再乘多少
    readonly Mixed md = new(), mk = new(); Material mat; double wind, windAt = double.NaN;   // 双精度：单精度连开约 24 天以后，每帧的增量比最小刻度还小，叶影就停了
    /// <summary>测试用：muted 里的灯每次 Push 以后强度归零（Push 会重写强度，直接改 Light.intensity 没有用）；plainHer：不做她身上的艺术倍数（herFill、去色），核对「她和房间同一把尺子」时用。</summary>
    [NonSerialized] public readonly System.Collections.Generic.HashSet<Light> muted = new(); [NonSerialized] public bool plainHer, noSunShadow, noLampShadow; [NonSerialized] public bool kitchenShadowMap;   // 测试用：厨房照旧画阴影图（对照）
    /// <summary>实时阴影有多深。很弱的光（月光 0.15、傍晚台灯刚亮到 0.15）不画阴影图，省得把投影件再画一遍；中间这一段让影子慢慢变深。以前在 0.35 一刀切，一天有六次画面突然跳一下。</summary>
    static float ShadowOf(float p, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, p));
    /// <summary>引擎会把强度低于 1/256 的灯整盏剔掉。灯离得很近（小屏到她的脸 0.2 BU，按平方反比放大 25 倍），剔掉那一下看得见。所以弱到那附近时强度停在 .006，改成把照射范围慢慢缩到零。</summary>
    readonly System.Collections.Generic.Dictionary<Light, float> reach = new();
    void Dim(Light l, float k)
    {
        if (!reach.TryGetValue(l, out float r)) reach[l] = r = l.range; float s = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.0015f, .02f, k)); l.intensity = s <= 0 ? 0 : Mathf.Max(k, .006f); l.range = r * Mathf.Lerp(.02f, 1, s);
    }
    /// <summary>合成过几次（测试用：钟点不变就不该再合）。</summary>
    [NonSerialized] public int mixes;

    void Load()
    {
        tab = table ? JsonUtility.FromJson<Table>(table.text) : new Table();
        foreach (var r in new[] { tab.desk, tab.kitchen }) Array.Sort(r.keys, (a, b) => a.h.CompareTo(b.h));
    }
    /// <summary>换了表或者层：下次 Push 重新读、重新合。</summary>
    public void Reload() { tab = null; md.last = mk.last = null; }
    void OnDestroy() { foreach (var m in new[] { md, mk }) { if (m.lm) { m.lm.Release(); DestroyImmediate(m.lm); } if (m.rf) { m.rf.Release(); DestroyImmediate(m.rf); } m.lm = m.rf = null; m.last = null; } if (cast) { cast.Release(); DestroyImmediate(cast); } castCb?.Release(); castCb = null; if (mat) DestroyImmediate(mat); }

    static Color Lin(string hex, float k) { ColorUtility.TryParseHtmlString(hex, out var c); c = c.linear; return new Color(c.r * k, c.g * k, c.b * k); }
    static Color LedColor(Table t, float night) => string.IsNullOrEmpty(t.ledNight) ? Lin(t.ledColor, 1) : Color.Lerp(Lin(t.ledColor, 1), Lin(t.ledNight, 1), night);
    static float Lum(Color c) => c.r * .2126f + c.g * .7152f + c.b * .0722f;
    /// <summary>云量（0 晴 … 1 阴）：有 Cloud 用 Cloud；−1（天气关着或未知）时按天气描述估，没有描述当晴。</summary>
    public static float CloudNow()
    {
        if (WeatherReadings.Cloud >= 0) return Mathf.Clamp01(WeatherReadings.Cloud); string s = WeatherReadings.Sky ?? "";
        if (int.TryParse(s, out int code)) return code <= 0 ? 0 : code == 1 ? .25f : code == 2 ? .55f : 1;   // WMO：0/1/2/3 晴到阴，其余（雾、雨、雪）都当阴
        return s.Contains("雨") || s.Contains("雪") || s.Contains("雾") || s.Contains("阴") ? 1 : s.Contains("多云") ? .55f : 0;
    }
    /// <summary>某个钟点、某种天气下一个房间的光。纯函数，测试直接调。</summary>
    public State At(bool isDesk, float hour, float cloud, float rain)
    {
        var r = isDesk ? T.desk : T.kitchen; var k = r.keys; hour = Mathf.Repeat(hour, 24); int j = 0; while (j < k.Length && k[j].h <= hour) j++; var a = k[(j + k.Length - 1) % k.Length]; var b = k[j % k.Length];
        float span = Mathf.Repeat(b.h - a.h, 24), f = span < 1e-4f ? 0 : Mathf.SmoothStep(0, 1, Mathf.Repeat(hour - a.h, 24) / span); float M(float x, float y) => Mathf.Lerp(x, y, f);
        bool moon = (a.sunP <= 0 ? b : a).moon > 0; Along(moon ? r.moonPath : r.sunPath, Mathf.Round(hour * 300) / 300, out float az, out float el);   // 方向每 12 秒走一小步（约 0.03°，光斑的边挪半个像素）：每秒都转的话，阴影贴图每秒重新对齐一次格子，影子的边会一直细细地抖
          // 太阳和月亮交班的那一刻强度都是 0，方向可以直接换
        float sunlit = M(Mathf.Clamp01(Lum(Lin(a.sun, a.sunP)) / .6f), Mathf.Clamp01(Lum(Lin(b.sun, b.sunP)) / .6f));   // 两头各算各的再插值，不能一刀切
        var s = new State
        {
            hour = hour, az = az, el = el, moon = moon, sun = Color.Lerp(Lin(a.sun, a.sunP), Lin(b.sun, b.sunP), f), sky = Color.Lerp(Lin(a.sky, a.skyP), Lin(b.sky, b.skyP), f), fill = Color.Lerp(Lin(a.fill, a.fillP), Lin(b.fill, b.fillP), f), view = Color.Lerp(Lin(a.view, a.viewP), Lin(b.view, b.viewP), f),
            lamp = M(a.lamp, b.lamp), screen = M(a.screen, b.screen), hall = M(a.hall, b.hall), led = M(a.led, b.led), lcd = M(a.lcd, b.lcd), leaf = M(a.leaf, b.leaf), her = M(a.her, b.her), herFill = M(a.herFill, b.herFill), rim = M(a.rim, b.rim), props = M(a.props, b.props), ev = M(a.ev, b.ev), glow = M(a.glow, b.glow), refl = M(a.refl, b.refl), edge = M(a.edge, b.edge), gloss = M(a.gloss, b.gloss), key = M(a.key, b.key), tile = M(a.tile, b.tile), skyEdge = M(a.skyEdge, b.skyEdge), bounce = M(a.bounce, b.bounce), pot = M(a.pot, b.pot),
            back = Vector4.Lerp(new Vector4(a.back[0], a.back[1], a.back[2], a.back[3]), new Vector4(b.back[0], b.back[1], b.back[2], b.back[3]), f),
        };
        float ra = az * Mathf.Deg2Rad, re = el * Mathf.Deg2Rad; s.sunDir = (isDesk ? deskWindowN : kitchenWindowN) * (Mathf.Cos(ra) * Mathf.Cos(re)) + (isDesk ? deskSide : kitchenSide) * (Mathf.Sin(ra) * Mathf.Cos(re)) + Vector3.down * Mathf.Sin(re);
        // 天气（调研 D 2.6）：阴天太阳收掉、天光变灰变匀；雨天更暗更冷，天光低于阈值就开台灯
        float o = s.cloud = Mathf.Clamp01(Mathf.Max(cloud, rain)), day = 1 - s.back.z; s.rain = rain = Mathf.Clamp01(rain); s.sun *= 1 - .92f * o; s.leaf *= 1 - .6f * o;
        Color Grey(Color c, float k, Color to) { float l = Lum(c); return Color.Lerp(c, new Color(l * to.r, l * to.g, l * to.b), k); }
        var grey = new Color(.96f, 1.0f, 1.07f); s.sky = Grey(s.sky, .8f * o, grey) * (1 + .25f * o * day) * (1 - .30f * rain); s.fill = Grey(s.fill, .6f * o, grey) * (1 - .12f * o * sunlit - .22f * rain); s.view = Grey(s.view, .5f * o, grey) * (1 - .25f * o * day - .2f * rain); s.ev += .12f * o * day;
        s.back = Vector4.Lerp(s.back, new Vector4(0, 0, s.back.z, day), o); if (isDesk) s.lamp = Mathf.Max(s.lamp, .6f * rain * day); else s.led = Mathf.Max(s.led, .6f * rain * day); return s;
    }
    static void Along(float[] p, float h, out float az, out float el)
    {
        int n = p.Length / 3; if (h < p[0] && p[(n - 1) * 3] >= 24) h += 24; int j = 0; while (j < n && p[j * 3] <= h) j++; int a = Mathf.Clamp(j - 1, 0, n - 1) * 3, b = Mathf.Min(j, n - 1) * 3; float f = a == b ? 0 : Mathf.Clamp01((h - p[a]) / (p[b] - p[a])); az = Mathf.Lerp(p[a + 1], p[b + 1], f); el = Mathf.Lerp(p[a + 2], p[b + 2], f);
    }
    /// <summary>沿太阳方向把一点退到窗墙内表面：u = dot(U, p)，v = dot(V, p)，t = 走过的距离，都是位置的线性函数（w 是常数项）。hole：太阳进得来的那一块洞（墙厚斜着挡掉的一边扣掉）；slope：往窗外每走 1 BU（垂直于窗墙），光线在窗上的 u、v 各退多少。</summary>
    public void Trace(bool isDesk, Vector3 sunDir, out Vector4 U, out Vector4 V, out Vector4 along, out Vector4 hole, out Vector2 slope)
    {
        var w = isDesk ? deskWindow : kitchenWindow; Vector3 L = -sunDir, N = isDesk ? deskWindowN : kitchenWindowN, ax = isDesk ? Vector3.right : Vector3.forward; float at = isDesk ? w.plane : w.plane * N.x, ln = Mathf.Min(Vector3.Dot(L, N), -.05f), ku = Vector3.Dot(L, ax) / ln, kv = L.y / ln;
        Vector4 Line(Vector3 a, float d) => new(a.x, a.y, a.z, d); U = Line(ax - N * ku, ku * at); V = Line(Vector3.up - N * kv, kv * at); along = Line(-N / ln, at / ln); var s = w.Size; float du = -ku * w.wall, dv = -kv * w.wall;   // 到外表面时又偏了多少：两个面都得落在洞里
        hole = new Vector4(w.u0 + Mathf.Max(0, -du), w.v0 + Mathf.Max(0, -dv), w.u0 + s.x - Mathf.Max(0, du), w.v0 + s.y - Mathf.Max(0, dv)); slope = new Vector2(ku, kv); if (leaky) hole = new Vector4(-99, -99, 99, 99);
    }
    /// <summary>测试用：当成到处都是窗（等于老写法里「画外每隔一段还有一扇、窗之间的墙也透光」）。光斑检查拿它确认自己真的会报错。shut：窗洞缩成零（只管画面，不管她的主光方向），看有没有绕过窗洞的太阳。</summary>
    [NonSerialized] public bool leaky, shut;
    /// <summary>这一点（房间局部）在不在窗格光里，0…1，边上 soft 宽的过渡；不算棂子和叶子。给她的脸、主光方向用。</summary>
    public float InSun(bool isDesk, Vector3 p, float soft = .12f)
    {
        Trace(isDesk, (isDesk ? Desk : Kitchen).sunDir, out var U, out var V, out _, out var h, out _); float u = Vector3.Dot(U, p) + U.w, v = Vector3.Dot(V, p) + V.w, d = Mathf.Min(Mathf.Min(u - h.x, v - h.y), Mathf.Min(h.z - u, h.w - v)); return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-soft, soft, d));
    }
    // ---------------- 听她的 ----------------
    /// <summary>她现在怎么样（FishLife 每帧给一次）：睡着没有、小屏在不在用、在不在厨房。灯自己慢慢跟过去：睡下以后 20 秒降到夜灯，醒来 5 秒亮起来，小屏 2.5 秒。
    /// snap：刚开页、直接就位时一步到位。没有人告诉它时（测试台的 FishLife.Off）就当她醒着、在桌前干活。</summary>
    public void Listen(bool asleep, float screen, bool inKitchen, float dt, bool snap)
    {
        float a = asleep ? 1 : 0, k = inKitchen ? 1 : 0; if (snap) { sleepy = a; screenOn = screen; cooking = k; return; }
        sleepy = Mathf.MoveTowards(sleepy, a, dt / (asleep ? 20 : 5)); screenOn = Mathf.MoveTowards(screenOn, screen, dt / 2.5f); cooking = Mathf.MoveTowards(cooking, k, dt / 4);
    }
    /// <summary>灯正在变：这时候两块屏都别降帧，不然会一格一格地跳。</summary>
    public bool Turning(bool asleep, float screen, bool inKitchen) => sleepy != (asleep ? 1 : 0) || screenOn != screen || cooking != (inKitchen ? 1 : 0);
    /// <summary>缓动走到哪了：x 睡着、y 小屏、z 厨房（测试用）。</summary>
    public Vector3 Mood { get => new(sleepy, screenOn, cooking); set { sleepy = value.x; screenOn = value.y; cooking = value.z; } } float sleepy, screenOn = 1, cooking;
    /// <summary>她动过台灯没有（FishBrain.LampBand、LampK、LampMix，FishLife 每帧给）：缺省就是照表。lampTable：表里现在的数，喂回给她；书桌还没画过是 NaN。</summary>
    [NonSerialized] public Vector4 lampBand = new(0, 9, 0, 9); [NonSerialized] public float lampK = 1, lampMix = 1, lampTable = float.NaN;
    float Lamp(float x, float k, float n) { x = Mathf.Lerp(Mathf.Clamp(x, lampBand.x, lampBand.y), Mathf.Clamp(x, lampBand.z, lampBand.w), k); return Mathf.Lerp(x, Mathf.Min(x, T.nightLamp * n), Mathf.SmoothStep(0, 1, sleepy)); }
    void Heed(bool isDesk, ref State s)
    {
        float n = s.back.z; if (isDesk) { s.lamp = Lamp(s.lamp, lampK, n); s.screen *= Mathf.SmoothStep(0, 1, screenOn); } else s.led = Mathf.Max(s.led, T.herLed * Mathf.Clamp01(s.back.y + n) * Mathf.SmoothStep(0, 1, cooking));   // 灯带：天一暗（夕阳也算，12-25 复看：18:30 做晚饭时灯带只开到四成，下半截反而比 23:30 暗）她在厨房就开到 herLed
    }
    /// <summary>云量 60 秒缓动：天气代码从「多云」跳到「阴」那一下，整屏会突然暗下去。第一次直接到位；很久没画（关过页）也直接到位。</summary>
    float cloudNow = -1; double cloudAt; [NonSerialized] public double fixedNow = -1; double Now => fixedNow >= 0 ? fixedNow : Time.unscaledTimeAsDouble;
    public float Cloud(double now) { float to = CloudNow(); cloudNow = cloudNow < 0 ? to : Mathf.MoveTowards(cloudNow, to, (float)Math.Min(1, Math.Max(0, now - cloudAt) / 60)); cloudAt = now; return Mathf.SmoothStep(0, 1, cloudNow) * .5f + cloudNow * .5f; }
    /// <summary>每次 Render 前调：算出现在的光，权重变了就重新合成，写全局量和灯。balls：她身上的遮蔽球（房间局部）。</summary>
    public State Push(bool isDesk, Transform room, float hour, FishCharacter her, Vector4[] balls)
    {
        if (fixedHour >= 0) hour = fixedHour; float rain = fixedRain >= 0 ? fixedRain : Mathf.Max(0, WeatherReadings.Rain), cloud = fixedCloud >= 0 ? fixedCloud : Cloud(Now);
        var s = At(isDesk, hour, cloud, rain); float plain = s.lamp, mixed = isDesk ? Lamp(plain, lampMix, s.back.z) : plain; if (isDesk) lampTable = plain; Heed(isDesk, ref s); if (isDesk) Desk = s; else Kitchen = s; var t = T; var b = isDesk ? desk : kitchen; var m = isDesk ? md : mk; var rk = isDesk ? t.desk : t.kitchen;
        Color lampC = Lin(t.lampColor, s.lamp * t.lampPower), ledC = LedColor(t, s.back.z) * (s.led * t.ledPower), lcdC = Lin(t.lcdColor, s.lcd * t.lcdPower), scr = Lin(t.screenColor, s.screen * t.screenGlow);
        var hc = Vector3.Lerp(new Vector3(t.hallDay[0], t.hallDay[1], t.hallDay[2]), new Vector3(t.hallNight[0], t.hallNight[1], t.hallNight[2]), s.back.z) * s.hall;   // 走廊的灯夜里更橙
        var stair = Color.Lerp(new Color(s.view.r * t.stairDay[0], s.view.g * t.stairDay[1], s.view.b * t.stairDay[2]), new Color(t.stairNight[0], t.stairNight[1], t.stairNight[2]) * s.hall, ShadowOf(s.back.z, .15f, .6f));   // 楼上漏下来的光：白天是天光（跟窗外一个颜色），天一暗就是暖灯
        // 每层的权重。太阳间接光按方位在相邻两个烘过的位置之间混
        for (int i = 0; i < b.layer.Length && i < MaxLayers; i++)
        {
            var c = b.layer[i] switch { "Sky" => s.sky, "Fill" => s.fill, "Lamp" => mixed == s.lamp ? lampC : Lin(t.lampColor, mixed * t.lampPower), "Screen" => scr, "Hall" => new Color(hc.x, hc.y, hc.z), "Stair" => stair, "LED" => ledC * t.ledBake, "LCD" => lcdC, _ => s.sun * (rk.sunBounce * s.bounce * Angle(b, i, s.az)) }; m.w[i] = new Vector4(c.r, c.g, c.b, b.layer[i] == "Fill" ? rk.contact : 0);
        }
        m.props = new Vector3(s.props, .28f * s.back.z, isDesk ? 1 : s.pot); Mix(b, m);
        // 全局量
        Shader.SetGlobalTexture(I.LM, m.lm); Shader.SetGlobalTexture(I.RF, m.rf); Shader.SetGlobalTexture(I.Leaf, leaf); int lamp = b.Index("Lamp"); Shader.SetGlobalTexture(I.LampLM, lamp >= 0 ? b.lm[lamp] : Texture2D.blackTexture); Shader.SetGlobalVector(I.LampW, new Vector4(lampC.r, lampC.g, lampC.b, lamp >= 0 && s.lamp > 1e-3f ? 1 : 0));
        Shader.SetGlobalMatrix(I.ToRoom, room.worldToLocalMatrix); Shader.SetGlobalVectorArray(I.SH, m.sh); Shader.SetGlobalVectorArray(I.Balls, balls); for (int i = 0; i < posts.Length; i++) posts[i] = i < b.posts.Length ? b.posts[i] : new Vector4(0, -100, .1f, 0); Shader.SetGlobalVectorArray(I.Posts, posts); Shader.SetGlobalVector(I.Mat, isDesk ? Mat : NoMat); Shader.SetGlobalVector(I.BoxLo, b.lo); Shader.SetGlobalVector(I.BoxHi, b.hi); Shader.SetGlobalVector(I.ReflAt, new Vector4(b.refl.x, b.refl.y, b.refl.z, s.refl));
        Shader.SetGlobalVector(I.SunAt, new Vector4(-s.sunDir.x, -s.sunDir.y, -s.sunDir.z, !isDesk && !kitchenShadowMap ? 1 : 0));
        Trace(isDesk, s.sunDir, out var lu, out var lv, out var lt, out var hole, out var slope); var win = isDesk ? deskWindow : kitchenWindow; Shader.SetGlobalVector(I.LeafU, lu); Shader.SetGlobalVector(I.LeafV, lv); Shader.SetGlobalVector(I.LeafT, lt); Shader.SetGlobalVector(I.Pane, shut ? new Vector4(0, 0, -1, -1) : hole); Panes(win, slope); Shader.SetGlobalVectorArray(I.Panes, panes); Shader.SetGlobalVector(I.Bars, new Vector4(win.veil, win.veilLight, rk.soft, 0));
        float w = Wind(), br = Mathf.Max(0, WeatherReadings.Breeze), gust = Mathf.Clamp01(WeatherReadings.Gusty);
        // 窗外两层枝叶：光线退到离窗 leafDepth 的那张片子上，落在哪就取哪。风：近处的枝条轻轻荡，叶子细细地颤；远处的整片慢慢移（单位 BU）
        float k0 = 1 / rk.leafSize[0], k1 = 1 / rk.leafSize[1], sway0 = .016f + .035f * br, trem = .006f + .016f * br, sway1 = .022f + .04f * br; Shader.SetGlobalVector(I.LeafK, new Vector4(k0, k1, isDesk ? s.leaf * leafShade : s.leaf, rk.leafBlur));
        Vector2 n0 = -slope * rk.leafDepth[0] - new Vector2(rk.leafAt[0], rk.leafAt[1]) + new Vector2(sway0 * Mathf.Sin(w * .55f) + trem * Mathf.Sin(w * 2.1f), sway0 * .6f * Mathf.Sin(w * .41f + 1) + trem * Mathf.Sin(w * 1.7f + .6f)), n1 = -slope * rk.leafDepth[1] - new Vector2(rk.leafAt[0], rk.leafAt[1]) + new Vector2(sway1 * Mathf.Sin(w * .37f + 2), sway1 * .5f * Mathf.Sin(w * .29f + .6f));
        Shader.SetGlobalVector(I.LeafM, new Vector4(n0.x * k0, n0.y * k0, n1.x * k1, n1.y * k1));
        Shader.SetGlobalVector(I.Wind, new Vector4(w, br, gust, s.rain)); Shader.SetGlobalVector(I.Back, s.back);
        if (!isDesk && s.sun.maxColorComponent > 0 && casts.Length > 0) Cast(room, s.sunDir, b.lo.z);
        // 金属、釉面、缎子反射到的那条亮处：白天是窗（书桌在左墙，厨房在画面右边外面），夜里是台灯、灯带。颜色按亮度归一
        // 厨房夜里：灯带在米盒托底下（y 3.49、z −1.75），从锅盖和她站的地方看是后上方
        {
            float n = s.back.z; var day = isDesk ? new Vector3(.15f, .35f, -1) : new Vector3(-1, .3f, .62f); var dark = isDesk ? new Vector3(-1, .5f, .28f) : new Vector3(-.05f, .66f, -.75f); Color warm = isDesk ? Lin(t.lampColor, 1) : LedColor(t, n), cold = s.view.maxColorComponent > .01f ? s.view : Color.white; warm *= 1 / Mathf.Max(Lum(warm), 1e-3f); cold *= 1 / Mathf.Max(Lum(cold), 1e-3f);
            var K = Vector3.Lerp(day, dark, n).normalized; var kc = Color.Lerp(Color.Lerp(cold, warm, n), Color.white, .3f); Shader.SetGlobalVector(I.Key, new Vector4(K.x, K.y, K.z, s.key)); Shader.SetGlobalVector(I.KeyCol, new Vector4(kc.r, kc.g, kc.b, s.tile)); Shader.SetGlobalVector(I.Top, isDesk ? Vector4.zero : new Vector4(ledC.r * t.ledTop, ledC.g * t.ledTop, ledC.b * t.ledTop, t.ledTopAt[0])); Shader.SetGlobalVector(I.TopCut, new Vector4(t.ledTopAt[1], t.ledTopAt[2], 0, 0)); var wc = string.IsNullOrEmpty(t.ledWashNight) ? ledC : Color.Lerp(Lin(t.ledColor, 1), Lin(t.ledWashNight, 1), Mathf.Clamp01(s.back.y + n)) * (s.led * t.ledPower); Shader.SetGlobalVector(I.Wash, isDesk ? Vector4.zero : new Vector4(wc.r * t.ledWash, wc.g * t.ledWash, wc.b * t.ledWash, t.ledWashLen));
        }
        // 发光件
        float night = s.back.z; glow[1] = Norm(lampC, s.lamp);
        glow[3] = new Vector4(s.hall, s.hall, s.hall, night); glow[4] = Norm(ledC, s.led); float ln = Mathf.Clamp01(s.back.y + s.back.z); var lc = new Vector4(Mathf.Lerp(t.lcdDay[0], t.lcdNight[0], ln), Mathf.Lerp(t.lcdDay[1], t.lcdNight[1], ln), Mathf.Lerp(t.lcdDay[2], t.lcdNight[2], ln), 0) * s.lcd; lc.w = ln; glow[5] = lc; glow[6] = new Vector4(s.view.r, s.view.g, s.view.b, 0); glow[7] = Norm(scr, s.screen); Shader.SetGlobalVectorArray(I.Glow, glow);   // 液晶屏的夜色按「夕阳 + 夜」算（12-25 复看：18:30 晚饭那张屏还像白天）；w 给 FishLcd 压字用
        // 灯
        var sun = isDesk ? deskSun : kitchenSun; if (sun) { float p = Mathf.Max(s.sun.r, Mathf.Max(s.sun.g, s.sun.b)); sun.intensity = p * ShadowOf(p, 0, .1f);   /* 从零慢慢起来：金属、玻璃上那几点太阳高光极亮，一刀切开关时会突然冒出来 */ sun.shadowStrength = s.moon ? 0 : ShadowOf(p, .22f, 1.1f);   /* 月光一律不画阴影图：那么淡的影子看不出来，却要把投影件整个再画一遍（书桌夜里贵一成） */ sun.shadows = noSunShadow || !isDesk && !kitchenShadowMap || sun.shadowStrength <= 0 ? LightShadows.None : LightShadows.Soft; if (p > 0) sun.color = new Color(s.sun.r / p, s.sun.g / p, s.sun.b / p).gamma; sun.transform.localRotation = Quaternion.LookRotation(s.sunDir) * Quaternion.Euler(0, 0, isDesk ? 30 : 0);   /* 书桌的太阳绕光轴转 30°：不转的话竖直的边（门、墙角、杯子）永远和阴影图的格子平行，太阳每走一步整条影子边一起跳一格；斜过来就摊平了，不花时间 */ }
        if (isDesk) { if (deskLamp) { ColorUtility.TryParseHtmlString(t.lampColor, out var c); deskLamp.color = c; Dim(deskLamp, s.lamp * t.lampPower); deskLamp.shadowStrength = ShadowOf(Mathf.Min(s.lamp, plain), .16f, .62f);   /* 她提前拍亮的那一阵也照表里的数：影子图不比不拍时早画 */ deskLamp.shadows = noLampShadow || deskLamp.shadowStrength <= 0 ? LightShadows.None : LightShadows.Soft; } if (deskScreen) Dim(deskScreen, s.screen * t.screenLight * (.35f + .65f * night)); } else if (kitchenLcd) { ColorUtility.TryParseHtmlString(t.lcdColor, out var c); kitchenLcd.color = c; Dim(kitchenLcd, s.lcd * t.lcdLight * night); }   // 白天液晶屏照不亮她：关掉它，厨房白天就一盏附加灯都没有
        foreach (var x in muted) if (x) x.intensity = 0;
        Shader.SetGlobalFloat(I.HerLeaf, 1); Shader.SetGlobalFloat(I.Rim, s.rim); Shader.SetGlobalFloat(I.Gloss, s.gloss);
        { float p = Mathf.Max(s.sun.r, Mathf.Max(s.sun.g, s.sun.b)), k = p > 0 && !muted.Contains(sun) ? Mathf.Min(p / 3, 1) * s.edge : 0; ColorUtility.TryParseHtmlString(t.edgeColor, out var c); if (p > 0) c *= Color.Lerp(Color.white, new Color(s.sun.r / p, s.sun.g / p, s.sun.b / p).gamma, .25f); Shader.SetGlobalVector(I.Edge, new Vector4(c.r, c.g, c.b, k)); }
        { ColorUtility.TryParseHtmlString(t.skyEdgeColor, out var c); Shader.SetGlobalVector(I.SkyEdge, new Vector4(c.r, c.g, c.b, plainHer ? 0 : s.skyEdge)); Shader.SetGlobalVector(I.WinDir, room.TransformDirection((isDesk ? new Vector3(.1f, .45f, -1) : new Vector3(-1, .4f, .25f)).normalized)); } return s;
    }
    static Vector4 Norm(Color c, float k) { float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); return m <= 0 ? Vector4.zero : new Vector4(c.r / m * k, c.g / m * k, c.b / m * k, 0); }
    /// <summary>叠好的毯子压在桌上那一块（房间局部 x、z、半宽、半长），FishProps 每帧写；没露面就是 NoMat。</summary>
    public static readonly Vector4 NoMat = new(0, -100, .1f, .1f); public static Vector4 Mat = NoMat;
    static readonly Vector4[] posts = new Vector4[4], panes = new Vector4[5];
    /// <summary>玻璃的净格子折到窗墙内表面上：光线斜着穿过窗扇，窗扇前后两面都得让开，所以棂子的影子比棂子宽一点。</summary>
    void Panes(Window w, Vector2 slope)
    {
        for (int a = 0; a < 2; a++) { var g = a == 0 ? w.glassU : w.glassV; float p = slope[a] * w.sash.x, q = slope[a] * w.sash.y; for (int i = 0; i < 5; i++) { float lo = 99, hi = 99; if (leaky) { if (i == 0) lo = -lo; } else if (i * 2 < g.Length) { lo = g[i * 2] + Mathf.Max(p, q); hi = Mathf.Max(lo, g[i * 2 + 1] + Mathf.Min(p, q)); } if (i < 4) { panes[a * 2][i] = lo; panes[a * 2 + 1][i] = hi; } else { panes[4][a * 2] = lo; panes[4][a * 2 + 1] = hi; } } }
    }
    static readonly Vector4[] glow = { new(1, 1, 1, 0), default, default, default, default, default, default, default };
    /// <summary>太阳层 i 在方位 az 时占多少：在相邻两个烘过的方位之间线性混，外面夹住。</summary>
    static float Angle(Baked b, int i, float az)
    {
        const float No = -900; float e = b.sunAz[i]; if (e < No) return 0; float lo = -999, hi = 999; for (int j = 0; j < b.layer.Length; j++) { float x = b.sunAz[j]; if (x < No || j == i) continue; if (x < e) lo = Mathf.Max(lo, x); if (x > e) hi = Mathf.Min(hi, x); }
        return az <= e ? lo < No ? 1 : Mathf.Clamp01((az - lo) / (e - lo)) : hi > 900 ? 1 : Mathf.Clamp01((hi - az) / (hi - e));
    }
    /// <summary>叶影、纱帘、雨痕共用的相位。传给着色器前折回 200π 以内（单精度够细）：用它的地方频率都是 0.01 的整数倍，折回时正好接上；雨痕的速度在 FishGlass 里也凑成了整圈。</summary>
    const double WindWrap = 200 * Math.PI;
    float Wind()
    {
        if (fixedWind >= 0) return (float)(fixedWind % WindWrap); double now = Time.unscaledTimeAsDouble; if (!double.IsNaN(windAt) && sway) wind += Math.Min(now - windAt, .5) * (1 + 2.2 * Mathf.Max(0, WeatherReadings.Breeze) + 1.5 * Mathf.Clamp01(WeatherReadings.Gusty)); windAt = now; return (float)(wind % WindWrap);
    }

    // ---------------- 厨房瓷砖墙上的影子 ----------------
    [Tooltip("往瓷砖墙上投影的静物：搁板、托架、碗、藤、米盒、顶搁板")] public Renderer[] casts = new Renderer[0]; RenderTexture cast; CommandBuffer castCb; Vector3 castDir;
    static readonly Vector4 CastAt = new(-.72f, 1.3f, 1 / 1.44f, 1 / 4.15f);   // 看得见的那块墙（锅盖以上、顶搁板以下）
    /// <summary>厨房没有实时阴影图。静物不动，太阳每 12 秒才走一小步，所以沿太阳方向把它们压平在墙上画一张小图，方向变了才重画。</summary>
    void Cast(Transform room, Vector3 L, float wall)
    {
        Shader.SetGlobalVector(I.CastAt, CastAt); if (cast && cast.IsCreated() && L == castDir) { Shader.SetGlobalTexture(I.Cast, cast); return; } castDir = L;
        if (!cast) cast = new RenderTexture(256, 736, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear) { name = "大肥鱼 墙上的影子", antiAliasing = 4, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; castCb ??= new CommandBuffer { name = "大肥鱼 墙上的影子" };
        if (!mat) mat = new Material(mixer) { hideFlags = HideFlags.DontSave }; float kx = -L.x / L.z, ky = -L.y / L.z, up = SystemInfo.graphicsUVStartsAtTop ? -2 : 2; Vector4 a = CastAt; var m = Matrix4x4.zero;   // 墙上的点 = 物体上的点 + (离墙多远) × (kx, ky)
        m.SetRow(0, new Vector4(2 * a.z, 0, 2 * a.z * kx, 2 * a.z * (-kx * wall - a.x) - 1)); m.SetRow(1, new Vector4(0, up * a.w, up * a.w * ky, up * a.w * (-ky * wall - a.y) - up * .5f)); m.SetRow(2, new Vector4(0, 0, 0, .5f)); m.SetRow(3, new Vector4(0, 0, 0, 1)); mat.SetMatrix(I.CastVP, m * room.worldToLocalMatrix);
        castCb.Clear(); castCb.SetRenderTarget(cast); castCb.ClearRenderTarget(false, true, Color.clear); foreach (var r in casts) { var q = !r ? null : r is SkinnedMeshRenderer k ? k.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; if (q) for (int i = 0; i < q.subMeshCount; i++) castCb.DrawMesh(q, r.localToWorldMatrix, mat, i, 1); }
        var act = RenderTexture.active; Graphics.ExecuteCommandBuffer(castCb); RenderTexture.active = act; Shader.SetGlobalTexture(I.Cast, cast);
    }

    // ---------------- 合成 ----------------
    void Mix(Baked b, Mixed m)
    {
        if (b.lm.Length == 0 || !b.lm[0]) return; bool ok = m.lm && m.lm.IsCreated() && m.last != null;
        if (ok) { float d = 0, a = 1e-4f; for (int i = 0; i < MaxLayers; i++) { d = Mathf.Max(d, (m.w[i] - m.last[i]).magnitude / (m.last[i].magnitude + .02f)); a += m.w[i].sqrMagnitude; } if (d < .004f) return; }
        if (!m.lm) { m.lm = RT(b.lm[0].width, b.lm[0].height, "大肥鱼 光照贴图"); m.rf = RT(b.rf[0].width, b.rf[0].height, "大肥鱼 反射"); }
        m.last ??= new Vector4[MaxLayers]; Array.Copy(m.w, m.last, MaxLayers); if (!mat) mat = new Material(mixer) { hideFlags = HideFlags.DontSave }; mixes++; int lamp = b.Index("Lamp");
        for (int pass = 0; pass < 2; pass++)
        {
            int k = 0; for (int i = 0; i < b.layer.Length && i < MaxLayers; i++)
            {
                if (m.w[i].sqrMagnitude <= 0 || pass == 0 && i == lamp) continue; if (k >= Slots) { Debug.LogError("同时亮着的光照层超过 " + Slots); break; } up[k] = m.w[i] * (pass == 1 && b.layer[i] == "Fill" ? FillInRefl : 1); if (pass == 1) up[k].w = 0;   // 贴地压暗只给光照贴图，反射图里压了金属会发黑
                mat.SetTexture(I.L[k++], pass == 0 ? b.lm[i] : b.rf[i]);
            }
            for (; k < Slots; k++) { up[k] = Vector4.zero; mat.SetTexture(I.L[k], Texture2D.blackTexture); }
            mat.SetVectorArray(I.W, up); Graphics.Blit(null, pass == 0 ? m.lm : m.rf, mat, 0);
        }
        // SH：点位 × 9 × RGB，按同样的权重加
        int n = Mathf.Min(b.points.Length, 6); m.pts ??= new SphericalHarmonicsL2[n];
        for (int p = 0; p < n; p++)
        {
            var h = new SphericalHarmonicsL2(); for (int i = 0; i < b.layer.Length && i < MaxLayers; i++) for (int c = 0; c < 3; c++) { float k = m.w[i][c]; if (k != 0) for (int q = 0; q < 9; q++) h[c, q] += b.sh[(i * b.points.Length + p) * 27 + c * 9 + q] * k; }
            m.pts[p] = h; Pack(p >= b.herPoints ? ForHer(h, m.props.x * (p == b.herPoints ? m.props.z : 1), m.props.y) : h, m.sh, p * 7);   // 她的点位之后第一个：书桌是台灯、笔筒（z 一直是 1），厨房是电饭煲那一组
        }
    }
    static readonly Vector4[] up = new Vector4[8];
    /// <summary>补光（观众那边和头顶开着口的地方）在反射图里只算这么多：照原样是一整片均匀的白，斜着看木头、茶水会被洗成灰的。</summary>
    const float FillInRefl = .38f;
    static void Pack(in SphericalHarmonicsL2 s, Vector4[] o, int k)   // 排法同 FishCharacter.SetSH
    {
        for (int c = 0; c < 3; c++) { o[k + c] = new Vector4(s[c, 3], s[c, 1], s[c, 2], s[c, 0] - s[c, 6]); o[k + 3 + c] = new Vector4(s[c, 4], s[c, 5], s[c, 6] * 3, s[c, 7]); } o[k + 6] = new Vector4(s[0, 8], s[1, 8], s[2, 8], 1);
    }
    /// <summary>某个位置（房间局部）的 SH：给她用的几个点位按距离混。</summary>
    public SphericalHarmonicsL2 Probe(bool isDesk, Vector3 at)
    {
        var b = isDesk ? desk : kitchen; var m = isDesk ? md : mk; var h = new SphericalHarmonicsL2(); if (m.pts == null) return h; float sum = 0; int n = Mathf.Min(b.herPoints, m.pts.Length);
        for (int i = 0; i < n; i++) { float d = (b.points[i] - at).sqrMagnitude + .02f, w = 1 / (d * d); h += m.pts[i] * w; sum += w; } return h * (1 / Mathf.Max(sum, 1e-6f));
    }
    /// <summary>给她用的环境光：乘 k，再按 grey 往同亮度的灰里带一点（眼睛会适应暖光；不带的话夜里肤色发棕）。</summary>
    public static SphericalHarmonicsL2 ForHer(in SphericalHarmonicsL2 s, float k, float grey)
    {
        var h = new SphericalHarmonicsL2(); for (int q = 0; q < 9; q++) { float l = s[0, q] * .2126f + s[1, q] * .7152f + s[2, q] * .0722f; for (int c = 0; c < 3; c++) h[c, q] = Mathf.Lerp(s[c, q], l, grey) * k; } return h;
    }
    static RenderTexture RT(int w, int h, string n) { var t = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = n, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; t.Create(); return t; }
    public RenderTexture DeskLM => md.lm;
    static class I
    {
        static int Id(string s) => Shader.PropertyToID(s);
        public static readonly int LM = Id("_FishLM"), LampLM = Id("_FishLampLM"), RF = Id("_FishRF"), Leaf = Id("_FishLeaf"), ToRoom = Id("_FishToRoom"), LampW = Id("_FishLampW"), SH = Id("_FishSH"), Balls = Id("_FishBalls"), BoxLo = Id("_FishBoxLo"), BoxHi = Id("_FishBoxHi"), ReflAt = Id("_FishReflAt"),
            LeafU = Id("_FishLeafU"), LeafV = Id("_FishLeafV"), LeafT = Id("_FishLeafT"), LeafK = Id("_FishLeafK"), LeafM = Id("_FishLeafM"), Pane = Id("_FishPane"), Panes = Id("_FishPanes"), Bars = Id("_FishBars"), SkyEdge = Id("_FishSkyEdge"), WinDir = Id("_FishWinDir"), Glow = Id("_FishGlow"), Back = Id("_FishBack"), Wind = Id("_FishWind"), W = Id("_W"), HerLeaf = Id("_FishHerLeaf"), Rim = Id("_FishRim"), Edge = Id("_FishEdge"), Gloss = Id("_FishGloss"), Key = Id("_FishKey"), KeyCol = Id("_FishKeyCol"), Top = Id("_FishTop"), TopCut = Id("_FishTopCut"), Wash = Id("_FishWash"), Posts = Id("_FishPosts"), Mat = Id("_FishMat"), SunAt = Id("_FishSunAt"), Cast = Id("_FishCast"), CastAt = Id("_FishCastAt"), CastVP = Id("_CastVP");
        public static readonly int[] L = { Id("_L0"), Id("_L1"), Id("_L2"), Id("_L3"), Id("_L4"), Id("_L5"), Id("_L6"), Id("_L7") };
    }
}
