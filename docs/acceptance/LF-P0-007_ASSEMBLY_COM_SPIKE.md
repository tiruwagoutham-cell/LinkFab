# LF-P0-007 装配体 COM 技术尖峰

## 状态

`ACCEPTED`。业务基线、真实组件树、参数写入、重建回读、整体 STEP 导出和统一验证均已通过。

## 输入基线

- 验收包：`samples/assembly/acceptance-package.json`；
- Pack and Go 根目录：`装配体/`；
- 根装配体：`desk.SLDASM`；
- 业务确认基线：10 个组件实例、4 个共享源、配置 `默认`、全部 `RESOLVED`、非轻量、非虚拟；
- 型号矩阵：32 组 `L/W/H`，单位 `mm`。

## API 决策

依据 SOLIDWORKS 2025 官方 API Help：

1. `ISldWorks.SetCurrentWorkingDirectory` 在打开含引用的装配体前指向任务包目录；
2. `ISldWorks.OpenDoc7` 使用 `swDocASSEMBLY`、`Silent=true`；
3. 只读取一次 `IConfigurationManager.ActiveConfiguration`；
4. 用 `IConfiguration.GetRootComponent3(false)` 获取活动配置根组件，不主动改变轻量化状态；
5. 递归调用 `IComponent2.GetChildren`；
6. 用 `Name2`、`GetPathName`、`ReferencedConfiguration`、`GetSuppression2`、`IsVirtual` 建立快照；
7. 仅在模型已加载时调用 `GetModelDoc2` 读取方程式；
8. 同一 `sourceRelativePath + referencedConfiguration` 只形成一个模型级写入目标；
9. 写入完成后使用 `ForceRebuild3(false)` 重建根装配体及子装配体；
10. 共享零件先 `Select4 + EditPart2`，完成后用 `EditAssembly` 返回根装配体；
11. 整体 STEP 导出前执行 `ActivateDoc3 + ClearSelection2 + SaveAs3`。

## 安全约束

- Runner 只处理任务目录中的完整 Pack and Go 副本；
- 所有源文件和副本均校验大小与 SHA-256；
- 组件解析到任务目录外立即失败；
- 不附着、不复用、不关闭用户已有 SolidWorks；
- 一个 Runner 进程只运行一个装配体任务；
- 实际树、配置或状态与验收包不一致时不执行写入；
- 重建、回读或导出失败时不发布制品。

## TDD 证据

先扩展 Runner smoke tests，再实现生产代码。首次构建出现 6 个预期编译错误，均指向尚不存在的装配体快照、比较器和共享源规划器。实现后：

- 相同组件树无差异；
- 配置漂移可被发现；
- 抑制/轻量状态漂移可被发现；
- 10 个实例正确归并为 4 个共享源；
- 同文件不同配置保持两个写入目标；
- 5 个参数绑定归并为 2 个模型写入目标；
- 同一共享源的所有实例路径仍被保留；
- SolidWorks 抑制状态码 `0/1/2/3/4/5` 有显式处理；
- `npm.cmd run build:dotnet` 通过，0 警告、0 错误。

## 真实只读发现

用户关闭既有会话后，执行 `desk-discovery-001`，真实文件比原业务基线多出 `desk-1/short-3`。业务负责人于 2026-07-25 确认该实例为设计意图，基线修正为 `short.SLDPRT × 3`、总实例 10。随后执行 `desk-discovery-002`：

- SOLIDWORKS 版本：`33.5.0`；
- 打开结果：`Error=0`、`Warning=0`；
- 根配置：`默认`；
- 6 个源文件与任务副本的 SHA-256 全部一致；
- 组件实例：10；
- 共享源：4；
- 所有组件状态为 `RESOLVED`、非轻量、非虚拟；
- Runner 完成后自有 SolidWorks 进程正常退出。

实际共享源数量：

| 共享源 | 实例数 | 方程式数 |
|---|---:|---:|
| `leg.SLDPRT` | 4 | 0 |
| `long.SLDPRT` | 2 | 0 |
| `short.SLDPRT` | 3 | 0 |
| `wood.SLDPRT` | 1 | 4 |

根装配体发现 6 条方程式，其中唯一全局变量为：

| 参数 | 方程式目标 | 索引 | 当前值 |
|---|---|---:|---:|
| `L` | `"L"` | 0 | 600 |
| `W` | `"W"` | 1 | 300 |
| `H` | `"H"` | 2 | 300 |

第二次发现的 `comparison.status` 为 `PASSED`，`mismatches` 和 `errors` 均为空。证据见 `samples/assembly/com-discovery-evidence.json`；首次门禁失败及业务处理保留在 `samples/assembly/com-discovery-mismatch.json`。

## 写入计划

`samples/assembly/com-spike-plan.json` 冻结 5 个显式方程式绑定：

| 参数 | 作用域 | 模型 | 方程式 |
|---|---|---|---|
| `L` | `ROOT_ASSEMBLY` | `desk.SLDASM|默认` | `"L"` |
| `W` | `ROOT_ASSEMBLY` | `desk.SLDASM|默认` | `"W"` |
| `H` | `ROOT_ASSEMBLY` | `desk.SLDASM|默认` | `"H"` |
| `L` | `SHARED_SOURCE` | `wood.SLDPRT|默认` | `"L"` |
| `W` | `SHARED_SOURCE` | `wood.SLDPRT|默认` | `"W"` |

根装配体一次写入 `L/W/H`；`wood.SLDPRT|默认` 一次写入 `L/W`。`leg/long/short` 没有可写方程式，继续由根装配体已有方程式驱动。

## 真实写入和导出

首、中、末三组型号各运行两次：

| 型号 | `L/W/H` (mm) | 两次 STEP DATA SHA-256 | 结果 |
|---|---|---|---|
| `desk-row-002` | `100/50/50` | `sha256:9f4454e641c5d4a2a5bd206da24d08e961748c1ad8e184547f9c1f80a874cd49` | 一致 |
| `desk-row-018` | `1700/850/850` | `sha256:33b1f90aed0214419f51fc74f2f673492ee591fe654f6fabf5d71db1be764d2a` | 一致 |
| `desk-row-033` | `3200/1600/1600` | `sha256:39d799b7b55b940d39b9ea3b57d42cce64bc2e4d930814160a75aa8900cb66a0` | 一致 |

六次运行全部满足：

- 10 个组件、4 个共享源与验收包一致；
- 5 个写入回读均在 `0.001 mm` 容差内；
- 2 个模型写入目标各调用一次；
- `ForceRebuild3(false)` 成功；
- 整体 STEP 非空并通过 ISO-10303-21 DATA 校验；
- `SaveAs3` 错误和警告均为 0；
- Runner 自有 SolidWorks 进程正常退出。

首次调试运行暴露 `InvalidComObjectException`：活动配置辅助读取释放了仍待使用的同一 COM RCW。修复为在切换配置后才重新取得活动配置对象，随后单次验证和六次正式验收均成功。

精简证据见 `samples/assembly/com-spike-evidence.json`，本机完整收据和 STEP 位于忽略目录 `work/lf-p0-007/spike-001/`。

## 最终验证

`npm.cmd run verify` 通过：

- 47 个 Node.js 测试全部通过；
- 140 个仓库文件格式检查通过；
- 8 个 .NET 工程 Release 构建通过，0 警告、0 错误；
- typed contract smoke tests 和 SolidWorks Runner smoke tests 通过。

## 已知边界

当前真实样本只有直接零件，没有多层子装配体。递归遍历和实例路径实现已经存在，但本工作包不把多层子装配体写成已完成的真实样本验证。GLB 转换属于 LF-P0-008。
