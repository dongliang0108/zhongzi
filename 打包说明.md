# 种子搜索器 — 打包说明

## 项目结构

```
zhongzi/
├── build.ps1           一键编译脚本
├── TorrentSearch.exe   编译产物（单文件，绿色免安装）
└── src/
    ├── Program.cs       入口（TLS 设置、线程池初始化）
    ├── Core.cs          数据模型、HTTP、过滤/排序、配置持久化
    ├── Sources.cs       42 个资源库源实现与注册表
    ├── MainForm.cs      主界面（搜索栏、热搜、结果列表、排序）
    ├── SettingsForm.cs  设置窗口（资源库勾选、代理、高级选项）
    └── app.manifest     程序清单（DPI 感知等）
```

## 环境要求

- Windows 7 及以上
- **无需安装任何 SDK / Visual Studio**——使用系统自带的 .NET Framework 4.x C# 编译器：
  - `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（64 位，脚本默认）
  - 不存在时自动回退到 32 位 `Framework\v4.0.30319\csc.exe`

## 一键打包

在项目根目录执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

成功输出：

```
编译中: C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
生成成功: D:\...\zhongzi\TorrentSearch.exe  (约 56 KB)
```

产物即根目录下的 `TorrentSearch.exe`，**单个文件、零依赖**（目标机器只需装有 Windows 自带的 .NET Framework 4.x），直接拷贝给任何人双击即可运行。

## 编译细节（build.ps1 做了什么）

| 步骤 | 说明 |
|---|---|
| 定位 csc | Framework64 → Framework 逐个回退，都找不到则报错 |
| 收集源码 | `src\*.cs` 全量编译，新增 .cs 文件无需改脚本 |
| 引用程序集 | System / System.Core / System.Windows.Forms / System.Drawing / System.Xml / System.Web.Extensions（JSON 反序列化用） |
| 编译参数 | `/target:winexe`（双击不弹控制台）、`/platform:anycpu`、`/optimize+`、`/win32manifest:src\app.manifest` |
| 失败处理 | csc 退出码非 0 直接 throw，错误信息原样透出 |

## 运行时数据

- 配置保存于 `%APPDATA%\TorrentSearch\config.xml`（资源库启用状态、代理、排序、历史记录等）
- 删除该文件即恢复出厂设置；exe 本身不做任何安装/注册动作

## 常见问题

1. **报「找不到 csc.exe」**
   系统未启用 .NET Framework 4.x（Win10/11 默认自带）。控制面板 → 程序 → 启用或关闭 Windows 功能 → 勾选「.NET Framework 4.8」后重试。

2. **双击 exe 报 SSL/TLS 安全通道错误**
   已在 Program.cs 启动时强制开启 TLS 1.2/1.1/1.0，正常不会出现；若仍出现，说明系统 Crypto 设置被改过，请恢复默认。

3. **搜不到结果 / 部分资源库全超时**
   多数境外资源站在境内网络直连不通。打开 设置 → HTTP 代理 填本地代理（如 `127.0.0.1:10808`）→ 点「测试代理」验证 → 确定。

4. **想改代码后重新打包**
   直接再跑一次 build.ps1 即可；若新增源，编辑 `src\Sources.cs` 后重编译，无需其他步骤。
