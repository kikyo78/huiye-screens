# python -X utf8 cooler_watch.py <program.exe> <seconds> <folder for pictures> [more arguments for the program, such as -sendside 600]
# KANALI installed elsewhere: set the environment variable KANALI to its folder first.
# With -keep the program is started the way the user starts it (the switch in its window decides about sending), and it goes on after a good run.
# Starts the program with sending switched on for that time and watches the cooler by itself, independent of what the program thinks. Cuts everything when the small fan is not set for more than 6 s, when the CPU reaches 80 degrees, or when the app that sets the fan is no longer the same.
import ctypes,subprocess,os,re,sys,time,datetime as D,json,glob
EXE,SEC,OUT=sys.argv[1],int(sys.argv[2]),sys.argv[3]; K=os.environ.get('KANALI',r'C:\Program Files\KANALI')   # set KANALI when it is installed somewhere else
env={**os.environ,'PATH':K+os.pathsep+os.environ['PATH']}; ADB=K+r'\bin\adb.exe'; HOME='com.baiyi.homeui.tkcfanhomeui'; LOG=os.environ['USERPROFILE']+r'\AppData\LocalLow\Huiye\辉叶\推送记录.txt'
KEEP='-keep' in sys.argv; MORE=[a for a in sys.argv[4:] if a!='-keep']
class Own:   # a program that does not end together with this script
    def __init__(s): s.pid=int(subprocess.run(['powershell','-NoProfile','-Command',"(Start-Process -FilePath '%s' -PassThru).Id"%EXE],capture_output=True,text=True).stdout); s.returncode='?'
    def poll(s):   # asked directly: 'tasklist' every few seconds keeps a Windows service busy
        k=ctypes.windll.kernel32; h=k.OpenProcess(0x1000,False,s.pid); c=ctypes.c_ulong(0)
        if not h: return 1
        k.GetExitCodeProcess(ctypes.c_void_p(h),ctypes.byref(c)); k.CloseHandle(ctypes.c_void_p(h)); return None if c.value==259 else 1
    def kill(s): subprocess.run(['taskkill','/F','/PID',str(s.pid)],capture_output=True)
def adb(*a,t=15,raw=False):
    r=subprocess.run([ADB,*a],capture_output=True,env=env,cwd=K,timeout=t); return r.stdout if raw else (r.stdout+r.stderr).decode('utf8','replace').strip()
def state():
    o=adb('shell','date "+%m-%d %H:%M:%S"; logcat -d -t 800 | grep -E "setFanSpeed---|cpu.:" | tail -14; echo HOME $(pidof '+HOME+'); echo RX $(pidof rainforest_stream)').splitlines(); now=D.datetime.strptime('2026-'+o[0].strip(),'%Y-%m-%d %H:%M:%S')
    f=[l for l in o if 'setFanSpeed---' in l]; c=[(l[:14],m.group(1)) for l in o if (m:=re.search(r'"cpu":\{"load":[\d.]+,"temperature":([\d.]+)',l))]; age=lambda s:(now-D.datetime.strptime('2026-'+s,'%Y-%m-%d %H:%M:%S')).total_seconds()
    return dict(fanage=age(f[-1][:14]) if f else 999,fan=f[-1].split('---')[-1].strip() if f else None,cpuage=age(c[-1][0]) if c else 999,cpu=float(c[-1][1]) if c else None,home=next((l[5:].strip() for l in o if l.startswith('HOME')),''),rx=next((l[3:].strip() for l in o if l.startswith('RX')),''))
def shot(n): open(f'{OUT}/dev_{n}.png','wb').write(adb('exec-out','screencap','-p',raw=True,t=20))
def bad(s,home): return 'fan not set for %.0f s'%s['fanage'] if s['fanage']>6 else 'no CPU temperature' if s['cpu'] is None or s['cpuage']>6 else 'CPU %.0f'%s['cpu'] if s['cpu']>=80 else 'the app that sets the fan changed' if s['home']!=home or not home else ''
os.makedirs(OUT,exist_ok=True); s=state(); home=s['home']; print('before',s,flush=True); b=bad(s,home)
if b or s['cpu']>=75: sys.exit('not safe to start: '+b)
shot('before'); mark=os.path.getsize(LOG) if os.path.exists(LOG) else 0; p=Own() if KEEP else subprocess.Popen([EXE,'-send',str(SEC)]+MORE); t0=time.time(); why=''; seen=0; rows=[]; pics={20:'start',SEC//2:'middle',SEC-15:'late'}; misses=0
try:
    while time.time()-t0<SEC+(0 if KEEP else 25):
        time.sleep(3)
        try: s=state(); misses=0
        except (subprocess.TimeoutExpired,ValueError,IndexError) as e:   # adb was restarted or the cable was touched: the program has to come back by itself, but not for long without eyes on the fan
            misses+=1; print(round(time.time()-t0),'cannot ask the cooler',type(e).__name__,flush=True)
            if misses>=3: why='lost sight of the cooler'; break
            continue
        rows.append((time.time()-t0,s)); why=bad(s,home)
        if why: break
        if p.poll() is not None: why='program ended, code %s'%p.returncode; break
        if os.path.exists(LOG):
            with open(LOG,'rb') as f: f.seek(min(mark,os.path.getsize(LOG))); new=f.read(); mark+=len(new)
            for l in new.decode('utf8','replace').splitlines(): print('   program:',l,flush=True)
        for k in [k for k in pics if time.time()-t0>k]: shot(pics.pop(k))
        if len(rows)%10==1: print(round(time.time()-t0),{k:v for k,v in s.items() if k!='home'},flush=True)
finally:
    if why: print('CUT:',why,flush=True)
    if why and p.poll() is None: p.kill()
    time.sleep(4)
    try: print('receiver still there:',repr(adb('shell','pidof rainforest_stream')),'| files:',repr(adb('shell','ls /data/local/tmp')),'| forwards:',repr(adb('forward','--list')))
    except subprocess.TimeoutExpired: print('cooler does not answer')
if why: 
    try: adb('shell','pkill -f rainforest_strea[m]; rm -rf /data/local/tmp/rainforest')
    except subprocess.TimeoutExpired: pass
time.sleep(2); s=state(); shot('after'); c=[r['cpu'] for _,r in rows if r['cpu']]; f=[r['fanage'] for _,r in rows]; print('after',s,'| same app sets the fan:',s['home']==home)
if rows: print('watched %.0f s, %d looks; CPU %.0f to %.0f; oldest fan setting %.0f s; receiver running in %d of %d looks'%(rows[-1][0],len(rows),min(c),max(c),max(f),sum(bool(r['rx']) for _,r in rows),len(rows)))
print('RESULT','cut: '+why if why else 'finished','| program still open:',p.poll() is None)
