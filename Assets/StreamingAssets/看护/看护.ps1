# 辉叶的看护：等辉叶结束，只有崩溃才把它重新打开。由辉叶自己启动；辉叶正常退出时会先把它关掉。
# 用户关掉（0）、被强制结束（1、-1）、关机，都不管。10 分钟内崩 3 次就停手，只提醒。
param([int]$Id, [string]$Exe, [string]$Folder)
$p = Get-Process -Id $Id -ErrorAction SilentlyContinue; if (-not $p) { exit }
$null = $p.Handle; $p.WaitForExit(); $code = $p.ExitCode; $hex = '{0:X8}' -f $code
# 崩溃时退出码是 Windows 的错误码，最高两位不全是 0；后面三个是关机、注销、Ctrl+C
if ($code -eq -1 -or ($code -band 0xC0000000) -eq 0 -or $hex -in '40010004', 'C000026B', 'C000013A') { exit }

$log = Join-Path $Folder '重启记录.txt'; $title = [IO.Path]::GetFileNameWithoutExtension($Exe)
function Write-Note($s) { [IO.File]::AppendAllText($log, (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $s + "`r`n", [Text.Encoding]::UTF8) }
function Get-Left { $o = Get-CimInstance Win32_OperatingSystem; $script:gb = [Math]::Round($o.FreePhysicalMemory / 1MB, 1), [Math]::Round($o.FreeVirtualMemory / 1MB, 1); $script:need = [Math]::Min(4, $o.TotalVisibleMemorySize / 1MB * .1), [Math]::Min(10, $o.TotalVirtualMemorySize / 1MB * .15);   # 要留多少按电脑的内存大小算：16 GB 的约 1.6 和 3，64 GB 的 4 和 10
  "内存剩 $($gb[0]) GB，连页面文件剩 $($gb[1]) GB" }
function Show-Tip($s) {
  Add-Type -AssemblyName System.Windows.Forms, System.Drawing; $n = New-Object Windows.Forms.NotifyIcon
  try { $n.Icon = [Drawing.Icon]::ExtractAssociatedIcon($Exe) } catch { $n.Icon = [Drawing.SystemIcons]::Information }
  $n.Visible = $true; $n.ShowBalloonTip(10000, $title, $s, 'None'); $end = (Get-Date).AddSeconds(12); while ((Get-Date) -lt $end) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 100 }; $n.Dispose()
}
Write-Note "崩溃 $hex，$(Get-Left)"
$crashes = @(Get-Content $log -Encoding UTF8 | Where-Object { $_ -match '^(\S+ \S+) 崩溃' -and [datetime]$Matches[1] -gt (Get-Date).AddMinutes(-10) }).Count
$set = Join-Path $Folder 'settings.json'; if ((Test-Path $set) -and (Get-Content $set -Raw -Encoding UTF8) -match '"reopen"\s*:\s*false') { exit }
if ($crashes -ge 3) { Write-Note '10 分钟内崩了 3 次，不再重开'; Show-Tip '10 分钟内意外退出了 3 次，先不自动打开了。'; exit }
Start-Sleep -Seconds 15   # 等崩溃报告写完，屏幕和显卡缓一下
for ($i = 0; $(Get-Left | Out-Null; $gb[0] -lt $need[0] -or $gb[1] -lt $need[1]); $i++) { if ($i -ge 60) { Write-Note '内存一直不够，没有重开'; Show-Tip '意外退出了。电脑内存不够，没有自动打开。'; exit }; Start-Sleep -Seconds 10 }
if (Get-Process -Name $title -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) { exit }   # 用户已经自己打开了
Start-Process -FilePath $Exe -WorkingDirectory (Split-Path $Exe); Write-Note '已重新打开'; Show-Tip '刚才意外退出，已经重新打开。'
