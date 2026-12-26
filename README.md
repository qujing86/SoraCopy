<p align="center"><img src="src/macos/SoraCopy-1024.png" width="116" alt="SoraCopy 图标"></p>
<h1 align="center">SoraCopy</h1>
<p align="center">把相机卡上的照片和视频拷到指定目录，自动分类、回读校验，并为索尼 FX5 原片关联预览。</p>
<p align="center"><a href="https://github.com/qujing86/SoraCopy/releases/tag/v1.2.2">下载 Windows 与 macOS 版</a> · <a href="docs/guide.md">使用指南</a> · <a href="docs/gallery.md">功能图解</a> · <a href="docs/windows-mxf-thumbnails.md">Windows 缩略图原理</a> · <a href="docs/build.md">源码构建</a></p>

## 拷完后，照片和视频放在哪里？

**归档的视频都进 `video/`。** 这张卡只有 RAW 视频，或只有普通视频，打开 `video/` 就能看到原片。两类都有时，才分出 `RAW/` 和 `非RAW/`。照片独立存放，纯照片卡不会创建 `video/`。

![单类视频直接放进 video，混合卡按 RAW 和非 RAW 分开。Thmbnl 和 XML 始终跟随对应原片](docs/images/v121/layout.png)

下面是一张混合卡开启「按相机编号归档」后的示例。关掉开关，`Picture`、`video` 和 `拷卡记录` 就直接出现在所选输出目录下。只创建有内容的目录。

```text
所选输出目录/
└── 261217-FX5-700/          可选的相机目录
    ├── Picture/
    │   ├── RAW/             相机 RAW 照片
    │   └── JPG/             JPG、JPEG
    ├── video/
    │   ├── RAW/
    │   │   ├── A001C001.mxf
    │   │   ├── Thmbnl/      索尼相机生成的预览 JPG
    │   │   └── XML/         片段元数据、卡索引
    │   └── 非RAW/
    │       ├── C0001.MP4
    │       └── XML/         对应视频的元数据
    └── 拷卡记录/             每次任务的 TSV 报告
```

| 拍摄内容 | 直接打开这个位置 |
| --- | --- |
| 只有索尼 FX5 X-OCN | `video/` 看 MXF，`video/Thmbnl/` 找预览，`video/XML/` 找元数据 |
| 只有索尼 M4ROOT/CLIP | `video/` 看 MP4、MOV，`video/XML/` 找元数据 |
| 只有佳能 CRM、尼康 NEV 等 RAW 视频 | `video/` 直接看原片 |
| RAW 照片加普通视频 | `Picture/RAW/` 和 `video/`，照片不会触发视频分层 |
| 同时拍了 RAW 视频和普通视频 | `video/RAW/` 和 `video/非RAW/`，各自带配套文件 |

**从 V01.1 升级**　索尼原来的 `MXF/` 和 `片段/` 已并入 `video/`。分层依据是本次输入范围内检测到的视频。选择同一个卡根目录分两次勾选，两次仍按同一规则归档。旧素材不会自动搬迁，向同一目录追加不同卡时也不会重排之前的文件。

## 下载与本次更新

**Mac.V01.2.2 修复了拷贝时路径和开关一起变灰的问题。** 输入、输出路径改用深底浅色文字。已开启的开关保留所选主题色，关闭项保持灰色，拷贝期间仍会锁定设置。六种主题均已检查。归档规则和校验逻辑不变，Windows 继续使用 V01.2.1。

| 系统 | 直接下载 | 打开方式 |
| --- | --- | --- |
| Windows 11 x64 | [Windows V01.2.1 · EXE](https://github.com/qujing86/SoraCopy/releases/download/v1.2.1/SoraCopy-V01.2.1.exe) | 直接运行 |
| macOS 12+，Apple M 系列 | [Mac.V01.2.2 · Apple Silicon ZIP](https://github.com/qujing86/SoraCopy/releases/download/v1.2.2/SoraCopy-Mac.V01.2.2-Apple-Silicon.zip) | 解压后将 SoraCopy.app 拖到「应用程序」 |
| macOS 12+，Intel | [Mac.V01.2.2 · Intel ZIP](https://github.com/qujing86/SoraCopy/releases/download/v1.2.2/SoraCopy-Mac.V01.2.2-Intel.zip) | 同上 |

[Mac 修复版源码](https://github.com/qujing86/SoraCopy/releases/download/v1.2.2/SoraCopy-Mac.V01.2.2-source.zip) · [双平台仓库源码](https://github.com/qujing86/SoraCopy/archive/refs/tags/v1.2.2.zip) · [下载文件的 SHA-256](https://github.com/qujing86/SoraCopy/releases/download/v1.2.2/SHA256SUMS.txt) · [使用指南](docs/guide.md) · [构建说明](docs/build.md)

已安装 Mac 旧版的用户请先退出 SoraCopy，再用解压后的应用替换旧版。Mac 版内置运行环境，使用本地临时签名，尚未通过 Apple 公证或 Mac 真机验证。首次打开可能遇到系统限制。

![Mac 版拷贝界面演示，输入和输出路径清晰可读，开启项显示薄荷绿，关闭项为灰色](docs/images/v122/mac-copy.png)

*上图为 Mac 版界面测试画面，路径与进度为演示数据。*

## 第一次使用

选择输入卡根目录和独立的输出目录，勾选素材类别。扫描完成后用「查看清单」核对文件和去向，确认无误再点「开始拷卡」。完成后可打开目录或查看 TSV 校验记录。

![SoraCopy V01.2.1 拷卡界面，数据仅作演示](docs/images/v121/copy.png)

[观看 9 秒 RGB 灯效](docs/images/v121/copy.webp) · [查看完整工作流程](docs/guide.md)

## 七个品牌的常见素材

| 品牌 | 照片与视频的归档规则 |
| --- | --- |
| 索尼 Sony | ARW 等照片归 RAW。识别为索尼 Clip 的 MXF 按 RAW 视频整理，M4ROOT/CLIP 的 MP4、MOV 按非 RAW 整理 |
| 佳能 Canon | CR2、CR3 等照片归 RAW。CRM 视频归 RAW，常见佳能 XF-AVC MXF 按非 RAW 处理 |
| 尼康 Nikon | NEF、NRW 照片归 RAW。NEV、R3D 视频归 RAW，MOV 还会检查编码 |
| 松下 LUMIX | 新增 RW2 照片分类，MOV、MP4 沿用视频编码检测 |
| 富士 FUJIFILM | 新增 RAF 照片分类，支持 JPG、MOV、MP4 |
| 哈苏 Hasselblad | 新增 3FR 照片分类，JPG 单独存放 |
| 大疆 DJI | DNG 和 JPG 分开存放。视频、字幕、音频与其他文件按下方规则处理 |

**视频分类**　还支持 BRAW、可识别的 ProRes RAW，以及常规 ProRes、H.264、H.265 等。通用 MOV、MP4、M4V 会检查容器中的编码标识，无法确认时暂归非 RAW 并提示核对。MTS、M2TS、AVI、MPG 可按视频文件收集。匹配的 XML 放进视频旁的 `XML/`，其他已识别的伴随文件可进入 `配套文件/`。

**大疆卡怎么拷**　勾选「照片」和「其他相机视频」可一起保留照片、视频和附属文件。软件根据常见 `DJI_` 文件名或与视频同名的 LRF 识别。在识别到的大疆范围内，**跳过 LRF、THM**，原卡不动。

- 同目录 SRT 跟视频放在一起。同名视频和字幕遇到重名冲突时一起编号，方便剪辑软件继续匹配。
- WAV、XMP 等可随片进入 `配套文件/`，XML 单独收纳。其余可收集文件放入 `其他文件/原相对路径/`，包括单独存放的字幕或音频。
- 自定义命名、混合来源和只选部分目录可能影响识别。系统文件、链接等仍会跳过，请核对清单。
## 按相机编号归档

开关默认关闭。打开后多一层 **`YYMMDD-机型简称-机身序列号后三位`**。例如 `261217-FX5-700` 表示 2026 年 12 月 17 日、FX5、机身尾号 700。尾号保留前导 0。

![日期、机型简称和机身尾号可在拷卡前修改](docs/images/v121/editor.png)

- 照片优先读 JPG EXIF，视频优先读配套 XML。缺项时尝试从 RAW 或视频文件头补充。每种文件最多抽取 20 个样本，按修改时间从早到晚取样，采用样本中最早的有效拍摄日。抽样只用于识别相机和日期。
- 一次输入只生成一个相机目录，跨天不拆分。混有多台设备时先选样本中最常见的机型，再选该机型下最常见的机身。平票优先参考 XML。要严格分机位，请逐台选卡。
- 简称示例包括 `ILCE-7RM5 → A7R5`、`ILCE-1M2 → A12`、`EOS R6 Mark II → R62`、`Nikon Z 6 III → Z63`。信息缺失或无法确定时会提示补填，Windows 点铅笔，Mac 点「编辑」。修改只对本次扫描生效。
## 在文件夹里直接看 FX5 原片缩略图

SoraCopy 逐条读取 MXF 的素材标识符 UMID，与片段 XML 或卡索引核对，再关联相机生成的 JPG。无需转码，不改写 MXF。显示缩略图不提供 X-OCN 播放解码。

![MXF 关联前后的显示效果示意](docs/images/mxf-comparison.jpg)

**Windows 11**　匹配成功后会尝试为当前账户注册 MXF 缩略图扩展，并保存本地 JPG 副本。退出主程序后仍可显示。换电脑请连同 `Thmbnl` 和 `XML` 一起带走，在偏好设置选择「重新关联 MXF 预览」。支持归档目录、`video`、`video/RAW` 和旧版 `MXF` 目录。还原扩展设置后，本地预览副本仍会保留。

**macOS**　使用 Finder 自定义文件图标，可在偏好设置中关闭。实际显示取决于磁盘格式与 Finder 设置。

[了解 Windows 修改了哪些设置、预览存在哪里、如何还原和清理 →](docs/windows-mxf-thumbnails.md)
## 拷贝、校验和重名处理

- **默认回读校验**　大文件分块读写。写入临时文件时计算源数据的 SHA-256，写完回读目标文件，校验一致后再使用正式文件名，保留原文件修改时间。
- **重复拷贝**　同名且内容一致就复用。内容不同则按组追加 `_02`、`_03` 等编号，配对的 RAW 与 JPG、MXF 与预览等一起编号。不会用新素材覆盖同名旧片。
- **取消与重试**　已完成文件保留。重新扫描后可复用相同文件，中断的单个文件从头拷贝。任务记录在 `拷卡记录/`，TSV 可用表格软件打开。
## RGB 跑马灯与实时进度

拷贝和回读时，窗口四周的亮条顺时针流动。暗色背景每 3 秒变换 120° 色相，9 秒循环。彩虹进度条显示实际完成比例，旁边可查看容量、文件数、当前阶段速度和剩余时间。任务结束后恢复原主题。可调六种主题色、透明度和界面缩放。

## 清卡前，请再核对一遍

SoraCopy 按所选类别整理文件，会改变目录层级。**校验通过只覆盖实际处理的文件**，无法证明整张卡的内容都已归档。HEIF/HIF 和 FFF 暂未作为常规照片格式分类。重要项目、依赖原卡目录的剪辑流程，请另存整卡备份。

Windows 使用真实 FX5 卡扫描了 16 条片段，并用一条约 889 MB 原片及配套文件验证拷贝、回读和预览配对。其他品牌主要用模拟目录或元数据样本测试。支持文件分类不代表每台机身都能自动读出型号和序列号。Mac 两种架构的包均已检查，尚未在 Mac 真机上验证。

[功能图解](docs/gallery.md) · [反馈问题](https://github.com/qujing86/SoraCopy/issues) · [上一版 V01.1](https://github.com/qujing86/SoraCopy/releases/tag/v1.1.0)
