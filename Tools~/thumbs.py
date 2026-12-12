# python -X utf8 thumbs.py    small pictures of all films for the list in the window (Content/缩略图). Films without one still work, they only show their name.
import os,subprocess,glob
C=os.path.dirname(os.path.abspath(__file__))+'/../Assets/StreamingAssets/Content/'; n=0
for d,s in (('水冷屏/视频','320:-2'),('侧屏/视频','-2:320'),('侧屏/视频_小屏960x320','-2:320')):
    os.makedirs(C+'缩略图/'+d,exist_ok=True)
    for f in glob.glob(C+d+'/*'):
        if not f.lower().endswith(('.mp4','.webm','.mov')): continue
        o=C+'缩略图/'+d+'/'+os.path.splitext(os.path.basename(f))[0]+'.jpg'
        if os.path.exists(o): continue
        for t in ('3','0'):
            subprocess.run(['ffmpeg','-v','error','-y','-ss',t,'-i',f,'-frames:v','1','-vf','scale='+s,'-q:v','3',o]); 
            if os.path.exists(o): n+=1; break
print(n,'thumbnails')
