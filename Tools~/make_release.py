# Zips the built program for a GitHub release, without the media of other programs (the same folders .gitignore keeps out) and without Unity's debug files. With the folder of the real-time scenes: they come in as they would be after their first start.
# python -X utf8 Tools~/make_release.py <version> [folder with the real-time scenes]      -> Build/huiye-<version>-windows-x64.zip
import os, sys, re, json, zipfile, subprocess
ver = sys.argv[1]; live = sys.argv[2] if len(sys.argv) > 2 else ''
repo = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
app = os.path.join(repo, 'Build', '辉叶 ' + ver); out = os.path.join(repo, 'Build', f'huiye-{ver}-windows-x64.zip')
C = '辉叶_Data/StreamingAssets/Content/'; M = '辉叶_Data/Managed/'
skip = re.compile('^(辉叶_BackUpThisFolder_ButDontShipItWithYourGame/|' + C + '(水冷屏|侧屏|图标/KANALI|字体/导入|缩略图)/|' + C + 'HUD/[^/]+/我的模板[^/]*/|' + C + '字体/开源/NotoSansCJK)')
SCENES = {'M_Xmas': 'Xmas3D', '大黑PA': 'DaikokuPA', '肥鱼日和': 'DaFeiYu3D'}   # folder -> name of its dll
ours = {f.replace('Assets/', '辉叶_Data/', 1) for f in subprocess.run(['git', '-C', repo, '-c', 'core.quotepath=off', 'ls-files', 'Assets/StreamingAssets'], capture_output=True, encoding='utf-8', check=True).stdout.splitlines()}
put = {f: os.path.join(repo, f) for f in ('LICENSE', '许可.md')}; text = {}
for d, _, files in os.walk(app):
    for f in files:
        p = os.path.join(d, f); rel = os.path.relpath(p, app).replace('\\', '/')
        if not skip.match(rel): put[rel] = p
odd = [r for r in put if r.startswith('辉叶_Data/StreamingAssets/') and r not in ours] + [r for r in put if re.search(r'glTFast|ffmpeg|实时场景|/(Xmas3D|DaikokuPA|DaFeiYu3D)\.dll', r)]
lost = [r for r in ours if not r.endswith('.meta') and not skip.match(r) and r not in put]
assert not lost, '打包好的程序里缺这些文件（版本号写错了，或者打包以后仓库又加了文件）：' + '\n'.join(lost)
assert not odd, '不该在公开包里：' + '\n'.join(odd)   # whatever is not in the repository stops the release
if live:
    j = json.load(open(put['辉叶_Data/ScriptingAssemblies.json'], encoding='utf-8-sig')); del put['辉叶_Data/ScriptingAssemblies.json']
    for s, dll in SCENES.items():
        need = ['场景.dll', '场景.bundle', '缩略图'] + (['场景_burst.dll'] if s == '肥鱼日和' else []); gone = [n for n in need if not os.path.exists(os.path.join(live, s, n))]; assert not gone, f'{s} 不完整，缺 ' + '、'.join(gone)   # a half-made folder must not get into the release
        for d, _, files in os.walk(os.path.join(live, s)):
            for f in files: p = os.path.join(d, f); put[C + '实时场景/' + s + '/' + os.path.relpath(p, os.path.join(live, s)).replace('\\', '/')] = p
        for f in os.listdir(os.path.join(repo, '实时场景', s)):
            if f.endswith('.txt'): put[C + '实时场景/' + s + '/' + f] = os.path.join(repo, '实时场景', s, f)   # the licences
        put[M + dll + '.dll'] = os.path.join(live, s, '场景.dll'); j['names'].append(dll + '.dll'); j['types'].append(16)   # what LivePacks.Sync would do at the first start: so the program does not have to start twice
    text = {'辉叶_Data/ScriptingAssemblies.json': json.dumps(j, separators=(',', ':')), M + '实时场景.txt': '\r\n'.join(SCENES.values()) + '\r\n'}
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for r, p in put.items(): z.write(p, f'辉叶 {ver}/{r}')
    for r, t in text.items(): z.writestr(f'辉叶 {ver}/{r}', t, zipfile.ZIP_DEFLATED, 9)
print(f'{out}\n{len(put) + len(text)} files, {sum(map(os.path.getsize, put.values())) / 2**20:.0f} MB before zipping, {os.path.getsize(out) / 2**20:.0f} MB zipped')
