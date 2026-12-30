using System;
using UnityEngine;

/// <summary>「大黑离场 · 中控」：副屏 480×1920，一整条车里的中控台，和水冷屏的「大黑离场」演同一出戏。两页各自照同一套作息、同一份设置算，不互相通消息；水冷屏放别的画面时它自己照样演。</summary>
public class DaikokuDashPage : Page
{
    const float DriftPx = 3; DaikokuDashView view; readonly DaikokuCar[] cars = new DaikokuCar[DaikokuShow.Names.Length];
    public override string Name => "大黑离场 · 中控";
    public override bool Fits(Panel p) => p == Panel.Side && !PageList.SideWide;
    public override string Thumb => Resources.Thumb("侧屏", Name + ".jpg");
    public override int Cell => 2;
    public override bool OwnBurnIn => true;
    public override bool OwnReadouts => true;   // 温度在表上，时间和占用在音响屏上
    public override bool ShowsHour => true;
    public override void Open(Panel p) { Close(); view = new DaikokuDashView(); }
    public override void Draw(RenderTexture screen)
    {
        if (view == null) return; DaikokuSettings.Tick(); if (!view.Ready) return;   // 还在读：留着 App 涂的黑底
        var s = DaikokuPage.Now(cars, out double seconds); var o = DaikokuSettings.I; view.Draw(screen, s, seconds, o.cpu, o.gpu, Readings.Get("CPULOAD"), Readings.Get("GPULOAD"), Readings.Get("RAMLOAD"), o.drift ? DriftPx : 0);
    }
    public override void Close() { DaikokuSettings.Save(); view?.Dispose(); view = null; }
    public override void Options(PageOptions o)
    {
        var t = DaikokuSettings.I; o.Section("大黑离场 · 中控"); o.Note("跟着水冷屏的「大黑离场」走，发车、作息在那一页里调");
        if (o.Toggle("防烧屏", ref t.drift)) DaikokuSettings.Changed(); o.Note("和水冷屏那一页是同一个开关");
    }
}
