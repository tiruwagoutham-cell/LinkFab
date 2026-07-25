# Contract examples

每个正式 Schema 必须配套至少一个有效示例和一个无效示例。

V1 当前包含：

- 零件与装配体 ModelTemplate；
- 零件与装配体 CadBindingRevision；
- 零件与装配体 GenerationJob；
- 零件与装配体 WorkerReceipt；
- 其余核心实体有效示例；
- 原始 COM 方法、绝对路径和缺失共享源身份三个无效示例。

新增 `.json` 示例必须登记到
`tests/contract/json-schema-contracts.test.mjs`，未登记文件会导致测试失败。
