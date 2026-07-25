# LF-P0-005 零件 COM 技术尖峰验收

## 结论

LF-P0-005 已验收。真实 SolidWorks COM 门禁和统一仓库验证均已通过，垫圈基模副本已完成：

`Open → GetEquationMgr → Write → EditRebuild3 → ReadBack → SaveAs STEP → Close`

首、中、末三个代表型号各运行两次，共 6 个独立 `win-x64` STA Runner 进程。六次运行均重建成功、回读符合 `0.001 mm` 容差、STEP 导出有效，且同型号两次的规范化 STEP DATA 指纹一致。

最终 `npm.cmd run verify` 结果：29/29 测试、110 个仓库文件格式检查、8 个 .NET 工程 Release 构建，0 警告、0 错误。

## 真实环境

| 项目 | 验证值 |
|---|---|
| 机器 | `RAINKO` |
| 操作系统 | `Microsoft Windows NT 10.0.26200.0` |
| SolidWorks | `SOLIDWORKS 2025`，产品版本 `33.5.0.0053` |
| COM Revision | `33.5.0` |
| Runner | `net8.0-windows`、`win-x64`、`STA` |
| 源快照 | `samples/part-washer/private/washer.SLDPRT` |
| 源 SHA-256 | `f996e98c9be8d9727af70a98ece921815bf10d2ec77c6e6e2e5872cfd81b27d6` |

每次任务均复制源快照到独立工作目录；原始 `.SLDPRT` 和私有快照不会被写入。

## 只读发现与绑定

只读发现运行 `lf-p0-005-discovery-002` 得到：

| 网页参数 | SolidWorks 配置 | 精确目标 | 类型 | 方程式索引 |
|---|---|---|---|---:|
| `INNER_DIAMETER` | `默认` | `"内径"` | 全局变量 | 1 |
| `OUTER_DIAMETER` | `默认` | `"外径"` | 全局变量 | 0 |
| `THICKNESS` | `默认` | `"高度"` | 全局变量 | 2 |

驱动关系同时发现为：

- `"D1@草图1"="外径"`；
- `"D2@草图1"="内径"`；
- `"D1@凸台-拉伸1"="高度"`。

版本化证据见 [`../../samples/part-washer/binding-discovery.json`](../../samples/part-washer/binding-discovery.json)。

## 代表型号双运行

| 型号用例 | 参数（内径/外径/厚度，mm） | 两次回读 | STEP 保存 | 规范化 DATA 指纹 |
|---|---|---|---|---|
| `washer-row-002` | `5 / 10 / 5` | 一致 | 0 error，0 warning | `5d4c585bd01a831d4a9985bf4524c6fb97f50729bd4a84fbb8b88392f70e59dd` |
| `washer-row-016` | `75 / 80 / 75` | 一致 | 0 error，0 warning | `dfd3bf5ece889e97961f2ac2ffc5018b242d551d479771f6341098a6da808022` |
| `washer-row-030` | `145 / 150 / 145` | 一致 | 0 error，0 warning | `b6cbd2e75a76c7f64d4fadc6a77efd6008a68b991d98f52e2f5037957e5e7fb7` |

机器可读证据见 [`../../samples/part-washer/com-spike-evidence.json`](../../samples/part-washer/com-spike-evidence.json)。完整收据和 STEP 制品保留在本机忽略目录 `work/lf-p0-005/spike-auto-003/`。

## 失败反馈与根因修复

1. 首次只读发现失败：重复激活已处于活动状态的 `默认` 配置，`ShowConfiguration2` 返回 false。修复为仅在目标配置不同时切换，并增加回归测试。
2. 首次自动双运行失败：`ExitApp` 返回后 `SLDWORKS.exe` 仍处于异步退出窗口，第二个 Runner 被安全门禁拒绝。修复为 Runner 成功退出前等待其自有进程真正结束，超时使用 `SW_SHUTDOWN_TIMEOUT`。
3. 第二次自动双运行失败：STEP AP203 的导出时间、实体编号和实体排列每次不同，原始 DATA 哈希不稳定。修复为排除日期时间实体、消除实体编号、按实体多集排序后计算规范化 DATA 指纹；几何实体类型或数值变化仍会失败。

## 安全边界

- 检测到已有 `SLDWORKS.exe` 时返回 `SW_EXISTING_SESSION_DETECTED`，不附着、不关闭用户会话；
- 一个 Runner 只打开一个副本并执行一个任务；
- 重建失败、回读超差、导出错误或 STEP 无效时不产生成功收据；
- GLB 不属于 LF-P0-005，仍由 LF-P0-008 冻结；
- 装配体 Pack and Go 与组件遍历不属于本工作包，下一工作包为 LF-P0-006。

## 可复现命令

```powershell
npm.cmd run build:dotnet
npm.cmd run washer:com-spike -- --package samples\part-washer\acceptance-package.json --work-root work\lf-p0-005\<new-run-id>
npm.cmd run verify
```
