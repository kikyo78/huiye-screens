# 辉叶 交接文档

写给第一次接手这个项目的人或 AI。读完这一份，应该能看懂项目、从源码跑起来、放心地改、在真机上测、打包发版。

- 核对日期：2026-12-12，程序版本 0.1（内测版）。
- `文件:行号` 指这一天的代码。代码一改行号就会漂，对不上时按名字搜。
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

每块屏的画面 = 背景 + HUD（文字和数据）。背景可以是实时渲染的场景、视频或图片。程序在显卡上把画面画好，转成 NV12，交给 ffmpeg 编成 H.264，再推给屏幕。场景是几层预先渲染好的图片，每帧一次全屏绘制，按当前时间混合光线，不放实时 3D 模型。

![真机上的水冷屏](docs/real.gif)

**现状**

- 0.1.1 内测版，只有 Windows 64 位。两块屏都在作者的真机上跑通了。
- 更新记录：0.1（2026-12-12）第一次公开；0.1.1（2026-12-12）KANALI 装在哪个文件夹都能找到，先开辉叶、后开 KANALI 时温度会自己接上，不用重开。
- 公开仓库：https://github.com/kikyo78/huiye-screens
- 发布页：https://github.com/kikyo78/huiye-screens/releases/latest （最新 tag `v0.1.1`，附件 `huiye-0.1.1-windows-x64.zip`，约 82 MB）
- 【作者实测，2026-12-12，作者的电脑：Windows 11 Pro、RTX 5070 Ti】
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
6. 显卡占用压到最低：场景用分层图片加一次全屏绘制，不放实时模型和灯光。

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
| 找不到 KANALI 的 adb.exe | 不连接 | 没有找到 KANALI：请先打开它，水冷屏要靠它连接 | `CoolerSender.cs:17` |
| 超过 15 秒没收到风扇数据，或者从没收到过（年龄记为 999） | 不连接 | 没有收到水冷屏的数据：请打开 KANALI，并检查连接 | `CoolerSender.cs:17`，`CoolerReadings.cs:12-14` |
| 从没收到过风扇数据（`Danger` 里的后备检查） | 不开始。`Missing` 先查，999 > 15 已经被上一行拦下，所以这行文字实际看不到【推论】 | 正在等水冷屏的风扇数据 | `CoolerSender.cs:20`，`Sender.cs:38` |
| 小风扇设定超过 6 秒没更新 | 马上停 | 小风扇没有在更新，已停止推送 | `CoolerSender.cs:15`（`Silent = 6`），`:20` |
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

需要：Python 3.8 或更新（脚本用了 `:=`），只用标准库；KANALI 不在默认目录时，先把环境变量 `KANALI` 设成它的文件夹；`-keep` 模式还要 PowerShell。先关掉已经开着的辉叶，打包设置了单实例（`Build.cs:14`）。

```powershell
# 在仓库根目录运行。推水冷屏 600 秒，图片存到 Build/watch（Build/ 已被 .gitignore 排除）
python -X utf8 Tools~/cooler_watch.py "Build/辉叶 0.1.1/辉叶.exe" 600 Build/watch

# 同时推副屏：多出来的参数原样交给辉叶（加 -keep 时不传）
python -X utf8 Tools~/cooler_watch.py "Build/辉叶 0.1.1/辉叶.exe" 600 Build/watch -sendside 600

# 像用户那样启动（推不推由窗口里的开关决定），跑完一切正常就让辉叶继续开着
python -X utf8 Tools~/cooler_watch.py "Build/辉叶 0.1.1/辉叶.exe" 3600 Build/watch -keep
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

- HUD 缓慢漂移：只对水冷屏生效，±12 像素，x 和 y 的周期大约 30 分钟和 48 分钟；像素风格下按像素块的整数倍移动（`App.cs:92-94`）。
- 设置里的“防烧屏”：每小时在最近用过的两个背景之间轮换，只在“不切换”模式下生效（`App.cs:80`）。
- 设置里的“电脑空闲多久后熄屏”：按 Windows 最后一次键鼠输入计时。熄屏时两块屏画黑，帧率降到 4；推流不断，发出去的是黑画面（`App.cs:74-82`）。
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

1. 从发布页下载 `huiye-0.1.1-windows-x64.zip`，解压到一个普通文件夹，比如 `D:\辉叶 0.1.1`。程序会往自己的 `辉叶_Data/StreamingAssets/Content` 里写东西（添加的视频图片、“我的模板”、解包的场景包），所以文件夹要可写。放进 `C:\Program Files` 可能写不进去【推论，没测过】。
2. 装 ffmpeg：`winget install Gyan.FFmpeg`，或者把 `ffmpeg.exe` 放到 `辉叶.exe` 旁边。装完重开辉叶。
3. 水冷屏：KANALI 开着（装在哪个文件夹都行，找法见 1.1 的“adb”一条）。
4. 副屏：先退出 TURZX，两个程序不能同时用这块屏。退出 TURZX 后副屏不亮，就重新插一下它的 USB。
5. 运行 `辉叶.exe`，在“屏幕”页上方选“水冷屏”或“副屏”，按右上角的“应用到水冷屏 / 应用到副屏”。出现绿点和“正在水冷屏上显示”就是在显示了。按“停止”，水冷屏回到原来的画面。

### 2.2 从源码运行

| 需要 | 版本 | 用来 |
|---|---|---|
| Unity | 6000.7.0f1（`ProjectSettings/ProjectVersion.txt:1`） | 运行、打包、做场景包 |
| ffmpeg | 要支持 `-stats_mux_pre`（`Encoder.cs:23`），旧版没有这个参数；N 卡要带 `h264_nvenc` | 推流 |
| KANALI | 装在默认目录 | 水冷屏、CPU 温度 |
| Python | 3.8 或更新 | `Tools~/` 里的脚本 |
| Blender | 5.x，最好是 NVIDIA RTX 显卡（OptiX）；别的显卡上 Cycles 会退回 CPU，很慢 | 重新渲染场景图层，可选 |
| Git Bash、JDK 17+、Android 的 `android.jar` 和 `d8.jar` | 见 11.3 | 重新编译接收端，可选 |

步骤：

1. `git clone https://github.com/kikyo78/huiye-screens.git`
2. Unity Hub → Add → 选仓库根目录，用 6000.7.0f1 打开。第一次打开要导入很久，会生成 `Library/`。
3. 先打开 `Assets/App/Main.unity`，再按 Play。直接按 Play 进的是空场景。`Main.unity` 丢了或坏了，用菜单 `雨林图书馆/做启动场景` 重新生成（`Build.cs:11`）。

编辑器里和成品的区别：

- `Content` 文件夹是 `Assets/StreamingAssets/Content`（`Page.cs:34`）。窗口里添加的视频图片和“我的模板”会落进被 .gitignore 排除的文件夹（`.gitignore:12-20`），不会被误提交。
- 编辑器和成品用同一个 persistentDataPath（公司 Huiye、产品名 辉叶），所以设置、HUD 工作副本、推送记录是共用的（`Settings.cs:21`，`ProjectSettings/ProjectSettings.asset:16-17`）。
- “点关闭按钮时最小化”只对成品生效，编辑器里不拦截退出（`Window.cs:60-61`）。
- 同一时间只能有一个辉叶推水冷屏，编辑器和成品之间也一样（互斥体，见 4.6）。副屏没有这样的锁，不要同时从编辑器和成品推副屏。
- 打开 Unity 编辑器会重启 adb server。如果这时成品正在推水冷屏，推流会断一下再自己连上（【作者实测】，重连逻辑见 5.6）。
- ffmpeg 最省事的是放在 PATH 里。装完 ffmpeg 要重启 Unity，它启动时拿到的 PATH 里还没有。

Unity 菜单都在“雨林图书馆”下：

| 菜单 | 做什么 | 代码 |
|---|---|---|
| 做启动场景 | 新建 `Assets/App/Main.unity`（一个物体“程序”，挂 `App` 和 `Window`），设为唯一的打包场景 | `Build.cs:11` |
| 打包程序 | 打包到 `Build/辉叶 <版本>/辉叶.exe`（版本号是 `Window.Version`），见 11.2 | `Build.cs:12-18` |
| 做场景包… | 见第 9 节和 `做场景包.md` | `MakeScenePack.cs:13` |
| 导入调色表（所有场景共用） | 需要没公开的 `Blender~/out/`，新克隆的仓库里用不了，也用不着 | `MakeScenePack.cs:57` |

命令行参数（测试用，`App.cs:27`）：

- `-send 600`：启动后推水冷屏 600 秒，到时间自己停，不改窗口里保存的开关
- `-sendside 600`：副屏同理

### 2.3 第一次运行是什么样

- 窗口默认 1440×900，可以调大小，按系统 DPI 缩放（`Build.cs:14`，`Window.cs:70`）。左侧导航是“屏幕 / 状态 / 设置”（`Window.cs:75`）。
- 默认背景和 HUD（`Settings.cs:17`）：
  - 水冷屏：背景“雨林图书馆 · 像素”，HUD“三项 · 左下”
  - 副屏：背景“雨林图书馆 · 像素”，HUD“雨林图书馆 · 大字”
- 不按“应用到…”就什么都不发，`send`、`sendSide` 默认是 false（`Settings.cs:20`）。中间只是预览，预览上方一行写着当前状态（`WindowDesk.cs:36`），比如：
  - 这里是预览。点右上角“应用到水冷屏”，真的屏幕才会显示
  - 没有找到 KANALI：请先打开它，水冷屏要靠它连接。可以先在这里布置，接上以后再应用
- 按下“应用到…”以后：显示“正在连接水冷屏”，连上后出现绿点和“正在水冷屏上显示”，预览上方显示“每秒 N 帧，延迟 X 秒”（`WindowDesk.cs:28-36`）。开关会保存，下次启动自动继续（`App.cs:27`）。
- “状态”页显示各项读数。底部一行说明水冷屏数据有没有到（`WindowOptions.cs:116-118`）。
- 第一次运行会在 `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\` 下生成 `settings.json` 等文件，见 4.7。

---

## 3. 目录地图

### 3.1 仓库里有的

| 路径 | 是什么 |
|---|---|
| `README.md` | 对外介绍 |
| `HANDOFF.md` | 本文件 |
| `做场景包.md` | 做场景包的说明 |
| `许可.md`、`LICENSE` | GPL-3.0，加一条和 Unity 引擎结合的附加许可；字体是 OFL；副屏协议参考的 MIT 声明 |
| `docs/` | README 用的图：logo、真机动图、截图 |
| `Assets/App/` | 程序本体：`App.cs`（主循环）、`Page.cs`（背景的基类）、`Settings.cs`。`Main.unity` 是启动场景，只有一个物体“程序”，挂 `App` 和 `Window` |
| `Assets/App/Editor/Build.cs` | 菜单“做启动场景”“打包程序” |
| `Assets/App/Hud/` | `Hud.cs`：theme.json 格式、绘制、找模板。`Parts.cs`：9 种组件 |
| `Assets/App/Pages/MediaPages.cs` | 视频和图片背景。新写的 Page 也放这个文件夹 |
| `Assets/App/Readings/` | 数据来源：`Readings.cs`、`CoolerReadings.cs`、`WindowsReadings.cs`（里面还有 `NvidiaReadings`） |
| `Assets/App/Send/` | 推流：`Sender.cs`、`CoolerSender.cs`（含 `SideSender`）、`Encoder.cs`、`Cooler.cs`（adb）、`SidePanel.cs`（WinUSB）、`Child.cs`（Job Object） |
| `Assets/App/Text/` | `Pen.cs`（立即模式绘图）、`Fonts.cs`（直接读字体文件）、`TextLayer.cs`（带辉光的文字层）、`Flat.shader`（7 个 pass：文字、图片、模糊、叠加、圆角、镜像/滤镜/旋转、NV12） |
| `Assets/App/Window/` | 窗口，4 个 partial 文件：`Window.cs`、`WindowDesk.cs`（屏幕页中间和顶栏）、`WindowLibrary.cs`（左栏）、`WindowOptions.cs`（右栏、状态页、设置页）。`icon.png` 是程序图标，`Resources/logo.png` 是窗口左上角的标志 |
| `Assets/Layers/` | 分层场景：`ScenePage.cs`（读包、解包、渲染）、`Hours.cs`（一天里的光线表）、`Wall.cs`（植物墙灯）、`Monitors.cs`（画面里三台小电脑的内容）、`Layers.shader`（pass 0 房间，pass 1 毛玻璃）、`Layers.hlsl`（场景包自带 shader 要 include 的公共部分）、`Resources/Common/`（`Look.asset` 胶片调色表、`Palette.asset` 限色调色板，所有场景共用） |
| `Assets/Layers/Editor/` | `MakeScenePack.cs`（做场景包、导入调色表），`LayerShot.cs`（出预览图、测每帧耗时，没有菜单入口） |
| `Assets/StreamingAssets/Content/` | 运行时内容，成品里是 `辉叶_Data/StreamingAssets/Content`。仓库里有：`HUD/水冷屏/`（7 套布局）、`主题风格.json`、`场景/雨林图书馆/`（做好的场景包）、`字体/开源/`（OFL 字体，许可证原文在 `授权/`） |
| `Assets/StreamingAssets/接收端/stream.jar` | 推到水冷屏上的接收端。程序用的是这一份（`App.cs:26`） |
| `Assets/Settings/`、`Assets/InputSystem_Actions.inputactions` | Unity URP 模板带来的。`ProjectSettings/QualitySettings.asset:51, 105` 引用了 `Assets/Settings/` 里的 `Mobile_RPAsset` 和 `PC_RPAsset`，`ProjectSettings/GraphicsSettings.asset:75` 引用了 `UniversalRenderPipelineGlobalSettings`，不要删 |
| `Packages/`、`ProjectSettings/` | Unity 工程设置 |
| `Scenes~/雨林图书馆/` | 场景包的源文件：`scene.json`，`水冷屏/`、`副屏竖放/`、`副屏横放/` 三组 16 位 PNG 图层，`HUD/侧屏/` 三套布局。名字以 `~` 结尾的文件夹 Unity 不会导入 |
| `Blender~/room_layers.py` | 渲染水冷屏的图层。需要没公开的 `library.blend` 和它旁边的几个 json/bin 文件 |
| `Blender~/glass_leaves.py` | 渲染副屏的毛玻璃和叶子，程序化生成，不需要 .blend，可以直接跑 |
| `Blender~/export_unity.py` | 给旧版实时 3D 用的；它也写出 `lut.bytes`，“导入调色表”要用 |
| `Blender~/palette.py` | 生成限色调色板表，输入 `palette.js` 不在仓库里 |
| `Blender~/logo/` | logo 候选图 `logo_b.png` 和生成用的提示词 `prompt.txt` |
| `Tools~/cooler_watch.py` | 真机测试时独立盯着水冷屏，见 1.4 |
| `Tools~/make_release.py` | 把打包好的程序打成发布用的 zip，见 11.4 |
| `Tools~/make_huds.py` | 生成 `Content/HUD/水冷屏/` 的 6 套和 `Scenes~/雨林图书馆/HUD/侧屏/` 的 3 套布局 |
| `Tools~/import_media.py`、`nrbf.py`、`known_colours.json` | 从本机装好的 KANALI、TURZX 里导入素材，结果只能本机用。`.turtheme` 用 `nrbf.py` 当纯数据解析，不执行文件里的东西 |
| `Tools~/thumbs.py` | 给视频生成缩略图，写进 `Content/缩略图/`。需要 PATH 里有 ffmpeg |
| `Receiver~/Stream.java`、`build.sh` | 水冷屏接收端的源码和编译脚本 |

本机生成、不进仓库的：`Library/`、`Temp/`、`Logs/`、`UserSettings/`、`obj/`、`Build/`、`*.csproj`、`*.sln`、`*.slnx`（`.gitignore:1-10`）。

### 3.2 故意不放进仓库的（作者本机还有）

| 什么 | 为什么 | `.gitignore` |
|---|---|---|
| `Content/水冷屏/`、`Content/侧屏/`、`Content/图标/KANALI/`、`Content/字体/导入/`、`Content/缩略图/` | KANALI、TURZX 的素材，不是我们的，只能本机自己用 | `:12-17` |
| `Content/HUD/*/我的模板*/` | 用户自己存的模板，可能带着 TURZX 主题的图片 | `:18-19` |
| `Content/**/*.meta` | Unity 给 Content 生成的 meta 文件 | `:20` |
| `Blender~/**/tmp/`、`Scenes~/**/tmp/`、`Blender~/out/`、`Blender~/out_full/` | 渲染的中间结果，可以重新生成 | `:22-26` |
| `Assets/Library3D/` | 旧版实时 3D 图书馆原型，已被分层图片替代；网格远超 GitHub 的 100 MB 限制 | `:28-30` |
| `Assets/TutorialInfo/`、`Assets/Readme.asset`、`Assets/Scenes/`（SampleScene） | Unity 模板留下的，没用 | `:36-42` |
| `Blender~/codex/`、`Blender~/side/`、`side_wall.py`、`side_things.py` | 副屏的旧做法，现在的流程不用 | `:43-46` |
| `Blender~/logo/logo_a.png`、`logo_c.png`、`logo_d.png` | 没选中的 logo 草稿 | `:47-49` |
| `Receiver~/stream.jar` | `build.sh` 的输出，程序用的是 `Assets/StreamingAssets/接收端/stream.jar` | `:50-51` |
| `Content/字体/开源/NotoSansCJK-Regular-1.otf` | 没用到，Apache 许可，Noto Sans SC 已经覆盖了同样的字 | `:52-53` |

作者本机的 `Content` 里有上面这些厂商素材，所以本机打包出来的 `Build/辉叶 <版本>/` 里也有。不要直接分享 `Build/` 里的文件夹，发布一律用 `Tools~/make_release.py` 打出来的 zip。

---

## 4. 架构

### 4.1 主要的类

| 类 | 文件 | 职责 |
|---|---|---|
| `App` | `Assets/App/App.cs` | 主 MonoBehaviour。两个 `Output`（水冷屏、副屏），每个有背景页、右半面、HUD、屏幕设置。每帧绘制，每秒检查一次（空闲、自动切换、防烧屏），窗口回到前台时重新扫描文件。目标 30 帧 |
| `Window`（4 个 partial 文件） | `Assets/App/Window/Window*.cs` | 整个窗口用 `Pen` 自己画，不用 Unity UI。有变化时当帧重画，另外在前台每 0.1 秒、在后台每 1 秒重画一次；拖动时帧率临时升到 60（`Window.cs:62-65`） |
| `Page`、`PageSource`、`PageList` | `Assets/App/Page.cs` | 背景的抽象。用反射找出所有有无参构造函数的子类（`Page.cs:36`） |
| `MediaPages`、`VideoPage`、`PicturePage`、`FilePage` | `Assets/App/Pages/MediaPages.cs` | 视频（Unity `VideoPlayer`，循环，静音）和图片 |
| `ScenePage`、`ScenePacks`、`SceneInfo` | `Assets/Layers/ScenePage.cs` | 场景包：读取、解包、渲染（AssetBundle 加一次全屏 `Graphics.Blit`）。同一个包同时开在两块屏上时只加载一次 |
| `Hours`、`Wall`、`Monitors` | `Assets/Layers/*.cs` | 一天中各时刻的光线表、植物墙灯光、画面里三台小电脑的内容 |
| `Hud`、`Parts` | `Assets/App/Hud/*.cs` | HUD 的数据格式（theme.json）、绘制、找模板；组件工厂 |
| `Pen`、`Fonts`、`FontFile`、`TextLayer` | `Assets/App/Text/*.cs` | 立即模式绘图（GL）；直接从字体文件读字形（SDF）；带辉光的文字层，内容变了才重画 |
| `Readings`、`ReadingSource`、`CoolerReadings`、`WindowsReadings`、`NvidiaReadings` | `Assets/App/Readings/*.cs` | 数据来源，见第 7 节 |
| `Sender`、`CoolerSender`、`SideSender` | `Assets/App/Send/Sender.cs`、`CoolerSender.cs` | 每块屏一个后台线程：连接、监视、清理、重连 |
| `Encoder` | `Assets/App/Send/Encoder.cs` | RenderTexture → NV12 → ffmpeg → 一帧一帧的 H.264 |
| `Cooler` | `Assets/App/Send/Cooler.cs` | 调用 KANALI 自带的 adb |
| `SidePanel` | `Assets/App/Send/SidePanel.cs` | 副屏的 WinUSB 协议 |
| `Child` | `Assets/App/Send/Child.cs` | 子进程放进 Job Object，辉叶结束时 adb、ffmpeg 跟着结束 |
| `Settings`、`PageStyle` | `Assets/App/Settings.cs` | `settings.json`、`主题风格.json` |
| `Build`、`MakeScenePack`、`LayerShot` | `Assets/App/Editor/Build.cs`、`Assets/Layers/Editor/*.cs` | 只在编辑器里用：打包程序、做场景包、出预览图和测帧时间 |

### 4.2 一帧里发生什么

`App.LateUpdate`（`App.cs:66-70`）：

1. 把设置交给各处（温度单位、网卡、时间、风、墙灯），`Readings.Tick()` 让每个数据来源按自己的间隔读一次。
2. 设置改过的，1 秒后写盘；HUD 改过的，1 秒后存工作副本。
3. 每秒一次 `EverySecond`：判断电脑是否空闲（熄屏）、自动切换背景、防烧屏轮换（`App.cs:72-83`）。
4. 每块没熄屏的屏执行 `Draw`（`App.cs:87-96`）：
   1. 背景 `Page.Draw` 画进这块屏的 RenderTexture。开了镜像或滤镜，先画进 `work`，再用 `Flat.shader` 的 pass 5 处理。左右两面放不同内容时各画一半再拼起来。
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

另外，打包时打开了 Unity 的 Force Single Instance（`Build.cs:14`）。

### 4.7 用户文件和日志

| 内容 | 位置 | 代码 |
|---|---|---|
| 设置 | `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\settings.json`。可读的 JSON，改动 1 秒后写盘 | `Settings.cs:21-23`，`App.cs:40` |
| 推送记录 | 同一目录的 `推送记录.txt`，格式 `MM-dd HH:mm:ss 名字: 内容`，超过 1 MB 删掉重来 | `Sender.cs:32`，`App.cs:26` |
| Unity 日志 | 同一目录的 `Player.log`（Unity 默认位置）。`Debug.LogError` 和异常都在这里 | — |
| HUD 工作副本 | 同一目录的 `正在用\水冷屏\`、`正在用\副屏竖放\`、`正在用\副屏横放\`，各一个 `theme.json` | `Hud.cs:36` |
| 我的模板 | `<程序>\辉叶_Data\StreamingAssets\Content\HUD\水冷屏\我的模板 N\`（副屏是 `HUD\侧屏\`） | `WindowLibrary.cs:91` |
| 自己添加的视频和图片 | `Content\水冷屏\视频\`、`Content\水冷屏\图片\`，副屏是 `Content\侧屏\…` | `WindowLibrary.cs:103`，`MediaPages.cs:10-11` |
| 视频缩略图 | `Content\缩略图\<同样的相对路径>.jpg` | `MediaPages.cs:34` |
| 场景包 | `Content\场景\<场景名>\`。放进去的 `*.huiye` 会自动解包，原文件改名为 `.huiye.done` | `ScenePage.cs:99-139` |
| 开机启动 | `shell:startup\辉叶.url` | `WindowOptions.cs:122` |

`推送记录.txt` 是排查推流问题的第一手材料。会出现的行（`Sender.cs:37-39`，`CoolerSender.cs:36, 45, 51, 70, 73, 76`）：

- `connected`（副屏是 `connected, <固件名>`）
- 每 10 秒一行：帧数、延迟，水冷屏还有风扇数据的年龄和 CPU 温度，副屏还有排队块数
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
4. `shell wm size` 要包含 `2240x1080` 或 `1080x2240`，否则报“这个型号的水冷屏还不支持（…），目前只支持 2240×1080”。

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
- 【作者实测】打开 Unity 编辑器会重启 adb server，推流会断，然后程序自己连回来。

### 5.7 出错时用户看到什么

这些文字显示在预览上方的状态行里。

| 文字 | 原因 | 怎么办 |
|---|---|---|
| 没有找到 KANALI：请先打开它，水冷屏要靠它连接 | 设置里没填、KANALI 没在运行、默认目录里也没有 `adb.exe` | 打开 KANALI；还不行就在 settings.json 的 `adb` 里填 KANALI 的文件夹 |
| 没有收到水冷屏的数据：请打开 KANALI，并检查连接 | 15 秒没有风扇数据，或者从没收到过 | 打开 KANALI，检查水冷屏的 USB |
| 正在等水冷屏的风扇数据 | `Danger` 里的后备文字。从没收到过风扇数据时上一行先出现，所以实际看不到【推论】 | — |
| 小风扇没有在更新，已停止推送 | 风扇设定超过 6 秒没更新 | 看 KANALI 是不是卡了或关了 |
| 读不到 CPU 温度，已停止推送 | CPU 温度超过 6 秒没来 | 同上 |
| CPU 太热，已停止推送 | CPU ≥ 80 °C | 降到 72 °C 及以下会自己恢复 |
| 另一个辉叶正在推送 | 互斥体被占 | 关掉另一个辉叶（包括编辑器里的） |
| 没有找到水冷屏 | adb 设备里没有跑着风扇应用的那台 | 检查连接 |
| 这个型号的水冷屏还不支持（…），目前只支持 2240×1080 | `wm size` 不对 | 目前不支持 |
| 接收程序没有启动 … | 8 秒内没等到 `ready`，后面附接收端的输出 | 看推送记录 |
| 水冷屏断开了 / 接收程序结束了 / 水冷屏没有显示画面 | 推流中断 | 会自动重连；反复出现就看推送记录 |
| 水冷屏没有回应 | adb 命令超时 | 会自动重连 |
| 没有找到 ffmpeg.exe | 程序目录和 PATH 里都没有 | 装 ffmpeg |

---

## 6. 副屏

依据：[phstudy/turing-smart-screen-cli](https://github.com/phstudy/turing-smart-screen-cli)（MIT，声明在 `许可.md`）。代码：`Assets/App/Send/SidePanel.cs`。

### 6.1 找设备、打开设备

- 直接调用 Windows 自带的 `setupapi` 和 `winusb.dll`，程序本身不装驱动（`SidePanel.cs:10, 21-24`）。
- 在设备接口 GUID `88BAE032-5A81-49f0-BC3D-A4FF138216D6` 下，找路径里有 `vid_1cbe&pid_0088` 的设备（`SidePanel.cs:17, 27-39`）。
- 同一厂商（1cbe）的其他型号会提示“这个型号的副屏还不支持（1cbe:xxxx），目前只支持 8.8 寸 480×1920”，不会硬推（`SidePanel.cs:41`，`CoolerSender.cs:62`）。窗口每 4 秒查一次设备在不在。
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
3. `Begin`（`SidePanel.cs:69-74`）：`StopFile`（111）和 `FileState`（112）都没回复，就报“副屏不接受指令：请先退出 TURZX，还不行就把副屏的 USB 线重新插一下”。然后等 `FileState` 变成 0，发透明 `Png`（102），发 `Rate`（15）= 60。
4. 每帧发 `Video`（121）。
5. 结束：`VideoEnd`（123）、`StopFile`（111），然后 `WinUsb_Free`（`SidePanel.cs:80-81`）。

### 6.5 竖放和横放

- 窗口上方有“竖放 / 横放”切换，只对副屏（`WindowDesk.cs:18`）。竖放画面 480×1920，横放 1920×480（`App.cs:29`）。
- 发给副屏的视频永远是 480×1920。横放时在 NV12 的 pass 里顺时针转 90°（`App.cs:69`，`Encoder.cs:44`）。
- 竖放和横放各自记住背景、HUD、是否改过（`Settings.cs:13` 的 `pageOther`、`hudOther`、`editedOther`，`App.cs:31-35`）。HUD 工作副本分别是 `正在用\副屏竖放` 和 `正在用\副屏横放`。
- 布局按 `width > height` 判断是给横放用的，只列出和当前方向一致的（`Hud.cs:38`，`App.cs:38`）。场景包按方向用 `side` 或 `sideWide` 那一份图层。

### 6.6 排队和延迟

- `Video` 的回复里带着屏上排队的块数。超过 3 块，就每 10 ms 用 `VideoState`（122）查一次，最多约 2 秒，还降不下来就报“副屏不再播放”（`SidePanel.cs:76-79`）。
- 窗口里的延迟 = 从画好到这一帧写进 USB 的时间 + 排队块数 × 1/30 秒（`CoolerSender.cs:70, 73`）。
- 5 秒没有一帧送出去，报“副屏没有接收画面”（`CoolerSender.cs:73`）。

### 6.7 写这部分代码时学到的

- Mono 的 `ICryptoTransform` 用过一次不会回到开头，所以每个命令新建一个加密器（`SidePanel.cs:61`）。
- 每个回复后面跟着一个空包。读回复时要跳过它，也要跳过属于别的命令的回复（`SidePanel.cs:64-65`）。
- 上一个程序可能留下没读走的回复，开始前要先清掉（`SidePanel.cs:54`）。
- 帧率设成和画面一样的 30，延迟会慢慢累积，代码注释说大约 4 分钟累积半秒（`CoolerSender.cs:69`）。【作者实测】设 60 时延迟稳定在约 0.1 秒，不设的话会涨到约 1 秒。
- 副屏“没有回应”的时候，先怀疑自己的协议代码，不要先怀疑线。（作者的经验）

### 6.8 和 TURZX 的冲突

- 两个程序不能同时用这块屏。TURZX 占着时，打开设备失败，错误码 5、8、32、170 都报“副屏正被 TURZX 占用，请先退出 TURZX”（`SidePanel.cs:46-47`）。其他错误码报“打不开副屏（n）”或“副屏没有回应（n）”。
- 屏能报出自己的名字、却不接受命令时，多半是 TURZX 退出时把它关掉了，要重新插 USB（`SidePanel.cs:71-72`）。
- 驱动：代码直接用 WinUSB，代码和文档里都没有装驱动的步骤。作者的电脑之前装过 TURZX。在没装过 TURZX 的电脑上 Windows 会不会自动给 1CBE:0088 绑定 WinUSB，还没验证（见第 14 节）。

### 6.9 副屏的出错文字

没有找到副屏；这个型号的副屏还不支持（…）；副屏正被 TURZX 占用，请先退出 TURZX；打不开副屏（n）；副屏没有回应（n）；副屏的接口不认识；副屏没有回应；副屏不接受指令：请先退出 TURZX，还不行就把副屏的 USB 线重新插一下；副屏已断开；副屏断开了（n）；副屏不再播放；副屏没有接收画面。都在 `SidePanel.cs` 和 `CoolerSender.cs:62, 73`。

---

## 7. 读数

### 7.1 来源

每个来源默认每秒读一次，都在主线程里调用（`Readings.cs:7, 49-53`）。

| 来源 | 数据名 | 怎么来的 |
|---|---|---|
| `CoolerReadings` | CPUTEMP、CPUCLOCK、CPUPWR、CPUVOLTAGE、GPUVOLTAGE、GPUFAN、MBTEMP、RAMCLOCK、HDDTEMP、HDDUSED、WATERPUMP、CPUFAN、COOLERFAN | 用 adb logcat 读水冷屏的日志。KANALI 每秒把数据发给水冷屏，水冷屏上的应用写进日志。`setFanSpeed---<值>` 是小风扇的设定（记为 COOLERFAN）；`---STATE_STATE---{json}` 里有 cpu、gpu、memory、disk、motherboard 和风扇、水泵的转速（`CoolerReadings.cs:17, 30-49`）。不需要驱动，不需要管理员权限，不改水冷屏上的任何东西 |
| `WindowsReadings` | CPULOAD、RAMLOAD、RAM、DOWNDSPEED、UPSPEED | `GetSystemTimes`、`GlobalMemoryStatusEx`、`NetworkInterface` 的 IPv4 统计（`WindowsReadings.cs:9-20`） |
| `NvidiaReadings` | GPUTEMP、GPULOAD、GPUPWR、GPUCLOCK、GPURAM、GPURAMLOAD | NVIDIA 驱动自带的 `nvml.dll`，第 0 块显卡（`WindowsReadings.cs:23-36`）。不是 N 卡就没有这些数 |
| 程序自己算 | TIME / CLOCK、DATE、DAY、HOUR、MINUTE、H1、H2、M1、M2、CPUMODEL、GPUMODEL、RAMMODEL、RAM_GB | 系统时间和 `SystemInfo`（`Readings.cs:32-47`） |

细节：

- STATE 里的风扇列表：名字里有 `Pump` 的记成 WATERPUMP，其他记成 CPUFAN（`CoolerReadings.cs:49`）。【推论】有好几个风扇时，后面的会覆盖前面的。
- 网速“自动”= 所有有网关的网卡加起来；设置里可以指定一块（`WindowsReadings.cs:12-18`）。
- 读数超过 15 秒没更新就清空，HUD 显示 `--`，旧数比没有数更糟（`CoolerReadings.cs:21`，`Readings.cs:34`）。
- 一个来源抛异常，这次运行里就永久停用它（`Readings.cs:52`）。比如启动时还没装 KANALI，或者不是 N 卡。装好以后要重启辉叶。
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

- 窗口里“显示哪个数据”的列表来自 `Readings.Choice`（`Readings.cs:28`，`WindowDesk.cs:166`）。显示名、单位、小数位在 `Readings.Known`（`Readings.cs:14-19`），别名在 `Readings.Name`（`Readings.cs:26`）。
- 有名字、没有来源的：FPS（游戏帧数）、Weather（天气，直接返回空，`Readings.cs:44`）、Volume（音量）、DRVLOAD。
- 进度条和圆环的满格值按名字后缀判断：CLOCK 6000，PWR 300，FAN（COOLERFAN 除外）和 WATERPUMP 3600，SPEED 10240，其他 100（`Hud.cs:55`）。

![模板页和状态页](docs/templates-status.jpg)

---

## 8. 窗口和设置

### 8.1 页面结构

- 窗口全部用 `Pen` 自己画（GL 立即模式），没有用 Unity UI。界面字体是 Noto Sans SC 和 Dosis Light（`Window.cs:70`）。
- 左侧导航：屏幕 / 状态 / 设置（`Window.cs:75`）。
- “屏幕”页（`WindowDesk.cs:6-21`）：
  - 顶栏：水冷屏 / 副屏；竖放 / 横放（只对副屏）；撤销、重做、已自动保存；右上角大按钮“应用到水冷屏 / 应用到副屏”，开着时换成状态和“停止”
  - 左栏：背景 / 组件 / 模板（`WindowLibrary.cs`）
  - 中间：屏幕预览，可以直接拖动、缩放组件（`WindowDesk.cs:71-146`）
  - 右栏：随选择变化。什么都没选是屏幕选项，选了一个组件是组件选项，选了多个是对齐和颜色（`WindowOptions.cs:24-111`）
- “状态”页：CPU、显卡、内存、散热、网络各项读数（`WindowOptions.cs:114-119`）。
- “设置”页：温度单位、开机启动、点关闭按钮时的行为、空闲熄屏、防烧屏、网卡、素材文件夹、版本、退出程序（`WindowOptions.cs:121-130`）。点关闭按钮默认只是把窗口最小化到任务栏，没有托盘图标（`Window.cs:60-61`）。

![编辑水冷屏](docs/editor-cooler.jpg)

![编辑副屏](docs/editor-side.jpg)

### 8.2 自动保存和撤销

- 设置改动 1 秒后写进 `settings.json`；退出时还没写盘的改动也会写上（`App.cs:40, 106`）。
- HUD 一改，就从模板复制一份工作副本到 `正在用\…\theme.json`，之后改的都是这份副本，1 秒后保存；模板本身不动（`App.cs:56`，`Hud.cs:36-37`）。改过之后顶栏显示“已自动保存”（`WindowDesk.cs:19`）。
- 撤销最多 60 步（`WindowDesk.cs:58`）。切换水冷屏/副屏或者竖放/横放时，撤销记录清空（`WindowDesk.cs:15, 18`）。
- 快捷键：Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z 撤销重做，Ctrl+A / C / X / V，Ctrl+D 复制一个，Delete 或 Backspace 删除，方向键移 1 像素、加 Shift 移 10 像素，Esc 取消选择（`WindowDesk.cs:71-146`）。

### 8.3 模板

- 模板从这些地方找，先程序自己的，再各个场景包（`Hud.cs:124-132`）：
  - `Content/HUD/水冷屏/<名字>/theme.json`、`Content/HUD/侧屏/<名字>/theme.json`
  - 每个场景包里的 `HUD/水冷屏/`、`HUD/侧屏/`
  - 本机用 `import_media.py` 导入的 TURZX 主题（`Content/侧屏/主题*`），公开仓库里没有
- 列表里的名字是**文件夹名**，不是 theme.json 里的 `name`。重名时，场景包里的那个前面加“包名 · ”（`Hud.cs:127-128`）。
- 坏掉的模板会记一条错误然后跳过（`Hud.cs:129`）。
- “把现在的样子存为模板”存到 `Content/HUD/<水冷屏或侧屏>/我的模板 N/`，连同用到的图片一起复制（`WindowLibrary.cs:80, 91`，`Hud.cs:40`）。
- “无文字”卡片 = 不显示 HUD，设置里记为 `"-"`（`WindowLibrary.cs:85`，`App.cs:52`）。
- 改过的模板，屏幕选项里会出现“恢复模板原来的样子”。

### 8.4 主题风格.json

给每个背景配一套字体、颜色、辉光、底色。文件在 `Content/主题风格.json`：

```json
{"styles":[{"page":"雨林图书馆 · 写实","font":"Dosis Light","colour":"#ffb45a","glow":1,"shade":0.5}]}
```

- `page` 是背景在列表里的名字，不带“（图）”（`Settings.cs:31`）。
- 没写的字段默认：Montserrat SemiBold、`#ffffff`、glow 0、shade 0.45（`Settings.cs:30`）。
- 谁优先（`App.cs:61-65`，`Settings.cs:31`）：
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
- 窗口回到前台时重新扫描字体（`App.cs:101`）。

### 8.6 settings.json 的字段

字段定义在 `Settings.cs:11-20`。新加字段只要给默认值，旧的 settings.json 照样能读。

| 字段 | 意思 |
|---|---|
| `cooler`、`side` | 每块屏一组：`page`（背景名）、`hud`（模板名，`"-"` = 无文字）、`edited`（用工作副本）、`before`（上一个背景，给防烧屏用）、`pageOther` / `hudOther` / `editedOther`（副屏另一个方向的）、`hudX` / `hudY` / `hudZoom`、`font` / `colour`（空 = 跟随背景）、`glow`、`play`（0 不切换，1 按顺序，2 随机）、`minutes`、`list`（打勾的背景）、`bright`、`mirror`、`turn`（上下颠倒）、`filter`（0 无，1 雨水，2 烟雾）、`filterStrength`、`split` / `right`（左右两面）、`wide`（副屏横放） |
| `hour` | -1 = 跟随现在，否则固定的小时 |
| `wallColour`、`wallBright`、`wallAllDay` | 墙灯颜色序号、亮度、白天也开（`wallAllDay` 窗口里没有开关） |
| `wind` | 叶子摆动 0–2 |
| `send`、`sendSide` | 两块屏的“应用”开关 |
| `fahrenheit`、`minimise`、`burnIn`、`sleepMinutes`、`network` | 设置页的选项 |
| `adb` | 现在没用到，留给以后设置 KANALI 路径 |

没有界面的：`hudX`、`hudY` 一直是 0；`wallAllDay` 只能手改 settings.json。

---

## 9. 场景包

完整说明在 [做场景包.md](做场景包.md)。这里只讲接手需要知道的。

- 场景包是一个 `.huiye` 文件，其实是 zip：`scene.json` + `layers.pack`（AssetBundle，里面是压成 BC6H/BC7 的图层，可能还有一个 shader）+ `预览/` + 可选的 `HUD/`、`字体/`。
- 源文件夹放在哪都行，例子是 `Scenes~/雨林图书馆/`。Unity 菜单 `雨林图书馆/做场景包…` 选文件夹，输出 `Build/场景包/<名字>.huiye`，同时替换 `Assets/StreamingAssets/Content/场景/<名字>/`，下次打包程序就带上了（`MakeScenePack.cs:13-42`）。
- 安装：窗口里“＋ 添加自己的”选 `.huiye`，或者放进 `Content/场景/`，切回窗口就自动解包（`WindowLibrary.cs:103`，`ScenePage.cs:109`）。
- 运行时每帧一次全屏 `Graphics.Blit`，用包里的 shader，没有就用内置的 `Library3D/Layers`（pass 0 房间，pass 1 毛玻璃）。光线按 `Hours.cs` 的表随时间变；图层按 17:30 的光渲染，其他时间由程序换算。
- 场景包里不会有程序代码：解包时只保留 `.json .pack .jpg .jpeg .png .ttf .otf .mp4 .webm .txt .md`，也不会写到包自己的文件夹以外（`ScenePage.cs:122-139`）。
- 场景包和 Unity 版本绑定（6000.7.0f1 的 AssetBundle）。以后换 Unity 大版本，要用源文件夹重新打包；打不开时报“场景包打不开：…（文件不完整，或者是用别的版本的 Unity 做的）”（`ScenePage.cs:94`）。
- 雨林图书馆的源文件：副屏图层可以用 `Blender~/glass_leaves.py` 重新渲染；水冷屏图层要 `library.blend` 等文件，还没公开（第 14 节）。做好的图层 PNG 都在 `Scenes~/雨林图书馆/`，所以场景包可以重新打。
- 测一帧的耗时：`LayerShot.Cost(page, panel)` 画 300 帧返回每帧毫秒数，没有菜单入口，要从编辑器脚本调用（`LayerShot.cs:21`）。

---

## 10. 扩展

### 10.1 新的背景类型（Page）

继承 `Page`，要有无参构造函数，放在 `Assets/App/Pages/`。启动时会被反射找到，自己出现在列表里（`Page.cs:9-25, 36`）。

- 必须实现：`Name`、`Draw(RenderTexture screen)`（显示时每帧调用）。
- 可以重写：`Group`（列表分类，默认“场景”）、`Thumb`（缩略图路径）、`Fits(Panel)`（适合哪块屏）、`Bright`（背景亮时 `auto` 颜色变深）、`Made`（文件换新时要变）、`Cell`（像素块大小，HUD 也跟着用）、`Open(Panel)`、`Close()`。
- 一个来源要产生多个背景（比如一个文件夹里每个文件一个），继承 `PageSource` 实现 `Pages()`，例子是 `MediaPages`（`Page.cs:28`，`MediaPages.cs:8-12`）。
- 打不开时抛异常就行：这块屏保持黑色，红条显示异常文字（`App.cs:42`）。

### 10.2 新的数据来源（ReadingSource）

继承 `ReadingSource`，无参构造函数，实现 `Read()`，在里面调用 `Readings.Set(名字, 值)`。可以重写 `Every`（秒）和 `Close()`（`Readings.cs:6-7`）。

- `Read()` 抛异常，这个来源这次运行就停用了（`Readings.cs:52`）。临时读不到时设 `float.NaN`，不要抛。
- 要让它能在窗口里选：
  1. `Readings.Known` 里加显示名、单位、小数位（`Readings.cs:14-19`）
  2. `Readings.Choice` 里对应分组加上名字（`Readings.cs:28`）。`Readings.cs:13` 的注释说只加 Known 就能选，实际不行
- 进度条、圆环的满格值按名字后缀判断（`Hud.cs:55`），起名时注意。
- 尽量用 TURZX 主题里已有的名字。

### 10.3 新的 HUD 组件

- `Parts.Kinds` 加一行，`Parts.Make` 加一个分支（`Parts.cs:4, 7, 14-26`）。
- 不需要数据的组件，还要改 `Parts.HasData`（`Parts.cs:27`）。
- 窗口里默认选哪个数据，在 `WindowLibrary.cs:47` 的 `First()`；组件卡片预览的位置偏移在 `WindowLibrary.cs:56`。
- `Make` 生成的内容以左上角为原点，大约 200 宽，是给竖放副屏的尺寸；放到别的屏上会按比例缩放（`Parts.cs:13, 29`）。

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

- `Assets/App/Window/Window.cs:11` 的 `Version`。输出文件夹名、产品版本号都跟着它（`Build.cs:14, 17`）。
- `Assets/App/Window/WindowOptions.cs:129` 写死了“（初版）”两个字，下个版本要一起改。
- 不要改 `Window.cs:11` 的 `Title`：产品名跟着它，persistentDataPath 也跟着变，用户的设置会“丢”（换到另一个文件夹）。`cooler_watch.py:5` 里推送记录的路径也写死了 `Huiye\辉叶`。

### 11.2 打包程序

1. 关掉所有在运行的辉叶，特别是 `Build/辉叶 <版本>/辉叶.exe`。它开着时打包会失败。
2. 打包会覆盖 `Build/辉叶 <版本>/辉叶_Data/StreamingAssets/Content`。在那个成品文件夹里加过的东西会丢，先拷出来。
3. Unity 菜单 `雨林图书馆/打包程序`（`Build.cs:12-18`）。它会设置：公司 Huiye，产品名 辉叶，版本取 `Window.Version`（现在是 0.1.1），窗口模式 1440×900 可调大小，后台运行，没有启动画面，单实例，图标 `Assets/App/Window/icon.png`；把 `Library3D/Flat` 和 `Library3D/Layers` 两个 shader 加进 Always Included Shaders；打包 StandaloneWindows64 到 `Build/辉叶 <版本>/辉叶.exe`。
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
python -X utf8 Tools~/make_release.py 0.1.1   # 换成 Window.Version 里的版本号
```

- 读 `Build/辉叶 <版本>/`，写 `Build/huiye-<版本>-windows-x64.zip`，zip 里的根文件夹是 `辉叶 <版本>/`。
- 加进 `LICENSE` 和 `许可.md`。
- 跳过（`make_release.py:9-10`）：`辉叶_BackUpThisFolder_ButDontShipItWithYourGame/`（Unity 的调试文件）、`Content/水冷屏/`、`Content/侧屏/`、`Content/图标/KANALI/`、`Content/字体/导入/`、`Content/缩略图/`、`Content/HUD/*/我的模板*/`、`字体/开源/NotoSansCJK*`。
- ffmpeg 不放进发布包，由用户自己装。

检查一遍 zip 里没有厂商素材、有许可文件：

```powershell
python -X utf8 -c "import zipfile,sys; n=zipfile.ZipFile(sys.argv[1]).namelist(); bad=[x for x in n if any(k in x for k in ('/Content/水冷屏/','/Content/侧屏/','/图标/KANALI/','/字体/导入/','/缩略图/','/我的模板','NotoSansCJK','DontShipItWithYourGame'))]; print(len(n),'files'); print('\n'.join(bad) or 'no vendor files'); print([x for x in n if x.endswith(('LICENSE','许可.md'))])" Build/huiye-0.1-windows-x64.zip
```

0.1.1 的 zip 跑出来是 `261 files`、`no vendor files`、`['辉叶 0.1.1/LICENSE', '辉叶 0.1.1/许可.md']`。

### 11.5 发到 GitHub

1. 把 zip 解压到一个新文件夹，用解压出来的 `辉叶.exe` 按第 12 节的清单测一遍。
2. 把这次发版对应的源码推到 https://github.com/kikyo78/huiye-screens （README、HANDOFF、做场景包、许可都更新好）。
3. 写发布说明，比如 `Build/release-notes.md`。至少写：版本和“内测版”；支持的两款屏；要求（Windows 10/11 64 位；装 ffmpeg；KANALI 装在默认目录并开着；用副屏要先退出 TURZX）；这次改了什么；已知问题。不要写作者的邮箱。
4. 用 GitHub CLI 发布（tag 命名沿用 `v0.1.0` 的格式）：

```powershell
gh auth status
gh release create v0.2.0 "Build/huiye-0.2-windows-x64.zip" --repo kikyo78/huiye-screens --title "辉叶 0.2" --notes-file Build/release-notes.md
gh release view v0.2.0 --repo kikyo78/huiye-screens
```

   tag 不存在时 `gh release create` 会在默认分支的最新提交上建 tag，要指定提交就加 `--target <分支或提交>`。
5. 附件传错了要替换：

```powershell
gh release upload v0.2.0 "Build/huiye-0.2-windows-x64.zip" --clobber --repo kikyo78/huiye-screens
```

6. 下载发布页上的 zip，再跑一次 11.4 的检查。

### 11.6 发布包里永远不能有的

- KANALI、TURZX 的任何东西：视频、主题、缩略图、图标、导入的字体，以及从 TURZX 主题存出来的“我的模板”
- `Build/` 里的文件夹原样打包（里面有本机的厂商素材）
- ffmpeg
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

- [ ] TURZX 开着时按“应用到副屏”，提示“副屏正被 TURZX 占用，请先退出 TURZX”；退出 TURZX 后能连上（不行就重插 USB）
- [ ] 竖放、横放都试一遍，画面方向对
- [ ] 跑 10 分钟以上，延迟稳定在约 0.1 秒，不往上涨
- [ ] 带 `-sendside 600` 跑一次 `cooler_watch.py`，两块屏同时推时水冷屏照样 `finished`

程序：

- [ ] 先在窗口里把两块屏都“应用”上，再用 `-keep` 跑 1 小时以上（`-keep` 时推不推只看窗口里的开关）
- [ ] 设置“电脑空闲 5 分钟熄屏”：到时间两块屏变黑，动一下鼠标恢复
- [ ] 添加一个 `.huiye`、一个视频、一张图片，都能显示
- [ ] 点关闭按钮只最小化；“设置 → 退出程序”后水冷屏回到原来的画面，副屏停止播放
- [ ] `推送记录.txt` 里没有反复出现的 `cut:`，`Player.log` 里没有异常
- [ ] 有条件的话，在一台没装过 TURZX 的电脑上试副屏（驱动问题，见第 14 节）

---

## 13. 踩过的坑

- **Mono 的子进程管道**：同时启动两个进程时，Mono 会把一次启动打开的管道交给另一个进程，第一个进程的读取方就会一直等第二个结束。所有子进程都在同一把锁下启动（`Child.cs:12`）。
- **Chocolatey 的 ffmpeg**：`chocolatey\bin` 里只是启动器，结束它会留下真正的 ffmpeg 一直跑。找 ffmpeg 时跳过这个目录（`Encoder.cs:51`）。
- **adb server 是共用的**：不能放进 Job Object，否则辉叶一退出就把 KANALI 也在用的 adb server 带走了。单独启动（`Cooler.cs:13-14`）。
- **被杀掉的程序留下的端口转发**：连接前先 `forward --list`，删掉旧的 `localabstract:rainforest`（`CoolerSender.cs:34-35`）。
- **pkill 匹配到自己**：`pkill -f rainforest_stream` 会匹配到执行它的 shell，所以写成 `rainforest_strea[m]`（`CoolerSender.cs:31`）。
- **Unity 编辑器会重启 adb server**：推流会断一下，代码要能自己重连。测试时别开编辑器。
- **Windows 的 WMI 和 CCleaner**：反复调用 tasklist 或 WMI，会让 WmiPrvSE 和 CCleaner 的服务一起忙起来（作者的经验）。测试脚本查进程是否还活着，直接用 `OpenProcess` + `GetExitCodeProcess`（`cooler_watch.py:9-12`）。
- **没有新画面时屏幕会以为断线**：比如开着选文件的对话框。编码器每 400 ms 重发上一帧，最多约 60 秒（`Encoder.cs:29-30`）。
- **旧数比没有数更糟**：读数超过 15 秒没更新就显示 `--`（`CoolerReadings.cs:21`）。
- **副屏的 DES、空包、旧回复、帧率**：见 6.7。
- **副屏没回应时先查自己的代码**，不要先怀疑线。
- **TURZX 退出时可能把副屏关掉**：屏还能报名字，但不接受命令，要重插 USB。
- **16 位 PNG**：Unity 自己的导入器会把 16 位截成 8 位，暗部出色带。`MakeScenePack` 自己读 PNG（`MakeScenePack.cs:75-78`）。
- **重新打包会覆盖成品的 Content**：在 `Build/辉叶 <版本>/` 里加的东西会丢；那个 `辉叶.exe` 开着时打包会失败。
- **第一次打开工程**：先打开 `Assets/App/Main.unity` 再按 Play。
- **实时 3D 放不进仓库**：最早的图书馆是实时 3D，网格远超 GitHub 的大小限制。现在的场景都是 Blender 渲染的分层图片，每帧一次全屏绘制，不放模型和灯光（`Layers.shader:1`，`.gitignore:28`），显卡占用见第 0 节的实测。

---

## 14. 已知问题和下一步

P1 = 先做，P2 = 应该做，P3 = 以后再说。

| 优先级 | 问题 | 在哪 | 打算 |
|---|---|---|---|
| P1 | 公开仓库少了 `Assets/Library3D/` 等被排除的文件夹，还没在一份干净的克隆上完整打开、编译、打包过（只用 grep 查过没有依赖；两个 shader 名还带 `Library3D/` 前缀，`Flat.shader:2`、`Layers.shader:2`） | 整个工程 | 接手后第一件事：干净克隆 → 打开 → Play → 打包 |
| P1 | 副屏在没装过 TURZX 的电脑上能不能用（Windows 会不会自动绑定 WinUSB）没验证 | `SidePanel.cs` | 找一台干净的电脑试，结果写进 README 和本文件 |
| P2 | 雨林图书馆水冷屏图层的 Blender 源文件没公开（`library.blend`，以及它旁边的 `eye.json`、`setup.json`、`room.json`、`room.bin`），水冷屏图层没法从仓库重新渲染。副屏的 `glass_leaves.py` 可以 | `Blender~/room_layers.py` | 公开这些文件 |
| P2 | `cooler_watch.py` 给设备时间和日志时间都拼上 `2026-`。【推论】跨年那几分钟里，12 月的日志会被算成比 1 月的“现在”还晚，年龄变成负数，过期的数据查不出来；闰年的 2 月 29 日拼成 `2026-02-29` 会解析失败，连续三次就中断测试 | `cooler_watch.py:17-18` | 年份从设备的 `date` 取，日志月份比当前月份大时减一年 |
| P2 | 只有 NVENC 在真机上验证过；AMD、Intel、libx264 没试 | `Encoder.cs:52-55` | 有机器时测 |
| P2 | 数据来源第一次读取失败后，这次运行就一直停用（比如不是 NVIDIA 显卡时的显卡读数）；水冷屏的读数从 0.1.1 起会一直重试 | `Readings.cs:52` | 失败后隔一段时间重试 |
| P2 | `Readings.cs:13` 的注释说登记到 `Known` 就能在窗口里选，实际要加到 `Choice` | `Readings.cs:13, 28` | 改注释，或者让 Choice 自动包含 Known |
| P2 | 程序目录必须可写；装进 Program Files 可能写不进去（没测过） | `Page.cs:34`、`WindowLibrary.cs:91, 103` | 用户内容考虑挪到 LocalLow |
| P2 | `Content/主题风格.json` 里有 15 个 KANALI 视频的标题（没有视频本身），还引用了没随程序带的字体 "HarmonyOS Sans Thin"（找不到时会换别的字体） | `Assets/StreamingAssets/Content/主题风格.json` | 清理成只有自己的背景 |
| P2 | `Content/HUD/水冷屏/三项 · 左下 2/` 是旧版本：没有 `group`、`role` 字段，json 里的 `name` 还是“三项 · 左下”；`make_huds.py` 不生成它，但它进了公开仓库和 0.1 的发布包 | 该文件夹 | 决定删掉还是重新生成 |
| P2 | 场景包正在显示时再导入同名的新包，会先删旧文件夹再关旧的 AssetBundle，Windows 允不允许没测过 | `ScenePage.cs:138`、`App.cs:104` | 测一次；有问题就先关再删 |
| P2 | 做场景包时不检查名字开头结尾的点和空格，这样的包能做出来却导入不了 | `MakeScenePack.cs:20` 对比 `ScenePage.cs:130` | 和导入时的规则统一 |
| P3 | “导入调色表”需要没公开的 `Blender~/out/`；`palette.py` 的输入 `palette.js` 也不在仓库。两个结果 `Look.asset`、`Palette.asset` 已经在仓库里，一般用不着 | `MakeScenePack.cs:57-61` | 需要时再公开输入 |
| P3 | 场景包解包时保留 `.mp4/.webm`，但目前没有代码读它们 | `ScenePage.cs:122` | 要么用上，要么从白名单拿掉 |
| P3 | 关闭按钮只是最小化到任务栏，没有托盘图标 | `Window.cs:60-61` | — |
| P3 | 副屏没有温度保护 | `CoolerSender.cs:59-79` | 它和散热无关；要不要加，问作者 |
| P3 | 有些设置没有界面：`wallAllDay` 只能改 settings.json；`hudX`、`hudY` 一直是 0；`Hud.Saved` 是检查用的开关，从来没被设成 true | `Settings.cs:13, 19`、`Hud.cs:31` | — |
| P3 | `import_media.py` 有些转换需要 N 卡；`thumbs.py` 写进仓库的 Content；发布包里的视频卡片没有缩略图是正常的 | `Tools~/` | — |
| P3 | 还没做的功能（作者的计划）：启动画面的样式、天气（`Weather` 返回空）、游戏帧数（`FPS` 没有来源）、瀑布模式、更多带主题的 HUD | `Readings.cs:26, 44` | — |

还没确认、要问作者的：

- `Build/场景包/雨林图书馆.huiye` 里的 `layers.pack` 是压缩过的，而现在的 `MakeScenePack.cs:39` 写的是不压缩，这个文件是不是用旧代码做的。
- 场景包里的许可说明该放哪：只有 `HUD/` 和 `字体/` 会被带进包里（`MakeScenePack.cs:37`）。

---

## 15. 给接手的 AI 和开发者

- 先读完这一份，再去读要改的代码。程序代码不多，`Assets/App` 和 `Assets/Layers` 合起来大约两千行（C# 和 shader）。
- 代码注释是英文，解释的是“为什么”。改代码时保留它们，新代码也这样写。改动尽量小；`Tools~/` 里的 Python 工具只用标准库，保持这样。
- 设备的规矩（第 1 节）没有例外：
  - KANALI 开着；不 root、不刷机、不停 `com.baiyi.homeui.tkcfanhomeui`
  - 水冷屏的自动停止规则（6 秒、80 °C、降到 72 °C 才恢复）不删、不放宽
  - 副屏只用 8 个已有命令；11、12、13、125 不发
  - 不确定一条 adb 命令或 USB 命令会对设备做什么，就不要发，先问作者
- 改了推流代码，先用 `Tools~/cooler_watch.py` 在真机上跑完，`RESULT finished` 才算过。跑的时候别开 Unity 编辑器。
- 测试脚本里查进程，不要轮询 tasklist 或 WMI。
- 副屏不回应时，先查自己的协议代码。
- 显卡占用压到最低。新场景用 Blender 渲染的分层图片，一次全屏绘制，不放实时模型和灯光。改完用 `LayerShot.Cost` 量一下每帧耗时。
- KANALI、TURZX 的素材永远不进仓库、不进发布包、不进场景包。提交前看一眼 `git status`，`Assets/StreamingAssets/Content/` 下不该出现 `水冷屏/`、`侧屏/`、`图标/KANALI/`、`字体/导入/`、`缩略图/`、`我的模板`。
- 这些名字不要随便改，改了会破坏已有的文件：
  - 数据名（CPUTEMP 等），TURZX 主题靠它们
  - `settings.json`、`scene.json`、`theme.json` 的字段名
  - `Window.Title`（会让用户设置换文件夹）
  - Unity 版本（场景包和 6000.7.0f1 绑定）
- 不要提交 `Build/`，也不要把 `Build/` 里的文件夹直接发给别人。
- 文中的行号会漂，对不上时按类名、方法名搜。
- 改了行为，顺手更新本文件对应的章节。

---

## 作者

- 小红书：-归墟（小红书号 333738742） https://www.xiaohongshu.com/user/profile/5ef75c40000000000100223c
- GitHub：[kikyo78](https://github.com/kikyo78)

想参加内测、提问题、有别的同款屏幕想适配的，到小红书主页私信或在笔记下面评论。代码问题也可以在 GitHub 提 Issue。
