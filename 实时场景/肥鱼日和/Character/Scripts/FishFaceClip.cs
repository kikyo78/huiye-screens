using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DaFeiYu
{
    /// <summary>
    /// 片段配套的 .face.json（05_动作 导出）：表情轨（按键线性插值）、事件、附加曲线（IK_L 等）。
    /// 解析一次，运行时只做插值，不分配。
    /// </summary>
    public sealed class FishFaceClip
    {
        public string name;
        public float duration, fps = 30;
        public bool loop;
        public readonly List<Channel> channels = new List<Channel>();
        public readonly List<Event> events = new List<Event>();
        public readonly Dictionary<string, Channel> curves = new Dictionary<string, Channel>();
        public sealed class Channel { public string name; public int shape = -2; public float[] t, v; }
        public struct Event { public float time; public string name, target; }

        public static FishFaceClip Parse(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            var c = new FishFaceClip
            {
                name = root.TryGetValue("clip", out var n) ? n as string : "",
                duration = F(root, "duration"), fps = root.ContainsKey("fps") ? F(root, "fps") : 30,
                loop = root.TryGetValue("loop", out var l) && l is bool b && b
            };
            var byName = new Dictionary<string, (List<float> t, List<float> v)>();
            if (root.TryGetValue("keys", out var keys) && keys is List<object> kl)
                foreach (Dictionary<string, object> k in kl)
                {
                    float t = F(k, "time");
                    if (k.TryGetValue("weights", out var w) && w is Dictionary<string, object> wd)
                        foreach (var kv in wd)
                        {
                            if (!byName.TryGetValue(kv.Key, out var ch)) byName[kv.Key] = ch = (new List<float>(), new List<float>());
                            ch.t.Add(t); ch.v.Add(System.Convert.ToSingle(kv.Value, CultureInfo.InvariantCulture));
                        }
                }
            foreach (var kv in byName) c.channels.Add(new Channel { name = kv.Key, t = kv.Value.t.ToArray(), v = kv.Value.v.ToArray() });
            if (root.TryGetValue("events", out var ev) && ev is List<object> el)
                foreach (Dictionary<string, object> e in el)
                    c.events.Add(new Event { time = F(e, "time"), name = e.TryGetValue("name", out var en) ? en as string : "", target = e.TryGetValue("target", out var et) ? et as string : "" });
            if (root.TryGetValue("curves", out var cv) && cv is Dictionary<string, object> cd)
                foreach (var kv in cd)
                    if (kv.Value is List<object> pts)
                    {
                        var t = new float[pts.Count]; var v = new float[pts.Count];
                        for (int i = 0; i < pts.Count; i++) { var p = (Dictionary<string, object>)pts[i]; t[i] = F(p, "time"); v[i] = F(p, "value"); }
                        c.curves[kv.Key] = new Channel { name = kv.Key, t = t, v = v };
                    }
            return c;
        }
        static float F(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v != null ? System.Convert.ToSingle(v, CultureInfo.InvariantCulture) : 0;

        public static float Eval(Channel c, float time)
        {
            var t = c.t; int n = t.Length;
            if (n == 0) return 0;
            if (time <= t[0]) return c.v[0];
            if (time >= t[n - 1]) return c.v[n - 1];
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int m = (lo + hi) >> 1; if (t[m] <= time) lo = m; else hi = m; }
            return Mathf.Lerp(c.v[lo], c.v[hi], (time - t[lo]) / Mathf.Max(1e-6f, t[hi] - t[lo]));
        }
        public float Wrap(float time) => loop && duration > 0 ? Mathf.Repeat(time, duration) : Mathf.Clamp(time, 0, duration);
        public float Curve(string key, float time) => curves.TryGetValue(key, out var c) ? Eval(c, Wrap(time)) : 0;

        /// <summary>把表情轨采样到 values[形态键下标]，has 标出这一帧片段管哪些键。</summary>
        public void Sample(float time, FishFace face, float[] values, bool[] has)
        {
            time = Wrap(time);
            if (from != null && mix < 1)   // 两段交叉淡化：先取上一段，再按 mix 往这一段走；只在一边有的键从（到）0 过渡
            {
                System.Array.Clear(values, 0, values.Length); from.Write(from.Wrap(fromTime), face, values, has, 1 - mix); Write(time, face, values, has, mix); return;
            }
            foreach (var ch in channels)
            {
                if (ch.shape == -2) ch.shape = face.Index(ch.name);
                if (ch.shape < 0 || ch.shape >= values.Length) continue;
                values[ch.shape] = Eval(ch, time); has[ch.shape] = true;
            }
        }

        /// <summary>从哪一段淡过来、停在那段的哪一刻、这一段占多少（1 = 已经淡完）。FishActor 每帧写。</summary>
        [System.NonSerialized] public FishFaceClip from; [System.NonSerialized] public float fromTime, mix = 1;
        void Write(float time, FishFace face, float[] values, bool[] has, float k)
        {
            foreach (var ch in channels)
            {
                if (ch.shape == -2) ch.shape = face.Index(ch.name);
                if (ch.shape < 0 || ch.shape >= values.Length) continue;
                values[ch.shape] += Eval(ch, time) * k; has[ch.shape] = true;
            }
        }

        /// <summary>够用的最小 JSON 解析（对象、数组、数字、字符串、true/false/null）。</summary>
        public static class Json
        {
            public static object Parse(string s) { int i = 0; return Value(s, ref i); }
            static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
            static object Value(string s, ref int i)
            {
                Skip(s, ref i);
                char c = s[i];
                if (c == '{')
                {
                    var d = new Dictionary<string, object>(); i++;
                    for (Skip(s, ref i); s[i] != '}'; Skip(s, ref i))
                    {
                        string k = Str(s, ref i); Skip(s, ref i); i++; d[k] = Value(s, ref i); Skip(s, ref i);
                        if (s[i] == ',') i++;
                    }
                    i++; return d;
                }
                if (c == '[')
                {
                    var l = new List<object>(); i++;
                    for (Skip(s, ref i); s[i] != ']'; Skip(s, ref i)) { l.Add(Value(s, ref i)); Skip(s, ref i); if (s[i] == ',') i++; }
                    i++; return l;
                }
                if (c == '"') return Str(s, ref i);
                if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
                if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
                if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
                int a = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                return double.Parse(s.Substring(a, i - a), CultureInfo.InvariantCulture);
            }
            static string Str(string s, ref int i)
            {
                var b = new System.Text.StringBuilder(); i++;
                while (s[i] != '"')
                {
                    if (s[i] == '\\') { i++; char e = s[i]; b.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'u' ? (char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber) : e); if (e == 'u') i += 4; }
                    else b.Append(s[i]);
                    i++;
                }
                i++; return b.ToString();
            }
        }
    }
}
