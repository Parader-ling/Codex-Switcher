# Codex Switcher

为 Windows 商店版 ChatGPT 中的 Codex 管理多个个人登录状态。支持账号备注、邮箱遮挡、深浅主题、5 小时与每周额度、重置时间和切换后重启客户端。第三方独立工具，侧栏入口使用 Windows 浮层。

## 安装

适用于 Windows 10 / 11 x64，需 .NET Framework 4.8 和带 Codex 的 OpenAI.Codex 商店客户端。请先打开客户端，在 Codex 中用 ChatGPT 账号登录。仅支持本地 auth.json 登录存储。请使用普通用户权限运行。

- 从 Releases 下载 Windows 压缩包，完整解压，双击 **Setup.exe**。
- 从仓库克隆或下载 ZIP，完整解压后双击 **Install.cmd**。脚本使用 Windows 自带的 .NET Framework C# 编译器构建，再打开安装器。无需 Visual Studio、GitHub CLI 或单独下载依赖。

确认安装后，选择是否登录 Windows 时自动启动侧栏。选择否时，可从开始菜单打开 **Codex Switcher - 侧栏**。安装位置为 %LOCALAPPDATA%\Programs\CodexSwitcher。安装包未签名，请核对来源，发布者可提供 SHA-256 校验值。

## 使用

1. 打开开始菜单中的 **Codex Switcher**，先点「保存当前」。
2. 点击「添加账号」，在官方 CLI 打开的浏览器页面登录另一个账号。若自动选错账号，请在浏览器中切换后重试。
3. 选中记录后点「备注」修改显示名称。点击「隐私」切换邮箱遮挡。自定义备注始终可见。
4. 保存所有进行中的工作，选择目标并点「确定切换」。确认后会先查询目标额度，再关闭 ChatGPT。等待 5 秒后可能强制结束该客户端的剩余进程，中断所有窗口中的任务。
5. 重启后检查客户端显示的账号。工具检查进程和本地登录文件，启动异常时尝试恢复原文件。若登录过期，请通过官方客户端重新登录。

侧栏程序运行期间，可按 Ctrl + Alt + S 呼出管理器。右键浮层按钮可退出侧栏。窄窗口、侧栏收起、非中文界面或客户端更新可能导致入口隐藏，仍可从开始菜单打开。快捷键被占用时请使用开始菜单。

## 数据与兼容性

- 登录文件默认位于 %USERPROFILE%\.codex\auth.json。设置 CODEX_HOME 时，管理器与客户端必须使用同一目录。工具替换该文件，不搬移项目、聊天或设置。其他使用同一目录的 CLI 也可能受影响。切换期间请暂停其他登录操作。
- 已保存的账号以 Windows DPAPI 当前用户范围加密，存入 %LOCALAPPDATA%\CodexSwitcher。备注以明文保存在 .alias 文件。相同 Windows 用户下的程序可能访问这些数据。
- 查询备用额度和添加账号时会在该目录内建立临时登录目录，里面可能有明文 auth.json。操作结束时尝试清理。异常中止后可能残留。请勿上传数据目录、真实账号截图或登录文件。
- 窗口打开时每 3 分钟通过官方 CLI 查询额度。网络、登录过期、套餐或客户端接口变化都可能影响结果。查询失败时会阻止换号。软件依赖 OpenAI.Codex_2p2nqsd0c76g0!App 和应用包内的 resources\codex.exe。
- 从旧便携版升级前请退出旧切换器和侧栏，并移除原有的手动启动快捷方式。两个版本共享账号目录。再次运行新版安装器可覆盖升级。

## 卸载

从开始菜单运行 **Codex Switcher - 卸载**。程序、快捷方式和本工具创建的启动项将被移除。保存的账号与备注会保留。如需清除，先在管理器中逐一移除记录。移除记录不会退出当前客户端。卸载助手可能在 Windows 临时目录留下一份 Switcher-*.exe。

## 本地构建与检查

在仓库根目录用 PowerShell 执行以下命令。构建产物位于 build 目录。

```powershell
.\Build.cmd
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
(Start-Process .\build\Setup.exe -ArgumentList '/test' -Wait -PassThru).ExitCode
(Start-Process .\build\Switcher.exe -ArgumentList '--test' -Wait -PassThru).ExitCode
```

两个退出码均应为 0。安装测试使用独立临时目录检查安装、升级、自启选择与卸载。管理器测试使用模拟账号检查加密和原子文件替换。测试不切换真实账号。

源码入口为 src/Switcher.cs、src/Sidebar.cs 与 src/Setup.cs。发布时将 build/Setup.exe 和 README.md 放入 Windows ZIP，单独发布校验值。
