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

<p align="center"><b>内测版 0.3.0</b> · 只有 Windows 版（10/11，64 位） · <a href="https://github.com/kikyo78/huiye-screens/releases/latest">下载</a> · 联系方式在最下面</p>

## 能做什么

- **实时渲染的场景**。每一帧都是辉叶按现在的时间现场画的。自带五个：雨林图书馆、匣中雨林、M_Xmas、肥鱼日和、大黑离场。图书馆里光跟着钟点变，桌上的辉光管时钟走的是真实时间；肥鱼日和里的小人按钟点吃饭睡觉；大黑离场的改装车一台台开走，周末晚上还会封路。哪个能放哪块屏，见“自带的场景”。
- **天气**。打开以后按你的 IP 定位出所在城市，显示那里现在的天气，也可以自己填城市。新组件“天气 · 今天”能放在任意一块屏上：天气、气温、今天最高和最低、降水概率，还有接下来 12 小时每小时的降水概率。场景也跟着天气下雨、刮风。默认关，见下面的“天气”一节。
- **一个窗口管两块屏**。水冷屏和副屏各配各的背景和 HUD（文字和数据），分别用“应用到水冷屏”“应用到副屏”推到真的屏幕上。副屏竖放、横放都行，两种摆法各记一套。
- **HUD 自己摆**。10 种组件：大数字、名称 + 数字、数字 + 刻度线、曲线、圆环、时间、日期、文字、线条、天气 · 今天。点一下或拖到屏上，会吸附对齐，最多能撤销 60 步。字可以发光，“辉光”从 0 调到 200%。摆好了点“存为模板”。水冷屏和副屏各自带 8 套模板，另外自带 17 种开源字体。每个场景各记各的排版，视频和图片共用一套。
- **视频和图片也能当背景**。mp4、webm、mov、png、jpg，点“＋ 添加自己的”选文件就行。可以按顺序或随机自动换，间隔 1 到 120 分钟。水冷屏的左右两面能放不同的视频或图片；很高的竖视频放到横放的副屏上，会自己转 90°。不要的点“背景”里的“删除”，可以多选：图片和视频直接删掉，找不回来；场景进回收站。
- **调画面**。亮度、雨水和烟雾滤镜、左右镜像、上下颠倒。雨林图书馆和匣中雨林能换“墙灯”（植物墙上的灯）的颜色（8 种）和“墙灯亮度”，它们的“风、雨和雾气”一栏有“屋里叶子”“墙里植物”两个摆动滑块、“墙里植物跟着天气的风”开关、“下雨”（跟着天气 / 一直下雨 / 不下雨）和“雨的大小”，带雾的场景还有“尘埃雾气”。大黑离场也能选“下雨”。三个新场景各有自己的选项，在右栏往下拉。“光线”里的“时间”可以选“实时”“固定”或“循环”。
- **照顾水冷屏**。风扇数据断了、读不到 CPU 温度、CPU 太热，推送都会自己停。AMOLED 上的 HUD 会在 12 像素内慢慢漂；电脑空闲久了，两块屏可以一起熄掉。
- **占用低**。雨林图书馆和匣中雨林是预先渲染好的几层图，运行时只用一个全屏 shader 按钟点给它们打光，作者电脑上 GPU 3D 占用约 2%。另外三个场景里有会动的模型，占用看下面的“作者电脑上的实测”。
- **能做新场景**。用分层图做的场景是一个 `.huiye` 文件，点“＋ 添加自己的”就装上了，不用改程序。要自己写程序的场景是一个文件夹，放进去就能用，见“文件夹场景”。
- 还有：“状态”页（CPU、显卡、内存、散热、网络，水泵转速和屏幕小风扇也在里面）、开机自动启动、°C / °F 切换。关掉窗口后收到屏幕右下角，两块屏继续显示。

## 自带的场景

| 场景 | 水冷屏 | 副屏 |
|---|---|---|
| 雨林图书馆 | 写实、像素 | 竖放、横放 |
| 匣中雨林 | 风格、写实 | 没有 |
| M_Xmas | 有 | 竖放 |
| 肥鱼日和 | 书桌 | 竖放，厨房 |
| 大黑离场 | 出口 | 竖放，中控台 |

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

副屏是一整面毛玻璃，叶子在玻璃后面：贴着玻璃的清楚，远一点的只剩模糊的影子，屏幕上沿更亮一些。玻璃的颜色也跟着时间变，图里从左到右是 06:36、12:08、17:42、23:04。雨林图书馆给副屏带了 6 套模板（竖放 5 套、横放 1 套），其中竖放的“雨林图书馆 · 天气”“雨林图书馆 · 天气大字”“雨林图书馆 · 极简”三套带天气。

## 匣中雨林

只有水冷屏的画面。有两种风格，在“背景”里叫“匣中雨林 · 风格”和“匣中雨林 · 写实”。还是雨林图书馆这间屋子，换了一个更低的视角。

<p align="center">
  <img src="docs/xiazhong.jpg" width="560" alt="匣中雨林的三个时刻：上午阳光穿过薄雾落成光柱，傍晚屋里一片暖橙，夜里窗外发蓝">
  <br>
  <sub>从上到下：10:00、18:00、22:00。</sub>
</p>

白天，阳光穿过屋里的薄雾，照出一道道光柱；天黑以后台灯亮起来，照着空气里的浮尘和咖啡机冒的蒸汽。桌上的辉光管时钟走的是现在的时间。雾的浓淡在“风、雨和雾气”的“尘埃雾气”里调，0 到 200%。

## M_Xmas

一个圣诞音乐盒，整幅画面用 ASCII 字符一格一格拼出来。

<p align="center">
  <img src="docs/xmas.jpg" width="640" alt="用绿色字符拼成的圣诞场景：中间是亮着橙色窗户的塔，塔尖一颗金色的星，两边是挂彩灯的冷杉">
</p>

水冷屏上，雪只落在水晶盒里（副屏竖版的夜空也下雪，可以关掉）；冰湖上有人溜冰，塔尖的星在转，圣诞老人隔一阵从月亮前飞过去。星怎么转、雪下多少、彩灯闪不闪、多久来一颗流星，都在右栏里调。“观看位置”可以按你坐的地方挪视点。

副屏竖放时用“M_Xmas · 竖版”，“模板”里有配好的“M_Xmas · 大字”和“M_Xmas · 监控”。

## 肥鱼日和

水冷屏是大肥鱼的书桌，副屏是她的厨房，中间有一扇门。

<p align="center">
  <img src="docs/fish.jpg" height="300" alt="水冷屏：蓝头发的小女仆走向书桌角落的木门，桌上立着“去吃饭了”的纸条">
  <img src="docs/fish-side.jpg" height="300" alt="副屏：08:27，她坐在电饭煲旁边吃一碗冒热气的米饭">
</p>

她按真实时间过日子。到了饭点，在桌上留张纸条，从书桌走到厨房，倒米、等电饭煲、开饭，早饭、午饭、晚饭、夜宵一天四顿。电饭煲的屏幕就是时钟和倒计时。起床、就寝在书桌的右栏改，饭点在厨房的右栏改；点“叫她一下”她会抬头看你。

只有副屏或者只有水冷屏也能用，那就只看得到其中一边。

**“和 DeepSeek 同步”**：打开以后，你用 DeepSeek，她也在桌前打字。默认关。它看什么、存什么，写在“肥鱼日和会看什么、存什么”里。

这是非官方的同人场景，和 DeepSeek 没有关系。形象出处：[上善无形](https://www.bilibili.com/opus/1231977657712771073)（原版）、[ZipZipPipe](https://t.bilibili.com/1231980045693616162)（女仆版）、[这个刀子真甜](https://www.bilibili.com/video/BV1yesD6EEQo/)（Q 版）；3D 造型参考 [Yukyra 的视频](https://www.bilibili.com/video/BV1kqCszKEmK/)，有改编。**这个场景的素材按 [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/deed.zh-hans) 共享，不能商用。**

## 大黑离场

横滨大黑停车场的出口，切下来一块放进水冷屏，底下看得到土层和水管。

<p align="center">
  <img src="docs/daikoku.jpg" height="300" alt="水冷屏：黄昏的停车场出口，一台改装车在路口烧胎冒烟，两边有人围着看，情报板上是时间和 CPU、GPU 温度">
  <img src="docs/daikoku-side.jpg" height="300" alt="副屏：一条中控台，三块圆表显示 CPU 温度、GPU 温度和转速，下面是收音机、空调旋钮和挡把">
</p>

下午四点以后改装车多起来，停一会儿，烧个胎，开走。高架桥和右边坡道上一直有普通车经过，还有贴着「出前」「通販」的出租车。周五、周六、周日晚上会封路，警车进来清场，十一点重新开放。不想等这个作息，把“发车”改成“随时都有车”。A80、FD3S、NSX、R34 四台车的车底灯默认关着，在右栏“车底氛围灯”里选一台车，打开“开灯”，就能分别选颜色和亮度。

路口的情报板上是现在的时间和 CPU、GPU 温度，所以这个场景第一次打开时不会再叠一层文字。天气打开时，你那里下雨，这里也下。

副屏是一条中控台，表和收音机屏上是你电脑的读数，和水冷屏演的是同一场。

车牌是虚构的。这个场景和车厂、警察机关、道路公司都没有关系，也没有得到它们的认可。道路走向取自 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)（ODbL）。

## 肥鱼日和会看什么、存什么

- 只有书桌或厨房开着时才运行。
- 打开“和 DeepSeek 同步”以后，每秒看一次最前面的窗口属于哪个程序。是浏览器时，才再看一眼窗口标题：有没有“DeepSeek”，是不是新对话的页面（用来猜你是不是刚问了一个新问题）。比完就清掉，不保存，也不写进记录。
- 不看你在 DeepSeek 里问了什么，不记按键。它只知道键盘鼠标多久没动、鼠标有没有挪。
- 这个场景自己不联网。天气用的是辉叶取到的数据，天气默认关。
- 它在你电脑上存两个文件，都在 `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\` 里：
  - `大肥鱼.json`：你在右栏调的设置。
  - `大肥鱼状态.json`：她吃过哪几顿、心情怎么样，还有最近约 30 天里你每天第一次和最后一次动键盘鼠标的时间，她靠这个知道你平时几点来。另外记着你最后一次动键盘鼠标的时刻、电脑这次开机多久、她每个动作上次是什么时候做的（打开同步以后，其中有一个动作是你打开 DeepSeek 时她朝你挥手）。不打开“和 DeepSeek 同步”，这一项也会记。
- 想清空：先退出辉叶，再删掉 `大肥鱼状态.json`。

## 天气

打开天气以后，辉叶按你的公网 IP 找到你所在的城市，再查那里的天气。不想按 IP 定位，就在“设置”的“城市”里自己填，填了以后只用你填的城市。

- **默认关**。在“设置”里打开“天气”。关掉就不再联网。
- **能看到什么**。组件“天气 · 今天”：城市、天气、现在的气温、今天最高和最低、今天的降水概率，还有接下来 12 小时每小时的降水概率。副屏竖放时，“雨林图书馆 · 天气”“雨林图书馆 · 天气大字”“雨林图书馆 · 极简”三套模板里已经放好了天气；横放时没有这三套，要自己把“天气 · 今天”拖上去。天气、气温、今天最高、今天最低、降水概率、风速、阵风、城市这几项也能单独放进别的组件。
- **场景跟着天气**。“下雨”选“跟着天气”时，你那里一下雨，水冷屏里的窗户也会淋湿，光线暗下来。副屏背景是雨林图书馆、“滤镜”选“无”时，下雨会自动加上雨水滤镜；视频和图片背景不会。大黑离场也会跟着下雨。“下雨”也可以选“一直下雨”或“不下雨”，这两项不用打开天气。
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

1. 到 [Releases](https://github.com/kikyo78/huiye-screens/releases/latest) 下载最新的 `huiye-版本号-windows-x64.zip`（现在是 0.3.0），解压，里面是 `辉叶 版本号` 文件夹。放在能写入的地方，比如 `D:\辉叶`，不要放进 `C:\Program Files`：你添加的视频、存的模板、装的场景都会存进这个文件夹，写不进去的话，文件夹场景也装不上。
2. 装 ffmpeg（辉叶不带它）。打开 PowerShell 运行：

   ```
   winget install Gyan.FFmpeg
   ```

   也可以把 `ffmpeg.exe` 放到 `辉叶.exe` 旁边。先装好 ffmpeg，再打开辉叶。
3. 用水冷屏：打开 KANALI，让它一直开着。辉叶会自己找到它，装在哪个文件夹都行。
4. 用副屏：先退出 TURZX，两个程序不能同时用这块屏。退出后副屏不亮，就把它的 USB 线重新插一下。
5. 打开 `辉叶.exe`，在“屏幕”页上方选“水冷屏”或“副屏”。第一次打开时，两块屏的背景都是“雨林图书馆 · 像素”，左边“背景”里可以换。
6. 点右上角的大按钮“应用到水冷屏”（或“应用到副屏”）。出现绿点和“正在水冷屏上显示”，屏幕上就是辉叶的画面了。预览上方会写着“每秒 30 帧，延迟 0.2 秒”这样的数。

不想显示了，点旁边的“停止”，水冷屏会回到原来的画面。辉叶记得这个开关，下次打开会自动接着显示。点窗口的关闭按钮，辉叶会收到屏幕右下角，两块屏继续显示。单击那里的图标再打开窗口，右键可以“退出程序”；看不到图标，就点右下角的“^”，它收在里面。想一关就退，把“设置”里的“关闭窗口时”改成“退出程序”。

从旧版升级：先退出旧版，新版解压到新文件夹就行。设置存在 `%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\`，新版会接着用。你自己添加的视频和图片、存的模板、装的场景包在旧文件夹的 `辉叶_Data\StreamingAssets\Content\` 里：视频和图片在 `水冷屏\`、`侧屏\` 下的 `视频`、`图片`，模板是 `HUD\水冷屏\`、`HUD\侧屏\` 里的“我的模板 N”，场景包在 `场景\`。只把这些自己加的东西复制到新文件夹的同一位置，不要把整个 `Content` 盖过去，否则新版自带的雨林图书馆会被换回旧的。以前开过“开机启动”的，在“设置”里关一下再打开：旧版写的启动项在中文 Windows 上没有生效，0.3.0 修好了。

窗口里出现这些提示时：

| 提示 | 怎么办 |
|---|---|
| 没有找到 ffmpeg.exe | 装 ffmpeg（第 2 步），或者把 `ffmpeg.exe` 放到 `辉叶.exe` 旁边 |
| 先打开 KANALI | 打开 KANALI，十几秒内会自己连上。还不行，看下面常见问题里的“KANALI 装在别的文件夹” |
| 收不到水冷屏数据：打开 KANALI，检查连线 | 打开 KANALI，检查水冷屏的线 |
| 副屏被 TURZX 占用，先退出它 | 退出 TURZX |
| 副屏不接受指令：退出 TURZX，不行再重插 USB 线 | 照着做：退出 TURZX，再把副屏的 USB 线拔下来重插 |
| 实时场景有变化，马上自动重开一次 | 不用管。你放进或拿走了文件夹场景，辉叶几秒后自己回来 |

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
- “设置”里的“崩溃后重新打开”默认关。打开以后，后台会多一个隐藏的 PowerShell 看着辉叶：崩溃了大约 15 秒后重新打开，10 分钟内崩 3 次就不再试，你自己关掉的不会再打开。
- 想自己动手的话：不要 root 水冷屏，不要刷固件，不要停掉上面的 `com.baiyi.homeui.tkcfanhomeui`，小风扇靠它调速。

**AMOLED 防烧屏**

- 水冷屏上的 HUD 在 ±12 像素内慢慢漂，横竖两个方向的周期大约是 30 分钟和 48 分钟。像素风格下按整格移动。
- “设置”里的“防烧屏”：每小时在最近用过的两个背景之间换一次，只在自动切换选“不切换”时生效。默认关。肥鱼日和的书桌和大黑离场自己会防烧屏，正放着它们时不会被换走；最近用过的两个背景里有它们时，换过去以后就停在那里。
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
`%USERPROFILE%\AppData\LocalLow\Huiye\辉叶\` 里有 `settings.json`、`推送记录.txt` 和 `Player.log`，打开过“崩溃后重新打开”的还有 `重启记录.txt`。反馈问题时带上 `推送记录.txt` 最好。

**杀毒软件说辉叶在运行 PowerShell？**
有两种情况会用到它：你打开了“崩溃后重新打开”；或者放进、拿走、删掉了文件夹场景，辉叶要重开自己。都用的是 Windows 自带的 PowerShell。前一种的脚本在 `辉叶_Data\StreamingAssets\看护\` 里，可以打开看；后一种没有脚本文件，只有一条“等辉叶退出，再打开它”的命令，写在源码 `Assets/App/LivePacks.cs` 的 `After` 里。

## 做自己的场景

雨林图书馆和匣中雨林本身就是场景包，用分层图做的新场景也这样加进来，不用改程序代码。

- 场景包是一个 `场景名.huiye` 文件，可以有水冷屏、副屏竖放、副屏横放三份画面（只做一份也行），再带上这个场景自己的 HUD 和字体。
- 画面是几层 PNG：同一个房间分别只开太阳、天光、灯、辉光管各渲染一张，都按傍晚 17:30 的光，程序按现在的钟点把它们混起来。最少只要一张 `room_D.png`，缺的图层当作黑色。
- 用 Unity 6000.7 打开本工程，菜单“雨林图书馆 / 做场景包…”，选你的文件夹，就得到 `Build/场景包/<名字>.huiye`。
- 装的时候点“＋ 添加自己的”选它，或者放进 `辉叶_Data/StreamingAssets/Content/场景/`，切回窗口就出现。
- 这几样效果是可选的，在 `scene.json` 里打开：浮尘、蒸汽和萤火虫（还要一张深度图和一张太阳遮挡图，用 `Blender~/air_maps.py` 几秒就能出）、窗上的雨、副屏的雨水滤镜、室内的雾和光柱、每个场景自己的夜里亮度。台灯层不用在 `scene.json` 里开，多放一张 `room_K.png` 这类 `_K` 图就行（这时 `top` 要写满 6 个数）。
- 用了多套太阳、像素格不是整数（比如 1.5 像素一格）或者带台灯层的场景包，会写成新格式（format 2）。0.1.0 和 0.1.1 打不开这种包（会提示“这个场景包需要更新版本的程序”），要先更新到 0.2.0 或更新的版本。匣中雨林就是这种。
- 场景包可以带一个自己的 `.shader`，但不带程序代码，解包时只留下图片、字体、布局这类文件。
- 雨林图书馆和匣中雨林做好的图层在 `Scenes~/雨林图书馆/` 和 `Scenes~/匣中雨林/`，可以直接重新打包。Blender 脚本要 Blender 5.x，推荐 NVIDIA RTX（OptiX）；别的显卡上 Cycles 会退回 CPU，很慢。

完整写法见 [做场景包.md](做场景包.md)。

### 文件夹场景

M_Xmas、肥鱼日和、大黑离场是另一种：一个文件夹，放在 `辉叶_Data\StreamingAssets\Content\实时场景\` 里，带着自己的程序（`场景.dll`）和素材（`场景.bundle`）。

- 放进去、拿走、换新版，辉叶几秒内会发现，自己重开一次，两块屏会黑几秒到十几秒。
- **文件夹里有程序，放进去就会运行，等于装了一个软件。只放信得过的人做的。**`.huiye` 场景包不一样，里面不许有程序。
- “＋ 添加自己的”装不了文件夹场景，要自己放进去。
- 它和辉叶的版本绑在一起。对不上的不会出现在列表里，换新版辉叶时要用配套的。
- 嫌占地方，可以在“背景”里删掉。辉叶会自己重开一次，文件夹进回收站，清空回收站才真的腾出空间。同一个场景的水冷屏和副屏画面会一起删。

三个场景的代码和做法在 [实时场景/](实时场景/说明.md)。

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
- 辉叶开着时再打开一次，只会把已经开着的窗口叫出来。

线程、协议、文件位置这些细节都在 [HANDOFF.md](HANDOFF.md)。想自己编译：用 Unity 6000.7 打开工程，先打开 `Assets/App/Main.unity` 再按 Play；打包用菜单“雨林图书馆 / 打包程序”。这样打出来的只有雨林图书馆和匣中雨林，另外三个从发布包的 `实时场景` 文件夹里拷过去就行。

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

三个新场景是 2026-12-30 用 0.3.0 正式包在同一台电脑上测的，两块屏一起推流，每组约 130 秒平均：

| 项目 | 大黑离场 + 中控 | 肥鱼日和 书桌 + 厨房 | M_Xmas + 竖版 |
|---|---|---|---|
| 水冷屏 | 约 30 帧，延迟 0.23 秒 | 约 30 帧，延迟 0.23 秒 | 约 30 帧，延迟 0.23 秒 |
| 副屏 | 约 30 帧，延迟 0.10 秒 | 约 30 帧，延迟 0.10 秒 | 约 30 帧，延迟 0.10 秒 |
| 辉叶的 CPU 占用 | 0.56% | 0.93% | 2.10% |
| ffmpeg 的 CPU 占用 | 0.30% | 0.30% | 0.31% |
| GPU 3D 占用 | 1.4% | 3.0% | 6.1% |
| NVENC 占用 | 6.7% | 7.4% | 8.2% |
| 显存 | 480 MB | 1420 MB | 1078 MB |
| 辉叶的内存 | 635 MB | 807 MB | 849 MB |
| ffmpeg 的内存 | 364 MB | 364 MB | 363 MB |

大黑离场是白天测的，周末晚上车多的时候会高一点。测大黑离场和 M_Xmas 时辉叶窗口开着；测肥鱼日和时窗口不在屏幕上，开着会再高一点。

另外，电脑空闲、屏幕熄灭时，辉叶把帧率降到每秒 4 帧。

## 已知限制

- 内测版，只有 Windows 版，界面只有中文，只支持上面两款屏。
- CPU 温度只能从 KANALI 经水冷屏读到；显卡读数只支持 NVIDIA。
- 只有 NVENC 在真机上试过，AMD、Intel 和 CPU 编码还没试。太旧的 ffmpeg 用不了，程序用到了新版才有的参数。
- 某个数据来源读取出错一次（比如没找到显卡，或者显卡驱动重启后没能马上找回来），这次运行里不会再试，要重开辉叶。水冷屏的数据和天气例外，会一直重试。
- 副屏只在装过 TURZX 的电脑上试过。没装过 TURZX 的电脑能不能直接连上，还没验证。
- 副屏没有温度保护。
- 电脑上开着 Unity 编辑器时，水冷屏可能会掉线：Unity 设置里的“Kill external ADB instances”和“Kill ADB server on exit”会把 KANALI 的 adb 关掉。从源码编译前，先在 Unity 的 Preferences > External Tools 里把这两项关掉。已经掉线、一直连不上时，重插水冷屏的 USB 或者重启电脑。
- 匣中雨林只有水冷屏的画面，副屏上还用不了。M_Xmas、肥鱼日和、大黑离场的副屏画面只能竖放。
- 三个文件夹场景只在作者的 NVIDIA 显卡上试过。
- 还没有“游戏帧数”“音量”这两项数据。
- 场景包和 Unity 6000.7 绑在一起。以后换 Unity 大版本，旧场景包可能要用原来的文件夹重新打一次。文件夹场景还和辉叶的版本绑在一起。
- 雨林图书馆和匣中雨林水冷屏部分的 Blender 源文件还没放进仓库，只有副屏的 `Blender~/glass_leaves.py` 能重新渲染。做好的图层都在 `Scenes~/` 里，场景包可以重新打。三个文件夹场景在仓库里只有代码，模型和贴图在发布包的 `场景.bundle` 里。

开发相关的其他问题见 [HANDOFF.md](HANDOFF.md)。

## 许可和商标

- 辉叶的代码（包括三个文件夹场景的代码）、雨林图书馆和匣中雨林的图、logo、HUD 布局和文档按 GPL-3.0 发布，另加两条 GPL-3.0 第 7 条的附加许可：允许和 Unity 引擎组合后转发，也允许和三个文件夹场景的非 GPL 素材放在一起分发。全文见 [LICENSE](LICENSE)，中文说明见 [许可.md](许可.md)。
- **肥鱼日和的模型、贴图、动作按 CC BY-NC-SA 4.0 发布，不能商用。**要拿辉叶去卖或商用，先删掉 `实时场景\肥鱼日和` 文件夹。
- M_Xmas 和大黑离场的模型、贴图按 [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/deed.zh-hans) 发布。
- 大黑离场的道路数据 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，按 ODbL 提供；制作时参考了[国土地理院](https://maps.gsi.go.jp/development/ichiran.html)的地图；路面贴图来自 [ambientCG](https://ambientcg.com/) 和 [Poly Haven](https://polyhaven.com/)（CC0）。
- M_Xmas 用到 Unity glTFast 的着色器（Apache-2.0）。
- 字体保留各自的 SIL Open Font License 1.1，许可证原文在 `Content/字体/开源/授权/`。
- 副屏的通信命令参考了 [phstudy/turing-smart-screen-cli](https://github.com/phstudy/turing-smart-screen-cli)（MIT）。
- 天气数据来自 [Open-Meteo.com](https://open-meteo.com/)（CC BY 4.0），地名数据基于 GeoNames；按 IP 定位用的是 ipwho.is 和 GeoJS。
- ffmpeg 不随程序分发，由使用者自己安装。
- 仓库和发布包里没有 KANALI、TURZX 的视频、主题、图片和商业字体。

TRYX、创氪星系、KANALI、TURZX、DeepSeek，以及大黑离场里的车型名称和标志，都属于各自的所有者。辉叶是个人项目，和这些公司没有关系，也没有得到它们的认可。大黑离场和警察机关、道路公司也没有关系。

## English

**Huiye (辉叶) 0.3.0** is an early test version of a Windows program (Windows 10/11, 64-bit) for two PC screens:

- the 90° bent AMOLED screen (2240×1080) on the 创氪星系 TRYX 展域 Panorama SE 360 AIO cooler
- the TURZX 8.8" USB side screen (1CBE:0088, 480×1920, standing or lying)

Its main feature is real-time rendered scenes. Five are bundled:

- "Rainforest Library" (雨林图书馆) and "Rainforest in a Box" (匣中雨林, cooler only) are pre-rendered light layers that one full-screen shader relights for the real time of day: leaves sway, the nixie clock on the table shows the real time, and dust, steam and fireflies are drawn live.
- M_Xmas, a Christmas music box written out in ASCII characters.
- 肥鱼日和, a small maid who lives by the real clock: a desk on the cooler, a kitchen on the side screen, four meals a day.
- 大黑离场, the exit of the Daikoku parking area in Yokohama, with tuned cars leaving, road closures on weekend evenings, and a centre console on the side screen.

The last three are new in 0.3.0; each also works on the cooler alone, and their side-screen pictures need the side screen upright. They are folders with their own program code (`Content/实时场景/`): anything put there runs, so only add folders from people you trust.

You can also use your own videos and pictures, and lay out your own HUD (temperatures, load, clock and more). On the author's PC the first two scenes use about 2 % GPU 3D and under 1 % CPU.

Also new in 0.3.0: closing the window keeps Huiye in the notification area (right-click the icon to quit), backgrounds can be deleted from the window, every scene remembers its own HUD, and Huiye can reopen itself after a crash (off by default).

Weather: when you turn it on (it is off by default), Huiye finds your city from your public IP address (ipwho.is, falling back to GeoJS), or uses the city you type in, and gets the weather from [Open-Meteo.com](https://open-meteo.com/) (CC BY 4.0) every 30 minutes, sending coordinates rounded to 0.1°. A new HUD component shows today's weather, and the scenes can rain and sway with the real wind.

Quick start: download the latest `huiye-<version>-windows-x64.zip` from [Releases](https://github.com/kikyo78/huiye-screens/releases/latest), install ffmpeg (`winget install Gyan.FFmpeg`), keep KANALI running for the cooler (any install folder works), quit TURZX for the side screen, start `辉叶.exe`, pick 水冷屏 (cooler) or 副屏 (side screen) at the top and press 应用到水冷屏 / 应用到副屏. 停止 (stop) gives the cooler its original picture back.

Privacy: 肥鱼日和 has a switch "和 DeepSeek 同步", off by default. When it is on, the scene looks once a second at which program is in front, and at the window title only if that is a browser, to see whether you are using DeepSeek and whether the chat is a new one. The program name and the title are neither stored nor sent. The scene keeps a local file with the first and last time you used the keyboard or mouse on each of the last 30 days or so.

Safety: the cooler's small fan is set by the cooler's own app from KANALI's CPU temperature, so KANALI must stay open. Huiye stops sending when the fan setting or the CPU temperature is more than 6 s old, or when the CPU reaches 80 °C (it starts again at 72 °C or below). It does not root the cooler or install anything; its picture is a layer on top of the original one.

The interface is in Chinese. Licence: GPL-3.0 with additional permissions for the Unity engine and for shipping it together with the non-GPL art of the three folder scenes ([LICENSE](LICENSE), [许可.md](许可.md)). The art of 肥鱼日和 is CC BY-NC-SA 4.0, **non-commercial**; the art of M_Xmas and 大黑离场 is CC BY-SA 4.0. Road data © OpenStreetMap contributors, ODbL. TRYX, 创氪星系, KANALI, TURZX, DeepSeek and the car names are trademarks of their owners; this is a personal project, not affiliated with or endorsed by them. Scene packs: [做场景包.md](做场景包.md). Developer notes: [HANDOFF.md](HANDOFF.md).

## 作者和内测交流

<!-- 以后有新账号，照下面的格式加一行 -->
- 小红书：-归墟（小红书号 333738742） https://www.xiaohongshu.com/user/profile/5ef75c40000000000100223c
- GitHub：kikyo78 https://github.com/kikyo78

**内测交流**：想参加内测、提问题、有别的同款屏幕想适配的，到小红书主页私信或在笔记下面评论；代码问题也可以在 GitHub 提 Issue。
