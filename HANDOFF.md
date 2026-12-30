# 辉叶 交接文档

写给第一次接手这个项目的人或 AI。读完这一份，应该能看懂项目、从源码跑起来、放心地改、在真机上测、打包发版。

- 核对日期：2026-12-30，程序版本 0.3.0（内测版）。
- `文件:行号` 大多还是 2026-12-13（0.2.0）那天的，0.3.0 改过的文件会差几行到十几行，对不上时按名字搜。
- 标【作者实测】的是作者在自己电脑上量的，不是保证。标【推论】的是从代码推出来、没在真机上验证过的。
- 路径默认相对仓库根目录。仓库根目录就是 Unity 工程根目录。

目录

- [0. 一页看懂](#0-一页看懂)
- [1. 红线](#1-红线)
- [2. 环境和运行](#2-环境和运行)
- [3. 目录地图](#3-目录地图)
- [4. 架构](#4-架构)
- [5. 水冷屏](#5-水冷屏)
- [6. 副屏](#6-副屏)
- [7. 读数](#7-读数)
- [8. 窗口和设置](#8-窗口和设置)
- [9. 场景包](#9-场景包)
- [10. 扩展](#10-扩展)
- [11. 构建和发布](#11-构建和发布)
- [12. 发布前的真机测试清单](#12-发布前的真机测试清单)
- [13. 踩过的坑](#13-踩过的坑)
- [14. 已知问题和下一步](#14-已知问题和下一步)
- [15. 给接手的 AI 和开发者](#15-给接手的-ai-和开发者)
- [作者](#作者)

---

## 0. 一页看懂

辉叶是一个 Windows 程序，用 Unity 6000.7 做，给两块屏出画面：

| | 水冷屏 | 副屏 |
|---|---|---|
| 设备 | 创氪星系 TRYX 展域 Panorama SE 360 一体式水冷，冷头上 90° 折弯的 AMOLED 屏，2240×1080（设备型号 cm01_se） | TURZX 8.8 寸副屏，USB 1CBE:0088，480×1920，竖放或横放 |
| 怎么连 | 用 KANALI 自带的 adb，在水冷屏里的小 Android 系统上临时跑一个接收端 | WinUSB，直接发 USB 命令 |
| 另一个程序 | KANALI 必须开着 | TURZX 必须先退出 |
| 主要代码 | `Assets/App/Send/CoolerSender.cs`、`Cooler.cs`、`Receiver~/Stream.java` | `Assets/App/Send/SidePanel.cs`，以及 `CoolerSender.cs` 里的 `SideSender` |

每块屏的画面 = 背景 + HUD（文字和数据）。背景可以是实时渲染的场景、视频或图片。程序在显卡上把画面画好，转成 NV12，交给 ffmpeg 编成 H.264，再推给屏幕。场景有两种：场景包（`.huiye`）是几层预先渲染好的图片，每帧一次全屏绘制，按当前时间混合光线，不放实时 3D 模型；文件夹场景（0.3.0 起）带着自己的程序和模型，见 9.3。

![真机上的水冷屏](docs/real.gif)

**现状**

- 0.3.0 内测版，只有 Windows 64 位。两块屏都在作者的真机上跑通了。
- 更新记录：
  - 0.1（2026-12-12）第一次公开。
  - 0.1.1（2026-12-12）KANALI 装在哪个文件夹都能找到，先开辉叶、后开 KANALI 时温度会自己接上，不用重开。
  - 0.2.0（0.1.1 之后的内部测试版都没公开，改动合在这一版里）：
    - 天气：默认关，在设置里打开才联网；按 IP 或填的城市查 Open-Meteo（7.3）。新组件“天气 · 今天”，天气的几项数据能放进任意组件；雨林图书馆的副屏多了“天气”“天气大字”“极简”三套 HUD。
    - 场景跟着天气：水冷屏的窗户下雨时淋湿，光线变暗；副屏毛玻璃自动加雨水滤镜；墙里的植物、窗外的雨林和副屏毛玻璃后面的叶子按风速、阵风摆。
    - 雨林图书馆的水冷屏加了浮尘（在阳光里闪，灯亮时灯下也看得见）、咖啡机的蒸汽、夜里窗外的萤火虫，由程序每帧现算（`Layers.hlsl` 的 `Air()`），Blender 只多出两张形状图（`Blender~/air_maps.py`），做法见 `做场景包.md` 4.5。
    - 新场景“匣中雨林”（只有水冷屏，9.2）。
    - 场景包格式 2：多套太阳、1.5 这样的小数像素块、台灯层 K。scene.json 另外多了 `dither`、`nightSun`、`nightDay`，`values` 里多了 `_Haze`（屋里的雾）、`_SideRain`，`_Air` 的第 4 个数管窗上的雨（9.1）。
    - 窗口：光线的“时间”多了“循环”；场景选项多了“风、雨和雾气”一栏；背景可以往右栏加自己的选项（`Page.Options`，10.1）；界面文字整体缩短。
  - 0.3.0：
    - 三个新场景：M_Xmas、肥鱼日和、大黑离场。它们是文件夹场景，不编进主程序，放进 `Content/实时场景/` 就能用（9.3）。
    - 关窗口后收到屏幕右下角（`Tray.cs`）。再打开一次 exe，只会把已经开着的窗口叫出来。
    - 背景可以在窗口里删：图片和视频直接删，场景进回收站（`App.Remove`、`Bin.cs`）。
    - 每个场景各记各的排版，图片和视频共用一套（`Settings.ScreenSet.readouts`）。
    - 崩溃后可以自动重新打开，默认关（`Guard.cs`、`看护/看护.ps1`）。
    - 右栏的“光线”和“下雨”按背景自己说的来：`Page.ShowsHour`、`Page.ShowsRain`。
    - 修正：开机启动的 `.url` 改成 UTF-16，中文 Windows 上才有效；显卡读数断开后会重新找显卡，读不到时显示 `--`；换推流线路时等显卡读完画面再放贴图。
- 公开仓库：https://github.com/kikyo78/huiye-screens
- 发布页：https://github.com/kikyo78/huiye-screens/releases/latest 。0.3.0 的 tag 是 `v0.3.0`，附件 `huiye-0.3.0-windows-x64.zip`，约 490 MB，大头是三个文件夹场景。上一版是 `v0.2.0`。
- 【作者实测，2026-12-12，作者的电脑：Windows 11 Pro、RTX 5070 Ti。测的是 0.2.0 之前的版本】
  - 水冷屏约 30 帧，延迟约 0.2 秒；副屏约 30 帧，延迟约 0.1 秒
  - 辉叶约占 0.5% CPU，ffmpeg 约 0.3%；GPU 3D 约 1.6–2%，NVENC 约 5–7%；内存约 480–590 MB
  - 水冷屏自己的 CPU：不推流时 36%，推流时约 39%
  - 10 分钟测试里 CPU 50–56 °C，风扇数据每 1 秒以内更新一次；连续跑了 3200 多秒没出问题

**最重要的 6 条**

1. 水冷屏：KANALI 一直开着。不 root，不刷固件，不停水冷屏上的 `com.baiyi.homeui.tkcfanhomeui`。屏幕旁边的小风扇靠它们调。
2. 水冷屏的自动停止规则不能删、不能放宽：小风扇设定或 CPU 温度超过 6 秒没更新、CPU ≥ 80 °C，马上停止推送；停下后降到 72 °C 及以下才恢复（见 1.2）。
3. 副屏：只发代码里已有的 8 个命令（10、15、102、111、112、121、122、123）。11、12、13、125 永远不发。
4. 改了推流相关的代码（`Assets/App/Send/`、`Receiver~/`、`Assets/App/Readings/CoolerReadings.cs`），先用 `Tools~/cooler_watch.py` 在真机上跑一遍。
5. KANALI、TURZX 的视频、主题、图片、字体不进仓库，也不进发布包。
6. 显卡占用压到最低：能用分层图片做的场景就用分层图片加一次全屏绘制，不放实时模型和灯光；要放会动的模型，做成文件夹场景，不动的部分照样预先渲染（9.3、第 15 节）。

---

## 1. 红线

这一节讲怎么不伤到设备。动推流代码之前必须读完。

### 1.1 KANALI 为什么必须开着

水冷屏里是一台小 Android 电脑。上面的应用 `com.baiyi.homeui.tkcfanhomeui` 按 KANALI 发来的 CPU 温度调屏幕旁边的小风扇（`CoolerSender.cs:10` 的注释；作者的经验）。KANALI 一关，小风扇就收不到新的设定。

辉叶还用着 KANALI 的两样东西：

- adb：KANALI 文件夹里的 `bin\adb.exe`。KANALI 文件夹按这个顺序找（`Cooler.Kanali`，`Cooler.cs`）：settings.json 里的 `adb`（填 KANALI 的文件夹、`KANALI.exe` 或 `adb.exe` 都行）→ 正在运行的 `KANALI.exe` 所在的文件夹（用 `QueryFullProcessImageNameW` 读，KANALI 以管理员身份运行也读得到）→ 默认的 `C:\Program Files\KANALI`。找不到时每 10 秒重找一次；找到的位置会写进 `Player.log`（`KANALI: …`）。
- CPU 温度：唯一来源是 KANALI 发给水冷屏的数据，辉叶从水冷屏的日志里读（`CoolerReadings.cs:8`）。没有水冷屏或者没开 KANALI，就没有 CPU 温度。

所以：

- 不要 root 水冷屏，不要刷固件，不要停止或卸载 `com.baiyi.homeui.tkcfanhomeui`。
- 水冷屏装不了应用。接收端用 `app_process` 临时运行，不装 APK，也不停任何别的进程（`Stream.java:14`）。
- 辉叶对水冷屏执行的全部 adb 命令列在 5.2。加新 adb 命令之前，先确认它不会碰到上面那个应用。
- 结束接收端用的是 `pkill -f rainforest_strea[m]`（`CoolerSender.cs:31, 51`）。方括号让这条正则匹配不到执行它的 shell 自己的命令行。不要改成更宽的匹配。

### 1.2 自动停止推送的规则

| 条件 | 程序做什么 | 窗口里显示 | 代码 |
|---|---|---|---|
| 找不到 KANALI 的 adb.exe | 不连接 | 先打开 KANALI | `CoolerSender.cs:17` |
| 超过 15 秒没收到风扇数据，或者从没收到过（年龄记为 999） | 不连接 | 收不到水冷屏数据：打开 KANALI，检查连线 | `CoolerSender.cs:17`，`CoolerReadings.cs:12-14` |
| 从没收到过风扇数据（`Danger` 里的后备检查） | 不开始。`Missing` 先查，999 > 15 已经被上一行拦下，所以这行文字实际看不到【推论】 | 正在等水冷屏的风扇数据 | `CoolerSender.cs:20`，`Sender.cs:38` |
| 小风扇设定超过 6 秒没更新 | 马上停 | 小风扇数据断了，已停止推送 | `CoolerSender.cs:15`（`Silent = 6`），`:20` |
| CPU 温度超过 6 秒没来，或者没有数值 | 马上停 | 读不到 CPU 温度，已停止推送 | `CoolerSender.cs:20` |
| CPU ≥ 80 °C | 马上停。之后只要高于 72 °C 就一直不恢复，降到 72 °C 及以下才继续 | CPU 太热，已停止推送 | `CoolerSender.cs:15`（`Hot = 80`），`:21`（`Hot - 8`） |
| 水冷屏 3 秒没回报已显示的帧（刚开始宽限 8 秒） | 断开 | 水冷屏没有显示画面 | `CoolerSender.cs:44` |

- 每次连接前先查 `Missing`（前两行），再查 `Danger`（其余的温度和风扇规则），有原因就等，每 500 ms 再查（`Sender.cs:38`）。推流中每 50 ms 再查一次 `Danger`，加上最后一行的画面检查（`CoolerSender.cs:44`）；`Missing` 推流中不再查，风扇断了由 6 秒那条拦住。
- 停下后，`finally` 里会清理接收端和端口转发（`CoolerSender.cs:48-52`），水冷屏回到原来的画面。条件恢复正常以后，程序自己重新连接（`Sender.cs:38-40`）。
- 风扇和 CPU 温度这份数据不走普通的读数表，由 `CoolerReadings` 用 `Interlocked` 单独提供给推流线程（`CoolerReadings.cs:11-14, 35-36`）。
- 水冷屏这一端也有保险：接收端 3 秒没有新画面、PC 断开、超过时间限制时会自己退出，原来的画面随之回来（`Stream.java:15, 24, 51`）。
- 副屏没有温度保护：`SideSender` 没有重写 `Danger`（`CoolerSender.cs:59-79`）。它是单独的 USB 屏，和散热没有关系。

### 1.3 副屏的命令

| 命令号 | 能不能发 | 说明 |
|---|---|---|
| 10、15、102、111、112、121、122、123 | 在用 | 每个的用途见 6.3 |
| 11 | 永远不发 | 重启屏（`SidePanel.cs:12`） |
| 12 | 永远不发 | 停机（`SidePanel.cs:12`） |
| 13、125 | 永远不发 | 作者的经验里列为不能发。代码里没有写它们是做什么的，不要去试 |

- 代码的原则写在 `SidePanel.cs:11-12`：只用显示画面需要的命令，不在屏上存任何东西，不改屏的设置。
- 发命令的方法 `Ask` 是私有的，只在 `SidePanel.cs:50, 72-73, 78, 80` 被调用。要加命令，先读 [phstudy/turing-smart-screen-cli](https://github.com/phstudy/turing-smart-screen-cli) 弄清它是什么，并且不能是上表里禁止的那几个。

### 1.4 改完推流代码，用 cooler_watch.py 测

`Tools~/cooler_watch.py` 不依赖辉叶自己的判断，它另开一条路，直接用 KANALI 的 adb 盯着水冷屏。

什么时候要跑：

- 改了 `Assets/App/Send/` 里任何文件、`Receiver~/Stream.java`、`Assets/App/Readings/CoolerReadings.cs`
- 每次发版之前

测试前先确认 Unity 编辑器没开着，或者 Preferences > External Tools 里的 Kill external ADB instances 和 Kill ADB server on exit 都已关掉（见第 13 节），否则 Unity 会结束 KANALI 的 adb，测试中途断线。

需要：Python 3.8 或更新（脚本用了 `:=`），只用标准库；KANALI 不在默认目录时，先把环境变量 `KANALI` 设成它的文件夹；`-keep` 模式还要 PowerShell。先关掉已经开着的辉叶：同时只能开一个，第二个会把第一个的窗口叫出来，然后自己退出（`Tray.OnlyOne`）。

发版前测的时候，把路径换成从 zip 解压出来的那份 `辉叶.exe`（见 11.4 和第 12 节），不要运行 `Build/` 里那份。

```powershell
# 在仓库根目录运行。推水冷屏 600 秒，图片存到 Build/watch（Build/ 已被 .gitignore 排除）
python -X utf8 Tools~/cooler_watch.py "Build/辉叶 0.3.0/辉叶.exe" 600 Build/watch

# 同时推副屏：多出来的参数原样交给辉叶（加 -keep 时不传）
python -X utf8 Tools~/cooler_watch.py "Build/辉叶 0.3.0/辉叶.exe" 600 Build/watch -sendside 600

# 像用户那样启动（推不推由窗口里的开关决定），跑完一切正常就让辉叶继续开着
python -X utf8 Tools~/cooler_watch.py "Build/辉叶 0.3.0/辉叶.exe" 3600 Build/watch -keep
```

它做的事（`cooler_watch.py:1-52`）：

- 开始前先查一次。风扇设定、CPU 温度、风扇应用的 PID 有问题（下面那几条），或者 CPU 已经 ≥ 75 °C，就不开始（`:21-23`）。
- 不加 `-keep` 时，用 `辉叶.exe -send <秒数> …` 启动程序，盯“秒数 + 25 秒”。加 `-keep` 时用 PowerShell 的 `Start-Process` 启动，盯“秒数”，多出来的参数（比如 `-sendside`）不会交给辉叶（`:6-8, 24, 26`）。
- 每 3 秒问一次水冷屏：设备时间、最近 800 行 logcat 里的 `setFanSpeed---` 和 CPU 温度、风扇应用的 PID、`rainforest_stream` 的 PID（`:16-19`）。
- 出现下面任何一种情况就杀掉辉叶、中断测试（`:21, 28-35, 43`）：
  - 风扇超过 6 秒没设定
  - 没有 CPU 温度，或者超过 6 秒没更新
  - CPU ≥ 80 °C
  - 风扇应用的 PID 变了或者没了
  - 连续 3 次问不到水冷屏
  - 辉叶自己退出了
- 同时打印辉叶 `推送记录.txt` 里新增的行（`:36-38`）。
- 用 `screencap` 截水冷屏，存成 `dev_before / start / middle / late / after.png`（`:20, 24, 39, 50`）。
- 结束后检查接收端进程、`/data/local/tmp`、adb 端口转发有没有清干净。中断过的话自己再 `pkill` 和 `rm -rf` 一次（`:45-49`）。
- 最后一行是 `RESULT …`：`finished` 表示跑完，`cut: <原因>` 表示中断过。
- 查辉叶是否还活着：`-keep` 时用 `OpenProcess` 和 `GetExitCodeProcess`（`:9-12`），不加时用 Python 自己的 `Popen.poll()`，都没用 tasklist，原因见第 13 节。

注意：

- 跑的时候不要打开 Unity 编辑器。编辑器会重启 adb server，脚本连续 3 次问不到水冷屏就会中断（`:28-31`）。
- 脚本把年份写死成 `2026-`（`:17-18`），跨年的时候算错，见第 14 节。

### 1.5 AMOLED 防烧屏

水冷屏是 AMOLED，固定不动的亮像素会烧屏。现在的措施：

- HUD 缓慢漂移：只对水冷屏生效，±12 像素，x 和 y 的周期大约 30 分钟和 48 分钟；像素风格下按像素块的整数倍移动（`App.cs:93-95`）。
- 设置里的“防烧屏”：每小时轮换最近用过的两个背景，只在“不切换”模式下生效（`App.cs:80`）。
- 设置里的“空闲后熄屏”：按 Windows 最后一次键鼠输入计时。熄屏时两块屏画黑，帧率降到 4；推流不断，发出去的是黑画面（`App.cs:74-82`）。
- 纯黑像素保持纯黑，在 AMOLED 上就是不亮。例外【推论，按调色表数据算的】：开了限色调色板的风格（比如“像素”）里，最黑的颜色是 #04070C，那些像素会微微亮。

新做场景和 HUD 时，水冷屏上避免大块长期不动的亮色。

### 1.6 紧急情况

- 窗口里按“停止”，或者“设置 → 退出程序”。水冷屏会回到原来的画面；副屏会收到结束命令（123、111），停止播放。
- 辉叶卡死时直接在任务管理器里结束它。它启动的 adb 命令进程和 ffmpeg 会跟着结束（adb server 除外，见 4.5），水冷屏上的接收端 3 秒后自己退出。
- 想手动清掉水冷屏上的接收端（只插着水冷屏这一台 adb 设备时），在 PowerShell 里执行和程序一样的清理命令：

```powershell
Set-Location "C:\Program Files\KANALI"   # 装在别处就换成那个文件夹。 adb 需要的文件在 KANALI 的主文件夹里（Cooler.cs:12）
.\bin\adb.exe shell "pkill -f rainforest_strea[m]; rm -rf /data/local/tmp/rainforest"
```

---

## 2. 环境和运行

### 2.1 用发布包

1. 从发布页下载 `huiye-0.3.0-windows-x64.zip`，解压到一个普通文件夹，比如 `D:\辉叶 0.3.0`。程序会往自己的文件夹里写东西（添加的视频图片、“我的模板”、解包的场景包、新装的文件夹场景），所以文件夹要可写。不要放进 `C:\Program Files`，那里写不进去。
2. 装 ffmpeg：`winget install Gyan.FFmpeg`，或者把 `ffmpeg.exe` 放到 `辉叶.exe` 旁边。装完重开辉叶。
3. 水冷屏：KANALI 开着（装在哪个文件夹都行，找法见 1.1 的“adb”一条）。
4. 副屏：先退出 TURZX，两个程序不能同时用这块屏。退出 TURZX 后副屏不亮，就重新插一下它的 USB。
5. 运行 `辉叶.exe`，在“屏幕”页上方选“水冷屏”或“副屏”，按右上角的“应用到水冷屏 / 应用到副屏”。出现绿点和“正在水冷屏上显示”就是在显示了。按“停止”，水冷屏回到原来的画面。

### 2.2 从源码运行

| 需要 | 版本 | 用来 |
|---|---|---|
| Unity | 6000.7.0f1（`ProjectSettings/ProjectVersion.txt:1`） | 运行、打包、做场景包 |
| ffmpeg | 要支持 `-stats_mux_pre`（`Encoder.cs:23`），旧版没有这个参数；N 卡要带 `h264_nvenc` | 推流 |
| KANALI | 装在哪都行（找法见 1.1） | 水冷屏、CPU 温度 |
| Python | 3.8 或更新 | `Tools~/` 里的脚本 |
| Blender | 5.x，最好是 NVIDIA RTX 显卡（OptiX）；别的显卡上 Cycles 会退回 CPU，很慢 | 重新渲染场景图层，可选 |
| Git Bash、JDK 17+、Android 的 `android.jar` 和 `d8.jar` | 见 11.3 | 重新编译接收端，可选 |

步骤：

1. `git clone https://github.com/kikyo78/huiye-screens.git`
2. Unity Hub → Add → 选仓库根目录，用 6000.7.0f1 打开。第一次打开要导入很久，会生成 `Library/`。
3. 先打开 `Assets/App/Main.unity`，再按 Play。直接按 Play 进的是空场景。`Main.unity` 丢了或坏了，用菜单 `雨林图书馆/做启动场景` 重新生成（`Build.cs:11`）。

编辑器里和成品的区别：

- `Content` 文件夹是 `Assets/StreamingAssets/Content`（`Page.cs:48`）。窗口里添加的视频图片和“我的模板”会落进被 .gitignore 排除的文件夹（`.gitignore:12-22`），不会被误提交。
- 编辑器和成品用同一个 persistentDataPath（公司 Huiye、产品名 辉叶），所以设置、HUD 工作副本、推送记录是共用的（`Settings.cs:22`，`ProjectSettings/ProjectSettings.asset:16-17`）。
- 收到右下角、崩溃后重新打开、文件夹场景都只在成品里生效。编辑器里不拦截退出（`Window.Quit`），也不读 `Content/实时场景/`。
- 同一时间只能有一个辉叶推水冷屏，编辑器和成品之间也一样（互斥体，见 4.6）。副屏没有这样的锁，不要同时从编辑器和成品推副屏。
- 打开 Unity 编辑器会重启 adb server。如果这时成品正在推水冷屏，推流会断一下再自己连上（【作者实测】，重连逻辑见 5.6）。
- ffmpeg 最省事的是放在 PATH 里。装完 ffmpeg 要重启 Unity，它启动时拿到的 PATH 里还没有。

Unity 菜单都在“雨林图书馆”下：

| 菜单 | 做什么 | 代码 |
|---|---|---|
| 做启动场景 | 新建 `Assets/App/Main.unity`（一个物体“程序”，挂 `App` 和 `Window`），设为唯一的打包场景 | `Build.cs:11` |
| 打包程序 | 打包到 `Build/辉叶 <版本>/辉叶.exe`（版本号是 `Window.Version`），见 11.2 | `Build.cs:12-18` |
| 做场景包… | 见第 9 节和 `做场景包.md` | `MakeScenePack.cs:13` |
| 导入调色表（所有场景共用） | 需要没公开的 `Blender~/out/`，新克隆的仓库里用不了，也用不着 | `MakeScenePack.cs:60` |

命令行参数（测试用，`App.cs:27`）：

- `-send 600`：启动后推水冷屏 600 秒，到时间自己停，不改窗口里保存的开关
- `-sendside 600`：副屏同理

### 2.3 第一次运行是什么样

- 窗口默认 1440×900，可以调大小，按系统 DPI 缩放（`Build.cs:14`，`Window.cs:70`）。左侧导航是“屏幕 / 状态 / 设置”（`Window.cs:75`）。
- 默认背景和 HUD（`Settings.cs:17`）：
  - 水冷屏：背景“雨林图书馆 · 像素”，HUD“三项 · 左下”
  - 副屏：背景“雨林图书馆 · 像素”，HUD“雨林图书馆 · 大字”
- 不按“应用到…”就什么都不发，`send`、`sendSide` 默认是 false（`Settings.cs:20`）。中间只是预览，预览上方一行写着当前状态（`WindowDesk.cs:36`），比如：
  - 只是预览，点右上角“应用到水冷屏”才会上屏
  - 先打开 KANALI。照样可以布置，连上再应用
- 按下“应用到…”以后：显示“正在连接水冷屏”，连上后出现绿点和“正在水冷屏上显示”，预览上方显示“每秒 N 帧，延迟 X 秒”（`WindowDesk.cs:28-36`）。开关会保存，下次启动自动继续（`App.cs:27`）。
- “状态”页显示各项读数。底部一行说明水冷屏数据有没有到（`WindowOptions.cs:132`）。
- “设置”里的“天气”默认关着，这时辉叶不上网（程序里只有 `WeatherReadings` 连外网；推水冷屏的 TCP 只连本机 127.0.0.1，见 4.4），天气的数显示 `--`（`Settings.cs:21`，见 7.3）。
- 第一次运行会在 `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\` 下生成 `settings.json` 等文件，见 4.7。

---

## 3. 目录地图

### 3.1 仓库里有的

| 路径 | 是什么 |
|---|---|
| `README.md` | 对外介绍 |
| `HANDOFF.md` | 本文件 |
| `做场景包.md` | 做场景包的说明 |
| `许可.md`、`LICENSE` | 代码和两个场景包是 GPL-3.0，加两条附加许可（和 Unity 引擎结合；和三个文件夹场景的非 GPL 素材一起分发）；三个文件夹场景的素材是 CC 协议，其中肥鱼日和不能商用（9.3）；字体是 OFL；副屏协议参考的 MIT 声明 |
| `docs/` | README 用的图：logo、真机动图、截图 |
| `Assets/App/` | 程序本体：`App.cs`（主循环）、`Page.cs`（背景的基类）、`Settings.cs`、`LivePacks.cs`（文件夹场景，9.3）、`Guard.cs`（崩溃后重新打开）、`Huiye.asmdef`（主程序编成 `Huiye.dll`，文件夹场景引用的就是它；`Assets/Layers/` 用 `Huiye.asmref` 并进来）。`Main.unity` 是启动场景，只有一个物体“程序”，挂 `App` 和 `Window` |
| `Assets/App/Editor/Build.cs` | 菜单“做启动场景”“打包程序” |
| `Assets/App/Hud/` | `Hud.cs`：theme.json 格式、绘制、找模板。`Parts.cs`：10 种组件（0.2.0 加了“天气 · 今天”） |
| `Assets/App/Pages/MediaPages.cs` | 视频和图片背景。新写的 Page 也放这个文件夹 |
| `Assets/App/Readings/` | 数据来源：`Readings.cs`、`CoolerReadings.cs`、`WindowsReadings.cs`（里面还有 `NvidiaReadings`）、`WeatherReadings.cs`（天气，7.3） |
| `Assets/App/Send/` | 推流：`Sender.cs`、`CoolerSender.cs`（含 `SideSender`）、`Encoder.cs`、`Cooler.cs`（adb）、`SidePanel.cs`（WinUSB）、`Child.cs`（Job Object） |
| `Assets/App/Text/` | `Pen.cs`（立即模式绘图）、`Fonts.cs`（直接读字体文件）、`TextLayer.cs`（带辉光的文字层）、`Flat.shader`（7 个 pass：文字、图片、模糊、叠加、圆角、镜像/滤镜/旋转、NV12） |
| `Assets/App/Window/` | 窗口，4 个 partial 文件：`Window.cs`、`WindowDesk.cs`（屏幕页中间和顶栏）、`WindowLibrary.cs`（左栏）、`WindowOptions.cs`（右栏、状态页、设置页）。`Tray.cs` 是右下角的图标和“只开一个”，`Bin.cs` 把文件送进回收站。`icon.png` 是程序图标，`Resources/logo.png` 是窗口左上角的标志 |
| `Assets/Layers/` | 分层场景：`ScenePage.cs`（读包、解包、渲染）、`Hours.cs`（一天里的光线表）、`Wall.cs`（植物墙灯）、`Monitors.cs`（画面里三台小电脑的内容）、`Layers.shader`（pass 0 房间，pass 1 毛玻璃）、`Layers.hlsl`（场景包自带 shader 要 include 的公共部分：多套太阳、叶子摆动、浮尘蒸汽萤火虫、雾、窗上的雨、调色）、`Resources/Common/`（`Look.asset` 胶片调色表、`Palette.asset` 限色调色板，所有场景共用）、`Resources/CellUp.shader`（像素块不是整数时，把一格一像素的小图摊到屏幕上，见 9.1） |
| `Assets/Layers/Editor/` | `MakeScenePack.cs`（做场景包、导入调色表），`LayerShot.cs`（出预览图、测每帧耗时，没有菜单入口） |
| `Assets/StreamingAssets/Content/` | 运行时内容，成品里是 `辉叶_Data/StreamingAssets/Content`。仓库里有：`HUD/水冷屏/`（8 套布局）、`HUD/侧屏/`（M_Xmas 的 2 套）、`主题风格.json`、`场景/雨林图书馆/`、`场景/匣中雨林/`（两个做好的场景包）、`字体/开源/`（OFL 字体，许可证原文在 `授权/`）。`场景/雨林图书馆/HUD/侧屏/` 里有副屏的 6 套布局，和源文件夹 `Scenes~/雨林图书馆/HUD/侧屏/` 一致。发布包里还有 `实时场景/`，仓库里没有 |
| `Assets/StreamingAssets/看护/看护.ps1` | 崩溃后重新打开辉叶的脚本，只在设置里打开“崩溃后重新打开”时运行 |
| `实时场景/` | 三个文件夹场景的代码、授权说明和做法。放在仓库根目录，Unity 不会导入它：放进 `Assets/` 会编进主程序，同名的文件夹场景就装不上了 |
| `Assets/StreamingAssets/接收端/stream.jar` | 推到水冷屏上的接收端。程序用的是这一份（`App.cs:26`） |
| `Assets/Settings/`、`Assets/InputSystem_Actions.inputactions` | Unity URP 模板带来的。`ProjectSettings/QualitySettings.asset:51, 105` 引用了 `Assets/Settings/` 里的 `Mobile_RPAsset` 和 `PC_RPAsset`，`ProjectSettings/GraphicsSettings.asset:75` 引用了 `UniversalRenderPipelineGlobalSettings`，不要删 |
| `Packages/`、`ProjectSettings/` | Unity 工程设置 |
| `Scenes~/雨林图书馆/` | 场景包的源文件：`scene.json`，`水冷屏/`、`副屏竖放/`、`副屏横放/` 三组 16 位 PNG 图层（`水冷屏/` 里还有浮尘用的 `depth.png`、`sunmap.png`，这两张是 8 位），`HUD/侧屏/` 六套布局（大字、横排、监控、天气、天气大字、极简）。名字以 `~` 结尾的文件夹 Unity 不会导入 |
| `Scenes~/匣中雨林/` | 匣中雨林的源文件：`scene.json` 和 `水冷屏/`（4 套阳光 `*_S0`～`*_S3`、台灯层 `*_K`、`depth.png`、`sunmap0`～`sunmap3.png`、`air.json`、`layout.json`）。没有副屏的图层 |
| `Blender~/room_layers.py` | 渲染水冷屏的图层。需要没公开的 `library.blend` 和它旁边的几个 json/bin 文件。可选参数能出多套太阳、单独的台灯层 K（文件开头的注释） |
| `Blender~/air_maps.py` | 出浮尘、雾、窗上的雨要用的形状图 `depth.png`、`sunmap*.png` 和 `air.json`，只算形状不打光。同样要 `library.blend` |
| `Blender~/glass_leaves.py` | 渲染副屏的毛玻璃和叶子，程序化生成，不需要 .blend，可以直接跑 |
| `Blender~/export_unity.py` | 给旧版实时 3D 用的；它也写出 `lut.bytes`，“导入调色表”要用 |
| `Blender~/palette.py` | 生成限色调色板表，输入 `palette.js` 不在仓库里 |
| `Blender~/logo/` | logo 候选图 `logo_b.png` 和生成用的提示词 `prompt.txt` |
| `Tools~/cooler_watch.py` | 真机测试时独立盯着水冷屏，见 1.4 |
| `Tools~/make_release.py` | 把打包好的程序打成发布用的 zip，见 11.4 |
| `Tools~/make_huds.py` | 生成 `Content/HUD/水冷屏/` 的 6 套和 `Scenes~/雨林图书馆/HUD/侧屏/` 里大字、监控、横排 3 套布局（天气、天气大字、极简三套不是它生成的） |
| `Tools~/import_media.py`、`nrbf.py`、`known_colours.json` | 从本机装好的 KANALI、TURZX 里导入素材，结果只能本机用。`.turtheme` 用 `nrbf.py` 当纯数据解析，不执行文件里的东西 |
| `Tools~/thumbs.py` | 给视频生成缩略图，写进 `Content/缩略图/`。需要 PATH 里有 ffmpeg |
| `Receiver~/Stream.java`、`build.sh` | 水冷屏接收端的源码和编译脚本 |

本机生成、不进仓库的：`Library/`、`Temp/`、`Logs/`、`UserSettings/`、`obj/`、`Build/`、`*.csproj`、`*.sln`、`*.slnx`（`.gitignore:1-10`）。

### 3.2 故意不放进仓库的（作者本机还有）

| 什么 | 为什么 | `.gitignore` |
|---|---|---|
| `Content/水冷屏/`、`Content/侧屏/`、`Content/图标/KANALI/`、`Content/字体/导入/`、`Content/缩略图/` | KANALI、TURZX 的素材，不是我们的，只能本机自己用 | `:12-17` |
| `Content/HUD/*/我的模板*/` | 用户自己存的模板，可能带着 TURZX 主题的图片 | `:20-21` |
| `Content/实时场景/` | 三个文件夹场景的成品，肥鱼日和的 `场景.bundle` 约 293 MB，超过 GitHub 的 100 MB 限制，只放在发布包里 | `:18-19` |
| `Content/**/*.meta` | Unity 给 Content 生成的 meta 文件 | `:22` |
| `Blender~/**/tmp/`、`Scenes~/**/tmp/`、`Blender~/out/`、`Blender~/out_full/` | 渲染的中间结果，可以重新生成 | `:24-28` |
| `Assets/Library3D/` | 旧版实时 3D 图书馆原型，已被分层图片替代；网格远超 GitHub 的 100 MB 限制 | `:30-32` |
| `Assets/TutorialInfo/`、`Assets/Readme.asset`、`Assets/Scenes/`（SampleScene） | Unity 模板留下的，没用 | `:38-44` |
| `Blender~/codex/`、`Blender~/side/`、`side_wall.py`、`side_things.py` | 副屏的旧做法，现在的流程不用 | `:45-48` |
| `Blender~/logo/logo_a.png`、`logo_c.png`、`logo_d.png` | 没选中的 logo 草稿 | `:49-51` |
| `Receiver~/stream.jar` | `build.sh` 的输出，程序用的是 `Assets/StreamingAssets/接收端/stream.jar` | `:52-53` |
| `Content/字体/开源/NotoSansCJK-Regular-1.otf` | 没用到，Apache 许可，Noto Sans SC 已经覆盖了同样的字 | `:54-55` |
| `Scenes~/匣中雨林/检查图/`、`检查图_正式/` | 做匣中雨林时出的检查图，很大，重新打包用不着 | `:57-59` |

作者本机的 `Content` 里有上面这些厂商素材，所以本机打包出来的 `Build/辉叶 <版本>/` 里也有。不要直接分享 `Build/` 里的文件夹，发布一律用 `Tools~/make_release.py` 打出来的 zip。

---

## 4. 架构

### 4.1 主要的类

| 类 | 文件 | 职责 |
|---|---|---|
| `App` | `Assets/App/App.cs` | 主 MonoBehaviour。两个 `Output`（水冷屏、副屏），每个有背景页、右半面、HUD、屏幕设置。每帧绘制，每秒检查一次（空闲、自动切换、防烧屏），窗口回到前台时重新扫描文件。目标 30 帧 |
| `Window`（4 个 partial 文件） | `Assets/App/Window/Window*.cs` | 整个窗口用 `Pen` 自己画，不用 Unity UI。有变化时当帧重画，另外在前台每 0.1 秒、在后台每 1 秒重画一次；拖动时帧率临时升到 60（`Window.cs:62-65`） |
| `Page`、`PageSource`、`PageOptions`、`PageList` | `Assets/App/Page.cs` | 背景的抽象。用反射找出所有有无参构造函数的子类，主程序和引用了 `Huiye` 的文件夹场景里都找（`PageList.Make`）。`PageOptions` 是背景往右栏加自己选项用的接口（10.1） |
| `MediaPages`、`VideoPage`、`PicturePage`、`FilePage` | `Assets/App/Pages/MediaPages.cs` | 视频（Unity `VideoPlayer`，循环，静音）和图片 |
| `ScenePage`、`ScenePacks`、`SceneInfo` | `Assets/Layers/ScenePage.cs` | 场景包：读取、解包、渲染（AssetBundle 加一次全屏 `Graphics.Blit`；像素块是 1.5 这样的小数时多一次 `CellUp`）。同一个包同时开在两块屏上时只加载一次 |
| `Hours`、`Wall`、`Monitors` | `Assets/Layers/*.cs` | 一天中各时刻的光线表（另有 `Hours.Loop`：一整天在几分钟里转一圈）、植物墙灯光、画面里三台小电脑的内容 |
| `Hud`、`Parts` | `Assets/App/Hud/*.cs` | HUD 的数据格式（theme.json）、绘制、找模板；组件工厂 |
| `Pen`、`Fonts`、`FontFile`、`TextLayer` | `Assets/App/Text/*.cs` | 立即模式绘图（GL）；直接从字体文件读字形（SDF）；带辉光的文字层，内容变了才重画 |
| `Readings`、`ReadingSource`、`CoolerReadings`、`WindowsReadings`、`NvidiaReadings`、`WeatherReadings` | `Assets/App/Readings/*.cs` | 数据来源，见第 7 节 |
| `Sender`、`CoolerSender`、`SideSender` | `Assets/App/Send/Sender.cs`、`CoolerSender.cs` | 每块屏一个后台线程：连接、监视、清理、重连 |
| `Encoder` | `Assets/App/Send/Encoder.cs` | RenderTexture → NV12 → ffmpeg → 一帧一帧的 H.264 |
| `Cooler` | `Assets/App/Send/Cooler.cs` | 调用 KANALI 自带的 adb |
| `SidePanel` | `Assets/App/Send/SidePanel.cs` | 副屏的 WinUSB 协议 |
| `Child` | `Assets/App/Send/Child.cs` | 子进程放进 Job Object，辉叶结束时 adb、ffmpeg 跟着结束 |
| `Settings`、`PageStyle` | `Assets/App/Settings.cs` | `settings.json`、`主题风格.json` |
| `Build`、`MakeScenePack`、`LayerShot` | `Assets/App/Editor/Build.cs`、`Assets/Layers/Editor/*.cs` | 只在编辑器里用：打包程序、做场景包、出预览图和测帧时间 |

### 4.2 一帧里发生什么

`App.LateUpdate`（`App.cs:66-70`）：

1. 把设置交给各处（温度单位、网卡、天气开关和城市、下雨方式、时间或循环、屋里叶子、墙里植物、尘埃雾气、墙灯），`Readings.Tick()` 让每个数据来源按自己的间隔读一次（`App.cs:68`）。
2. 设置改过的，1 秒后写盘；HUD 改过的，1 秒后存工作副本。
3. 每秒一次 `EverySecond`：判断电脑是否空闲（熄屏）、自动切换背景、防烧屏轮换（`App.cs:72-83`）。
4. 每块没熄屏的屏执行 `Draw`（`App.cs:87-97`）：
   1. 背景 `Page.Draw` 画进这块屏的 RenderTexture。开了镜像或滤镜，先画进 `work`，再用 `Flat.shader` 的 pass 5 处理。左右两面放不同内容时各画一半再拼起来。副屏的场景在 `values` 里写了 `_SideRain`、用户的滤镜是“无”、雨量 `WeatherReadings.Rain` 大于 0.02（跟着天气在下雨，或选了“一直下雨”）时，自动按雨水滤镜画，强度 0.8 × 雨量（`App.cs:89`）。滤镜按背景的像素块取样，像素风格的格子不会被雨打散（`App.cs:92`，`Flat.shader:54, 59`）。
   2. HUD：`Hud.Draw` → `TextLayer`。文字在自己的透明层上，内容变了才重画；辉光用 pass 2 模糊、pass 3 叠加。数值每秒更新一次。
   3. 亮度：盖一层黑色，透明度 = 1 − 亮度。
   4. 上下颠倒：pass 5 把整幅画面转 180°。
5. 画好的两张图交给 `ToCooler.Frame` 和 `ToSide.Frame`（副屏横放时带上 `turned`）。

一块屏出错不影响另一块：`Draw` 包在 `Safe` 里，同一条错误只记一次（`App.cs:71`）。背景打不开时这块屏保持黑色，窗口左下角红条显示原因 10 秒（`App.cs:42`）。

### 4.3 线程

| 线程 | 做什么 | 代码 |
|---|---|---|
| Unity 主线程 | 画两块屏和窗口；`Encoder.Frame` 把画面转成 NV12，用 `AsyncGPUReadback` 读回内存 | `Encoder.cs:41-46` |
| “水冷屏”“副屏” | 每块屏一个 boss 线程：检查、连接、推流、清理、重连 | `Sender.cs:19, 33-43` |
| “encoder in” | 往 ffmpeg 的 stdin 喂画面 | `Encoder.cs:26, 30` |
| “encoder out” | 按 ffmpeg 报告的帧长切开 stdout，调用回调。水冷屏在这里写 TCP，副屏在这里写 USB | `Encoder.cs:26, 33-36`，`CoolerSender.cs:41, 70` |
| “cooler shown” | 接收水冷屏发回的“已显示”帧号，算延迟 | `CoolerSender.cs:40` |
| “cooler log” | 一直读水冷屏的 logcat | `CoolerReadings.cs:20, 24-43` |

所有子进程都在同一把锁下启动，原因见第 13 节（`Child.cs:12-24`）。

天气不开线程：`UnityWebRequest` 发出去以后，每秒在主线程的 `WeatherReadings.Read` 里看一次有没有回来（`WeatherReadings.cs:35-55`）。

### 4.4 数据流

水冷屏：

```mermaid
flowchart TD
  A["App.LateUpdate（主线程）<br/>背景 + HUD 画进 RenderTexture 2240×1080"] --> B["Encoder.Frame（主线程）<br/>Flat.shader pass 6 转成 NV12<br/>AsyncGPUReadback 读回"]
  B --> C["线程 encoder in<br/>写进 ffmpeg 的 stdin"]
  C --> D["ffmpeg 子进程<br/>H.264，16000 kbit/s，30 帧"]
  D --> E["线程 encoder out<br/>按 stderr 报的帧长切开 stdout"]
  E --> F["TCP 127.0.0.1:端口<br/>8 字节头 + 一帧 H.264"]
  F --> G["adb forward<br/>tcp:端口 到 localabstract:rainforest"]
  G --> H["水冷屏上的 Stream.java（app_process）<br/>MediaCodec 解码，画到 SurfaceControl 图层"]
  H -- "每显示一帧回报帧号（4 字节）" --> I["线程 cooler shown<br/>算延迟"]
```

副屏：

```mermaid
flowchart TD
  A["App.LateUpdate（主线程）<br/>RenderTexture 480×1920 或 1920×480"] --> B["Encoder.Frame（主线程）<br/>横放时在 pass 6 里转 90°<br/>发出去的永远是 480×1920"]
  B --> C["线程 encoder in 到 ffmpeg<br/>H.264，6000 kbit/s，30 帧"]
  C --> D["线程 encoder out<br/>SidePanel.Show：命令 121 带上这一帧"]
  D --> E["WinUSB bulk OUT<br/>副屏"]
  E -- "回复里带屏上排队的块数" --> D
```

读数和水冷屏的安全检查：

```mermaid
flowchart LR
  K["KANALI（电脑上）"] -- "每秒发数据" --> C["水冷屏上的应用<br/>com.baiyi.homeui.tkcfanhomeui"]
  C --> F["屏幕旁边的小风扇"]
  C -- "写进日志" --> L["水冷屏的 logcat"]
  L -- "adb logcat（线程 cooler log）" --> R["CoolerReadings"]
  R --> N["Readings<br/>HUD 和状态页"]
  R -- "风扇设定时间、CPU 温度" --> S["CoolerSender.Danger<br/>每 50 ms 查一次"]
  S -- "不安全" --> X["停止推送<br/>水冷屏回到原画面"]
```

### 4.5 子进程和 Job Object

- `Child.Start` 把 adb 命令和 ffmpeg 放进同一个 Job Object，标志 `0x3000` = `KILL_ON_JOB_CLOSE` + `SILENT_BREAKAWAY_OK`（`Child.cs:13-21`）。辉叶一结束，哪怕是崩溃或被杀，这些子进程都跟着结束。
- 它们自己再启动的进程不在 Job 里。主要是 adb server：别的程序（KANALI）也在用它，不能跟着辉叶一起死。adb server 用 `Child.Free` 单独启动（`Cooler.cs:13-14`，`Child.cs:23-24`）。

### 4.6 推水冷屏的互斥体

`CoolerSender.Once` 一开始拿命名互斥体 `huiye-cooler`，拿不到就报“另一个辉叶正在推送”（`CoolerSender.cs:25-26`）。这样打包好的程序和编辑器里的测试不会互相抢。上一个辉叶崩溃留下的废弃互斥体（`AbandonedMutexException`）当作拿到了。

Unity 自己的 Force Single Instance 是关着的（它会弹“Fatal error”）。成品里由 `Tray.OnlyOne` 管：程序最早的时候拿一个互斥体，拿不到就叫出已经开着的窗口，然后退出。

### 4.7 用户文件和日志

| 内容 | 位置 | 代码 |
|---|---|---|
| 设置 | `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\settings.json`。可读的 JSON，改动 1 秒后写盘 | `Settings.cs:22-24`，`App.cs:40` |
| 推送记录 | 同一目录的 `推送记录.txt`，格式 `MM-dd HH:mm:ss 名字: 内容`，超过 1 MB 改名成 `.old`，再从头写 | `Sender.cs:32`，`App.cs:26` |
| Unity 日志 | 同一目录的 `Player.log`（Unity 默认位置）。`Debug.LogError` 和异常都在这里；天气的回复解析出错时记一条 `weather: …` 警告 | `WeatherReadings.cs:39` |
| HUD 工作副本 | 同一目录的 `正在用\`。每块屏、每个场景各一个文件夹，改过排版才有，比如 `正在用\水冷屏 · 匣中雨林 · 写实\`、`正在用\副屏竖放 · 肥鱼日和 · 厨房\`；图片和视频共用 `正在用\水冷屏\`、`正在用\副屏竖放\`、`正在用\副屏横放\`。里面是 `theme.json` 和用到的图片 | `Hud.WorkDir` |
| 我的模板 | `<程序>\辉叶_Data\StreamingAssets\Content\HUD\水冷屏\我的模板 N\`（副屏是 `HUD\侧屏\`） | `WindowLibrary.cs:91` |
| 自己添加的视频和图片 | `Content\水冷屏\视频\`、`Content\水冷屏\图片\`，副屏是 `Content\侧屏\…` | `WindowLibrary.cs:103`，`MediaPages.cs:10-11` |
| 视频缩略图 | `Content\缩略图\<同样的相对路径>.jpg` | `MediaPages.cs:34` |
| 场景包 | `Content\场景\<场景名>\`。放进去的 `*.huiye` 会自动解包，原文件改名为 `.huiye.done` | `ScenePage.cs:133-173` |
| 开机启动 | `shell:startup\辉叶.url` | `WindowOptions.cs:136, 140` |
| 重启记录 | LocalLow 那个目录的 `重启记录.txt`，打开过“崩溃后重新打开”才有 | `看护.ps1` |
| 文件夹场景的设置 | 同一目录的 `M_Xmas.json`、`大肥鱼.json`、`大肥鱼状态.json`、`大黑PA.json` | `实时场景/` 里各场景的代码 |
| 文件夹场景的登记 | `辉叶_Data\Managed\实时场景.txt`，还有 `ScriptingAssemblies.json` 里多出来的几行 | `LivePacks.Sync` |

`推送记录.txt` 是排查推流问题的第一手材料。会出现的行（`Sender.cs:37-39`，`CoolerSender.cs:36, 45, 51, 70, 73, 76`）：

- `connected`（副屏是 `connected, <固件名>`）
- 每 10 秒一行：帧数、延迟，水冷屏还有风扇数据的年龄和 CPU 温度，副屏还有排队块数，最后是整机剩余内存
- `waiting: <原因>`：不满足条件，在等
- `cut: <原因>`：连接断了，或者被安全检查停了
- `closed`：清理完成
- `time is up`：`-send` 给的时间到了

---

## 5. 水冷屏

### 5.1 认屏幕

“应用到水冷屏”随时可以按，但 `CoolerSender.Missing` 不返回空就不会去连，状态行显示原因（`CoolerSender.cs:17`，`Sender.cs:38`）：

1. 找得到 KANALI 的 `bin\adb.exe`（`Cooler.Installed`；找法见 1.1 的“adb”一条）。
2. 15 秒内收到过风扇数据，说明 KANALI 在跑、水冷屏连着。

连接时（`CoolerSender.cs:30-31`，`Cooler.cs:21-27`）：

3. `adb start-server`（单独启动，不进 Job），`adb devices`，再对每台设备执行 `shell pidof com.baiyi.homeui.tkcfanhomeui`。有这个进程的那台才是水冷屏。碰巧插着的手机不会被当成水冷屏。
4. `shell wm size` 要包含 `2240x1080` 或 `1080x2240`，否则报“这款水冷屏还不支持（…），只支持 2240×1080”。

### 5.2 adb 的用法

- 用 KANALI 的 `adb.exe`，工作目录设为 KANALI 文件夹，KANALI 文件夹加到 PATH 最前面，因为 adb 要用的文件在那里（`Cooler.cs:12`）。
- 每条命令都有超时：`devices` 和 `pidof` 8 秒，一般命令 10 秒，清理 5 秒。超时报“水冷屏没有回应”（`Cooler.cs:18, 25-29`，`CoolerSender.cs:51`）。
- 辉叶对水冷屏执行的**全部** adb 命令：

| 命令 | 用途 | 代码 |
|---|---|---|
| `start-server` | 启动 adb server | `Cooler.cs:14` |
| `devices` | 列设备 | `Cooler.cs:25` |
| `shell pidof com.baiyi.homeui.tkcfanhomeui` | 认出水冷屏 | `Cooler.cs:26` |
| `shell wm size` | 查分辨率 | `CoolerSender.cs:31` |
| `shell "pkill -f rainforest_strea[m]; mkdir -p /data/local/tmp/rainforest"` | 清掉上次的接收端，建目录 | `CoolerSender.cs:31` |
| `push <stream.jar> /data/local/tmp/rainforest/s.jar` | 推接收端 | `CoolerSender.cs:31` |
| `shell "CLASSPATH=/data/local/tmp/rainforest/s.jar exec app_process / --nice-name=rainforest_stream Stream <秒数> 2>&1"` | 启动接收端 | `CoolerSender.cs:32` |
| `forward --list`、`forward --remove <本地端口>` | 删掉被杀掉的程序留下的 `localabstract:rainforest` 转发 | `CoolerSender.cs:35` |
| `forward tcp:0 localabstract:rainforest` | 拿一个本地端口 | `CoolerSender.cs:36` |
| `shell "pkill -f rainforest_strea[m]; rm -rf /data/local/tmp/rainforest"`、`forward --remove tcp:<端口>` | 结束时清理 | `CoolerSender.cs:51` |
| `logcat -v raw -T 1 MsgReceiverManager:D TKSMainActivity:D *:S` | 读 KANALI 发给水冷屏的数据 | `CoolerReadings.cs:32` |

没有 root、刷机、安装、停应用这类命令。

### 5.3 接收端

源码 `Receiver~/Stream.java`，编译后是 `Assets/StreamingAssets/接收端/stream.jar`（编译见 11.3）。

在水冷屏上：

- 文件：`/data/local/tmp/rainforest/s.jar`
- 进程名：`rainforest_stream`
- 监听抽象 Unix socket `rainforest`，准备好后打印 `ready`。PC 端最多等 8 秒，等不到就报“接收程序没有启动”（`CoolerSender.cs:33`）
- 建一个 2240×1080 不透明的 `SurfaceControl` 图层，名字也叫 `rainforest`。第一帧解码出来以后，把它放到 `0x7ffffff0` 层并设为可见，盖在原来的画面上（`Stream.java:25, 40`）
- 只接受一个连接，用 MediaCodec `video/avc` 解码，`KEY_PRIORITY 0`，单帧最大 2 MB（`Stream.java:28-38`）

协议：

- PC → 水冷屏：每帧 = 帧号（int）+ 长度（int）+ 数据，大端，数据是 H.264 Annex-B（`CoolerSender.cs:41, 55`，`Stream.java:44-49`）
- 水冷屏 → PC：每真正显示一帧，回一个 int 帧号（`Stream.java:37`）

接收端自己退出的条件（`Stream.java:15, 19, 24, 45, 51`）：

- 3 秒没有新画面（刚启动时给 PC 10 秒连接）
- 超过时间限制：参数是秒数，0 = 不限；用 `-send` 时是剩余时间加 5 秒（`CoolerSender.cs:32`）
- PC 断开（IOException）
- 收到长度不合法的帧

它一退出，原来的画面就回来了。PC 端崩溃时，水冷屏上只留下一个 3168 字节的 `s.jar`，下次连接会覆盖（`CoolerSender.cs:11`）。

### 5.4 视频格式和编码器

- 主线程：`Flat.shader` 的 pass 6 把画面画成 R8 格式的 NV12 纹理（2240×1620），`AsyncGPUReadback` 读回。共 4 个缓冲，队列容量 3。已经有超过 2 个读回没完成，或者没有空缓冲，这一帧就丢掉（`Encoder.cs:15, 22, 41-46`）。
- ffmpeg 参数（`Encoder.cs:22-23`）：输入 `-f rawvideo -pix_fmt nv12`，30 帧，码率 16000 kbit/s（副屏 6000，`-b:v` 和 `-maxrate` 相同），GOP 60，没有 B 帧，BT.709 有限范围，`-flush_packets 1`，输出 `-f h264`。每帧长度通过 `-stats_mux_pre` 写到 stderr，所以一帧出来马上就能发，不用等下一帧。
- 编码器按 Unity 用的显卡厂商选，启动时选一次（`Encoder.cs:53-55`，`App.cs:26`）：

| 显卡 | 编码器 |
|---|---|
| NVIDIA | `h264_nvenc -preset p3 -tune ull -zerolatency 1 -delay 0 -rc cbr -profile:v main` |
| AMD / ATI | `h264_amf -usage ultralowlatency -rc cbr` |
| Intel | `h264_qsv -preset veryfast -async_depth 1` |
| 其他 | `libx264 -preset ultrafast -tune zerolatency`（CPU 编码） |

  每一种后面还加了 AUD（`-aud 1`，libx264 是 `-x264-params aud=1`）。只有 NVENC 在真机上试过。用的 ffmpeg 要带对应的编码器。
- 找 ffmpeg：先找程序目录（`AppDomain.BaseDirectory`），再找 PATH 里每个目录的 `ffmpeg.exe`，跳过 Chocolatey 的 `chocolatey\bin`。找不到报“没有找到 ffmpeg.exe”（`Encoder.cs:23, 51`）。
- 没有新画面时（比如开着选文件的对话框、正在加载大视频），每 400 ms 重发上一帧，不然屏幕会以为连接断了。最多重发 150 次（约 60 秒），之后不再发，因为那时程序多半卡住了，旧画面上的旧数字比没有还糟（`Encoder.cs:29-30`）。

### 5.5 帧数和延迟怎么算

- 每一帧记下它画好的时间（`Encoder.Made`），按帧号低 8 位存进 `made[256]`（`CoolerSender.cs:41`）。
- “cooler shown” 线程收到水冷屏回报的帧号，延迟 = 现在 − 这帧画好的时间（`CoolerSender.cs:40`）。所以这个延迟是从 PC 画好到水冷屏真正显示。
- `Meter` 每秒结算一次，窗口显示“每秒 N 帧，延迟 X 秒”，推送记录每 10 秒写一行（`Sender.cs:47-51`，`CoolerSender.cs:45`）。

### 5.6 断线和重连

- `Sender.Boss` 是一个循环（`Sender.cs:33-43`）：不想推就闲着；`Missing` 或 `Danger` 有原因就等，每 500 ms 再查；都没问题就 `Once` 连一次。
- `Once` 抛异常时，异常文字显示在预览上方，状态变成“水冷屏还没连上”，然后等一会儿重连。等待时间 1 → 2 → 4 → 8 → 15 秒，最长 15 秒；成功显示过画面就从 1 秒重新算（`Sender.cs:39-40`）。
- 读数那边的 logcat 断了，每 3 秒重连一次（`CoolerReadings.cs:41`）。
- 【作者实测】Unity 编辑器在默认设置下会结束 KANALI 的 adb，推流会断；一般几秒后程序自己连回来，但也遇到过水冷屏卡在 offline、只能重启电脑的情况。原因和设置见第 13 节。

### 5.7 出错时用户看到什么

这些文字显示在预览上方的状态行里。

| 文字 | 原因 | 怎么办 |
|---|---|---|
| 先打开 KANALI | 设置里没填、KANALI 没在运行、默认目录里也没有 `adb.exe` | 打开 KANALI；还不行就在 settings.json 的 `adb` 里填 KANALI 的文件夹 |
| 收不到水冷屏数据：打开 KANALI，检查连线 | 15 秒没有风扇数据，或者从没收到过 | 打开 KANALI，检查水冷屏的 USB |
| 正在等水冷屏的风扇数据 | `Danger` 里的后备文字。从没收到过风扇数据时上一行先出现，所以实际看不到【推论】 | — |
| 小风扇数据断了，已停止推送 | 风扇设定超过 6 秒没更新 | 看 KANALI 是不是卡了或关了 |
| 读不到 CPU 温度，已停止推送 | CPU 温度超过 6 秒没来 | 同上 |
| CPU 太热，已停止推送 | CPU ≥ 80 °C | 降到 72 °C 及以下会自己恢复 |
| 另一个辉叶正在推送 | 互斥体被占 | 关掉另一个辉叶（包括编辑器里的） |
| 没有找到水冷屏 | adb 设备里没有跑着风扇应用的那台 | 检查连接 |
| 这款水冷屏还不支持（…），只支持 2240×1080 | `wm size` 不对 | 目前不支持 |
| 接收程序没有启动 … | 8 秒内没等到 `ready`，后面附接收端的输出 | 看推送记录 |
| 水冷屏断开了 / 接收程序退出了 / 水冷屏没有显示画面 | 推流中断 | 会自动重连；反复出现就看推送记录 |
| 水冷屏没有回应 | adb 命令超时 | 会自动重连 |
| 没有找到 ffmpeg.exe | 程序目录和 PATH 里都没有 | 装 ffmpeg |

---

## 6. 副屏

依据：[phstudy/turing-smart-screen-cli](https://github.com/phstudy/turing-smart-screen-cli)（MIT，声明在 `许可.md`）。代码：`Assets/App/Send/SidePanel.cs`。

### 6.1 找设备、打开设备

- 直接调用 Windows 自带的 `setupapi` 和 `winusb.dll`，程序本身不装驱动（`SidePanel.cs:10, 21-24`）。
- 在设备接口 GUID `88BAE032-5A81-49f0-BC3D-A4FF138216D6` 下，找路径里有 `vid_1cbe&pid_0088` 的设备（`SidePanel.cs:17, 27-39`）。
- 同一厂商（1cbe）的其他型号会提示“这款副屏还不支持（1cbe:xxxx），只支持 8.8 寸 480×1920”，不会硬推（`SidePanel.cs:41`，`CoolerSender.cs:62`）。窗口每 4 秒查一次设备在不在。
- 打开：`CreateFileW` → `WinUsb_Initialize` → 取 bulk 类型的 IN、OUT pipe（有多个时用最后找到的），读写超时 2 秒（`SidePanel.cs:46-48, 52`）。

### 6.2 每个命令的包

- 500 字节的头（`SidePanel.cs:60`）：
  - `[0]` 命令号，`[2] = 0x1A`，`[3] = 0x6D`
  - `[4..7]` 当天零点以来的毫秒数（小端）
  - `[8]` 一个参数值；或者有数据时 `[8..11]` 是数据长度（大端）
- 头用 DES-CBC 加密，PKCS7 填充，key = IV = `slv3tuzx`，每台屏都一样（`SidePanel.cs:17, 49, 61`）。
- 加密后的头放进一个 512 字节的块，`[510] = 161`，`[511] = 26`。有数据就接在第 512 字节后面，整个一次写出去（`SidePanel.cs:62-63`）。
- 读回复：最多读 8 次，只认 `n > 8` 并且 `reply[0] == 命令号` 的那个（`SidePanel.cs:64-65`）。

### 6.3 命令表

| 号 | 代码里的名字 | 怎么用 |
|---|---|---|
| 10 | `Sync` | 打开设备时发；回复的第 8–39 字节是固件名，写进推送记录（`SidePanel.cs:50`） |
| 111 | `StopFile` | 开始时让屏停下它自己在播的内容；结束时再发一次（`:72, 80`） |
| 112 | `FileState` | 查状态，最多等 20×100 ms，直到 `r[8] == 0`（`:72-73`） |
| 102 | `Png` | 发一张 480×1920 的透明 PNG 当底图（`:73`；PNG 在 `App.cs:26` 生成） |
| 15 | `Rate` | 设帧率，值 60（`:73`，`CoolerSender.cs:69`） |
| 121 | `Video` | 发一帧 H.264；回复的 `[8]` 是屏上排队的块数（`:78`） |
| 122 | `VideoState` | 排队太多时查询，`[8]` 是排队块数（`:78`） |
| 123 | `VideoEnd` | 结束推流（`:80`） |

禁止的 11、12、13、125 见 1.3。

### 6.4 一次连接的顺序

1. 打开设备，先清掉上一个程序留下的回复：超时 60 ms，最多读 99 次（`Drain`，`SidePanel.cs:50, 54`）。
2. `Sync`（10），拿到固件名。没有回复报“副屏没有回应”。
3. `Begin`（`SidePanel.cs:69-74`）：`StopFile`（111）和 `FileState`（112）都没回复，就报“副屏不接受指令：退出 TURZX，不行再重插 USB 线”。然后等 `FileState` 变成 0，发透明 `Png`（102），发 `Rate`（15）= 60。
4. 每帧发 `Video`（121）。
5. 结束：`VideoEnd`（123）、`StopFile`（111），然后 `WinUsb_Free`（`SidePanel.cs:80-81`）。

### 6.5 竖放和横放

- 窗口上方有“竖放 / 横放”切换，只对副屏（`WindowDesk.cs:18`）。竖放画面 480×1920，横放 1920×480（`App.cs:29`）。
- 发给副屏的视频永远是 480×1920。横放时在 NV12 的 pass 里顺时针转 90°（`App.cs:69`，`Encoder.cs:44`）。
- 竖放和横放各自记住背景、HUD、是否改过（`Settings.cs:13` 的 `pageOther`、`hudOther`、`editedOther`，`App.cs:31-35`）。HUD 工作副本分别是 `正在用\副屏竖放` 和 `正在用\副屏横放`。
- 布局按 `width > height` 判断是给横放用的，只列出和当前方向一致的（`Hud.cs:38`，`App.cs:38`）。场景包按方向用 `side` 或 `sideWide` 那一份图层。

### 6.6 排队和延迟

- `Video` 的回复里带着屏上排队的块数。超过 3 块，就每 10 ms 用 `VideoState`（122）查一次，最多约 2 秒，还降不下来就报“副屏卡住了”（`SidePanel.cs:76-79`）。
- 窗口里的延迟 = 从画好到这一帧写进 USB 的时间 + 排队块数 × 1/30 秒（`CoolerSender.cs:70, 73`）。
- 5 秒没有一帧送出去，报“副屏没有接收画面”（`CoolerSender.cs:73`）。

### 6.7 写这部分代码时学到的

- Mono 的 `ICryptoTransform` 用过一次不会回到开头，所以每个命令新建一个加密器（`SidePanel.cs:61`）。
- 每个回复后面跟着一个空包。读回复时要跳过它，也要跳过属于别的命令的回复（`SidePanel.cs:64-65`）。
- 上一个程序可能留下没读走的回复，开始前要先清掉（`SidePanel.cs:54`）。
- 帧率设成和画面一样的 30，延迟会慢慢累积，代码注释说大约 4 分钟累积半秒（`CoolerSender.cs:69`）。【作者实测】设 60 时延迟稳定在约 0.1 秒，不设的话会涨到约 1 秒。
- 副屏“没有回应”的时候，先怀疑自己的协议代码，不要先怀疑线。（作者的经验）

### 6.8 和 TURZX 的冲突

- 两个程序不能同时用这块屏。TURZX 占着时，打开设备失败，错误码 5、8、32、170 都报“副屏被 TURZX 占用，先退出它”（`SidePanel.cs:46-47`）。其他错误码报“打不开副屏（n）”或“副屏没有回应（n）”。
- 屏能报出自己的名字、却不接受命令时，多半是 TURZX 退出时把它关掉了，要重新插 USB（`SidePanel.cs:71-72`）。
- 驱动：代码直接用 WinUSB，代码和文档里都没有装驱动的步骤。作者的电脑之前装过 TURZX。在没装过 TURZX 的电脑上 Windows 会不会自动给 1CBE:0088 绑定 WinUSB，还没验证（见第 14 节）。

### 6.9 副屏的出错文字

没有找到副屏；这款副屏还不支持（…）；副屏被 TURZX 占用，先退出它；打不开副屏（n）；副屏没有回应（n）；认不出副屏的接口；副屏没有回应；副屏不接受指令：退出 TURZX，不行再重插 USB 线；副屏已断开；副屏断开了（n）；副屏卡住了；副屏没有接收画面。都在 `SidePanel.cs` 和 `CoolerSender.cs:62, 73`。

---

## 7. 读数

### 7.1 来源

每个来源默认每秒读一次，都在主线程里调用（`Readings.cs:7, 51-55`）。

| 来源 | 数据名 | 怎么来的 |
|---|---|---|
| `CoolerReadings` | CPUTEMP、CPUCLOCK、CPUPWR、CPUVOLTAGE、GPUVOLTAGE、GPUFAN、MBTEMP、RAMCLOCK、HDDTEMP、HDDUSED、WATERPUMP、CPUFAN、COOLERFAN | 用 adb logcat 读水冷屏的日志。KANALI 每秒把数据发给水冷屏，水冷屏上的应用写进日志。`setFanSpeed---<值>` 是小风扇的设定（记为 COOLERFAN）；`---STATE_STATE---{json}` 里有 cpu、gpu、memory、disk、motherboard 和风扇、水泵的转速（`CoolerReadings.cs:17, 30-49`）。不需要驱动，不需要管理员权限，不改水冷屏上的任何东西 |
| `WindowsReadings` | CPULOAD、RAMLOAD、RAM、DOWNDSPEED、UPSPEED | `GetSystemTimes`、`GlobalMemoryStatusEx`、`NetworkInterface` 的 IPv4 统计（`WindowsReadings.cs:9-20`） |
| `NvidiaReadings` | GPUTEMP、GPULOAD、GPUPWR、GPUCLOCK、GPURAM、GPURAMLOAD | NVIDIA 驱动自带的 `nvml.dll`，第 0 块显卡（`WindowsReadings.cs:23-36`）。不是 N 卡就没有这些数 |
| `WeatherReadings` | WEATHERTEMP、TODAYHITEMP、TODAYLOTEMP、RAINPROB、WINDSPEED、WINDGUST、RAIN1～RAIN12、RAINH1～RAINH12，文字 WEATHER、CITY | 联网向 Open-Meteo 要天气，默认关着，用户在设置里打开才联网。细节见 7.3（`WeatherReadings.cs`） |
| 程序自己算 | TIME / CLOCK、DATE、DAY、HOUR、MINUTE、H1、H2、M1、M2、CPUMODEL、GPUMODEL、RAMMODEL、RAM_GB | 系统时间和 `SystemInfo`（`Readings.cs:33-48`） |

细节：

- STATE 里的风扇列表：名字里有 `Pump` 的记成 WATERPUMP，其他记成 CPUFAN（`CoolerReadings.cs:49`）。【推论】有好几个风扇时，后面的会覆盖前面的。
- 网速“自动”= 所有有网关的网卡加起来；设置里可以指定一块（`WindowsReadings.cs:12-18`）。
- 读数超过 15 秒没更新就清空，HUD 显示 `--`，旧数比没有数更糟（`CoolerReadings.cs:21`，`Readings.cs:35`）。天气另算，3 小时（7.3）。
- 一个来源抛异常，这次运行里就永久停用它（`Readings.cs:54`）。比如启动时还没装 KANALI，或者不是 N 卡。装好以后要重启辉叶。`WeatherReadings` 在 `Read` 里自己接住请求失败和解析出错，不会因为一次失败被停用（`WeatherReadings.cs:39, 63`）。
- 华氏度只在显示文字时换算。传给场景 shader 的 `_Readings` 是原始的摄氏度。
- 风扇设定时间和 CPU 温度另有一份，给推流线程做安全检查用，不经过这张表（`CoolerReadings.cs:11-14`）。

### 7.2 名字

数据名沿用 TURZX 主题里的名字，所以 TURZX 的主题文件能直接用（`Readings.cs:9`）。不要改这些名字。

| 分组（窗口里） | 数据名 → 窗口里的叫法 |
|---|---|
| CPU | CPUTEMP CPU 温度、CPULOAD CPU 占用、CPUCLOCK CPU 频率、CPUPWR CPU 功耗、CPUVOLTAGE CPU 电压、CPUMODEL CPU 型号 |
| 显卡 | GPUTEMP GPU 温度、GPULOAD GPU 占用、GPUCLOCK GPU 频率、GPUPWR GPU 功耗、GPUVOLTAGE GPU 电压、GPURAMLOAD 显存占用、GPUMODEL 显卡型号 |
| 内存 · 主板 · 硬盘 | RAMLOAD 内存占用、RAMCLOCK 内存频率、RAMMODEL 内存大小、MBTEMP 主板温度、HDDTEMP 硬盘温度、HDDUSED 硬盘占用 |
| 散热 | WATERPUMP 水泵、CPUFAN CPU 风扇、GPUFAN 显卡风扇、COOLERFAN 屏幕小风扇 |
| 网络 | DOWNDSPEED 下载、UPSPEED 上传 |
| 时间 | TIME 时间、DATE 日期、DAY 星期 |
| 天气 | WEATHER 天气、WEATHERTEMP 气温、TODAYHITEMP 今天最高、TODAYLOTEMP 今天最低、RAINPROB 降水概率、WINDSPEED 风速、WINDGUST 阵风、CITY 城市 |

- 窗口里“显示哪个数据”的列表来自 `Readings.Choice`（`Readings.cs:29`，`WindowDesk.cs:166`）。显示名、单位、小数位在 `Readings.Known`（`Readings.cs:14-20`），别名在 `Readings.Name`（`Readings.cs:27`）。
- RAIN1～RAIN12（n 小时后的降水概率）、RAINH1～RAINH12（那一小时是几点）不在列表里，“天气 · 今天”组件直接用它们（`Parts.cs:35`）。
- WEATHER、CITY 是文字：天气用 WMO 天气代码换成“晴”“小雨”这样的中文，城市是“位置”一行显示的名字，没有时显示 `--`。TURZX 主题里的 `Weather` 显示同样的天气文字（`Readings.cs:35, 45, 49`）。
- 有名字、没有来源的：FPS（游戏帧数）、Volume（音量）、DRVLOAD。
- 进度条和圆环的满格值按名字后缀判断：CLOCK 6000，PWR 300，FAN（COOLERFAN 除外）和 WATERPUMP 3600，SPEED 10240，其他 100（`Hud.cs:55`）。WINDSPEED 也以 SPEED 结尾，满格是 10240 km/h，放进进度条几乎是空的（第 14 节）。

![模板页和状态页](docs/templates-status.jpg)

### 7.3 天气

代码：`Assets/App/Readings/WeatherReadings.cs`（以下没写文件名的行号都指它）。

- 开关：设置页的“天气”，默认关（`Settings.cs:21`）。关着时不发请求，正在进行的请求中止，已有的天气数据清掉（`:38, 103`）。
- 在哪：设置页的“城市”填了名字，就用 Open-Meteo 的地名服务（`language=zh`）取第一个结果的坐标。留空就按 IP 定位：先问 ipwho.is，不行再问 get.geojs.io；再拿 IP 定位给的城市名去地名服务查中文名，在查到的地点里取离坐标最近的一个，经纬度都差不到 0.5 度才用它的名字，否则用原来的名字（`:45, 63-81`）。城市名改完停 2 秒才去查（`:42, 45`）。查不到时“位置”一行显示 `找不到“…”`，改名之前不再查（`:66`）。
- 发出去的坐标先四舍五入到 0.1 度（约 10 公里）（`:47, 54`）。Open-Meteo 不用注册、不用 Key，数据是 CC BY 4.0，设置页“位置”一行写着“天气数据：Open-Meteo.com”（`WindowOptions.cs:145`）。
- 频率：一次只发一个请求，超时 15 秒（`:55`）。天气 30 分钟查一次；按 IP 定位时，位置 6 小时重查一次；失败后等 15 秒、30 秒……最长 10 分钟再试（`:46-47, 56`）。超过 3 小时没更新上，所有天气数显示 `--`，“跟着天气”的雨也停（`:85, 95`）。
- 钟点：请求带 `timezone=auto`，“今天”和“n 小时后”按那个地方的钟点算（`:47, 86-87`）。
- 解析：Open-Meteo 的数组里会有 `null`，`JsonUtility` 读不了，先换成 -999，-900 以下当作没有（`:59, 85`）。
- 交给场景的数：
  - `WeatherReadings.Rain`，0～1：下雨的天气代码先换成 0.2～1，再和当前降水量（4 mm 算 1）取大的，雪和其他天气是 0（`:102`）；变化时 20 秒渐变过去（`:19, 51`）。场景选项“下雨”选“一直下雨”时取“雨的大小”滑块，选“不下雨”时是 0，这两种不用打开天气（`:16, 51`）。
  - `WeatherReadings.Breeze`：风速 2 km/h 算 0，40 km/h 算 1，30 秒渐变；不知道时是 -1。`Gusty`：阵风比平均风速大多少，大 25 km/h 算 1（`:21, 97`）。
- 场景怎么用（`ScenePage.cs:87-90, 97`）：
  - `_Breeze` =“墙里植物”滑块 ×（天气没开、数据过期或关了“墙里植物跟着天气的风”时取 0.55，否则 0.15 + 1.35 × Breeze）。它驱动 `Layers.hlsl` 的 `Sway`：水冷屏植物墙毛玻璃后面的叶子、窗外的雨林、副屏毛玻璃后面的叶子（`Layers.shader:21, 28, 48`）。屋里的叶子用 `Swing`，只跟“屋里叶子”滑块（`_Wind`）走。
  - `_Gust`：跟着天气时是 Gusty（不知道时 0.5）加 0.3 × 雨量，否则 0.5。
  - `_Rain`：只给会显示雨的场景，就是水冷屏 `_Air` 第 4 个数大于 0，或副屏写了 `_SideRain`（`ScenePage.cs:57, 88`）。下雨时阳光、天光、天色、辉光按雨量调暗，副屏毛玻璃后面的光也暗一点。水冷屏窗上的水珠和发虚在 `Layers.hlsl` 的 `Window`、`WetGlass`；雨越大萤火虫越少，湿叶子抖得越少（`Layers.hlsl:70, 144`）。副屏的雨是整屏的雨水滤镜（4.2）。
  - `ScenePage.Seconds` ≥ 0（出预览图、做检查时固定时间）不接天气，雨量取 `ScenePage.FixedRain`，默认 0，也就是不下雨（`ScenePage.cs:44, 87-88`）。

---

## 8. 窗口和设置

### 8.1 页面结构

- 窗口全部用 `Pen` 自己画（GL 立即模式），没有用 Unity UI。界面字体是 Noto Sans SC 和 Dosis Light（`Window.cs:70`）。
- 左侧导航：屏幕 / 状态 / 设置（`Window.cs:75`）。
- “屏幕”页（`WindowDesk.cs:6-21`）：
  - 顶栏：水冷屏 / 副屏；竖放 / 横放（只对副屏）；撤销、重做、已自动保存；右上角大按钮“应用到水冷屏 / 应用到副屏”，开着时换成状态和“停止”
  - 左栏：背景 / 组件 / 模板（`WindowLibrary.cs`）
  - 中间：屏幕预览，可以直接拖动、缩放组件（`WindowDesk.cs:71-146`）
  - 右栏：随选择变化。什么都没选是屏幕选项，选了一个组件是组件选项，选了多个是对齐和颜色（`WindowOptions.cs:24-125`）
- 屏幕选项从上到下（`WindowOptions.cs:39-68`）：文字风格、显示的组件；背景支持时多出“光线”（`Page.ShowsHour`）一栏；场景包都有“风、雨和雾气”一栏，别的背景 `Page.ShowsRain` 是 true 时有一栏“雨”，里面只有“下雨”；背景自己的选项（`Page.Options`，10.1）；自动切换背景；画面（亮度、滤镜、镜像、颠倒，水冷屏还有左右两面）。场景的两栏（`WindowOptions.cs:54-56`）：
  - 光线：“时间”选实时、固定或循环；小时滑块，拖它会变回“固定”；选“循环”时多一个“一圈”（1～120 分）；画面里有植物墙时（`wallLamp`）有墙灯颜色和墙灯亮度。
  - 风、雨和雾气：“屋里叶子”“墙里植物”两个滑块，开关“墙里植物跟着天气的风”。场景会显示雨时（`ScenePage.ShowsRain`）有“下雨”：跟着天气、一直下雨（多一个“雨的大小”）、不下雨；选“跟着天气”而天气没开时提示“先在“设置”里打开天气”。场景写了 `_Haze` 时（`ScenePage.ShowsHaze`）有“尘埃雾气”（0～2 倍）。
  - 这两栏的值存在 settings.json 顶层，两块屏共用（8.6）。
- “状态”页：CPU、显卡、内存、散热、网络各项读数（`WindowOptions.cs:128-133`）。
- “设置”页：温度单位、开机启动、关闭窗口时、崩溃后重新打开、空闲后熄屏、防烧屏、网速看哪块网卡、素材文件夹、天气、版本、退出程序（`WindowOptions.cs`）。“天气”打开后多出两行：“城市”输入框（空着就按 IP 定位）和“位置”（现在用的地点和数据来源）（`WindowOptions.cs:143-145`）。点关闭按钮默认是收到屏幕右下角（`Window.Quit`、`Tray.Hide`）：单击图标打开窗口，右键有“退出程序”。

![编辑水冷屏](docs/editor-cooler.jpg)

![编辑副屏](docs/editor-side.jpg)

### 8.2 自动保存和撤销

- 设置改动 1 秒后写进 `settings.json`；退出时还没写盘的改动也会写上（`App.cs:40, 107`）。
- HUD 一改，就从模板复制一份工作副本到 `正在用\…\theme.json`，之后改的都是这份副本，1 秒后保存；模板本身不动（`App.cs:56`，`Hud.cs:36-37`）。改过之后顶栏显示“已自动保存”（`WindowDesk.cs:19`）。
- 撤销最多 60 步（`WindowDesk.cs:58`）。切换水冷屏/副屏、竖放/横放，或者换背景带来另一套排版时，撤销记录清空（`WindowDesk.cs:15, 18`）。
- 快捷键：Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z 撤销重做，Ctrl+A / C / X / V，Ctrl+D 复制一个，Delete 或 Backspace 删除，方向键移 1 像素、加 Shift 移 10 像素，Esc 取消选择（`WindowDesk.cs:71-146`）。

### 8.3 模板

- 模板从这些地方找，先程序自己的，再各个场景包（`Hud.cs:124-132`）：
  - `Content/HUD/水冷屏/<名字>/theme.json`、`Content/HUD/侧屏/<名字>/theme.json`
  - 每个场景包里的 `HUD/水冷屏/`、`HUD/侧屏/`
  - 本机用 `import_media.py` 导入的 TURZX 主题（`Content/侧屏/主题*`），公开仓库里没有
- 列表里的名字是**文件夹名**，不是 theme.json 里的 `name`。重名时，场景包里的那个前面加“包名 · ”（`Hud.cs:127-128`）。
- 坏掉的模板会记一条错误然后跳过（`Hud.cs:129`）。
- “存为模板”存到 `Content/HUD/<水冷屏或侧屏>/我的模板 N/`，连同用到的图片一起复制（`WindowLibrary.cs:80, 91`，`Hud.cs:40`）。
- “无文字”卡片 = 不显示 HUD，设置里记为 `"-"`（`WindowLibrary.cs:85`，`App.cs:52`）。
- 改过的模板，屏幕选项里会出现“还原模板”。

### 8.4 主题风格.json

给每个背景配一套字体、颜色、辉光、底色。文件在 `Content/主题风格.json`：

```json
{"styles":[{"page":"雨林图书馆 · 写实","font":"Dosis Light","colour":"#ffb45a","glow":1,"shade":0.5}]}
```

- `page` 是背景在列表里的名字，不带“（图）”（`Settings.cs:32`）。
- 没写的字段默认：Montserrat SemiBold、`#ffffff`、glow 0、shade 0.45（`Settings.cs:31`）。
- 谁优先（`App.cs:61-65`，`Settings.cs:32`）：
  1. 窗口里这块屏单独选的字体、颜色（空 = 跟随背景）
  2. `主题风格.json` 里的条目
  3. 场景包 `scene.json` 里 `looks` 的设置
  4. 上面的默认值
- 辉光是相乘：背景风格的 glow × 窗口里的辉光滑块。
- HUD 里颜色写 `theme`、字体写 `theme` 或留空，就跟随这套风格（`Hud.cs:11, 71-72`）。

### 8.5 字体

- 字体按 name 表里的字族名或全名找，不按文件名（`Fonts.cs:29-37`）。
- 找的顺序：`Content/字体/`（含子文件夹）→ `Content/场景/`（所有场景包）→ Windows 字体文件夹 → `%LOCALAPPDATA%\Microsoft\Windows\Fonts`（`Fonts.cs:26`）。同名时先找到的算数。
- 字体列表里只有 Content 和场景包里的字体；Windows 系统字体只能按名字被引用，不在列表里（`Fonts.cs:20`）。
- 找不到时不报错：先从名字末尾去掉词（“Bahnschrift SemiBold”→“Bahnschrift”），再用 Noto Sans SC，再用第一个认识的字体（`Fonts.cs:40-45`）。字体名写错只能靠眼睛看出来。
- 窗口回到前台时重新扫描字体（`App.cs:98, 102`）。

### 8.6 settings.json 的字段

字段定义在 `Settings.cs:11-21`。新加字段只要给默认值，旧的 settings.json 照样能读。

| 字段 | 意思 |
|---|---|
| `cooler`、`side` | 每块屏一组：`page`（背景名）、`hud`（模板名，`"-"` = 无文字）、`edited`（用工作副本）、`before`（上一个背景，给防烧屏用）、`pageOther` / `hudOther` / `editedOther`（副屏另一个方向的）、`hudX` / `hudY` / `hudZoom`、`font` / `colour`（空 = 跟随背景）、`glow`、`play`（0 不切换，1 按顺序，2 随机）、`minutes`、`list`（打勾的背景）、`bright`、`mirror`、`turn`（上下颠倒）、`filter`（0 无，1 雨水，2 烟雾）、`filterStrength`、`split` / `right`（左右两面）、`wide`（副屏横放）、`readouts`（每个场景各自的排版：换走时存、换回来时取，图片和视频共用一条） |
| `hour` | -1 = 实时，否则固定的小时 |
| `hourLoop`、`loopMinutes` | 光线“时间”选“循环”：一整天在 loopMinutes 分钟里转一圈（`Hours.Loop`，按 DateTime.Ticks 算，零点不跳；1440 就是实时）。拖小时滑块会变回“固定” |
| `wallColour`、`wallBright`、`wallAllDay` | 墙灯颜色序号、亮度、白天也开（`wallAllDay` 窗口里没有开关） |
| `wind` | “屋里叶子”，屋里植物的摆动 0–2（`_Wind`） |
| `wallSway`、`swayWeather` | “墙里植物”，植物墙、窗外雨林和副屏叶子的摆动 0–2；它们是否跟着天气的风（默认 true）（7.3） |
| `rainLook`、`rainAmount` | “下雨”：0 跟着天气，1 一直下雨，2 不下雨；一直下雨时的雨量 0.1–1（默认 1） |
| `haze` | “尘埃雾气”，乘场景自己的 `_Haze` 浓度，0–2（默认 1） |
| `send`、`sendSide` | 两块屏的“应用”开关 |
| `reopen` | “崩溃后重新打开”，默认 false。`看护.ps1` 也读这个名字，不要改 |
| `fahrenheit`、`minimise`、`burnIn`、`sleepMinutes`、`network` | 设置页的选项 |
| `weather`、`city` | 设置页的“天气”（默认 false，不联网）和“城市”（空 = 按 IP 定位） |
| `adb` | KANALI 在哪：填 KANALI 的文件夹、`KANALI.exe` 或 `adb.exe` 都行，空着就自动找（1.1）。窗口里没有这个选项，只能手改 |

没有界面的：`hudX`、`hudY` 一直是 0；`wallAllDay` 只能手改 settings.json。

---

## 9. 场景包

完整说明在 [做场景包.md](做场景包.md)。这里只讲接手需要知道的。

- 场景包是一个 `.huiye` 文件，其实是 zip：`scene.json` + `layers.pack`（AssetBundle，里面是压成 BC6H/BC7 的图层，可能还有一个 shader）+ `预览/` + 可选的 `HUD/`、`字体/`。
- 源文件夹放在哪都行，例子是 `Scenes~/雨林图书馆/`、`Scenes~/匣中雨林/`。Unity 菜单 `雨林图书馆/做场景包…` 选文件夹，输出 `Build/场景包/<名字>.huiye`，同时整个替换 `Assets/StreamingAssets/Content/场景/<名字>/`，下次打包程序就带上了（`MakeScenePack.cs:13-45`）。
- 整个替换的意思是：Content 里那份包只留下源文件夹里有的东西（`MakeScenePack.cs:40, 43`）。在窗口里改过、只存在于 Content 的 HUD，重新打包前要先拷回 `Scenes~/名字/HUD/`，不然会丢。雨林图书馆副屏的 6 套现在源文件夹里都有。
- 安装：窗口里“＋ 添加自己的”选 `.huiye`，或者放进 `Content/场景/`，切回窗口就自动解包（`WindowLibrary.cs:103`，`ScenePage.cs:143`）。
- 运行时每帧一次全屏 `Graphics.Blit`（像素块是小数时两次，见 9.1），用包里的 shader，没有就用内置的 `Library3D/Layers`（pass 0 房间，pass 1 毛玻璃）。光线按 `Hours.cs` 的表随时间变；图层按 17:30 的光渲染，其他时间由程序换算。
- 场景包里不会有程序代码：解包时只保留 `.json .pack .jpg .jpeg .png .ttf .otf .mp4 .webm .txt .md`，也不会写到包自己的文件夹以外（`ScenePage.cs:156-173`）。
- 场景包和 Unity 版本绑定（6000.7.0f1 的 AssetBundle）。以后换 Unity 大版本，要用源文件夹重新打包；打不开时报“场景包打不开：…（文件不全，或 Unity 版本不对）”（`ScenePage.cs:128`）。
- 两个场景的源文件：雨林图书馆的副屏图层可以用 `Blender~/glass_leaves.py` 重新渲染；两个场景的水冷屏图层和形状图都要 `library.blend` 等文件，还没公开（第 14 节）。做好的图层 PNG 都在 `Scenes~/` 里，所以场景包可以重新打。
- 测一帧的耗时：`LayerShot.Cost(page, panel)` 画 300 帧返回每帧毫秒数，没有菜单入口，要从编辑器脚本调用（`LayerShot.cs:21`）。

### 9.1 格式 2 和可选效果

字段的写法见 `做场景包.md` 第 2、3 节和 4.5。这里列出它们在代码里落在哪。

- `format`：程序认到 2（`ScenePage.cs:12`）。包里的数比程序认的大，列表里不显示它，报“需要新版辉叶”（`ScenePage.cs:146, 163`）。做包时用了多套太阳或小数像素块写 2（`MakeScenePack.cs:19`），有台灯层 `*_K` 也写 2（`MakeScenePack.cs:29`），否则写 1。第 19 行在合并 `layout.json`（`:26`）之前就定了格式，所以 `suns` 只写在 `layout.json` 里时包是格式 1。0.1 和 0.1.1 只认 1，打开格式 2 的包报“这个场景包需要更新版本的程序”。匣中雨林是格式 2，雨林图书馆还是 1。
- 多套太阳：`room_S0`～`S3` 这样最多 4 套阳光层，`suns` 写每套渲染时的钟点，`moon` 指定夜里用哪套（`ScenePage.cs:32`）。白天按钟点在最近的两套之间平滑混合；夜里（5:30 前、19:30 起）只用 `moon` 那套，没写就用钟点最晚的那套，换套正好在钟点表没有阳光的时刻（`ScenePage.cs:106-117`）。权重进 `_SunW`，`Layers.hlsl` 的 `Suns()`、`SunLit()` 只读权重大于 0 的那几套（`Layers.hlsl:40-61`）。只有一套 `room_S` 的旧包当作第 0 套（`ScenePage.cs:73, 75-76`）。做包时 `suns` 的个数要和 `room_S*` 的套数一样（`MakeScenePack.cs:27-28`）。
- 台灯层 K：`room_K`、`plants_K`、`front_K`。有 K 的包，`_Lamp` 只乘吊灯的钟点值（`Hours.Light.hang`），K 乘台灯的值（`table`），夜里能做出吊灯全关、只开台灯；没有 K 的包照旧用两者合起来的 `lamp`（`ScenePage.cs:74, 91`，`Hours.cs:6, 22`）。有 K 时 `top` 要写 6 个数（S D P N W K），或者只写 1 个（`MakeScenePack.cs:29`）。
- 小数像素块：`looks` 里的 `coolerCell`、`sideCell` 可以写 1.5。这时场景先按一格一像素画进一张小图，再由 `Resources/CellUp.shader` 摊到屏幕上，落在两格交界的屏幕像素按面积混两格的颜色，每一格看起来一样大（`ScenePage.cs:54, 100-103`）。HUD 用的 `Cell` 取整数部分。`CellUp.shader` 靠 `Resources.Load` 进打包，不要挪出 `Resources/`。
- `dither`：`looks` 里的字段，换限色调色板前加的抖动，-1 = 0.05（`ScenePage.cs:20, 87`，`Layers.hlsl:176`）。
- `nightSun`、`nightDay`：夜里月光（S）和窗光（D）的倍数，跟着钟点表的“夜”渐变（`ScenePage.cs:31, 89`）。
- `values` 里的效果开关：`_Air`（浮尘、蒸汽、萤火虫，第 4 个数是窗上的雨）、`_Haze`（屋里的雾和光柱，窗口里有“尘埃雾气”滑块）、`_SideRain`（副屏下雨时加雨水滤镜）。除 `_SideRain` 外都要 `Blender~/air_maps.py` 出的 `depth.png` 和 `air.json` 里的数；浮尘和雾里的光柱还要 `sunmap*.png`，窗上的雨还要 `_FlyHi`（它的 z 是窗户所在的平面）。代码在 `Layers.hlsl` 的 `Air()`、`Haze()`、`Window()`、`WetGlass()` 和 `App.cs:89`。

### 9.2 自带的两个场景包

| | 雨林图书馆 | 匣中雨林 |
|---|---|---|
| 画面 | 水冷屏、副屏竖放、副屏横放 | 只有水冷屏 |
| 风格 | 写实；像素（水冷屏 4 像素一格，副屏 2 像素一格，全用限色调色板） | 风格（1.5 像素一格，调色板 0.78，`dither` 0.03）；写实 |
| 格式 | 1 | 2 |
| 太阳 | 一套 | 4 套（S0～S3 分别是 9:00、13:00、16:30、18:30；`moon` 是 2，夜里用 16:30 那套） |
| 效果 | 浮尘、蒸汽、萤火虫、窗上的雨；副屏下雨加滤镜 | 浮尘、蒸汽、萤火虫、窗上的雨、尘埃雾气、台灯层 K |
| 自带 HUD | 副屏 6 套（大字、天气、天气大字、极简、监控是竖放，横排是横放） | 没有 |

数据来自 `Assets/StreamingAssets/Content/场景/*/scene.json` 和各自的 `HUD/` 文件夹。

### 9.3 文件夹场景

M_Xmas、肥鱼日和、大黑离场（文件夹名 `大黑PA`）不是场景包，是带着自己程序的文件夹：`Content/实时场景/<名字>/` 里有 `场景.dll`、`场景.bundle`、`缩略图/`，肥鱼日和还有 `场景_burst.dll`。怎么写、怎么做成文件夹，见 [实时场景/说明.md](实时场景/说明.md)。装进来的代码在 `Assets/App/LivePacks.cs`：

- 为什么要重开：Unity 只对启动时就认识的程序集做序列化（带嵌套类的 `JsonUtility`、`ScriptableObject`、预制体上的脚本）。所以要把 `场景.dll` 拷进 `Managed/`，写进 `ScriptingAssemblies.json`，再重开一次。`App` 每 5 秒看一次文件夹有没有变。
- `Managed/实时场景.txt` 记着哪些 dll 是从文件夹来的。拿走文件夹，对应的 dll 和登记也会一起去掉。
- 正在用的 dll 删不掉、盖不了，但能改名：先改成 `.old`，下次启动再删。
- 坏的、名字重复的、和这版辉叶对不上的文件夹只跳过，记一条日志。
- 程序所在的文件夹不能写时装不上，窗口上会提示，不会反复重开。
- 做发布包时先把这一步做完（`Tools~/make_release.py`），用户第一次打开就不用重开。
- **文件夹里的程序没有任何限制，等于装了一个软件。**`.huiye` 场景包不受影响，里面照旧不许有程序。

| | M_Xmas | 肥鱼日和 | 大黑离场 |
|---|---|---|---|
| 水冷屏的页面 | M_Xmas | 肥鱼日和 · 书桌 | 大黑离场 |
| 副屏的页面（只能竖放） | M_Xmas · 竖版 | 肥鱼日和 · 厨房 | 大黑离场 · 中控 |
| 素材的许可 | CC BY-SA 4.0 | CC BY-NC-SA 4.0，不能商用 | CC BY-SA 4.0，道路数据 ODbL |

---

## 10. 扩展

### 10.1 新的背景类型（Page）

继承 `Page`，要有无参构造函数，放在 `Assets/App/Pages/`。启动时会被反射找到，自己出现在列表里（`Page.cs:9-27, 50`）。

- 必须实现：`Name`、`Draw(RenderTexture screen)`（显示时每帧调用）。
- 可以重写：`Group`（列表分类，默认“场景”）、`Thumb`（缩略图路径）、`Fits(Panel)`（适合哪块屏）、`Bright`（背景亮时 `auto` 颜色变深）、`Made`（文件换新时要变）、`Cell`（像素块大小，HUD 也跟着用）、`Open(Panel)`、`Close()`、`Options(PageOptions)`（见下）。0.3.0 加了：`Home`（删背景时删哪个文件或文件夹）、`OwnBurnIn`（自己防烧屏，不参加每小时轮换）、`OwnReadouts`（画面里有时间和温度，第一次打开不叠文字）、`ShowsHour`、`ShowsRain`（右栏出不出“光线”和“下雨”）、`WarmUp()`（启动时做一次的准备工作）。
- 一个来源要产生多个背景（比如一个文件夹里每个文件一个），继承 `PageSource` 实现 `Pages()`，例子是 `MediaPages`（`Page.cs:30`，`MediaPages.cs:8-12`）。
- 自己的选项：重写 `Options(PageOptions o)`，在里面按顺序调用 `o.Section`（小标题）、`o.Note`（灰色说明）、`o.Toggle`、`o.Amount`（滑块）、`o.Choice`（几选一）、`o.Button`。它们画在右栏“显示的组件”（是场景时还有“光线”“风、雨和雾气”）的下面、“自动切换背景”的上面，样式和窗口一致；值用 `ref` 传进去，用户改了返回 true（`Page.cs:25-26, 32-42`，`WindowOptions.cs:26-38, 58`）。接口只负责画和改值，不替背景保存，要记住就自己存。不重写就什么都不画。三个文件夹场景都用了它，写法可以照 `实时场景/大黑PA/Scripts/DaikokuPage.cs`；场景包的选项是窗口直接画的，没用它。
- 打不开时抛异常就行：这块屏保持黑色，红条显示异常文字（`App.cs:42`）。

### 10.2 新的数据来源（ReadingSource）

继承 `ReadingSource`，无参构造函数，实现 `Read()`，在里面调用 `Readings.Set(名字, 值)`。可以重写 `Every`（秒）和 `Close()`（`Readings.cs:6-7`）。

- `Read()` 抛异常，这个来源这次运行就停用了（`Readings.cs:54`）。临时读不到时设 `float.NaN`，不要抛。要联网的来源照 `WeatherReadings` 的做法：在 `Read` 里查请求有没有回来，不开线程，错误自己接住（7.3）。
- 要让它能在窗口里选：
  1. `Readings.Known` 里加显示名、单位、小数位（`Readings.cs:14-20`）
  2. `Readings.Choice` 里对应分组加上名字（`Readings.cs:29`）。`Readings.cs:13` 的注释说只加 Known 就能选，实际不行
  3. 显示文字而不是数字的（像 WEATHER、CITY），还要在 `Readings.Show` 和 `Readings.Text` 里单独处理（`Readings.cs:35, 45, 49`）
- 进度条、圆环的满格值按名字后缀判断（`Hud.cs:55`），起名时注意。
- 尽量用 TURZX 主题里已有的名字。

### 10.3 新的 HUD 组件

- `Parts.Kinds` 加一行，`Parts.Make` 加一个分支（`Parts.cs:4, 7, 14-26`）。
- 不需要数据的组件，还要改 `Parts.HasData`（`Parts.cs:27`）。
- 窗口里默认选哪个数据，在 `WindowLibrary.cs:47` 的 `First()`；组件卡片预览的位置偏移在 `WindowLibrary.cs:56`。
- `Make` 生成的内容以左上角为原点，大约 200 宽，是给竖放副屏的尺寸；放到别的屏上会按比例缩放（`Parts.cs:13, 39-40`）。
- 由很多项组成的组件可以写成单独的方法，例子是“天气 · 今天”的 `Parts.Weather`（`Parts.cs:28-37`）：城市和天气、气温、最高最低和降水概率三行、12 根小时降水条。它不需要用户选数据，所以也写进了 `HasData`。改它里面数字的大小时，排成几行的数字各自原地放大（`WindowOptions.cs:85`）。

### 10.4 HUD 的 theme.json

格式就是 TURZX 主题的 theme.json（`Hud.cs:9-27`）。下面这个例子和在窗口里放一个“大数字”组件生成的内容一样（`Parts.cs:9-10, 18`），只是挪了位置：

```json
{
  "name": "我的布局",
  "width": 480,
  "height": 1920,
  "glow": 1,
  "items": [
    {
      "type": "GraphItem", "group": "CPU 温度", "role": "name", "posX": 40, "posY": 120,
      "m_data": { "DataName": "StaticText", "Value": "CPU 温度", "ValueWithUnit": "CPU 温度" },
      "fontConfig": { "name": "Noto Sans SC", "isBold": true, "size": 23, "color": "#f3e6cc", "plain": true, "alignment": { "index": 0 } }
    },
    {
      "type": "GraphItem", "group": "CPU 温度", "role": "value", "DisplayName": "数据", "posX": 38, "posY": 212,
      "m_data": { "DataName": "CPUTEMP", "ShowUnit": true, "Long": true },
      "fontConfig": { "name": "theme", "size": 118, "color": "theme", "plain": true, "alignment": { "index": 0 } }
    }
  ]
}
```

顶层字段：

- `name`：列表里不用它，列表用文件夹名（`Hud.cs:128`）
- `width`、`height`：设计时的画布大小，必须 > 0。显示时等比缩放、居中（`Hud.cs:78-79`）。`width > height` 表示给横放副屏用
- `glow`：辉光，只对自己的模板生效（`Hud.cs:81`）
- `video`、`themePic`、`films`、`foreign`：TURZX 主题用的，自己的模板留空或 false

item 的 `type`（`Hud.cs:88-118`）：`GraphItem`（文字或数值）、`GraphImage`、`GraphAnimation`（主题背景）、`GraphClock`（指针）、`Box`（线条、色块、圆角块、框）、`GraphStatuBar`（进度条，`direction` 0–3）、`GraphArchBar`（圆环）、`GraphLine`（曲线）。

item 的其他字段：

- `group`：同组的一起选中、一起移动；`role`：name、value、unit、bar 或空
- `DisplayName`：下划线后面是变体，比如 `数据_h:m`
- `hide`、`bitmap`（图片文件，和 theme.json 放同一个文件夹）
- 位置尺寸：`posX`、`posY`、`width`、`height`
- 颜色：`FrontColor`、`BackColor`、`GradientColor`、`LineColor`、`FillColor`、`BorderColor`
- 形状：`lineWidth`、`radius`、`direction`、`SplitBlockWidth`、`SplitBlankWidth`、`archWidth`、`diameter`、`startPer`、`totalAngel`、`maxValue`、`borderWidth`、`centerX`、`centerY`、`angle`、`endAngle`、`zoom_rate`
- 开关：`useGradient`、`fillBack`、`trBack`、`useSubsection`、`useBlock`、`rollDirection`
- `m_data`：`DataName`（数据名；`StaticText` 是固定文字）、`Value`、`ValueWithUnit`、`ShowUnit`、`Long`（单位写全，比如 "4310 MHz"）、`Rate`、`queueLen`（曲线保留的点数，至少 10）
- `fontConfig`：`name`（`theme` 或空 = 跟随背景风格）、`color`、`size`、`interval`（字距）、`isBold`、`plain`（true：单位是像素，y 是基线；false：按 Windows 的方式，单位是磅，y 是顶部）、`alignment.index`（0 左，1 中，2 右）（`Hud.cs:18`）

颜色可以写 `#rrggbb`、`#rrggbbaa`，或者这几个词：`auto`（适合背景深浅的墨色）、`paper`（它的反色）、`accent`（橙色）、`theme`（背景风格的颜色）。后面加 `:0.6` 表示 60% 不透明（`Hud.cs:11, 71`）。

### 10.5 新的屏幕

`Sender.cs:6` 的注释说继承 `Sender`、实现 `Once` 就行。实际上 `App` 只写死了 `ToCooler` 和 `ToSide`（`App.cs:17, 20, 26`），窗口也只有“水冷屏 / 副屏”两个选项，`Panel` 枚举也只有两个值（`Page.cs:7`）。加一块屏要改的地方不止一个类。新屏幕的协议和红线要先弄清楚，参照第 1 节写进本文件。

---

## 11. 构建和发布

### 11.1 改版本号

- `Assets/App/Window/Window.cs:11` 的 `Version`。输出文件夹名、产品版本号都跟着它（`Build.cs:14, 17`）。`ProjectSettings/ProjectSettings.asset:162` 的 `bundleVersion` 打包时会被它覆盖（`Build.cs:14`）。
- 设置页的版本一行直接显示 `Title + " " + Version`（`WindowOptions.cs:147`）。0.1.x 在后面写死了“（初版）”，0.2.0 去掉了，以后改版本号不用再动这里。
- 不要改 `Window.cs:11` 的 `Title`：产品名跟着它，persistentDataPath 也跟着变，用户的设置会“丢”（换到另一个文件夹）。`cooler_watch.py:5` 里推送记录的路径也写死了 `Huiye\辉叶`。

### 11.2 打包程序

1. 关掉所有在运行的辉叶，特别是 `Build/辉叶 <版本>/辉叶.exe`。它开着时打包会失败。
2. 打包会覆盖 `Build/辉叶 <版本>/辉叶_Data/StreamingAssets/Content`。在那个成品文件夹里加过的东西会丢，先拷出来。
3. Unity 菜单 `雨林图书馆/打包程序`（`Build.cs:12-18`）。它会设置：公司 Huiye，产品名 辉叶，版本取 `Window.Version`（现在是 0.3.0），窗口模式 1440×900 可调大小，后台运行，没有启动画面，图标 `Assets/App/Window/icon.png`；把 `Library3D/Flat` 和 `Library3D/Layers` 两个 shader 加进 Always Included Shaders；打包 StandaloneWindows64 到 `Build/辉叶 <版本>/辉叶.exe`。`CellUp.shader` 在 `Assets/Layers/Resources/` 里，随 Resources 进包，不在那个列表里（9.1）。
4. Console 里看 `BUILD Succeeded <n> MB 0 errors`。

### 11.3 接收端（只在改了 Stream.java 时）

1. 准备一个文件夹，里面要有：
   - `jdk/<任意 JDK 17+>/`
   - `platforms/android-11/android.jar`
   - `build-tools/android-14/lib/d8.jar`
2. 在 Git Bash 里：

```bash
cd Receiver~
ANDROID_TOOLS=D:/android-tools bash build.sh   # 换成你自己的文件夹
```

3. 脚本做的事（`Receiver~/build.sh`）：`javac --release 8` → `D8 --release --min-api 30` → 生成 `Receiver~/stream.jar`，再复制到 `Assets/StreamingAssets/接收端/stream.jar`。程序推送的是后者。
4. 重新打包程序，用 `cooler_watch.py` 测。

### 11.4 打发布用的 zip

```powershell
python -X utf8 Tools~/make_release.py 0.3.0 "<放着三个文件夹场景的文件夹>"   # 换成 Window.Version 里的版本号
```

- 读 `Build/辉叶 <版本>/`，写 `Build/huiye-<版本>-windows-x64.zip`，zip 里的根文件夹是 `辉叶 <版本>/`。
- 加进 `LICENSE` 和 `许可.md`。
- 写了第二个参数时，把里面的 `M_Xmas`、`大黑PA`、`肥鱼日和` 放进 `Content/实时场景/`，加上仓库 `实时场景/` 里各自的授权说明，再把 `场景.dll` 拷进 `Managed/`、写好登记，用户第一次打开就不用重开。不写就只有两个场景包。
- `StreamingAssets` 里有仓库没有的文件，或者 `Build/` 里那份已经装过文件夹场景，脚本会停下来列出来。所以新文件要先 `git add`，`Build/` 里那份打包以后不要先运行。
- 跳过：`辉叶_BackUpThisFolder_ButDontShipItWithYourGame/`（Unity 的调试文件）、`Content/水冷屏/`、`Content/侧屏/`、`Content/图标/KANALI/`、`Content/字体/导入/`、`Content/缩略图/`、`Content/HUD/*/我的模板*/`、`字体/开源/NotoSansCJK*`。
- ffmpeg 不放进发布包，由用户自己装。

检查一遍 zip 里没有厂商素材、有许可文件：

```powershell
python -X utf8 -c "import zipfile,sys; n=zipfile.ZipFile(sys.argv[1]).namelist(); bad=[x for x in n if any(k in x for k in ('/Content/水冷屏/','/Content/侧屏/','/图标/KANALI/','/字体/导入/','/Content/缩略图/','/我的模板','NotoSansCJK','DontShipItWithYourGame'))]; print(len(n),'files'); print('\n'.join(bad) or 'no vendor files'); print([x for x in n if x.endswith(('LICENSE','许可.md'))])" Build/huiye-0.3.0-windows-x64.zip
```

第二行要是 `no vendor files`，第三行里要有 `LICENSE` 和 `许可.md`。

### 11.5 发到 GitHub

1. 把 zip 解压到一个新文件夹，用解压出来的 `辉叶.exe` 按第 12 节的清单测一遍。
2. 把这次发版对应的源码推到 https://github.com/kikyo78/huiye-screens （README、HANDOFF、做场景包、许可都更新好）。
3. 写发布说明，比如 `Build/release-notes.md`。至少写：版本和“内测版”；支持的两款屏；要求（Windows 10/11 64 位；装 ffmpeg；KANALI 开着；用副屏要先退出 TURZX）；这次改了什么；已知问题。打开天气会联网，要写清楚发给谁、发什么（7.3）。不要写作者的邮箱。
4. 用 GitHub CLI 发布（tag 命名沿用 `v0.1.0`、`v0.1.1` 的格式）：

```powershell
gh auth status
gh release create v0.3.0 "Build/huiye-0.3.0-windows-x64.zip" --repo kikyo78/huiye-screens --title "辉叶 0.3.0" --notes-file Build/release-notes.md
gh release view v0.3.0 --repo kikyo78/huiye-screens
```

   tag 不存在时 `gh release create` 会在默认分支的最新提交上建 tag，要指定提交就加 `--target <分支或提交>`。
5. 附件传错了要替换：

```powershell
gh release upload v0.3.0 "Build/huiye-0.3.0-windows-x64.zip" --clobber --repo kikyo78/huiye-screens
```

6. 下载发布页上的 zip，再跑一次 11.4 的检查。

### 11.6 发布包里永远不能有的

- KANALI、TURZX 的任何东西：视频、主题、缩略图、图标、导入的字体，以及从 TURZX 主题存出来的“我的模板”
- `Build/` 里的文件夹原样打包（里面有本机的厂商素材）
- ffmpeg
- 作者自己存的“我的模板”和没有许可证的字体
- `NotoSansCJK-Regular-1.otf`（Apache 许可，没用到）
- Unity 的 `辉叶_BackUpThisFolder_ButDontShipItWithYourGame/`

---

## 12. 发布前的真机测试清单

用解压出来的发布包测，不用 `Build/` 里的。

准备：

- [ ] KANALI 开着，水冷屏显示它自己的画面
- [ ] TURZX 已退出
- [ ] ffmpeg 找得到（窗口里不出现“没有找到 ffmpeg.exe”）
- [ ] 解压到一个新的、可写的文件夹

水冷屏：

- [ ] `cooler_watch.py <exe> 600 <文件夹>` 最后一行以 `RESULT finished` 开头
- [ ] 输出里 CPU 最高值低于 80，“oldest fan setting” 不超过 6 秒，`same app sets the fan: True`
- [ ] 结束后 `receiver still there` 为空，`files`（`/data/local/tmp`）里没有 `rainforest`，`forwards` 里没有 `localabstract:rainforest`
- [ ] `dev_middle.png`、`dev_late.png` 是辉叶的画面，`dev_before.png`、`dev_after.png` 是原来的画面
- [ ] 窗口里显示约 30 帧、延迟约 0.2 秒（作者机器上的数）
- [ ] 按“停止”后几秒内水冷屏回到原来的画面
- [ ] 推流中在任务管理器里结束辉叶：水冷屏回到原来的画面，没有残留的 ffmpeg 和 adb 命令进程（adb server 本来就会留着）

副屏：

- [ ] TURZX 开着时按“应用到副屏”，提示“副屏被 TURZX 占用，先退出它”；退出 TURZX 后能连上（不行就重插 USB）
- [ ] 竖放、横放都试一遍，画面方向对
- [ ] 跑 10 分钟以上，延迟稳定在约 0.1 秒，不往上涨
- [ ] 带 `-sendside 600` 跑一次 `cooler_watch.py`，两块屏同时推时水冷屏照样 `finished`

程序：

- [ ] 先在窗口里把两块屏都“应用”上，再用 `-keep` 跑 1 小时以上（`-keep` 时推不推只看窗口里的开关）
- [ ] “空闲后熄屏”选 5 分钟：到时间两块屏变黑，动一下鼠标恢复
- [ ] 添加一个 `.huiye`、一个视频、一张图片，都能显示
- [ ] 五个场景的每一页都能在支持的屏上显示；第一次打开没有自己重开；匣中雨林的“风格”（1.5 像素一格）格子大小均匀；光线“时间”选“循环”，一圈 1 分钟，光线跟着转
- [ ] 第一次运行“天气”是关的，天气的数是 `--`；打开后“位置”一行出现城市，“天气 · 今天”有数；“城市”填一个不存在的名字，显示 `找不到“…”`；关掉后天气的数回到 `--`
- [ ] 场景选项“下雨”选“一直下雨”：水冷屏的窗户淋湿、光线变暗；副屏（滤镜选“无”）出现雨水滤镜；选“不下雨”后都消失（雨量 20 秒渐变）
- [ ] 点关闭按钮收到右下角，单击图标回来，右键能退出；开着时再双击一次 exe，叫出的是原来的窗口
- [ ] 删一张图、一个文件夹场景：图没了，场景进了回收站；从回收站放回去，几秒后重开，场景又在列表里
- [ ] 把整个程序放进不能写的文件夹打开：五个场景都能用，不反复重开。再用管理员权限往 `Content/实时场景/` 放一个新的文件夹场景：提示“实时场景装不上：这个文件夹不能写，换个地方解压”，不重开，别的场景照常用。放开写权限再打开，它自己装上
- [ ] “设置 → 退出程序”后水冷屏回到原来的画面，副屏停止播放
- [ ] `推送记录.txt` 里没有反复出现的 `cut:`，`Player.log` 里没有异常
- [ ] 有条件的话，在一台没装过 TURZX 的电脑上试副屏（驱动问题，见第 14 节）

---

## 13. 踩过的坑

- **Mono 的子进程管道**：同时启动两个进程时，Mono 会把一次启动打开的管道交给另一个进程，第一个进程的读取方就会一直等第二个结束。所有子进程都在同一把锁下启动（`Child.cs:12`）。
- **Chocolatey 的 ffmpeg**：`chocolatey\bin` 里只是启动器，结束它会留下真正的 ffmpeg 一直跑。找 ffmpeg 时跳过这个目录（`Encoder.cs:51`）。
- **adb server 是共用的**：不能放进 Job Object，否则辉叶一退出就把 KANALI 也在用的 adb server 带走了。单独启动（`Cooler.cs:13-14`）。
- **被杀掉的程序留下的端口转发**：连接前先 `forward --list`，删掉旧的 `localabstract:rainforest`（`CoolerSender.cs:34-35`）。
- **pkill 匹配到自己**：`pkill -f rainforest_stream` 会匹配到执行它的 shell，所以写成 `rainforest_strea[m]`（`CoolerSender.cs:31`）。
- **Unity 编辑器会杀掉 KANALI 的 adb**：装了 Android Build Support 的 Unity 带着自己的 adb。Preferences > External Tools 里的 **Kill external ADB instances** 打开时，编辑器启动、扫描设备（比如手机蓝牙断开一下）都会把 `KANALI\bin\adb.exe` 当成外来的 adb 结束掉；**Kill ADB server on exit** 打开时，编辑器和 batchmode 打包一退出就 `adb kill-server`。【作者实测】2026-12-12 三次断线都是这样来的。最糟的一次，Unity 的 adb 和重新拉起的 KANALI adb 同一秒去连水冷屏，水冷屏那头的 adb 卡在 offline，`reconnect`、`kill-server` 都救不回来，只能重启电脑或拔插 USB（KANALI 占着 COM3，`pnputil /restart-device` 会被否决）。**打开 Unity 或跑 batchmode 之前，先把这两项都关掉。**它们是 Unity 的个人设置，存在 `HKCU\Software\Unity Technologies\Unity Editor 5.x` 的 `AndroidADBKillExternalInstance_*` 和 `AndroidADBKillServerOnExit_*`。本工程只打 Windows 版，不需要 Android 模块。
- **Windows 的 WMI 和 CCleaner**：反复调用 tasklist 或 WMI，会让 WmiPrvSE 和 CCleaner 的服务一起忙起来（作者的经验）。测试脚本查进程是否还活着，直接用 `OpenProcess` + `GetExitCodeProcess`（`cooler_watch.py:9-12`）。
- **没有新画面时屏幕会以为断线**：比如开着选文件的对话框。编码器每 400 ms 重发上一帧，最多约 60 秒（`Encoder.cs:29-30`）。
- **旧数比没有数更糟**：读数超过 15 秒没更新就显示 `--`（`CoolerReadings.cs:21`）。
- **副屏的 DES、空包、旧回复、帧率**：见 6.7。
- **副屏没回应时先查自己的代码**，不要先怀疑线。
- **TURZX 退出时可能把副屏关掉**：屏还能报名字，但不接受命令，要重插 USB。
- **16 位 PNG**：Unity 自己的导入器会把 16 位截成 8 位，暗部出色带。`MakeScenePack` 自己读 PNG（`MakeScenePack.cs:78-81`）。`depth.png`、`sunmap*.png`、`screens.png` 存的是编码过的数据，做包时不压缩、不按光图换算、用点采样（`MakeScenePack.cs:73-74`）。
- **`_Secs` 会回绕**：shader 里的时间每 1000π 秒回到 0（`ScenePage.cs:60`）。动画的频率要用 `Hz()`、`Pace()` 取整到回绕时正好走完整圈，不然每隔约 52 分钟跳一下（`Layers.hlsl:62, 150`）。
- **1.5 像素一格不能直接画**：直接按 1.5 像素取格子，格子会一宽一窄。先一格一像素画小图，再用 `CellUp.shader` 按面积摊开（9.1）。
- **`JsonUtility` 读不了 `null`**：Open-Meteo 的数组里有 `null`，先替换成 -999 再读（`WeatherReadings.cs:59`）。
- **中文输入法**：设置页的“城市”框获得焦点时设 `Input.imeCompositionMode = On`，中文输入法才能往这个自己画的输入框里打字，离开后换回 `Auto`（`WindowOptions.cs:143`）。
- **重新打包会覆盖成品的 Content**：在 `Build/辉叶 <版本>/` 里加的东西会丢；那个 `辉叶.exe` 开着时打包会失败。
- **第一次打开工程**：先打开 `Assets/App/Main.unity` 再按 Play。
- **实时 3D 放不进仓库**：最早的图书馆是实时 3D，网格远超 GitHub 的大小限制。现在的两个场景包都是 Blender 渲染的分层图片，每帧一次全屏绘制，不放模型和灯光（`Layers.shader:1`，`.gitignore:30`），显卡占用见第 0 节的实测。

---

## 14. 已知问题和下一步

P1 = 先做，P2 = 应该做，P3 = 以后再说。

| 优先级 | 问题 | 在哪 | 打算 |
|---|---|---|---|
| P1 | 水冷屏卡在 offline 时辉叶只会每 3 秒等一次，不会自己恢复，也不告诉用户该做什么；读风扇日志的 logcat 卡住（不断开也不出字）时永远不会重连 | `Cooler.cs`、`CoolerSender.cs`、`CoolerReadings.cs:34` | 区分「找不到」和「offline」，offline 一会儿先试一次 `reconnect offline`，再提示关 Unity、拔插 USB 或重启；logcat 10 秒没输出就重连；发现 Unity 开着且那两个设置打开时提醒 |
| P1 | 公开仓库少了 `Assets/Library3D/` 等被排除的文件夹，还没在一份干净的克隆上完整打开、编译、打包过（只用 grep 查过没有依赖；两个 shader 名还带 `Library3D/` 前缀，`Flat.shader:2`、`Layers.shader:2`） | 整个工程 | 接手后第一件事：干净克隆 → 打开 → Play → 打包 |
| P1 | 副屏在没装过 TURZX 的电脑上能不能用（Windows 会不会自动绑定 WinUSB）没验证 | `SidePanel.cs` | 找一台干净的电脑试，结果写进 README 和本文件 |
| P2 | 两个场景水冷屏图层的 Blender 源文件没公开（`library.blend`，以及它旁边的 `eye.json`、`setup.json`、`room.json`、`room.bin`），水冷屏图层和 `air_maps.py` 的形状图没法从仓库重新渲染。副屏的 `glass_leaves.py` 可以 | `Blender~/room_layers.py`、`Blender~/air_maps.py` | 公开这些文件 |
| P2 | `cooler_watch.py` 给设备时间和日志时间都拼上 `2026-`。【推论】跨年那几分钟里，12 月的日志会被算成比 1 月的“现在”还晚，年龄变成负数，过期的数据查不出来；闰年的 2 月 29 日拼成 `2026-02-29` 会解析失败，连续三次就中断测试 | `cooler_watch.py:17-18` | 年份从设备的 `date` 取，日志月份比当前月份大时减一年 |
| P2 | 只有 NVENC 在真机上验证过；AMD、Intel、libx264 没试 | `Encoder.cs:52-55` | 有机器时测 |
| P2 | 数据来源第一次读取失败后，这次运行就一直停用（比如不是 NVIDIA 显卡时的显卡读数）；水冷屏的读数从 0.1.1 起会一直重试，天气自己处理失败、也会一直重试 | `Readings.cs:54` | 失败后隔一段时间重试 |
| P2 | `Readings.cs:13` 的注释说登记到 `Known` 就能在窗口里选，实际要加到 `Choice` | `Readings.cs:13, 29` | 改注释，或者让 Choice 自动包含 Known |
| P2 | 程序目录必须可写；装进 Program Files 时，添加的视频、“我的模板”和文件夹场景都写不进去 | `Page.cs:48`、`WindowLibrary.cs:91, 103` | 用户内容考虑挪到 LocalLow |
| P2 | `Content/主题风格.json` 里有 15 个 KANALI 视频的标题（没有视频本身），还引用了没随程序带的字体 "HarmonyOS Sans Thin"（找不到时会换别的字体） | `Assets/StreamingAssets/Content/主题风格.json` | 清理成只有自己的背景 |
| P2 | `Content/HUD/水冷屏/三项 · 左下 2/` 是旧版本：没有 `group`、`role` 字段，json 里的 `name` 还是“三项 · 左下”；`make_huds.py` 不生成它，但它进了公开仓库和 0.1 的发布包 | 该文件夹 | 决定删掉还是重新生成 |
| P2 | 场景包正在显示时再导入同名的新包，会先删旧文件夹再关旧的 AssetBundle，Windows 允不允许没测过 | `ScenePage.cs:172`、`App.cs:105` | 测一次；有问题就先关再删 |
| P2 | 做场景包时不检查名字开头结尾的点和空格，这样的包能做出来却导入不了 | `MakeScenePack.cs:20` 对比 `ScenePage.cs:164` | 和导入时的规则统一 |
| P3 | “导入调色表”需要没公开的 `Blender~/out/`；`palette.py` 的输入 `palette.js` 也不在仓库。两个结果 `Look.asset`、`Palette.asset` 已经在仓库里，一般用不着 | `MakeScenePack.cs:60-64` | 需要时再公开输入 |
| P3 | 场景包解包时保留 `.mp4/.webm`，但目前没有代码读它们 | `ScenePage.cs:156` | 要么用上，要么从白名单拿掉 |
| P3 | 匣中雨林只有水冷屏的画面，副屏上选不到它 | `Content/场景/匣中雨林/scene.json` 的 `parts` | 要的话做副屏图层 |
| P3 | WINDSPEED 以 SPEED 结尾，进度条和圆环按 10240 算满格，放进去几乎是空的 | `Hud.cs:55` | 给风速单独定一个满格值 |
| P2 | 三个文件夹场景只在作者的 RTX 5070 Ti 上跑过，AMD、Intel 显卡没试 | `实时场景/` | 有机器时测，占用写进 README |
| P3 | 三个文件夹场景的副屏页只能竖放 | `XmasPage.cs`、`FishPages.cs`、`DaikokuDashPage.cs` | — |
| P3 | 文件夹场景和辉叶的版本绑在一起：`Huiye.dll` 里用到的类和方法改了名，场景要重做 | `LivePacks.cs`、`PageList.Types` | 改 `public` 的东西之前先想到它们 |
| P3 | 副屏没有温度保护 | `CoolerSender.cs:59-79` | 它和散热无关；要不要加，问作者 |
| P3 | 有些设置没有界面：`wallAllDay` 只能改 settings.json；`hudX`、`hudY` 一直是 0；`Hud.Saved` 是检查用的开关，从来没被设成 true | `Settings.cs:13, 19`、`Hud.cs:31` | — |
| P3 | `import_media.py` 有些转换需要 N 卡；`thumbs.py` 写进仓库的 Content；发布包里的视频卡片没有缩略图是正常的 | `Tools~/` | — |
| P3 | 还没做的功能（作者的计划）：启动画面的样式、游戏帧数（`FPS` 没有来源）、瀑布模式、更多带主题的 HUD | `Readings.cs:27` | — |

还没确认、要问作者的：

- `Build/场景包/雨林图书馆.huiye` 里的 `layers.pack` 是压缩过的，而现在的 `MakeScenePack.cs:42` 写的是不压缩，这个文件是不是用旧代码做的。
- 场景包里的许可说明该放哪：只有 `HUD/` 和 `字体/` 会被带进包里（`MakeScenePack.cs:40`）。

---

## 15. 给接手的 AI 和开发者

- 先读完这一份，再去读要改的代码。程序代码不多，`Assets/App` 和 `Assets/Layers` 合起来两千六百多行（C# 和 shader）。
- 代码注释是英文，解释的是“为什么”。改代码时保留它们，新代码也这样写。改动尽量小；`Tools~/` 里的 Python 工具只用标准库，保持这样。
- 设备的规矩（第 1 节）没有例外：
  - KANALI 开着；不 root、不刷机、不停 `com.baiyi.homeui.tkcfanhomeui`
  - 水冷屏的自动停止规则（6 秒、80 °C、降到 72 °C 才恢复）不删、不放宽
  - 副屏只用 8 个已有命令；11、12、13、125 不发
  - 不确定一条 adb 命令或 USB 命令会对设备做什么，就不要发，先问作者
- 改了推流代码，先用 `Tools~/cooler_watch.py` 在真机上跑完，`RESULT finished` 才算过。跑的时候别开 Unity 编辑器。
- 测试脚本里查进程，不要轮询 tasklist 或 WMI。
- 天气默认关，关着时不联网。打开后：按 IP 定位的请求不带别的数据；查地名只发城市名；查天气只发取到 0.1 度的坐标。和所有联网请求一样，这几个服务（ipwho.is、get.geojs.io、Open-Meteo）能看到用户的 IP 地址。改天气代码时守住这几条（`WeatherReadings.cs:9-10`）。
- 副屏不回应时，先查自己的协议代码。
- 显卡占用压到最低。能用分层图片做的场景就用分层图片，一次全屏绘制。要放会动的模型，做成文件夹场景，不动的部分照样预先渲染。改完用 `LayerShot.Cost` 量一下每帧耗时。
- KANALI、TURZX 的素材永远不进仓库、不进发布包、不进场景包。提交前看一眼 `git status`，`Assets/StreamingAssets/Content/` 下不该出现 `水冷屏/`、`侧屏/`、`图标/KANALI/`、`字体/导入/`、`缩略图/`、`我的模板`、`实时场景/`。
- 这些名字不要随便改，改了会破坏已有的文件：
  - 数据名（CPUTEMP 等），TURZX 主题靠它们
  - `settings.json`、`scene.json`、`theme.json` 的字段名
  - `Window.Title`（会让用户设置换文件夹）
  - Unity 版本（场景包和 6000.7.0f1 绑定）
  - `Huiye` 这个程序集名（文件夹场景引用它）
- 不要提交 `Build/`，也不要把 `Build/` 里的文件夹直接发给别人。
- 文中的行号会漂，对不上时按类名、方法名搜。
- 改了行为，顺手更新本文件对应的章节。

---

## 作者

- 小红书：-归墟（小红书号 333738742） https://www.xiaohongshu.com/user/profile/5ef75c40000000000100223c
- GitHub：[kikyo78](https://github.com/kikyo78)

想参加内测、提问题、有别的同款屏幕想适配的，到小红书主页私信或在笔记下面评论。代码问题也可以在 GitHub 提 Issue。
