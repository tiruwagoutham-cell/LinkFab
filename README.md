# LinkFab

LinkFab 是面向机械产品的参数化选型、三维预览与 SolidWorks 自动生成平台。

当前状态：`P0 技术验证 / LF-P0-004 已验收 / 等待 LF-P0-005`。

本阶段只建立工程边界、测试入口和长期上下文，不包含业务页面、规则引擎或 SolidWorks COM 实现。

## 统一验证

Windows PowerShell：

```powershell
npm.cmd run verify
```

这个命令依次执行：

1. 仓库基线测试；
2. Web 无业务基线测试；
3. JSON Schema 契约测试；
4. JavaScript 语法和仓库格式检查；
5. .NET Release 构建；
6. .NET 类型契约冒烟测试。

## 目录

- `apps/web/`：客户前台与 `/admin` 的未来 Web 工程；
- `services/api/`：云 API；
- `services/sw-worker-supervisor/`：Windows Worker 监督进程；
- `services/sw-worker-runner/`：每任务独立 STA 执行进程；
- `packages/`：领域、规则和契约类库；
- `contracts/`：跨进程 OpenAPI、JSON Schema 和示例；
- `database/migrations/`：数据库迁移；
- `samples/`：脱敏验收清单，不保存私有 CAD 源文件；
- `docs/`：架构、决策、测试、安全和进度；
- `outputs/`：已确认的规划交付物。

## 规划文件

- [优化执行方案](outputs/机械产品三维可视化-优化执行方案.md)
- [Codex 全程开发执行计划](outputs/Codex全程开发执行计划.md)
- [Freeplane 执行清单](outputs/机械产品三维可视化-优化执行清单.mm)
