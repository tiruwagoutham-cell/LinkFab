# 垫圈验收样本

本目录承载 LF-P0-004 的脱敏数据和自动验收规则。真实 SolidWorks 文件只能放入被 `.gitignore` 排除的 `private/`，不得提交到仓库。

## 当前状态

验收夹具已经实现。真实 `.SLDPRT` 已冻结到私有快照，29 个数值组合和用户确认已记录在 [`model-matrix.json`](model-matrix.json)。SolidWorks 配置和方程式原始名称将在 LF-P0-005 的只读发现阶段补齐。当前状态以 [`required-inputs.json`](required-inputs.json) 为准。

## 目录约定

```text
samples/part-washer/
├─ acceptance-package.schema.json
├─ required-inputs.json
├─ model-matrix.json             # 从用户型号表提取并经业务确认
├─ acceptance-package.json       # 收到并脱敏真实业务数据后由 Codex 创建
└─ private/
   └─ washer.SLDPRT              # 真实基模，仅保存在本机
```

`acceptance-package.json` 必须包含：

- 一个真实 `.SLDPRT` 的文件名、私有相对路径、SHA-256、配置和 SolidWorks 版本；
- 内径、外径、厚度对应的原始方程式或全局变量名；
- 20–50 个唯一标准型号；
- 每个型号的唯一输入、期望回读、关键尺寸、容差和预期型号名；
- 正常值、边界值以及至少 3 个非法值；
- STEP、GLB 制品要求；
- 业务负责人签认。

## 验收命令

检查数据、真实基模哈希和业务签认：

```powershell
npm.cmd run washer:validate -- --package samples/part-washer/acceptance-package.json --require-ready
```

将指定型号与 LF-P0-005 生成的 `WorkerReceipt` 对比：

```powershell
npm.cmd run washer:compare -- --package samples/part-washer/acceptance-package.json --case washer-standard-001 --receipt work/receipt.json
```

详细字段和交付方式见 [`../../docs/acceptance/LF-P0-004_WASHER_ACCEPTANCE.md`](../../docs/acceptance/LF-P0-004_WASHER_ACCEPTANCE.md)。
