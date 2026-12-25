<div align="center">

<img src="assets/logo-512.png" width="108" alt="简境桌面 JingDesk logo">

# 简境桌面 · JingDesk

**让桌面，回归简单。**

轻量、纯离线的 Windows 桌面整理与效率工具。

[下载安装版 / Download](https://github.com/Hong-Box/JingDesk/releases/latest) · [问题反馈 / Issues](https://github.com/Hong-Box/JingDesk/issues)

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square)
![Native WinForms](https://img.shields.io/badge/Native-WinForms-512BD4?style=flat-square)
![License MIT](https://img.shields.io/badge/License-MIT-38A169?style=flat-square)
![Offline](https://img.shields.io/badge/100%25-Offline-1E7892?style=flat-square)

<img src="media/desktop.png" width="960" alt="简境桌面默认五面板界面">

<sub>演示界面 · 冰晶蓝主题 · 示例资料</sub>

</div>

## 为什么选择简境桌面？

简境桌面把桌面上的应用、文档、图片及文件夹自动分区归纳，提供独立的待办、日历、时钟、便签小组件。无需账号，也不依赖 WebView2、Electron 或云端服务。所有资料仍在原位置，不进行物理移动或删除。

| 特色 | 体验 |
| --- | --- |
| 智能收纳 | 自动识别应用、文件夹、文档、图片、压缩包、影音与其他文件 |
| 全部应用 | 自动应用分类、用户自定义分类、真实 Windows 图标 |
| 文件资料 | 一个统一分区内按类型切换，搜索、排序、图标与列表视图 |
| 日历与待办 | 日 / 周 / 月视图、农历日期、任务卡片及完成状态 |
| 随手便签 | 桌面直接编辑，本地自动保存，可关闭和重新打开 |
| 桌面时钟 | 三格数字显示，无需复杂持续动效 |
| 个性化 | 十种主题、透明度与自由拖动布局，默认冰晶蓝 |
| 本地效率 | Ctrl+Alt+Space 快速搜索，Ctrl+Alt+G 显示/隐藏分区，布局备份与恢复 |

<details><summary>查看更多：整理工作台</summary>

<img src="media/workbench.png" width="900" alt="简境桌面工作台（演示）">

</details>

## 产品宣传片

[<img src="media/promo-cover.png" width="700" alt="19 秒产品宣传片">](https://github.com/Hong-Box/JingDesk/releases/download/v1.2.0/JingDesk-19s-Promo.mp4)

[观看／下载 19.2 秒高清短片（MP4）](https://github.com/Hong-Box/JingDesk/releases/download/v1.2.0/JingDesk-19s-Promo.mp4)

## 轻量表现

1.2.0 合成演示实测：主程序约 236 KiB；4K / 250% DPI 完整五面板 5 秒空闲工作集约 63 MiB。1020 个合成项目启动约 460 ms（不含小组件）。这是单机样本，并非所有设备的承诺。

## 下载和使用

在 [Releases](https://github.com/Hong-Box/JingDesk/releases/latest) 选择适合的版本。

| 版本 | 适合 | 启动设置 |
| --- | --- | --- |
| **安装版** Setup x64 | 长期常用，开始菜单入口 | 安装时默认开机启动，可取消勾选或在偏好设置中修改 |
| **便携版** Portable ZIP | 解压即用、独立目录携带 | 默认不开机启动，可在偏好设置中自主启用 |
| **源码** Source ZIP | 学习、修改与自行编译 | 按本文编译说明操作 |

1. 安装或解压后运行简境桌面。
2. 首次启动自动整理；常规宽屏显示应用、待办日历、时钟、便签、统一文件资料。
3. 拖动面板并调整主题、透明度。已自定义的布局在托盘选择「应用推荐桌面布局」即可使用推荐位置，内容不变。
4. 若需要恢复原 Windows 桌面图标，在托盘选择「恢复原桌面图标」；退出软件也会恢复本程序修改的显示状态。

> 适配 Windows 10/11 x64、.NET Framework 4.8。便携版迁移目录前先关闭开机启动，在新位置按需启用。软件不要求管理员权限。安装版首次默认勾选开机启动，升级时保留明确选择；其他路径的已有启动项不会被抢占。

## 隐私与资料安全

- 本地配置、文件引用、待办和便签保存在本机。
- 仅扫描桌面和用户指定映射目录的顶层；不递归扫描全盘，不上传资料。
- 收纳为虚拟分区；不移动、删除、重新命名原文件。扫描异常时保留原桌面图标。
- 不内置广告、账户服务或遥测上报。
- 如需备份个人数据，请备份程序数据目录；不要把个人配置提交到公共仓库。

## 源码与构建

原生 C# / WinForms，依赖 .NET Framework 4.8，自带轻量图标和界面资源。

```powershell
git clone https://github.com/Hong-Box/JingDesk.git
cd JingDesk
powershell -ExecutionPolicy RemoteSigned -File .\build.ps1
```

安装包使用 Inno Setup 6 构建，具体参数见 [使用说明](USAGE.md)。编译后输出 `简境桌面.exe`。源文件位于 `src/`，回归测试位于 `tests/`。不需要安装 WebView2 或 Electron。

## 反馈与贡献

欢迎在 [Issues](https://github.com/Hong-Box/JingDesk/issues) 提交问题或功能建议。请附上版本、Windows 版本、DPI 缩放和复现步骤，不要附带真实私密文件、便签内容或账号信息。

## License

本项目采用 [MIT License](LICENSE)。安装程序第三方许可及翻译归属见 [THIRD_PARTY_NOTICES](packaging/THIRD_PARTY_NOTICES.txt)。

**JingDesk** is a lightweight, offline-native desktop organizer for Windows. It groups applications and files into virtual panels and includes a calendar, to-do list, clock and sticky notes. Your original files stay where they are. No accounts, no Electron, no WebView2.

<div align="center">

Made with care by Hong · 简境桌面

</div>