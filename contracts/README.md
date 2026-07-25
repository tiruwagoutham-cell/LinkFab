# Contracts

跨进程契约必须先在这里版本化，再由 Web、API 和 Worker 使用。

V1 已建立：

- `json-schema/v1/`：八个核心实体和共享定义；
- `examples/v1/`：零件、装配体、回执及安全反例；
- `openapi/`：P1 开始建立 HTTP API 契约。

JSON Schema 是语言无关的权威结构契约，`.NET` 类型位于
`packages/contracts/LinkFab.Contracts/V1/`。

破坏性字段变更必须创建新版本目录，不能原地修改已发布版本的语义。
