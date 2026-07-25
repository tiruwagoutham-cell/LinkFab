# LF-P0-006 装配体验收包

## 状态

`ACCEPTED`。Pack and Go 文件审计、可执行验收规则和业务确认均已完成。

## 输入

- 本地包根目录：`装配体/`；
- 根装配体：`desk.SLDASM`；
- 零件源：`leg.SLDPRT`、`long.SLDPRT`、`short.SLDPRT`、`wood.SLDPRT`；
- 型号表：`型号表.xlsx`；
- 来源：用户提供的未压缩 Pack and Go 目录。

## 已验证事实

1. 目录内存在 1 个根装配体、4 个零件源和 1 个型号表；
2. 6 个文件的大小和 SHA-256 与验收包清单一致；
3. 型号表 `Sheet1!A1:C33` 包含表头 `L/W/H` 和 32 组数据，单位按项目约定为 `mm`；
4. `Sheet2`、`Sheet3` 为空，型号表未包含组件实例、配置、抑制或轻量化信息；
5. 针对当前预期清单，缺失依赖为空，未声明 CAD 文件为空；
6. 缺失依赖会返回 `ASSEMBLY_DEPENDENCY_MISSING:<relativePath>` 并阻止进入 LF-P0-007。

机器可读证据：

- `samples/assembly/acceptance-package.json`；
- `samples/assembly/model-matrix.json`；
- `samples/assembly/dependency-audit.json`；
- `samples/assembly/acceptance-package.schema.json`。

## 已确认的预期清单

业务负责人于 2026-07-25 确认以下预期；它们是 LF-P0-007 的对比基线，不是 SolidWorks 实际回读结果：

| 共享源 | 预期实例数 | 引用配置 | 抑制状态 | 轻量化 | 虚拟 |
|---|---:|---|---|---|---|
| `leg.SLDPRT` | 4 | `默认` | `RESOLVED` | 否 | 否 |
| `long.SLDPRT` | 2 | `默认` | `RESOLVED` | 否 | 否 |
| `short.SLDPRT` | 3 | `默认` | `RESOLVED` | 否 | 否 |
| `wood.SLDPRT` | 1 | `默认` | `RESOLVED` | 否 | 否 |

预期根实例为 `desk-1`，直接子实例共 10 个。重复实例全部保留；共享源身份严格使用 `sourceRelativePath + referencedConfiguration`，不会因文件名相同而丢失实例，也不会把不同配置错误合并。

## 自动验收规则

- 验收包必须通过 JSON Schema；
- 根装配体和型号表必须在文件清单中声明；
- 文件路径必须是安全相对路径；
- 每个组件实例路径必须唯一并位于根实例下；
- 每个非虚拟组件必须解析到声明过的 CAD 源文件；
- 每个组件必须解析到唯一的共享源身份；
- 共享源预期实例数必须与实例清单完全一致；
- `LIGHTWEIGHT` 与 `isLightweight` 必须一致；
- 实际文件的大小和 SHA-256 必须匹配；
- 缺失引用、额外 CAD 文件或内容漂移都会使验收失败；
- 业务确认未完成时，验收包结构可以有效，但 `readyForComSpike` 必须为 `false`。

## TDD 证据

首次运行装配体验收测试时，因 `scripts/assembly-acceptance-core.mjs` 尚不存在而按预期失败：

```text
Error [ERR_MODULE_NOT_FOUND]: Cannot find module
'...\scripts\assembly-acceptance-core.mjs'
```

实现后，装配体专项测试通过 9/9。测试覆盖完整包、缺失依赖、额外 CAD 文件、校验和漂移、重复实例、共享源计数、配置身份、轻量化一致性、业务确认门禁和 32 行型号矩阵。

## 阶段边界

LF-P0-006 不启动 SolidWorks，不调用 COM，也不把文件内部实际组件树当作已发现事实。实际根组件遍历、子装配体、配置、抑制/轻量化和重复源写入验证属于 LF-P0-007；届时必须将 COM 发现结果与本验收包逐项比较。

## 退出门禁

- [x] 用户提供的 Pack and Go 目录已建立文件级清单；
- [x] 组件实例、共享源、配置、抑制和轻量化预期结构已建立；
- [x] 文件大小和 SHA-256 已验证；
- [x] 缺失引用可被主动报告并阻断下一阶段；
- [x] 业务负责人确认 10 个实例、4 个共享源及其配置和状态；
- [x] 确认后重新运行 `npm.cmd run assembly:validate`；
- [x] 最终 `npm.cmd run verify` 通过：39/39 测试、124 个仓库文件格式检查、8 个 .NET 工程构建，0 警告、0 错误。
