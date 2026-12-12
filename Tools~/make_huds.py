# python -X utf8 make_huds.py    writes our own HUD layouts (Content/HUD). They are plain data: the window of the program changes the same files.
import json,os
C=os.path.dirname(os.path.abspath(__file__))+'/../Assets/StreamingAssets/Content/HUD/'; SCENE=os.path.dirname(os.path.abspath(__file__))+'/../Scenes~/雨林图书馆/HUD/'   # layouts that belong to the scene go into its pack
CREAM='#f3e6cc'; AMBER='theme'
def text(s,x,y,size,font='Dosis Medium',color=CREAM,bold=False,align=0,gap=0): return dict(type='GraphItem',DisplayName='文字',posX=x,posY=y,m_data=dict(DataName='StaticText',ValueWithUnit=s,Value=s),fontConfig=dict(name=font,size=size,color=color,isBold=bold,interval=gap,plain=True,alignment=dict(index=align)))
def data(n,x,y,size,font='Dosis Light',color=CREAM,unit=False,long=False,align=0,variant='',bold=False): return dict(type='GraphItem',DisplayName='数据'+('_'+variant if variant else ''),posX=x,posY=y,m_data=dict(DataName=n,ShowUnit=unit,Long=long),fontConfig=dict(name=font,size=size,color=color,isBold=bold,plain=True,alignment=dict(index=align)))
def box(x,y,w,h,color=CREAM,radius=0,line=0): return dict(type='Box',DisplayName='色块',posX=x,posY=y,width=w,height=h,FrontColor=color,radius=radius,lineWidth=line)
def bar(n,x,y,w,h,color=AMBER): return dict(type='GraphStatuBar',DisplayName='刻度',posX=x,posY=y,width=w,height=h,FrontColor=color,m_data=dict(DataName=n))
def line(n,x,y,w,h,top=100): return dict(type='GraphLine',DisplayName='曲线',posX=x,posY=y,width=w,height=h,lineWidth=2,LineColor=AMBER,FillColor='theme:0.18',maxValue=top,m_data=dict(DataName=n,queueLen=60))
def save(screen,name,w,h,items,glow=1):
    d=(SCENE if name.startswith('雨林图书馆') else C)+screen+'/'+name; os.makedirs(d,exist_ok=True); json.dump(dict(name=name,width=w,height=h,glow=glow,items=items),open(d+'/theme.json','w',encoding='utf8'),ensure_ascii=False,indent=1); print(screen,name,len(items),'items')
def label(s,x,y,size=23,color=CREAM): return dict(text(s,x,y,size,'Noto Sans SC',color,True),role='name')
def sign(s,x,y,size=25,align=0): return dict(text(s,x,y,size,color='#f3e6cc:0.75',align=align),role='unit')
def g(name,*items):   # a component: what belongs together is chosen and moved as one
    for q in items: q['group']=name; q['role']=q.get('role') or ('value' if q.get('m_data',{}).get('DataName','StaticText')!='StaticText' else '')
    return list(items)

# ---------- portrait screen: four columns of 88 between the joints of the glass, gutter 16; type starts on a column line ----------
X=[40,144,248,352]; W=400; H=192; RULE='#f3e6cc:0.55'; SOFT='#f3e6cc:0.75'
thick=lambda y,n:g(n,box(40,y,W,5,AMBER)); thin=lambda y,x=40,w=W:box(x,y,w,1.5,RULE)
def table(y,rows,step):
    o=[]
    for i,(s,n) in enumerate(rows): yy=y+i*step; o+=g(s,*([thin(yy)] if i else []),label(s,X[0],yy+step*.66,22,SOFT),data(n,X[2],yy+step*.68,33,'Dosis Medium',long=True,unit=True))
    return o
def two(y,a,b,sgn,bars):   # two numbers side by side, each on its half
    o=[]
    for n,x,v in ((a[0],X[0],a[1]),(b[0],X[2],b[1])): o+=g(n,*([thin(y,x,H),bar(v,x,y-4,H,8)] if bars else []),label(n,x,y+40),sign(sgn,x+H,y+40,align=2),data(v,x-7,y+188,178))
    return o
big=thick(150,'分隔线 1')+g('标题',label('雨林图书馆',X[0],192),text('RAINFOREST',X[2],192,23,color=SOFT,gap=.6))+g('时间',data('H1',X[0]-13,490,386,color=AMBER),data('H2',X[2]-13,490,386,color=AMBER),data('M1',X[0]-13,786,386,color=AMBER),data('M2',X[2]-13,786,386,color=AMBER))+g('日期',thin(828),data('DATE',X[0],866,27,'Dosis Medium',long=True),data('DAY',X[2],866,27,'Dosis Medium',long=True))+thick(892,'分隔线 2')+two(892,('CPU 温度','CPUTEMP'),('GPU 温度','GPUTEMP'),'°C',False)+two(1112,('CPU 占用','CPULOAD'),('GPU 占用','GPULOAD'),'%',True)+thick(1334,'分隔线 3')+table(1339,[('内存','RAMLOAD'),('显存','GPURAMLOAD'),('CPU 功耗','CPUPWR'),('GPU 功耗','GPUPWR'),('下载','DOWNDSPEED'),('上传','UPSPEED')],54)
save('侧屏','雨林图书馆 · 大字',480,1920,big,.5)
def unit(y,p,temp,use,clock,pwr,volt):   # one processor: temperature large on the left, pairs beside it, its curve
    pair=lambda s,n,x,yy,*more:g(p+' '+s,*more,label(s,x,yy,22,SOFT),data(n,x,yy+42,36,'Dosis Medium',long=True,unit=True))
    return thick(y,p+' 分隔线')+g(p+' 标题',text(p,X[0],y+52,44,'Dosis Medium'),label('状态',X[1]-14,y+50,27),data(p+'MODEL',440,y+48,22,'Dosis Medium',SOFT,align=2,unit=True),thin(y+70))+g(p+' 温度',data(temp,X[0]-6,y+212,176,color=AMBER),sign('°C',X[0]+188,y+122,30),label(p+' 温度',X[0],y+252))+pair('占用',use,X[2]+40,y+104)+pair('频率',clock,X[2]+40,y+198,thin(y+168,X[2]+40,152))+pair('功耗',pwr,X[0],y+302,thin(y+270))+pair('电压',volt,X[2]+40,y+302)+g(p+' 占用曲线',line(use,X[0],y+362,W,52),thin(y+414))
full=thick(150,'分隔线')+g('时间',data('TIME',X[0]-6,308,178,color=AMBER,variant='h:m'))+g('日期',data('DATE',X[0],348,27,'Dosis Medium',long=True),data('DAY',X[2],348,27,'Dosis Medium',long=True))+unit(376,'CPU','CPUTEMP','CPULOAD','CPUCLOCK','CPUPWR','CPUVOLTAGE')+unit(810,'GPU','GPUTEMP','GPULOAD','GPUCLOCK','GPUPWR','GPUVOLTAGE')+thick(1244,'表格分隔线')+table(1249,[('内存','RAMLOAD'),('显存','GPURAMLOAD'),('主板','MBTEMP'),('水泵','WATERPUMP'),('屏幕小风扇','COOLERFAN'),('下载','DOWNDSPEED'),('上传','UPSPEED')],56)
save('侧屏','雨林图书馆 · 监控',480,1920,full,.5)

# the same for a screen on its side (1920 x 480): time, two processors, table; everything hangs from one line at the top
A1,B1,C1=40,900,1440; hang=lambda x,w,n:g(n,box(x,40,w,5,AMBER))
def at(x,p): return g(p+' 温度',label(p+' 温度',x,80),sign('°C',x+222,80,align=2),data(p+'TEMP',x-7,216,168))+g(p+' 占用',thin(244,x,222),bar(p+'LOAD',x,240,222,8),label(p+' 占用',x,284),sign('%',x+222,284,align=2),data(p+'LOAD',x-7,420,168))
def right(y,rows,step):
    o=[]
    for i,(s,n) in enumerate(rows): yy=y+i*step; o+=g(s,*([box(C1,yy,440,1.5,RULE)] if i else []),label(s,C1,yy+step*.66,22,SOFT),data(n,C1+220,yy+step*.68,33,'Dosis Medium',long=True,unit=True))
    return o
save('侧屏','雨林图书馆 · 横排',1920,480,hang(A1,820,'分隔线 1')+hang(B1,500,'分隔线 2')+hang(C1,440,'分隔线 3')+g('标题',label('雨林图书馆',A1,80))+g('日期',data('DATE',A1+430,80,27,'Dosis Medium',long=True),data('DAY',A1+640,80,27,'Dosis Medium',long=True))+g('时间',data('H1',A1-13,424,400,color=AMBER),data('H2',A1+187,424,400,color=AMBER),data('M1',A1+417,424,400,color=AMBER),data('M2',A1+617,424,400,color=AMBER))+at(B1,'CPU')+at(B1+278,'GPU')+right(45,[('内存','RAMLOAD'),('显存','GPURAMLOAD'),('CPU 功耗','CPUPWR'),('GPU 功耗','GPUPWR'),('水泵','WATERPUMP'),('下载','DOWNDSPEED'),('上传','UPSPEED')],56),.5)

# ---------- cooler screen (2240 x 1080, bent in the middle: the left face ends at 1120). Font and colour come from the background's style, so one layout fits every film ----------
T='theme'
def block(names,x,y,size,step,align=0):
    o=[]
    for i,(s,n) in enumerate(names): yy=y+i*step; o+=g(s,dict(label(s,x,yy,size*.27,'theme:0.85'),DisplayName='名称'),data(n,x-(0 if align else size*.03),yy+size*.86,size,T,T,unit=True,long=True,align=align))
    for q in o: q['fontConfig']['alignment']['index']=align
    return o
three=[('CPU 温度','CPUTEMP'),('CPU 占用','CPULOAD'),('GPU 温度','GPUTEMP')]
save('水冷屏','三项 · 左下',2240,1080,block(three,110,400,150,222),.6); save('水冷屏','三项 · 左上',2240,1080,block(three,110,130,150,222),.6); save('水冷屏','三项 · 右下',2240,1080,block(three,2130,400,150,222,2),.6)
save('水冷屏','一排 · 底部',2240,1080,sum([block([q],x,850,150,0) for q,x in zip(three+[('GPU 占用','GPULOAD')],(110,600,1230,1720))],[]),.6)
save('水冷屏','两项 · 左右两面',2240,1080,block([('CPU 温度','CPUTEMP')],110,760,250,0)+block([('GPU 温度','GPUTEMP')],2130,760,250,0,2),.6)
save('水冷屏','时间 · 大字',2240,1080,g('时间',data('TIME',110,900,330,T,T,variant='h:m'))+g('日期',data('DATE',116,985,58,T,'theme:0.85',long=True),data('DAY',440,985,58,T,'theme:0.85',long=True)),.6)
