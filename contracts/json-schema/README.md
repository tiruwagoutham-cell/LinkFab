# JSON Schema

V1 使用 JSON Schema Draft 2020-12。

核心实体：

- `ProductRevision`
- `ModelTemplate`
- `ParameterDefinition`
- `RuleRevision`
- `CadBindingRevision`
- `GenerationJob`
- `Artifact`
- `WorkerReceipt`

`common.schema.json` 保存共享 ID、校验和、组件身份、命令白名单、任务阶段和回执结构。

运行：

```powershell
npm.cmd run test
```

Schema 只负责结构验证。跨记录唯一性、冲突写入、数值关系、requested/readback
相等性等业务语义必须由 API 和 Worker 再验证。
