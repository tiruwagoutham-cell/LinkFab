# Progress

Current phase: P0
Current work package: LF-P0-007
Status: ACCEPTED
Next planned work package: LF-P0-008

## 当前目标

在独立 `win-x64` STA Runner 中，用真实 `desk.SLDASM` 完成装配体 COM 技术尖峰：

`复制 Pack and Go → 设置工作目录 → OpenDoc7 → 根组件递归遍历 → 方程式发现 → 共享源去重写入 → ForceRebuild3 → 整体 STEP 导出 → Close`

## 验收标准

- [x] 使用 SOLIDWORKS 2025 官方 API Help 核对装配体遍历成员；
- [x] 每个任务复制完整 Pack and Go 到独立工作目录；
- [x] 源文件与工作副本逐文件校验大小和 SHA-256；
- [x] 遍历顺序固定为 `ActiveConfiguration → GetRootComponent3 → GetChildren`；
- [x] 所有组件实例均保留完整任务内实例路径；
- [x] 共享源身份固定为 `sourceRelativePath + referencedConfiguration`；
- [x] 抑制、轻量化和虚拟状态使用显式映射；
- [x] 纯逻辑测试覆盖预期树对比和重复源去重；
- [x] 真实组件树与 LF-P0-006 的 10 实例预期清单一致；
- [x] 根装配体和四个共享源的方程式发现完成；
- [x] 同一共享源和配置只执行一次模型级写入；
- [x] 写入后 `ForceRebuild3(false)` 成功；
- [x] 整体 STEP 导出成功并通过制品校验；
- [x] 真实运行收据和制品证据归档；
- [x] 最终 `npm.cmd run verify` 通过；
- [x] 所有门禁满足后将状态改为 `ACCEPTED`。

## 已完成实现

- 新增装配体预期树比较器；
- 新增共享源去重规划器；
- 新增 `GetSuppression2` 状态映射；
- 新增严格的装配体验收包加载器；
- 新增完整 Pack and Go 任务副本与逐文件校验；
- 新增 `discover-assembly` 白名单 Runner 命令；
- 新增 `run-assembly-case` 白名单 Runner 命令；
- 新增 `npm.cmd run assembly:com-discover` 发现入口；
- 新增 `npm.cmd run assembly:com-spike` 首/中/末双运行入口；
- 打开装配体前调用 `SetCurrentWorkingDirectory`，防止引用解析到错误目录；
- 组件路径解析到任务目录外时报告 `SW_ASSEMBLY_DEPENDENCY_UNRESOLVED`；
- 固化 `L/W/H` 根装配体绑定和 `wood.SLDPRT` 的 `L/W` 共享源绑定；
- 共享源使用 `EditPart2` 在装配体上下文内编辑，并用 `EditAssembly` 返回根装配体；
- 每次任务先只读发现并严格比对，匹配后才允许写入。

## TDD 反馈

首次 .NET 构建按预期失败，报告缺少：

```text
AssemblyExpectationComparer
AssemblySharedSourcePlanner
AssemblyComponentSnapshot
```

新增写入规划测试后，首次 .NET 构建按预期报告缺少 `AssemblyParameterBinding` 和 `AssemblyWritePlanner`；实现去重规划器后通过。首次真实写入又暴露：

```text
InvalidComObjectException: COM object that has been separated from its underlying RCW cannot be used.
```

根因是活动配置辅助读取释放了仍要使用的同一 COM RCW。修复生命周期后，单次真实写入和后续六次验收均成功。

## 真实发现

`desk-discovery-001` 首次发现实际存在 `desk-1/short-3`。业务负责人确认其为设计意图后，LF-P0-006 基线已修正为 10 个实例。随后 `desk-discovery-002` 在机器 `RAINKO`、SOLIDWORKS `33.5.0` 上严格通过：

- 打开结果：`Error=0`、`Warning=0`；
- 根配置：`默认`；
- 实际组件：10 个；
- 共享源：4 个；
- 全部组件为 `RESOLVED`、非轻量、非虚拟；
- `leg.SLDPRT × 4`；
- `long.SLDPRT × 2`；
- `short.SLDPRT × 3`；
- `wood.SLDPRT × 1`；
- 根装配体唯一全局变量：`"L"`、`"W"`、`"H"`；
- `leg/long/short` 无方程式，`wood` 有 4 条方程式；
- Runner 完成后自有 SolidWorks 进程已退出。

## 真实写入与导出

使用首、中、末三组型号各运行两次，共 6 个独立任务：

- `desk-row-002`：`L=100`、`W=50`、`H=50`；
- `desk-row-018`：`L=1700`、`W=850`、`H=850`；
- `desk-row-033`：`L=3200`、`W=1600`、`H=1600`。

六次运行全部满足：

- 根装配体 `L/W/H` 和 `wood.SLDPRT` 的 `L/W` 回读误差不超过 `0.001 mm`；
- 根装配体与 `wood.SLDPRT|默认` 各执行一次模型级写入批次；
- `ForceRebuild3(false)` 成功；
- 整体 STEP 有效，`SaveAs3` 错误和警告均为 0；
- 同型号两次的规范化 STEP DATA SHA-256 一致；
- 自有 SolidWorks 进程均正常退出。

## 当前状态

LF-P0-007 已验收。最终 `npm.cmd run verify` 通过：47 个 Node.js 测试全部通过，140 个文件格式检查通过，8 个 .NET 工程 0 警告、0 错误。

## 已知边界

- 当前真实样本只有直接零件，递归实现已具备，但不能把多层子装配体写成已完成的真实样本验证；
- GLB 转换仍属于 LF-P0-008；
- 下一阶段不得在 LF-P0-007 验收前启动。

## 详细验收

见 [`acceptance/LF-P0-007_ASSEMBLY_COM_SPIKE.md`](acceptance/LF-P0-007_ASSEMBLY_COM_SPIKE.md)。
