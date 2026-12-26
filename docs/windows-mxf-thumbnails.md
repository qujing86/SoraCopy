# Windows 为什么能显示 FX5 的 MXF 缩略图？

适用于 SoraCopy V01.2.1 · Windows 11 x64

**资源管理器显示的是相机拍摄时生成的 JPG。** SoraCopy 把这张图和对应的 MXF 配好对，再通过 Windows 的缩略图接口把画面交给资源管理器。这个过程无需转码，也不会把图片写进 MXF。

![示意图：同一条 A001C001.mxf 关联前显示文件图标，关联后显示相机预览](images/mxf-comparison.jpg)

*画面为示意。能看到缩略图和能否播放 X-OCN 是两件独立的事，播放仍需要支持该格式的软件。*

## 先看它会改变什么

| 关心的问题 | V01.2.1 的实际行为 |
| --- | --- |
| 会改原片或原卡吗？ | 缩略图关联只读归档后的 MXF、JPG 和 XML，单独保存预览副本。原片内的视频、音频和元数据保持原样。 |
| 会把素材发到哪里？ | 这套预览逻辑在本机完成，无需上传原片、JPG、XML 或机身信息。拷卡本身会把所选文件写到你指定的目标路径，包括你主动选择的网络盘或同步目录。 |
| 会在电脑里留下什么？ | 当前 Windows 账户下会保存一份缩略图扩展和已匹配的 JPG 副本。Windows 自己也可能缓存生成的缩略图。 |
| 会影响哪些文件？ | 扩展按当前账户的 `.mxf` 文件类型注册。其他目录里的 MXF 也可能向它请求预览。双击 MXF 时的默认打开软件保持不变。 |
| 关闭 SoraCopy 后还有效吗？ | 有效。资源管理器需要图像时由 Windows 调用扩展，SoraCopy 主程序可以退出。 |

## 一条 MXF 怎样找到自己的画面

以 `A001C001.mxf` 为例。只有 RAW 视频时，素材直接归入下图的 video 目录。混合卡则把下图中的 video/ 换成 video/RAW/，其余结构相同。实际文件名以相机生成的为准。

```text
video/
├── A001C001.mxf                  原片
├── Thmbnl/
│   └── A001C001T01.jpg           相机生成的预览图
└── XML/
    ├── A001C001M01.xml           这一条片段的元数据
    └── MEDIAPRO.xml              整张卡的素材索引（如有）
```

**第一步，按文件名找候选文件。** 程序从 MXF 文件名找到对应的 `M01.xml` 和 `T01.jpg`。两张卡上可能都有 `A001C001.mxf`，还需要核对素材内部的编号。

**第二步，核对素材标识符。** 程序在 MXF 开头的 16 KiB 中寻找支持的 32 字节 UMID，并与片段 XML 里 `TargetMaterial` 的 `umidRef` 比对。两者不一致就跳过并记录提示。缺少片段 XML 时，程序会尝试用 `MEDIAPRO.xml` 同时核对 UMID 和预览图路径。

UMID 标识的是一条素材，和归档目录名里的机身序列号尾号用途不同。**每类最多抽样 20 个文件**只适用于识别相机，预览配对会逐条检查选中的索尼 MXF。16 KiB 也只指查找编号时的读取范围，拷贝和回读校验会处理完整文件。

**第三步，在当前账户下保存 JPG 副本。** 程序检查图片格式和尺寸，以 UMID 的十六进制字符串命名副本。同一台电脑、同一账户下，如果副本仍在，已关联的 MXF 改名或移到其他目录后通常仍能显示预览。首次配对和换电脑重建关联时，程序还需要用配套文件名查找候选图。

## Windows 做了哪些操作

拷贝结束或手动重新关联时，只要有预览匹配成功，SoraCopy 就会尝试为当前用户启用 64 位缩略图扩展。按 **Win + R**，输入 `%LOCALAPPDATA%\FX5Thumb`，即可查看程序保存的文件。

| 位置 | 内容 |
| --- | --- |
| `FX5Thumb-1.dll` | 随 EXE 提供的 Windows 缩略图扩展 |
| `Previews\<UMID>.jpg` | 相机预览图的本地副本，每条匹配的素材对应一个编号 |

JPG 副本保留了相机生成的画面及其原有元数据。即使拔出存储卡或移走硬盘，电脑里仍可能留有这些画面。处理需要保密的项目时，请把预览副本和系统缩略图缓存一并纳入素材管理。

<details>
<summary>查看注册表位置、Windows 接口和其他缩略图扩展的兼容方式</summary>

以下位置均相对于当前账户的 `HKEY_CURRENT_USER\Software\Classes`。日常使用可以在软件里还原，无需手动编辑注册表。

- `.mxf\ShellEx\{e357fccd-a995-4576-b01f-234630154e96}` 指定 MXF 的缩略图处理程序。
- `CLSID\{e6e63813-e759-43b9-9e68-366d8ca4243b}\InprocServer32` 指向本机的 `FX5Thumb-1.dll`，上一级的 `FormerProvider` 记录原有的用户级处理程序设置。

如果当前已有其他处理程序，V01.2.1 仅对自身和已知的 Icaros 处理程序继续安装。遇到其他扩展会保留原设置并提示。关联成功后，程序通过 `SHChangeNotify` 通知 Windows 刷新。

资源管理器需要缩略图时，Windows 通过 `IInitializeWithStream` 或 `IInitializeWithFile` 传入文件流或路径。扩展用 UMID 查找本地 JPG，借助 Windows 图像处理组件 WIC 处理 EXIF 方向和缩放，再通过 `IThumbnailProvider::GetThumbnail` 返回位图。

找不到缓存时，如果系统提供了可用的本地磁盘路径，扩展会尝试按索尼原卡结构寻找并核对预览图。仍未匹配时会尝试调用本机已有的 Icaros。若也无法提供图像，资源管理器可能只显示普通图标。

</details>

## 换电脑、看不到预览或想停用

![Windows 偏好设置中重新关联 MXF 预览和还原原有缩略图设置两个按钮](images/v121/settings.png)

- **换电脑或换 Windows 账户**　带上归档后的整个 `video` 文件夹，包括 `Thmbnl` 和 `XML`。在新环境打开 SoraCopy，点「偏好设置 → 重新关联 MXF 预览」，选中该文件夹。也可以选上一级归档目录、video/RAW 或旧版 MXF 文件夹。
- **只有部分素材有图**　先在「查看清单」或拷卡记录中检查预览配对数和提示。确认对应 JPG、XML 和文件名齐全。若只有一条从未配对的 MXF，且找不到相机 JPG，就无法用此方法找回相机预览。
- **配对成功但只显示图标**　把资源管理器切换到大图标视图，检查「文件夹选项 → 查看」里的「始终显示图标，从不显示缩略图」有没有被勾选。然后刷新文件夹，必要时重新关联。
- **停用扩展**　在「偏好设置」里点「还原原有缩略图设置」并确认。程序恢复原有用户级缩略图设置，注销自己的扩展，并尝试移除 DLL。若系统仍在使用 DLL，文件可能暂时保留。仅删除主程序 EXE 不会执行还原。
- **清理本地预览**　还原操作会保留归档素材和本地 JPG 副本。如需清理，先还原设置，确认归档盘的 `video\Thmbnl` 或 `video\RAW\Thmbnl` 已妥善保存，再按需清理 `%LOCALAPPDATA%\FX5Thumb\Previews` 中的副本。Windows 自己的缩略图缓存独立管理。以后再次拷贝到能匹配预览的素材或手动关联时，程序会再次尝试启用扩展。

## 可以去哪里核对

下面的源码链接固定在本次发布的版本上，方便逐项核对。

| 想了解的部分 | 对应实现 |
| --- | --- |
| 拷贝完成后何时开始关联 | [Engine.cs · 拷贝、校验和预览配对](https://github.com/qujing86/SoraCopy/blob/v1.2.1/src/windows/Engine.cs#L288-L310) |
| 如何核对 UMID、XML 和 JPG | [Link.cs · 读取标识、匹配和重新关联](https://github.com/qujing86/SoraCopy/blob/v1.2.1/src/windows/Link.cs#L14-L127) |
| 安装路径、注册表、预览副本及还原 | [Thumb.cs · 当前账户设置](https://github.com/qujing86/SoraCopy/blob/v1.2.1/src/windows/Thumb.cs#L16-L104) |
| 如何从文件头查找编号并显示图片 | [FX5Thumb.cpp · 文件头和 JPG 读取](https://github.com/qujing86/SoraCopy/blob/v1.2.1/src/windows/FX5Thumb.cpp#L25-L119) · [取图顺序和回退处理](https://github.com/qujing86/SoraCopy/blob/v1.2.1/src/windows/FX5Thumb.cpp#L194-L212) |

微软文档 · [IThumbnailProvider](https://learn.microsoft.com/zh-cn/windows/win32/api/thumbcache/nn-thumbcache-ithumbnailprovider) · [SHChangeNotify](https://learn.microsoft.com/zh-cn/windows/win32/api/shlobj_core/nf-shlobj_core-shchangenotify)

[返回使用指南](guide.md) · [查看 V01.2.1 发布页](https://github.com/qujing86/SoraCopy/releases/tag/v1.2.1)
