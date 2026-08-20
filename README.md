# LanShare

局域网文件与文本共享工具。在 Windows 上启动后，同一局域网内的其他设备（手机、电脑）通过浏览器访问即可互传文件和文本。

## 功能特性

- **无需安装客户端** — 其他设备直接用浏览器访问，不需要安装任何 App
- **文件传输** — 支持拖拽上传、多文件、分块传输、断点续传
- **文本共享** — 快速发送和接收文本消息，支持一键复制
- **实时同步** — WebSocket 推送，所有连接设备实时看到更新
- **二维码连接** — 手机扫码即可访问，无需手动输入地址
- **系统托盘** — 最小化到托盘，不占用任务栏；支持开机自启
- **文件预览** — 支持图片、视频、音频、PDF、文本等格式的在线预览
- **局域网发现** — 自动获取本机局域网 IP，生成访问地址

## 截图

> 运行后主窗口会显示 Web 界面，其他设备通过浏览器访问同一地址即可使用。

## 技术栈

- **桌面端**: WPF + WebView2
- **服务端**: ASP.NET Core Minimal API + Kestrel
- **前端**: Vue 3 (CDN 引入，无需构建)
- **实时通信**: WebSocket
- **二维码**: QRCoder

## 运行要求

- Windows 10/11
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 或更高版本
- WebView2 Runtime（Windows 11 已内置，Windows 10 通常也已安装）

## 快速开始

### 1. 克隆仓库

```bash
git clone https://github.com/yuruzhang/LanShare.git
cd LanShare
```

### 2. 运行项目

```bash
dotnet run --project LanShare/LanShare.csproj
```

程序启动后会自动打开主窗口，并在系统托盘显示图标。点击托盘图标可复制局域网访问地址。

### 3. 其他设备访问

在同一 Wi-Fi 或局域网内的手机、平板、电脑上打开浏览器，访问程序显示的局域网地址（如 `http://192.168.1.100:xxxxx`），即可看到相同的操作界面，开始传输文件或文本。

## 项目结构

```
LanShare/
├── LanShare/
│   ├── App.xaml.cs           # 应用入口、托盘图标、开机自启
│   ├── MainWindow.xaml       # WPF 主窗口（内嵌 WebView2）
│   ├── MainWindow.xaml.cs    # 窗口加载与关闭逻辑
│   ├── LanShare.csproj       # 项目文件
│   ├── Server/
│   │   ├── WebHost.cs        # ASP.NET Core 服务器启动、API 路由
│   │   ├── FileEndpoints.cs  # 文件上传/下载/预览/删除 API
│   │   ├── FileStore.cs      # 文件数据内存存储
│   │   ├── TextStore.cs      # 文本数据内存存储
│   │   └── WsHub.cs          # WebSocket 连接管理与广播
│   ├── Models/
│   │   ├── FileItem.cs       # 文件模型
│   │   └── TextMessage.cs    # 文本消息模型
│   └── wwwroot/              # 前端静态资源
│       ├── index.html        # Vue 3 单页面应用
│       └── style.css         # 样式表
└── LanShare.sln
```

## 构建与发布

### 开发调试

```bash
dotnet run --project LanShare/LanShare.csproj
```

### 发布单文件可执行程序

```bash
dotnet publish LanShare/LanShare.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o ./publish
```

发布后 `publish/` 目录下的 `LanShare.exe` 可以直接运行，无需额外安装 .NET Runtime。

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。

## 致谢

- [QRCoder](https://github.com/codebude/QRCoder) — 二维码生成
- [H.NotifyIcon](https://github.com/HavenDV/H.NotifyIcon) — WPF 系统托盘图标
- [Vue.js](https://vuejs.org/) — 前端框架
- [ASP.NET Core](https://dotnet.microsoft.com/apps/aspnet) — Web 服务器
