<p align="center"><img src="src/macos/SoraCopy-1024.png" width="116" alt="SoraCopy 图标"></p>
<h1 align="center">SoraCopy</h1>
<p align="center">从相机卡拷出素材，按拍摄日期、机型和机身尾号整理照片与视频。</p>
<p align="center"><a href="https://github.com/qujing86/SoraCopy/releases/tag/v1.1.0">下载 V01.1</a> · <a href="docs/guide.md">使用指南</a> · <a href="docs/gallery.md">功能图解</a> · <a href="docs/windows-mxf-thumbnails.md">Windows 缩略图原理</a> · <a href="docs/build.md">从源码构建</a></p>

选中相机卡和目标文件夹，SoraCopy 会把照片、视频和配套文件分开存放，默认逐个回读校验，并为有配套预览的索尼 FX5 原片关联缩略图。多机位拍摄时，逐张卡打开「按相机编号归档」，就能在文件夹名里看到拍摄日期、机型和机身尾号。

## 下载

| 系统 | 程序 | 使用方式 |
| --- | --- | --- |
| Windows 11 x64 | [SoraCopy-V01.1.exe](https://github.com/qujing86/SoraCopy/releases/download/v1.1.0/SoraCopy-V01.1.exe) | 直接运行 |
| macOS 12+ · Apple M 系列 | [Apple Silicon 版](https://github.com/qujing86/SoraCopy/releases/download/v1.1.0/SoraCopy-Mac.V01.1-Apple-Silicon.zip) | 解压后将 SoraCopy.app 拖到「应用程序」 |
| macOS 12+ · Intel | [Intel 版](https://github.com/qujing86/SoraCopy/releases/download/v1.1.0/SoraCopy-Mac.V01.1-Intel.zip) | 解压后将 SoraCopy.app 拖到「应用程序」 |

Mac 版已内置运行环境，采用本地临时签名，尚未通过 Apple 公证或 Mac 真机验证。系统可能拦截首次打开。[核对下载文件的 SHA-256](SHA256SUMS.txt)

![SoraCopy V01.1 主界面，输出路径下方可打开按相机编号归档](docs/images/windows.png)

## 一张卡拷出来是什么样

以 `261217-FX5-700` 为例，前六位表示 2026 年 12 月 17 日，FX5 是机型简称，700 是机身序列号后三位。下图列出可用的分类，实际目录取决于所选素材。

```text
261217-FX5-700/
├── MXF/             索尼原片平铺，配套文件在 Thmbnl/ 和 XML/
├── 片段/            索尼 M4ROOT/CLIP 视频，元数据在 XML/
├── Picture/
│   ├── RAW/         ARW、CR3、NEF 等
│   └── JPG/
├── video/
│   ├── RAW/         CRM、NEV、R3D、ProRes RAW 等
│   └── 非RAW/       H.264、H.265、普通 ProRes 等
└── 拷卡记录/         文件来源、去向和校验结果
```

**一次输入只创建一个相机目录。** 默认关闭相机归档，直接在输出路径下分类。开启后，照片优先读 JPG 的 EXIF，视频优先读配套 XML。每类最多抽取 20 个样本，取样本中最早的拍摄日。遇到多种机型，按出现次数最多的机型和该机型下最常见的机身确定目录。跨天素材放在一起。缺项或无法确定时可以手动补填。

![相机识别结果和目录编辑界面](docs/images/camera.png)

## 文件校验与缩略图

**[Windows 上的 MXF 缩略图从哪里来？](docs/windows-mxf-thumbnails.md)** 了解相机 JPG 如何与原片配对、扩展会改动哪些设置，以及怎样还原和清理本地预览。

- 默认开启 SHA-256 回读校验，核对通过后才使用正式文件名。同名且内容一致的文件可复用，内容不同则按组编号保留。
- 索尼 FX5 的 MXF 可通过相机生成的 JPG 和 XML 关联缩略图。Windows 版为当前用户注册资源管理器缩略图扩展，可在偏好设置中还原。Mac 版使用 Finder 自定义图标，显示效果取决于磁盘格式和系统设置。
- 窗口支持等比缩放，可调主题色和透明度。进度区显示已拷字节、文件数、实时速度和预计剩余时间。

**清卡前请核对素材。** SoraCopy 只复制选定范围内可识别的文件，并重新整理目录结构。重要拍摄请另存整卡备份。已用真实 FX5 素材测试 Windows 版，佳能、尼康采用模拟目录和元数据测试。具体机型和固件可能影响识别结果。

[Windows 说明](src/windows/Windows说明.txt) · [macOS 说明](src/macos/Mac使用说明.txt) · [反馈问题](https://github.com/qujing86/SoraCopy/issues)
