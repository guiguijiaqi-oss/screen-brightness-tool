# ScreenBrightness（个人定制屏幕亮度托盘小工具）

> [!WARNING]
> **⚠️ 非通用软件声明（Not General-Purpose Software）**
>
> 本项目为**个人自用定制小工具**，并非面向大众的通用屏幕亮度调节软件。
>
> - 本工具仅在作者个人环境（**Windows 10 x64 + Lenovo Y27q-30 外接显示器，基于底层 DDC/CI VCP `0x10` 与 Windows 10 `Segoe MDL2 Assets` 任务栏风格**）下开发与实测通过。
> - 不同品牌/型号显示器、显卡驱动、转接线/扩展坞、显示器 OSD 未开启 DDC/CI、开启 HDR 模式或不同 Windows 版本下，**均可能出现无法识别、无法调节或界面比例差异**。
> - 本仓库仅供个人备份与技术参考，不承诺对其他硬件与系统的通用兼容性或长期维护。

## 安装包下载（GitHub Releases）

前往本仓库右侧 **Releases** 页面下载安装包：

- **Program Files 一键安装包（推荐，需 UAC 管理员确认）**：`ScreenBrightness-Setup-ProgramFiles-v1.1.0-win-x64.exe`
  - 原生 C# UAC 安装器，自带 Windows 管理员盾牌图标，无批处理编码/换行符问题
  - 安装到 `C:\Program Files\ScreenBrightness\`
  - 自动创建 **桌面快捷方式**（`屏幕亮度调节.lnk`）与「开始菜单」快捷方式
  - 自动开启 **开机自动启动**，并注册 Windows「应用和功能」卸载项
- **用户目录免 UAC 安装包**：`ScreenBrightness-Setup-User-v1.1.0-win-x64.exe`
  - 无需管理员权限，安装到 `%LOCALAPPDATA%\Programs\ScreenBrightness\`
- **绿色压缩包**：`ScreenBrightness-v1.1.0-win-x64.zip`
  - 解压后可直接双击 `ScreenBrightness.exe` 运行，或使用内附的 `install.bat` / `uninstall.bat`

## 核心功能

- **原生托盘风格**：采用 Windows 官方 `Segoe MDL2 Assets`（`U+E706`）按系统小图标像素尺寸渲染，自动适配深色 / 浅色任务栏主题。
- **硬件级无损调光**：通过底层 DDC/CI VCP `0x10` 直接控制显示器物理背光（附高阶 API 与笔记本 WMI 回退），后台合并防抖队列防止 I2C 总线丢包。
- **托盘悬浮滑块面板**：左键点击任务栏亮度图标弹出深色滑块面板，支持拖动、鼠标滚轮 `±5%`、`Shift` + 滚轮 `±1%` 及方向键微调，点击外部或按 `Esc` 自动收起。
- **一键情景预设（可自定义）**：内置 **夜间 10% / 办公 35% / 明亮 70% / 极亮 100%** 四档预设；右键任意预设按钮可将当前亮度存为该预设。
- **托盘右键快捷菜单**：快速切换预设、调节滚轮步进（`2%` / `5%` / `10%`）、刷新显示器、开关「开机自动启动」。
- **附带命令行参数**：
  - `ScreenBrightness.exe --probe`：探测显示器与当前硬件亮度
  - `ScreenBrightness.exe --set 40`：设置亮度为 40%
  - `ScreenBrightness.exe --delta -10`：相对调节亮度 -10%

## 从源码编译与打包

无需安装 Visual Studio 或额外 SDK，使用 Windows 内置 `.NET Framework 4.x` 编译器（`csc.exe`）即可编译打包：

```powershell
# 仅编译主程序
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 编译主程序并生成全部安装包与压缩包（输出到 dist/）
powershell -ExecutionPolicy Bypass -File .\package.ps1
```

## 卸载方式

- 在 Windows「设置 → 应用 → 应用和功能」中找到 **ScreenBrightness（非通用个人亮度工具）** 点击卸载；或
- 直接运行安装目录下的 `uninstall.bat`（`C:\Program Files\ScreenBrightness\uninstall.bat` 或 `%LOCALAPPDATA%\Programs\ScreenBrightness\uninstall.bat`）。

> 配置文件默认保存在 `%APPDATA%\ScreenBrightnessTray\settings.ini`。
