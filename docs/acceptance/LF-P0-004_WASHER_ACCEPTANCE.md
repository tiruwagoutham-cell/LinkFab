# LF-P0-004 垫圈验收包

## 1. 当前结论

LF-P0-004 已验收。真实垫圈基模已冻结并校验 SHA-256；`Sheet1!A2:C30` 的 29 个唯一数值组合、单位、“高度→厚度”、型号命名规则和 `0.001 mm` 回读容差均已由用户确认。正式验收包已通过 `--require-ready`，可以进入 LF-P0-005。

用户不知道 SolidWorks 配置和方程式原始名称。两项被显式记录为 `PENDING_DISCOVERY`，由 LF-P0-005 的首个只读阶段发现；在发现完成前不得写入、重建或导出。`D_INNER` 等 synthetic 示例名称不得用于真实绑定。

## 2. 已实现的验收边界

事实来源为 [`../../samples/part-washer/acceptance-package.schema.json`](../../samples/part-washer/acceptance-package.schema.json)。夹具执行以下检查：

1. 数据来源必须明确区分 `USER_PROVIDED` 与 `SYNTHETIC_TEST`；
2. 真实源文件必须是 `private/` 下的 `.SLDPRT`，并与清单内 SHA-256 一致；
3. 文档类型固定为 `PART`；未知配置和方程式必须显式使用 `PENDING_DISCOVERY`，不得猜测；
4. 必须定义 `INNER_DIAMETER`、`OUTER_DIAMETER`、`THICKNESS`，LF-P0-005 写入前再补齐相同配置下的 `ROOT_DOCUMENT` 方程式绑定；
5. 标准型号必须为 20–50 个，完整输入、`caseId` 和型号名分别唯一；
6. 每个型号必须同时拥有输入、期望回读、关键尺寸、单位和容差；
7. 期望型号名必须由声明式命名规则确定，不允许任意脚本；
8. 标准型号同时覆盖正常值和边界值；
9. 非法用例不少于 3 个，且期望错误码必须与实际非法关系一致；
10. Worker 回执必须成功完成写入、重建和回读，并提供有效 STEP 与 GLB；
11. 工程尺寸必须由业务负责人签认。

几何基础规则目前只冻结以下三条，不扩展到材料、倒角或标准号：

- `INNER_DIAMETER > 0`；
- `OUTER_DIAMETER > INNER_DIAMETER`；
- `THICKNESS > 0`。

## 3. 用户提供数据的最简方式

把以下材料作为文件上传或提供本机绝对路径即可，Codex 负责转成最终 JSON，不要求手工编辑 Schema。

### 3.1 真实基模

- 已将 `垫圈.SLDPRT` 冻结为 `samples/part-washer/private/washer.SLDPRT`；
- 原文件与私有快照 SHA-256 均为 `f996e98c9be8d9727af70a98ece921815bf10d2ec77c6e6e2e5872cfd81b27d6`；
- 配置名将在 LF-P0-005 只读发现。

### 3.2 型号表

已读取 `20-50型号表.xlsx`：

- `Sheet1!A1:C30`；
- 表头为“外径、内径、高度”；
- 数据行 29 行；
- 三项数值组合全部唯一；
- `Sheet2`、`Sheet3` 为空；
- 无型号名、单位和容差。

提取和确认结果见 [`../../samples/part-washer/model-matrix.json`](../../samples/part-washer/model-matrix.json)。用户已确认单位为 `mm`、“高度”对应 `THICKNESS`、型号命名规则和 `0.001 mm` 回读容差。

### 3.3 方程式说明

| 网页参数 | SolidWorks 原始名称 | 类型 | 配置 | 单位 |
|---|---|---|---|---|
| 内径 | 由真实基模读取 | 方程式或全局变量 | 由用户确认 | mm |
| 外径 | 由真实基模读取 | 方程式或全局变量 | 由用户确认 | mm |
| 厚度 | 由真实基模读取 | 方程式或全局变量 | 由用户确认 | mm |

自动匹配只接受唯一的规范化名称。零匹配或多匹配必须由用户明确关联，不能猜测。

### 3.4 关键尺寸与签认

至少确认：

- 内径、外径、厚度的允许误差；
- 型号名生成规则；
- 哪些型号是最小/最大边界；
- 至少 3 个非法组合及期望错误；
- 业务验收人名称或内部角色。

## 4. 自动验证

准备完成后执行：

```powershell
npm.cmd run washer:validate -- --package samples/part-washer/acceptance-package.json --require-ready
```

只有输出同时满足以下条件，才允许把 LF-P0-004 标为 `ACCEPTED`：

```text
valid = true
readyForComSpike = true
standardModelCount = 20..50
errors = []
blockers = []
```

LF-P0-005 产生真实回执后，逐型号执行：

```powershell
npm.cmd run washer:compare -- --package samples/part-washer/acceptance-package.json --case <case-id> --receipt <receipt.json>
```

对比失败会返回稳定错误，例如：

- `MODEL_NAME_MISMATCH`；
- `READBACK_MISMATCH`；
- `REBUILD_NOT_PASSED`；
- `MISSING_VALID_ARTIFACT:STEP`；
- `MISSING_VALID_ARTIFACT:GLB`。

## 5. 隐私和仓库边界

- `.SLDPRT` 只保存在 `samples/part-washer/private/`，该路径已被 `.gitignore` 排除；
- 验收清单只保留脱敏参数、方程式名称、哈希和期望值；
- 不保存客户名称、订单号、绝对源路径或访问凭据；
- Worker 必须复制模板后再修改，绝不改写本验收包中的主文件。
