# DisplayToggleTray

[English](README.md) | [日本語](README.ja.md) | **简体中文**

![Icon](icon.png)

一个常驻在 Windows 通知区域（系统托盘）的小工具，可以通过右键菜单
逐个启用 / 禁用扩展显示器。无需管理员权限。
菜单中的每个显示器都有一个序号（1. 2. 3. …），序号对每个显示器是
固定的，切换其他显示器时不会改变。

## 使用方法

1. 启动后，通知区域会出现一个图标（没有窗口）。
2. 右键单击图标，会按名称列出已连接的显示器。
   带勾选项表示当前已启用的显示器。
3. 单击某个条目，即可单独启用 / 禁用该显示器。
4. 双击图标可以启用所有显示器
   （恢复最后保存的扩展桌面布局）。
5. 在菜单中选择 `Exit` 退出。

最后一个仍在启用的显示器无法被禁用，以免屏幕意外全部变黑。

## 关于 SmartScreen 警告

本应用没有进行代码签名，因此首次运行下载的 exe 时，Windows 可能会显示
“Windows 已保护你的电脑”（Microsoft Defender SmartScreen）。
出现这种情况时，请选择“更多信息”→“仍要运行”。
也可以在文件属性中勾选“解除锁定”，或在 PowerShell 中运行
`Unblock-File` 来去除警告（每个版本只需操作一次）。

## 构建

需要 .NET 8 SDK（Windows）。

```powershell
cd src
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

生成的文件位于 `src/bin/Release/net8.0-windows/win-x64/publish/DisplayToggleTray.exe`。
如需开机自启，请将该 exe 的快捷方式放入 `shell:startup` 文件夹。

## 工作原理

本应用使用 Windows CCD API（user32.dll 中的 `QueryDisplayConfig` /
`SetDisplayConfig`）。

- **禁用**：从当前启用的路径中移除目标显示器的路径，然后使用
  `SDC_USE_SUPPLIED_DISPLAY_CONFIG` 重新应用其余路径。
- **启用**：`QDC_ALL_PATHS` 返回的路径中包含实际不存在的组合，
  因此会先用 `SDC_VALIDATE` 验证每个候选路径，只应用验证通过的路径。
  如果没有候选路径通过验证，则使用 `SDC_TOPOLOGY_EXTEND`
  恢复最后保存的扩展桌面布局。
- 应用配置时会带上 `SDC_SAVE_TO_DATABASE` 进行保存。
  Windows 从未见过的组合可能会以 `ERROR_GEN_FAILURE (31)` 失败；
  在 Windows 显示设置中启用一次该组合并保存后，之后即可正常切换。

> 备注：据报告，在 Windows 11 24H2 上，NirSoft MultiMonitorTool 的
> `/enable` 和 `/disable` 命令已经失效。本应用直接调用 CCD API，
> 原因正在于此。

## 已知限制

- 不支持复制（镜像）布局，仅支持扩展桌面。
- 启用的回退方式（`SDC_TOPOLOGY_EXTEND`）恢复的是整个已保存的布局，
  而不只是目标显示器。因此，如果多台显示器被逐个禁用，
  用这种方式恢复其中一台时，会回到保存时的整体配置。
- 显示器名称来自 EDID 的友好名称。如果无法获取名称，
  将显示为 `Display <id>`。

## 许可证

MIT License. See [LICENSE](LICENSE).
