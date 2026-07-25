# Assembly sample

LF-P0-006 在这里保存 Pack and Go 文件清单、组件树期望值、共享源身份、引用配置、状态和验收记录。

真实 `.SLDASM`、`.SLDPRT` 和依赖文件不会进入仓库。当前用户提供的本地包根目录为仓库下的 `装配体/`，其 CAD 文件已由根级 `.gitignore` 忽略。

## 文件

- `acceptance-package.schema.json`：装配体验收包的严格 JSON Schema；
- `acceptance-package.json`：桌子装配体的预期组件实例和共享源清单；
- `model-matrix.json`：由 `型号表.xlsx` 回读并规范化的 32 组 `L/W/H`；
- `dependency-audit.json`：本机文件、大小和 SHA-256 审计结果。

## 已确认预期

现有文件足以确认 Pack and Go 目录包含根装配体、四个零件源和型号表，但型号表没有组件树信息。业务负责人确认的预期如下：

- `leg.SLDPRT × 4`；
- `long.SLDPRT × 2`；
- `short.SLDPRT × 3`；
- `wood.SLDPRT × 1`；
- 全部引用配置为 `默认`；
- 全部实例为 `RESOLVED`、非轻量、非虚拟。

业务负责人已于 2026-07-25 确认以上清单，`businessApproval.status` 为 `APPROVED`。

## 验证

```powershell
npm.cmd run assembly:validate
```

缺失源文件会报告稳定错误码 `ASSEMBLY_DEPENDENCY_MISSING:<relativePath>`，并阻止进入装配体 COM 技术尖峰。

LF-P0-007 已冻结 [`com-spike-plan.json`](com-spike-plan.json) 中的 `L/W/H` 显式绑定。真实发现证据见 [`com-discovery-evidence.json`](com-discovery-evidence.json)，首/中/末三组双运行证据见 [`com-spike-evidence.json`](com-spike-evidence.json)。
