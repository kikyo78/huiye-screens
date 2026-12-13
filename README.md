<p align="center">
  <img src="docs/logo.png" width="112" alt="辉叶的 logo：灯管的轮廓里有一片叶子">
</p>

<h1 align="center">辉叶 Huiye</h1>

<p align="center">能让水冷头上的折屏显示实时渲染的场景（不是视频！），旁边的副屏也可以统一控制。</p>

<p align="center">
  <img src="docs/real.gif" width="400" alt="手机拍的真机：机箱里的水冷屏正在显示雨林图书馆和 CPU、GPU 读数">
  <br>
  <sub>手机拍的真机。冷头屏幕里是雨林图书馆，左边是 CPU 和显卡的读数。</sub>
</p>

<p align="center"><b>内测版 0.2.0</b> · 只有 Windows 版（10/11，64 位） · <a href="https://github.com/kikyo78/huiye-screens/releases/latest">下载</a> · 联系方式在最下面</p>

## 能做什么

- **实时渲染的场景**。每一帧都是辉叶按现在的时间现场画的。自带两个场景：“雨林图书馆”有“写实”和“像素”两种风格；“匣中雨林”也有两种，在“背景”里叫“匣中雨林 · 风格”和“匣中雨林 · 写实”。光跟着钟点变，叶子在摆，桌上的辉光管时钟走的是真实时间；水冷屏上的浮尘、蒸汽和萤火虫也是每帧现算的。
- **天气**。打开以后按你的 IP 定位出所在城市，显示那里现在的天气，也可以自己填城市。新组件“天气 · 今天”能放在任意一块屏上：天气、气温、今天最高和最低、降水概率，还有接下来 12 小时每小时的降水概率。场景也跟着天气下雨、刮风。默认关，见下面的“天气”一节。
- **一个窗口管两块屏**。水冷屏和副屏各配各的背景和 HUD（文字和数据），分别用“应用到水冷屏”“应用到副屏”推到真的屏幕上。副屏竖放、横放都行，两种摆法各记一套。
- **HUD 自己摆**。10 种组件：大数字、名称 + 数字、数字 + 刻度线、曲线、圆环、时间、日期、文字、线条、天气 · 今天。点一下或拖到屏上，会吸附对齐，最多能撤销 60 步。字可以发光，“辉光”从 0 调到 200%。摆好了点“存为模板”。水冷屏自带 7 套模板，雨林图书馆给副屏带了 6 套，另外自带 17 种开源字体。
- **视频和图片也能当背景**。mp4、webm、mov、png、jpg，点“＋ 添加自己的”选文件就行。可以按顺序或随机自动换，间隔 1 到 120 分钟。水冷屏的左右两面能放不同的视频或图片；很高的竖视频放到横放的副屏上，会自己转 90°。
- **调画面**。亮度、雨水和烟雾滤镜、左右镜像、上下颠倒。场景里能换“墙灯”（植物墙上的灯）的颜色（8 种）和“墙灯亮度”。“风、雨和雾气”一栏有“屋里叶子”“墙里植物”两个摆动滑块、“墙里植物跟着天气的风”开关、“下雨”（跟着天气 / 一直下雨 / 不下雨）和“雨的大小”，带雾的场景还有“尘埃雾气”。“光线”里的“时间”可以选“实时”“固定”或“循环”。
- **照顾水冷屏**。风扇数据断了、读不到 CPU 温度、CPU 太热，推送都会自己停。AMOLED 上的 HUD 会在 12 像素内慢慢漂；电脑空闲久了，两块屏可以一起熄掉。
- **占用低**。场景是预先渲染好的几层图，运行时只用一个全屏 shader 按钟点给它们打光。作者电脑上 GPU 3D 占用约 2%。
- **能做新场景**。一个场景就是一个 `.huiye` 文件，点“＋ 添加自己的”就装上了，不用改程序。
- 还有：“状态”页（CPU、显卡、内存、散热、网络，水泵转速和屏幕小风扇也在里面）、开机自动启动、°C / °F 切换、关掉窗口后屏幕继续显示。

## 雨林图书馆

冷头上那块折成 90° 的小屏，现在是一间图书馆。房间的墙角正好落在屏幕的折弯上，透视按从座位上看过去的角度做。坐在桌前看，两面墙往里退，像冷头里嵌着一个小房间。

<p align="center">
  <img src="docs/cooler.jpg" width="460" alt="从座位上看水冷屏：图书馆的墙角落在屏幕的 90° 折弯上，桌上的辉光管时钟显示 17:36">
  <br>
  <sub>从座位上看过去的样子。长桌上的辉光管时钟是 17:36。</sub>
</p>

长桌上的辉光管时钟显示现在的时间。旁边三台小电脑也开着：一台滚着绿色的字，一台画 CPU 占用的曲线，一台画显卡占用的柱子。后两台跟着你电脑此刻的负载在动，每台的屏幕只有 84×64 像素。

光跟着现在的钟点走。中午屋里亮堂；傍晚吊灯和台灯亮起来；夜里窗外暗下去，植物墙的灯换成你选的颜色。叶子一直在慢慢晃。

画面里还有几样会动的小东西。白天，太阳照进来的那几道光里有浮尘在闪，照不到的地方看不见；傍晚和夜里灯亮着时，灯光也会把屋里的浮尘照出来。吧台上的咖啡机一直冒着蒸汽；天黑以后，窗外的雨林里有萤火虫飞。这三样都是程序每帧现算的，用的是它们在房间里的 3D 位置：浮尘会被家具挡住，从座位上看过去，位置和房间对得上。

<table>
  <tr>
    <td width="50%"><img src="docs/day.gif" alt="水冷屏的一整天：光线随钟点变化，最后是夜里的像素风格"></td>
    <td width="50%"><img src="docs/day-night.jpg" alt="上：白天的写实风格，带 CPU 温度、CPU 占用、GPU 温度；下：夜里的像素风格"></td>
  </tr>
  <tr>
    <td>水冷屏的一天：光跟着钟点走，最后一段是像素风格的夜里。</td>
    <td>上：写实风格，白天，钟上是 10:12。下：像素风格，夜里 23:12。</td>
  </tr>
</table>

像素风格在水冷屏上 4 个像素算一格，只用 139 种颜色，连 HUD 的字也是一格一格的。想提前看半夜的样子，把右边“光线”里的“时间”从“实时”换成“固定”，再拖一下小时滑块。选“循环”，一整天会在 1 到 120 分钟里转完一圈，转一圈要多久在“一圈”里设。

<p align="center">
  <img src="docs/side-day.jpg" width="520" alt="副屏竖放在 06:36、12:08、17:42、23:04 四个时刻的样子">
</p>

副屏是一整面毛玻璃，叶子在玻璃后面：贴着玻璃的清楚，远一点的只剩模糊的影子，屏幕上沿更亮一些。玻璃的颜色也跟着时间变，图里从左到右是 06:36、12:08、17:42、23:04。副屏自带的 6 套模板（竖放 5 套、横放 1 套）里，竖放的“雨林图书馆 · 天气”“雨林图书馆 · 天气大字”“雨林图书馆 · 极简”三套带天气。

## 匣中雨林

0.2.0 新加的场景，只有水冷屏的画面。有两种风格，在“背景”里叫“匣中雨林 · 风格”和“匣中雨林 · 写实”。还是雨林图书馆这间屋子，换了一个更低的视角。

<p align="center">
  <img src="docs/xiazhong.jpg" width="560" alt="匣中雨林的三个时刻：上午阳光穿过薄雾落成光柱，傍晚屋里一片暖橙，夜里窗外发蓝">
  <br>
  <sub>从上到下：10:00、18:00、22:00。</sub>
</p>

白天，阳光穿过屋里的薄雾，照出一道道光柱；天黑以后台灯亮起来，照着空气里的浮尘和咖啡机冒的蒸汽。桌上的辉光管时钟走的是现在的时间。雾的浓淡在“风、雨和雾气”的“尘埃雾气”里调，0 到 200%。

## 天气

打开天气以后，辉叶按你的公网 IP 找到你所在的城市，再查那里的天气。不想按 IP 定位，就在“设置”的“城市”里自己填，填了以后只用你填的城市。

- **默认关**。在“设置”里打开“天气”。关掉就不再联网。
- **能看到什么**。组件“天气 · 今天”：城市、天气、现在的气温、今天最高和最低、今天的降水概率，还有接下来 12 小时每小时的降水概率。副屏竖放时，“雨林图书馆 · 天气”“雨林图书馆 · 天气大字”“雨林图书馆 · 极简”三套模板里已经放好了天气；横放时没有这三套，要自己把“天气 · 今天”拖上去。天气、气温、今天最高、今天最低、降水概率、风速、阵风、城市这几项也能单独放进别的组件。
- **场景跟着天气**。“下雨”选“跟着天气”时，你那里一下雨，水冷屏里的窗户也会淋湿，光线暗下来。副屏背景是雨林图书馆、“滤镜”选“无”时，下雨会自动加上雨水滤镜；视频和图片背景不会。“下雨”也可以选“一直下雨”或“不下雨”，这两项不用打开天气。
- **风**。“墙里植物跟着天气的风”开着时（默认开），墙里的植物、窗外的雨林和副屏毛玻璃后面的叶子按真实的风速和阵风摆，和“下雨”选哪项无关。关掉这个开关或者没开天气时，它们按固定的微风摆。
- **多久更新**。天气每 30 分钟查一次；城市留空时，每 6 小时重新定位一次。超过 3 小时没更新上，数字显示 `--`，场景里的雨也会停。

打开天气后，辉叶会发出这些请求：

| 发给谁 | 发什么 | 什么时候 |
|---|---|---|
| [ipwho.is](https://ipwho.is/)，失败时改用 [GeoJS](https://www.geojs.io/) | 请求里没有你的数据，但对方能看到你的公网 IP | 城市留空时，每 6 小时一次 |
| Open-Meteo 地名查询 | 你填的城市名；或者按 IP 定位得到的城市名，用来查它的中文名 | 填了城市、或刚按 IP 定位完时 |
| Open-Meteo 天气 | 经纬度，四舍五入到 0.1 度（约 10 公里） | 每 30 分钟一次 |

这些请求都由辉叶直接发出，不经过作者的服务器。天气数据来自 [Open-Meteo.com](https://open-meteo.com/)（[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)），地名数据基于 [GeoNames](https://www.geonames.org/)；“设置”里“位置”那一行也写着来源。

## 窗口

<p align="center">
  <img src="docs/editor-cooler.jpg" width="640" alt="编辑水冷屏的窗口：左边是背景列表，中间预览，右边是文字风格、辉光、整体缩放、显示的组件、光线和时间">
</p>

编辑水冷屏：左边挑背景，中间是预览，右边调文字风格、辉光、显示的组件和光线。没点“应用到水冷屏”之前，中间只是预览，可以先慢慢摆；改动会自动保存，模板本身不会被改。

<details>
<summary>再看两张截图</summary>

<p align="center">
  <img src="docs/editor-side.jpg" width="560" alt="编辑副屏的窗口：左边是组件，中间是竖放的预览，右边是 CPU 温度的字体、大小和颜色">
</p>

编辑副屏：左边是组件，右边改选中的“CPU 温度”用什么字体、多大、什么颜色。

<p align="center">
  <img src="docs/templates-status.jpg" width="640" alt="上：模板页，像素风格的预览；下：状态页，CPU、显卡、内存、散热、网络的读数">
</p>

上：模板页（像素风格）。下：“状态”页，水泵 3417 rpm、屏幕小风扇 39% 这些数也在里面。

</details>

## 支持的屏幕

| | 型号 |
|---|---|
| 水冷屏 | 创氪星系 TRYX 展域 Panorama SE 360 一体式水冷，冷头上 90° 折弯的 AMOLED 屏，2240×1080（设备型号 cm01_se） |
| 副屏 | TURZX 8.8 寸副屏（USB 1CBE:0088，480×1920，竖放或横放） |

- 只接其中一块也能用。只有副屏时没有 CPU 温度，见下面的常见问题。
- 接的是别的型号，辉叶会提示“还不支持”，不会往上推画面。

## 快速开始

需要 Windows 10/11 64 位，和上面任意一块屏。

1. 到 [Releases](https://github.com/kikyo78/huiye-screens/releases/latest) 下载最新的 `huiye-版本号-windows-x64.zip`（现在是 0.2.0），解压，里面是 `辉叶 版本号` 文件夹。放在能写入的地方，比如 `D:\辉叶`：你添加的视频、存的模板、装的场景包都会存进这个文件夹。
2. 装 ffmpeg（辉叶不带它）。打开 PowerShell 运行：

   ```
   winget install Gyan.FFmpeg
   ```

   也可以把 `ffmpeg.exe` 放到 `辉叶.exe` 旁边。先装好 ffmpeg，再打开辉叶。
3. 用水冷屏：打开 KANALI，让它一直开着。辉叶会自己找到它，装在哪个文件夹都行。
4. 用副屏：先退出 TURZX，两个程序不能同时用这块屏。退出后副屏不亮，就把它的 USB 线重新插一下。
5. 打开 `辉叶.exe`，在“屏幕”页上方选“水冷屏”或“副屏”。第一次打开时，两块屏的背景都是“雨林图书馆 · 像素”，左边“背景”里可以换。
6. 点右上角的大按钮“应用到水冷屏”（或“应用到副屏”）。出现绿点和“正在水冷屏上显示”，屏幕上就是辉叶的画面了。预览上方会写着“每秒 30 帧，延迟 0.2 秒”这样的数。

不想显示了，点旁边的“停止”，水冷屏会回到原来的画面。辉叶记得这个开关，下次打开会自动接着显示。点窗口的关闭按钮默认只是最小化，屏幕继续显示；要完全退出，去“设置”点“退出程序”。

从 0.1.x 升级：解压到新文件夹就行。设置存在 `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\`，新版会接着用。你自己添加的视频和图片、存的模板、装的场景包在旧文件夹的 `辉叶_Data\StreamingAssets\Content\` 里：视频和图片在 `水冷屏\`、`侧屏\` 下的 `视频`、`图片`，模板是 `HUD\水冷屏\`、`HUD\侧屏\` 里的“我的模板 N”，场景包在 `场景\`。只把这些自己加的东西复制到新文件夹的同一位置，不要把整个 `Content` 盖过去，否则新版自带的雨林图书馆会被换回旧的。

窗口里出现这些提示时：

| 提示 | 怎么办 |
|---|---|
| 没有找到 ffmpeg.exe | 装 ffmpeg（第 2 步），或者把 `ffmpeg.exe` 放到 `辉叶.exe` 旁边 |
| 先打开 KANALI | 打开 KANALI，十几秒内会自己连上。还不行，看下面常见问题里的“KANALI 装在别的文件夹” |
| 收不到水冷屏数据：打开 KANALI，检查连线 | 打开 KANALI，检查水冷屏的线 |
| 副屏被 TURZX 占用，先退出它 | 退出 TURZX |
| 副屏不接受指令：退出 TURZX，不行再重插 USB 线 | 照着做：退出 TURZX，再把副屏的 USB 线拔下来重插 |

## 安全

**水冷屏**

- 水冷屏的小风扇（“状态”页里叫“屏幕小风扇”）由水冷屏自己的程序控制，它按 KANALI 发来的 CPU 温度调转速。所以用水冷屏时，KANALI 要一直开着。
- 辉叶不 root、不装应用，也不停水冷屏上原有的程序。它的画面是另起一层，叠在原画面上面。
- 推送时每 50 毫秒检查一次，下面任何一条成立就停止推送，水冷屏回到原来的画面：

  | 情况 | 窗口里的提示 |
  |---|---|
  | 小风扇的设定超过 6 秒没更新 | 小风扇数据断了，已停止推送 |
  | 超过 6 秒读不到 CPU 温度 | 读不到 CPU 温度，已停止推送 |
  | CPU 到 80 °C（降到 72 °C 及以下才恢复推送） | CPU 太热，已停止推送 |

- 还没收到风扇数据时，推送不会开始。
- 辉叶崩溃或者线断了，水冷屏上的接收程序 3 秒收不到新画面就自己退出，原来的画面回来。
- 想自己动手的话：不要 root 水冷屏，不要刷固件，不要停掉上面的 `com.baiyi.homeui.tkcfanhomeui`，小风扇靠它调速。

**AMOLED 防烧屏**

- 水冷屏上的 HUD 在 ±12 像素内慢慢漂，横竖两个方向的周期大约是 30 分钟和 48 分钟。像素风格下按整格移动。
- “设置”里的“防烧屏”：每小时在最近用过的两个背景之间换一次，只在自动切换选“不切换”时生效。默认关。
- “空闲后熄屏”：从不、5 分钟、10 分钟、30 分钟、1 小时，按最后一次键盘鼠标操作算，熄屏时两块屏都是黑的。默认是“从不”。

**副屏**

- 辉叶只用 8 个命令和它通信，不往屏里存东西，不改屏的设置，从不发停机和重启命令。
- 副屏没有温度保护，它是一块普通的 USB 屏。

## 常见问题

**用了辉叶，KANALI 还要开着吗？**
要。用水冷屏时 KANALI 要一直开着：小风扇按它发来的 CPU 温度转，辉叶连水冷屏用的也是 KANALI 自带的 adb。辉叶只在原来的画面上面叠一层自己的画面。

**KANALI 装在别的文件夹？**
没关系。辉叶会看正在运行的 KANALI 在哪个文件夹，用那里的 adb。万一还是提示找不到：先在“设置”里点“退出程序”，打开 `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\settings.json`，把 `"adb": ""` 改成 KANALI 的文件夹，比如 `"adb": "D:/Apps/KANALI"`（用 `/`，或者把 `\` 写成 `\\`），保存后再打开辉叶。

**按 IP 定位的城市不对？**
IP 定位只能大概找到城市；开着代理或 VPN 时，会定位到代理所在的地方。在“设置”的“城市”里填上你的城市就行。

**只有副屏，没有这款水冷屏，能用吗？**
能。CPU 温度只能从 KANALI 发给水冷屏的数据里来，所以这时 CPU 温度显示 `--`。CPU 占用、内存、网速来自 Windows，照常显示。

**显卡不是 NVIDIA？**
编码器按显卡自动选：NVIDIA 用 NVENC，AMD 用 AMF，Intel 用 QSV，其他用 CPU 编码（libx264），ffmpeg 里要有对应的编码器。作者只在 NVIDIA 上真机试过。显卡的温度、占用、功耗、频率、显存目前只从 NVIDIA 驱动读，别的显卡这几项显示 `--`。

**为什么有的数显示 `--`？**
超过 15 秒没有新数据就显示 `--`，代码注释写的理由是：旧数比没有数更糟。CPU 温度是 `--` 时，看看水冷屏插好没有、KANALI 开着没有，“状态”页底部也有提示。先开辉叶、后开 KANALI 也没关系，十几秒内会自己接上。天气显示 `--` 时，先看“设置”里天气开了没有，再看“位置”那一行有没有显示出城市。

**出问题了，记录在哪？**
`%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\` 里有 `settings.json`、`推送记录.txt` 和 `Player.log`。反馈问题时带上 `推送记录.txt` 最好。

## 做自己的场景

自带的两个场景本身就是场景包，新场景也这样加进来，不用改程序代码。

- 场景包是一个 `场景名.huiye` 文件，可以有水冷屏、副屏竖放、副屏横放三份画面（只做一份也行），再带上这个场景自己的 HUD 和字体。
- 画面是几层 PNG：同一个房间分别只开太阳、天光、灯、辉光管各渲染一张，都按傍晚 17:30 的光，程序按现在的钟点把它们混起来。最少只要一张 `room_D.png`，缺的图层当作黑色。
- 用 Unity 6000.7 打开本工程，菜单“雨林图书馆 / 做场景包…”，选你的文件夹，就得到 `Build/场景包/<名字>.huiye`。
- 装的时候点“＋ 添加自己的”选它，或者放进 `辉叶_Data/StreamingAssets/Content/场景/`，切回窗口就出现。
- 这几样效果是可选的，在 `scene.json` 里打开：浮尘、蒸汽和萤火虫（还要一张深度图和一张太阳遮挡图，用 `Blender~/air_maps.py` 几秒就能出）、窗上的雨、副屏的雨水滤镜、室内的雾和光柱、每个场景自己的夜里亮度。台灯层不用在 `scene.json` 里开，多放一张 `room_K.png` 这类 `_K` 图就行（这时 `top` 要写满 6 个数）。
- 用了多套太阳、像素格不是整数（比如 1.5 像素一格）或者带台灯层的场景包，会写成新格式（format 2）。0.1.0 和 0.1.1 打不开这种包（会提示“这个场景包需要更新版本的程序”），要先更新到 0.2.0。匣中雨林就是这种。
- 场景包可以带一个自己的 `.shader`，但不带程序代码，解包时只留下图片、字体、布局这类文件。
- 两个场景做好的图层在 `Scenes~/雨林图书馆/` 和 `Scenes~/匣中雨林/`，可以直接重新打包。Blender 脚本要 Blender 5.x，推荐 NVIDIA RTX（OptiX）；别的显卡上 Cycles 会退回 CPU，很慢。

完整写法见 [做场景包.md](做场景包.md)。

## 它是怎么工作的

```mermaid
flowchart LR
  P["辉叶<br/>场景图层 + HUD，每秒 30 帧"] --> F["ffmpeg<br/>编成 H.264"]
  F -->|"KANALI 自带的 adb"| C["水冷屏<br/>约 3 KB 的接收程序<br/>叠一层画面"]
  F -->|"WinUSB"| S["副屏"]
  K["KANALI"] -->|"CPU 温度"| C
  C -.->|"温度、转速、已显示的帧号"| P
```

- 辉叶用 Unity 6000.7 写，整个窗口是程序自己画的。每块屏有一张画布，背景在下，HUD 在上，每秒画 30 次。
- 画面在显卡上转成 NV12，读回内存，交给 ffmpeg 编成 H.264。N 卡用 NVENC。
- 水冷屏：辉叶用 KANALI 自带的 adb，把一个约 3 KB 的接收程序推到水冷屏的临时目录，用 `app_process` 启动，不装 APK。它用 MediaCodec 解码，作为一层 `SurfaceControl` 盖在原画面上；每显示一帧就把帧号发回电脑，窗口里的延迟就是这样算的。
- 副屏：直接走 WinUSB，通信命令参考了 [phstudy/turing-smart-screen-cli](https://github.com/phstudy/turing-smart-screen-cli)。横放时画面先在显卡上转 90°，副屏收到的始终是 480×1920。
- 读数：KANALI 每秒把 CPU 温度、风扇和水泵转速发给水冷屏，水冷屏上的程序把它们写进日志，辉叶读的就是这份日志，所以不用装驱动，也不用管理员权限。CPU 占用、内存、网速来自 Windows，显卡数据来自 NVIDIA 驱动，天气来自 Open-Meteo（打开天气时）。

几个小地方：

- 辉叶只连正在运行 `com.baiyi.homeui.tkcfanhomeui` 的设备，碰巧插着的手机不会被当成水冷屏。
- 结束接收程序用的是 `pkill -f rainforest_strea[m]`，方括号让这条命令不会匹配到它自己。
- adb 命令和 ffmpeg 放在 Windows 的 Job Object 里，辉叶就算崩溃或被杀，它们也跟着结束。
- 副屏的帧率设成 60，画面实际是 30 帧。代码注释记着原因：设成 30 的话延迟会慢慢累积，大约 4 分钟多出半秒。
- 同时只能有一个辉叶推送水冷屏，第二个会提示“另一个辉叶正在推送”。

线程、协议、文件位置这些细节都在 [HANDOFF.md](HANDOFF.md)。想自己编译：用 Unity 6000.7 打开工程，先打开 `Assets/App/Main.unity` 再按 Play；打包用菜单“雨林图书馆 / 打包程序”。

## 作者电脑上的实测

2026-12-13 在作者的电脑上测的（Windows 11，RTX 5070 Ti，NVENC 编码）：0.2.0 正式包，两块屏一起推流，天气开着，取约 2 分钟平均。水冷屏分别放匣中雨林和雨林图书馆各测一轮，副屏都是“雨林图书馆 · 像素”加天气模板。只是一台电脑上的数，不是保证值。

| 项目 | 水冷屏放匣中雨林 | 水冷屏放雨林图书馆 |
|---|---|---|
| 水冷屏 | 30.3 帧，延迟 0.23 秒 | 30.0 帧，延迟 0.22 秒 |
| 副屏 | 30.1 帧，延迟 0.10 秒 | 30.3 帧，延迟 0.10 秒 |
| 辉叶的 CPU 占用 | 0.68% | 0.59% |
| ffmpeg 的 CPU 占用 | 0.29% | 0.34% |
| GPU 3D 占用 | 2.0% | 2.3% |
| NVENC 占用 | 6.6% | 6.6% |
| 内存 | 531 MB | 514 MB |

测试时水冷屏的 CPU 在 50–52 °C。下面几项是 0.1 时测的：

| 项目 | 实测 |
|---|---|
| 水冷屏自己的 CPU 占用 | 不推送时 36%，推送时约 39% |
| 水冷屏连续推送 10 分钟 | CPU 50–56 °C，风扇数据每 1 秒以内更新一次 |
| 连续运行 | 超过 3200 秒，没出问题 |

另外，电脑空闲、屏幕熄灭时，辉叶把帧率降到每秒 4 帧。

## 已知限制

- 内测版，只有 Windows 版，界面只有中文，只支持上面两款屏。
- CPU 温度只能从 KANALI 经水冷屏读到；显卡读数只支持 NVIDIA。
- 只有 NVENC 在真机上试过，AMD、Intel 和 CPU 编码还没试。太旧的 ffmpeg 用不了，程序用到了新版才有的参数。
- 某个数据来源第一次读取就失败（比如显卡读数），这次运行里不会再试，要重开辉叶。水冷屏的数据和天气例外，会一直重试。
- 副屏只在装过 TURZX 的电脑上试过。没装过 TURZX 的电脑能不能直接连上，还没验证。
- 副屏没有温度保护。
- 电脑上开着 Unity 编辑器时，水冷屏可能会掉线：Unity 设置里的“Kill external ADB instances”和“Kill ADB server on exit”会把 KANALI 的 adb 关掉。从源码编译前，先在 Unity 的 Preferences > External Tools 里把这两项关掉。已经掉线、一直连不上时，重插水冷屏的 USB 或者重启电脑。
- 匣中雨林只有水冷屏的画面，副屏上还用不了。
- 还没有“游戏帧数”“音量”这两项数据。
- 关闭按钮只是最小化到任务栏，没有托盘图标。
- 场景包和 Unity 6000.7 绑在一起。以后换 Unity 大版本，旧场景包可能要用原来的文件夹重新打一次。
- 两个场景水冷屏部分的 Blender 源文件还没放进仓库，只有副屏的 `Blender~/glass_leaves.py` 能重新渲染。做好的图层都在 `Scenes~/` 里，场景包可以重新打。

开发相关的其他问题见 [HANDOFF.md](HANDOFF.md)。

## 许可和商标

- 辉叶的代码、两个场景的图、logo、HUD 布局和文档按 GPL-3.0 发布，另加一条 GPL-3.0 第 7 条的附加许可，允许和 Unity 引擎组合后转发。全文见 [LICENSE](LICENSE)，中文说明见 [许可.md](许可.md)。
- 字体保留各自的 SIL Open Font License 1.1，许可证原文在 `Content/字体/开源/授权/`。
- 副屏的通信命令参考了 [phstudy/turing-smart-screen-cli](https://github.com/phstudy/turing-smart-screen-cli)（MIT）。
- 天气数据来自 [Open-Meteo.com](https://open-meteo.com/)（CC BY 4.0），地名数据基于 GeoNames；按 IP 定位用的是 ipwho.is 和 GeoJS。
- ffmpeg 不随程序分发，由使用者自己安装。
- 仓库和发布包里没有 KANALI、TURZX 的视频、主题、图片和商业字体。

TRYX、创氪星系、KANALI、TURZX 是各自所有者的商标。辉叶是个人项目，和这些公司没有关系，也没有得到它们的认可。

## English

**Huiye (辉叶) 0.2.0** is an early test version of a Windows program (Windows 10/11, 64-bit) for two PC screens:

- the 90° bent AMOLED screen (2240×1080) on the 创氪星系 TRYX 展域 Panorama SE 360 AIO cooler
- the TURZX 8.8" USB side screen (1CBE:0088, 480×1920, standing or lying)

Its main feature is real-time rendered scenes. The two bundled scenes, "Rainforest Library" and "Rainforest in a Box" (匣中雨林, new in 0.2.0, cooler only), are made of pre-rendered light layers that one full-screen shader relights for the real time of day: leaves sway, the nixie clock on the table shows the real time, and dust, steam and fireflies are drawn live. You can also use your own videos and pictures, and lay out your own HUD (temperatures, load, clock and more). On the author's PC it uses about 2 % GPU 3D and under 1 % CPU.

New in 0.2.0: weather. When you turn it on (it is off by default), Huiye finds your city from your public IP address (ipwho.is, falling back to GeoJS), or uses the city you type in, and gets the weather from [Open-Meteo.com](https://open-meteo.com/) (CC BY 4.0) every 30 minutes, sending coordinates rounded to 0.1°. A new HUD component shows today's weather, and the scenes can rain and sway with the real wind.

Quick start: download the latest `huiye-<version>-windows-x64.zip` from [Releases](https://github.com/kikyo78/huiye-screens/releases/latest), install ffmpeg (`winget install Gyan.FFmpeg`), keep KANALI running for the cooler (any install folder works), quit TURZX for the side screen, start `辉叶.exe`, pick 水冷屏 (cooler) or 副屏 (side screen) at the top and press 应用到水冷屏 / 应用到副屏. 停止 (stop) gives the cooler its original picture back.

Safety: the cooler's small fan is set by the cooler's own app from KANALI's CPU temperature, so KANALI must stay open. Huiye stops sending when the fan setting or the CPU temperature is more than 6 s old, or when the CPU reaches 80 °C (it starts again at 72 °C or below). It does not root the cooler or install anything; its picture is a layer on top of the original one.

The interface is in Chinese. Licence: GPL-3.0 with an additional permission for the Unity engine ([LICENSE](LICENSE), [许可.md](许可.md)). TRYX, 创氪星系, KANALI and TURZX are trademarks of their owners; this is a personal project, not affiliated with or endorsed by them. Scene packs: [做场景包.md](做场景包.md). Developer notes: [HANDOFF.md](HANDOFF.md).

## 作者和内测交流

<!-- 以后有新账号，照下面的格式加一行 -->
- 小红书：-归墟（小红书号 333738742） https://www.xiaohongshu.com/user/profile/5ef75c40000000000100223c
- GitHub：kikyo78 https://github.com/kikyo78

**内测交流**：想参加内测、提问题、有别的同款屏幕想适配的，到小红书主页私信或在笔记下面评论；代码问题也可以在 GitHub 提 Issue。
