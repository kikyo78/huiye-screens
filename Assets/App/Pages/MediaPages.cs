using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;

/// <summary>Every film and picture in Content/水冷屏 and Content/侧屏 is a page.</summary>
public class MediaPages : PageSource
{
    public override IEnumerable<Page> Pages() => new[] { (Panel.Cooler, "水冷屏/"), (Panel.Side, "侧屏/") }.SelectMany(x =>
        PageList.Files(x.Item2 + "视频", ".mp4", ".webm", ".mov").Select(f => (Page)new VideoPage(x.Item1, f)).Concat(PageList.Files(x.Item2 + "图片", ".png", ".jpg", ".jpeg").Select(f => new PicturePage(x.Item1, f))));
}

public abstract class FilePage : Page
{
    protected readonly Panel panel; protected readonly string file;
    protected FilePage(Panel p, string f) { panel = p; file = f; }
    public override string Name => Path.GetFileNameWithoutExtension(file); public override string Thumb => file; public override string Home => file;
    public override bool Fits(Panel p) => p == panel;
    /// <summary>Nothing to show yet, or a file that cannot be read.</summary>
    protected static void Black(RenderTexture screen) { var a = RenderTexture.active; RenderTexture.active = screen; GL.Clear(false, true, Color.black); RenderTexture.active = a; }
    /// <summary>Fills the screen and cuts what is too much.</summary>
    public static void Fill(Texture t, RenderTexture screen)
    {
        if (screen.width > screen.height * 3 && t.height > t.width * 2) { float q = Mathf.Max((float)screen.width / t.height, (float)screen.height / t.width), w = t.width * q, h = t.height * q; Pen.Begin(screen, screen.width, screen.height); Pen.Picture(t, (screen.width - w) / 2, (screen.height - h) / 2, w, h, -90, w / 2, h / 2); Pen.End(); return; }   // a tall film on a screen that lies on its side (TURZX stores its wide films like that)
        float a = (float)t.width / t.height, b = (float)screen.width / screen.height; var s = a > b ? new Vector2(b / a, 1) : new Vector2(1, a / b); Graphics.Blit(t, screen, s, (Vector2.one - s) / 2);
    }
}

public class VideoPage : FilePage
{
    VideoPlayer v;
    public VideoPage(Panel p, string f) : base(p, f) { }
    public override string Group => "视频"; public override string Thumb { get { var t = file.Replace('\\', '/').Replace("/Content/", "/Content/缩略图/"); return Path.ChangeExtension(t, ".jpg"); } }
    public override void Open(Panel p) { Close(); v = new GameObject("视频 " + Name).AddComponent<VideoPlayer>(); v.source = VideoSource.Url; v.url = file; v.isLooping = true; v.renderMode = VideoRenderMode.APIOnly; v.audioOutputMode = VideoAudioOutputMode.None; v.errorReceived += (_, e) => Debug.LogError(file + ": " + e); v.Play(); }
    public override void Draw(RenderTexture screen) { if (v && v.texture) Fill(v.texture, screen); else Black(screen); }
    public override void Close() { if (v) Object.Destroy(v.gameObject); v = null; }
}

public class PicturePage : FilePage
{
    Texture2D t;
    public PicturePage(Panel p, string f) : base(p, f) { }
    public override string Name => base.Name + "（图）"; public override string Group => "图片";
    public override void Open(Panel p) { Close(); try { var b = File.ReadAllBytes(file); t = new Texture2D(2, 2); t.LoadImage(b); } catch (IOException e) { Debug.LogError(file + ": " + e.Message); } }
    public override void Draw(RenderTexture screen) { if (t) Fill(t, screen); else Black(screen); }
    public override void Close() { if (t) Object.Destroy(t); t = null; }
}
