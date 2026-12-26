# 构建 SoraCopy V01.2.1

[Mac.V01.2.2 · Windows V01.2.1](https://github.com/qujing86/SoraCopy/releases/tag/v1.2.2)

Mac 专用源码包解压后包含 macos 文件夹。要构建两个平台，请使用本次发布的仓库源码。以下路径以 GitHub 仓库为准。

两个平台的源码分别放在 `src/windows` 和 `src/macos`，可独立构建。示例均从仓库根目录运行。

## Windows 11 x64

安装 .NET Framework 4.8、.NET SDK 8 及 PowerShell 7。项目已包含 WPF 界面、图标和 FX5Thumb 原生扩展。

```powershell
./src/windows/build.ps1
```

可执行文件为 `src/windows/SoraCopy.exe`。需要编译 FX5Thumb.dll 时，可用 Zig 0.14.1 在 `src/windows` 中运行以下命令。

```powershell
zig c++ -target x86_64-windows-gnu -O2 -g0 -s -fno-exceptions -fno-rtti -fno-sanitize=all -nostdlib++ -shared -o FX5Thumb.dll FX5Thumb.cpp -lole32 -lgdi32 -lshlwapi -luuid -lwindowscodecs FX5Thumb.def
```

在测试目录运行 `build.ps1 -Test` 后可用 Python 3 和 Pillow 执行 `TestCamera.py`，验证机型简称、抽样上限、XML 优先级、手动补填、重复拷贝和校验。再运行 `python ./src/windows/TestLayout.py` 检查视频分层、附件位置、DJI 过滤和重名处理。默认测试不会注册缩略图扩展。[详细说明](../src/windows/BUILD.txt)

## macOS

需要 .NET SDK 8、PowerShell 7、Node.js 和 [rcodesign 0.29.0](https://github.com/indygreg/apple-platform-rs/releases/tag/apple-codesign%2F0.29.0)。首次构建从 NuGet 还原依赖。脚本为 Apple Silicon 和 Intel 分别打包并使用本地临时签名。

```powershell
./src/macos/Mac/build-mac.ps1
python ./src/macos/Mac/verify_zip.py ./src/macos/artifacts
```

第二条命令需要 Python 3 和 Pillow，用于检查压缩包、内嵌资源、执行权限和程序摘要。[详细说明](../src/macos/BUILD.txt) · [第三方声明](../src/macos/Mac/ThirdPartyNotices.txt)
