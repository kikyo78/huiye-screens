# Zips the built program for a GitHub release, without the media of other programs (the same folders .gitignore keeps out) and without Unity's debug files.
# python -X utf8 Tools~/make_release.py [version]      -> Build/huiye-<version>-windows-x64.zip
import os, sys, re, zipfile

ver = sys.argv[1] if len(sys.argv) > 1 else '0.1'
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Build')
app = os.path.join(root, '辉叶 ' + ver)
out = os.path.join(root, f'huiye-{ver}-windows-x64.zip')
C = '辉叶_Data/StreamingAssets/Content/'
skip = re.compile('^(辉叶_BackUpThisFolder_ButDontShipItWithYourGame/|' + C + '(水冷屏|侧屏|图标/KANALI|字体/导入|缩略图)/|' + C + 'HUD/[^/]+/我的模板[^/]*/|' + C + '字体/开源/NotoSansCJK)')

n = size = 0
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for f in ('LICENSE', '许可.md'): z.write(os.path.join(root, '..', f), f'辉叶 {ver}/{f}')   # the licence and the notices must travel with the program
    for d, _, files in os.walk(app):
        for f in files:
            p = os.path.join(d, f); rel = os.path.relpath(p, app).replace('\\', '/')
            if skip.match(rel): continue
            z.write(p, f'辉叶 {ver}/{rel}'); n += 1; size += os.path.getsize(p)
print(f'{out}\n{n} files, {size / 2**20:.0f} MB before zipping, {os.path.getsize(out) / 2**20:.0f} MB zipped')
