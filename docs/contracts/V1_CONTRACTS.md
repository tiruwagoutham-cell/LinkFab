# LinkFab V1 领域与契约

## 1. 权威来源

| 层 | 位置 | 作用 |
|---|---|---|
| 语言无关结构 | `contracts/json-schema/v1/` | Web、API、Worker 和导入导出的权威结构 |
| 有效/无效样例 | `contracts/examples/v1/` | 契约测试和开发参考 |
| .NET 强类型镜像 | `packages/contracts/LinkFab.Contracts/V1/` | API、Supervisor 和 Runner 消费 |
| Node 契约测试 | `tests/contract/json-schema-contracts.test.mjs` | Draft 2020-12 严格编译与示例验证 |
| .NET 冒烟测试 | `tests/dotnet/LinkFab.Contracts.SmokeTests/` | 严格反序列化和 wire-name 往返 |

JSON Schema 是跨语言事实来源。`.NET` DTO 必须跟随 Schema，不能反向私自改变协议字段。

## 2. 八个核心实体

| 实体 | 主要职责 | 关键不可变引用 |
|---|---|---|
| `ProductRevision` | 一个产品草稿、审核或发布版本 | 模板、规则、绑定和参数定义 ID |
| `ModelTemplate` | 零件或装配体模板修订 | 文档类型、源校验和、配置、依赖和组件快照 |
| `ParameterDefinition` | 客户输入和派生参数定义 | 类型、单位、范围、权限和显示顺序 |
| `RuleRevision` | 规则语言版本、AST、文本和校验结果 | 产品版本、语言版本和 AST 版本 |
| `CadBindingRevision` | 规则参数到受控 CAD 目标的显式绑定 | 模板版本、参数、命令类型和目标 |
| `GenerationJob` | Worker 消费的不可变任务快照 | 所有版本 ID、参数指纹、命令和输出请求 |
| `Artifact` | STEP、GLB、BOM、回执或日志制品 | 任务、对象存储 key、大小、校验和与验证结果 |
| `WorkerReceipt` | Worker 的完整、可审计执行结果 | 环境、源版本、写入回读、重建、制品和错误 |

所有核心记录均包含 `tenantId` 或通过任务引用租户。客户绝对路径、开发机路径和任意可执行代码不能进入契约。

## 3. 零件与装配体统一方式

零件和装配体使用相同的 `GenerationJob` 和 `WorkerReceipt` Schema，通过
`documentType` 区分：

- `PART`：根文档直接绑定方程式或属性；
- `ASSEMBLY`：组件模型写入必须使用共享源身份；
- 共享源身份固定为 `sourceRelativePath + referencedConfiguration`；
- 每个装配体实例仍使用独立 `instancePath` 保留在组件快照中；
- 重复实例可以共享一个源模型写入，但不能在显示树中被合并。

有效样例：

- `generation-job.part.valid.json`
- `generation-job.assembly.valid.json`
- `worker-receipt.part.valid.json`
- `worker-receipt.assembly.valid.json`

## 4. CAD 命令白名单

V1 只允许：

1. `SET_EQUATION`
2. `SET_COMPONENT_EQUATION`
3. `SET_ACTIVE_CONFIGURATION`
4. `SET_CUSTOM_PROPERTY`
5. `SET_COMPONENT_CUSTOM_PROPERTY`
6. `REBUILD`
7. `SAVE_AS`
8. `EXPORT_BOM`
9. `EXPORT_PREVIEW`
10. `EXPORT_STEP`

契约中不存在 ProgID、COM 方法名、脚本、进程命令、文件通配符或开发机绝对路径。

`generation-job.raw-com.invalid.json` 证明 `ISldWorks.OpenDoc7` 一类原始方法名会被结构校验拒绝。

## 5. 装配体身份

装配体组件同时保留：

```text
实例身份：instancePath
共享源身份：sourceRelativePath + referencedConfiguration
```

`cad-binding-revision.missing-shared-source.invalid.json` 证明组件模型写入缺少共享源身份时无法通过。

在实际执行阶段还必须进行语义校验：

- 同一共享源、同一字段出现不同写入值时拒绝任务；
- 抑制或缺失组件不允许直接模型写入；
- 轻量化组件只有在需要模型内容时才解析；
- 修改配置后必须重建并重新遍历。

## 6. 任务与回执

任务阶段固定为：

```text
QUEUED
HEALTH_CHECK
DOWNLOAD
OPEN
DISCOVER
APPLY
REBUILD
READBACK
SAVE
EXPORT
CONVERT
VALIDATE
UPLOAD
COMPLETE
FAILED
```

成功回执必须：

- `status = SUCCEEDED`；
- `finalStage = COMPLETE`；
- `errors` 为空；
- 保存 Worker、SolidWorks、转换器版本；
- 保存源模板、依赖包和参数指纹；
- 保存 requested/readback；
- 保存每个制品的校验和及验证结果。

JSON Schema 不能比较两个字段的数值相等性，因此 requested/readback 一致性由 Worker
语义验证负责。失败时使用稳定错误码并禁止发布制品。

## 7. 规则契约边界

`RuleRevision` V1 只冻结：

- 规则语言版本；
- AST 外壳和节点身份；
- 文本表达；
- 积木文档校验和；
- 校验状态、错误和警告。

完整表达式节点、函数、单位推导和求值语义在 P2 规则引擎阶段冻结。当前版本不接受任意脚本执行。

## 8. 版本策略

- Schema `$id` 固定在 `/v1/`；
- 实例 `schema` 使用 `实体名.v1`；
- 已发布 V1 只能做向后兼容的可选字段扩展；
- 删除字段、改变含义、改变枚举或必填性时创建 V2；
- 任务快照和 Worker 回执必须记录所用版本；
- API、Worker 和缓存指纹升级时必须明确版本迁移。

## 9. 验证命令

```powershell
npm.cmd run test
npm.cmd run build:dotnet
dotnet run --project tests\dotnet\LinkFab.Contracts.SmokeTests\LinkFab.Contracts.SmokeTests.csproj --configuration Release --no-build --no-restore -- .
npm.cmd run verify
```

当前契约测试验证：

- 九份 Schema 在 Ajv strict 模式下编译；
- 12 个有效示例通过；
- 3 个危险或模糊示例失败；
- `.NET` 严格反序列化、未知字段拒绝和枚举 wire-name 往返；
- 零件和装配体任务使用同一份 Schema。
