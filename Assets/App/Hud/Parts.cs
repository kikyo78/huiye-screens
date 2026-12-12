using System.Collections.Generic;
using System.Linq;

/// <summary>The components one can put on a screen. A new kind: add a line to Kinds and a case to Make.</summary>
public static class Parts
{
    public static readonly (string kind, string name)[] Kinds = { ("大数字", "大数字"), ("并排", "名称 + 数字"), ("刻度", "数字 + 刻度线"), ("曲线", "曲线"), ("圆环", "圆环"), ("时间", "时间"), ("日期", "日期"), ("文字", "文字"), ("线条", "线条") };
    const string Cream = "#f3e6cc", Bold = "Noto Sans SC";
    static Hud.Item Text(string s, float x, float y, float size, string role, string colour = Cream, int align = 0) => new() { role = role, posX = x, posY = y, m_data = new Hud.Data { DataName = "StaticText", Value = s, ValueWithUnit = s }, fontConfig = new Hud.FontConfig { name = role == "name" ? Bold : "theme", isBold = role == "name", size = size, color = colour, plain = true, alignment = new Hud.Align { index = align } } };
    static Hud.Item Value(string n, float x, float y, float size, bool unit, string colour = "theme", int align = 0) => new() { role = "value", posX = x, posY = y, DisplayName = n == "TIME" ? "数据_h:m" : "数据", m_data = new Hud.Data { DataName = n, ShowUnit = unit, Long = unit || n is "DATE" or "DAY" }, fontConfig = new Hud.FontConfig { name = "theme", size = size, color = colour, plain = true, alignment = new Hud.Align { index = align } } };
    static Hud.Item Box(float x, float y, float w, float h, string colour = "theme") => new() { type = "Box", posX = x, posY = y, width = w, height = h, FrontColor = colour };
    public static string Unit(string n) => Readings.Known.TryGetValue(n, out var k) ? (Readings.Fahrenheit && n.EndsWith("TEMP") ? "°F" : k.unit.Trim()) : "";
    /// <summary>Its items around 0,0 (top left corner), about 200 wide: the size for the portrait screen.</summary>
    public static List<Hud.Item> Make(string kind, string data)
    {
        var name = Readings.Name(data); var l = kind switch
        {
            "大数字" => new List<Hud.Item> { Text(name, 0, 20, 23, "name"), Value(data, -2, 112, 118, true) },
            "并排" => new() { Text(name, 0, 22, 22, "name"), Value(data, 200, 23, 33, true, Cream, 2) },
            "刻度" => new() { Box(0, 4, 200, 1.5f, Cream + "8c"), new Hud.Item { type = "GraphStatuBar", role = "bar", posX = 0, posY = 0, width = 200, height = 8, FrontColor = "theme", m_data = new Hud.Data { DataName = data } }, Text(name, 0, 44, 23, "name"), Value(data, -2, 136, 118, true, Cream) },
            "曲线" => new() { Text(name, 0, 20, 22, "name"), Value(data, 200, 21, 30, true, Cream, 2), new Hud.Item { type = "GraphLine", role = "bar", posX = 0, posY = 34, width = 200, height = 62, lineWidth = 2, LineColor = "theme", FillColor = "theme:0.2", maxValue = 100, m_data = new Hud.Data { DataName = data, queueLen = 60 } } },
            "圆环" => new() { new Hud.Item { type = "GraphArchBar", role = "bar", posX = 0, posY = 0, width = 0, diameter = 150, archWidth = 10, startPer = 62.5f, totalAngel = 270, FrontColor = "theme", BackColor = Cream + "33", m_data = new Hud.Data { DataName = data } }, Value(data, 75, 92, 44, true, Cream, 1), Text(name, 75, 142, 20, "name", Cream, 1) },
            "时间" => new() { Value("TIME", -2, 78, 110, false) }, "日期" => new() { Value("DATE", 0, 26, 30, false, Cream), Value("DAY", 150, 26, 30, false, Cream) }, "线条" => new() { Box(0, 0, 200, 4) }, _ => new() { Text("双击改文字", 0, 36, 40, "name") }
        };
        var g = kind is "时间" or "日期" or "文字" or "线条" ? kind : name; foreach (var i in l) i.group = g; return l;
    }
    public static bool HasData(string kind) => kind is not ("时间" or "日期" or "文字" or "线条");
    /// <summary>Puts a component onto a layout; its name gets a number if it is there already.</summary>
    public static List<Hud.Item> Put(Hud h, List<Hud.Item> items, float x, float y, float scale) { var n = items[0].group; int k = 2; while (h.t.items.Any(i => i.group == n)) n = items[0].group + " " + k++; foreach (var i in items) { Scale(i, 0, 0, scale); i.posX += x; i.posY += y; i.group = n; h.t.items.Add(i); } return items; }
    public static void Scale(Hud.Item i, float ox, float oy, float q) { i.posX = ox + (i.posX - ox) * q; i.posY = oy + (i.posY - oy) * q; i.width *= q; i.height *= q; i.fontConfig.size *= q; i.fontConfig.interval *= q; i.diameter *= q; i.archWidth *= q; i.lineWidth *= q; i.radius *= q; if (i.type == "GraphClock") { i.centerX = ox + (i.centerX - ox) * q; i.centerY = oy + (i.centerY - oy) * q; } }
}
