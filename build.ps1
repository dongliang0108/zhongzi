$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$root = $PSScriptRoot
$srcDir = Join-Path $root 'src'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw "找不到 csc.exe，请安装 .NET Framework 4.x" }

$files = Get-ChildItem $srcDir -Filter *.cs | ForEach-Object { $_.FullName }
$out = Join-Path $root 'TorrentSearch.exe'
$manifest = Join-Path $srcDir 'app.manifest'

$refs = @('System.dll', 'System.Core.dll', 'System.Windows.Forms.dll',
          'System.Drawing.dll', 'System.Xml.dll', 'System.Web.Extensions.dll') |
        ForEach-Object { '/reference:' + $_ }

$cscArgs = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+')
$cscArgs += ('/win32manifest:' + $manifest)
$cscArgs += ('/win32icon:' + (Join-Path $srcDir 'app.ico'))

# 将收款码图片作为已命名资源嵌入 exe（与 SponsorForm.cs 中的 embeddedName 保持一致）
$wxpay  = Join-Path $root 'wxpay.png'
$alipay = Join-Path $root 'alipay.png'
if (Test-Path $wxpay)  { $cscArgs += ('/resource:' + $wxpay  + ',TorrentSearch.wxpay.png')  }
if (Test-Path $alipay) { $cscArgs += ('/resource:' + $alipay + ',TorrentSearch.alipay.png') }

$cscArgs += ('/out:' + $out)
$cscArgs += $refs
$cscArgs += $files

Write-Host "编译中: $csc"
& $csc $cscArgs
if ($LASTEXITCODE -ne 0) { throw "编译失败 (exit $LASTEXITCODE)" }

Write-Host ""
Write-Host ("生成成功: {0}  ({1:N0} 字节)" -f $out, (Get-Item $out).Length)
