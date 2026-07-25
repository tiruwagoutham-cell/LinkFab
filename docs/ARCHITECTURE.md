# Architecture

## 系统边界

```text
Web
  -> Cloud API
    -> PostgreSQL
    -> Object storage
    -> Persistent generation jobs
      <- outbound Worker Supervisor
        -> isolated STA Worker Runner
          -> SolidWorks 2025 COM
          -> STEP / GLB artifacts
```

## 仓库模块

- `apps/web`：未来的 Vue 3 + TypeScript 客户前台和 `/admin`；
- `services/api`：ASP.NET Core API；
- `services/sw-worker-supervisor`：领取任务、租约、心跳和子进程监管；
- `services/sw-worker-runner`：单任务、单 STA 进程中的 SolidWorks COM；
- `packages/domain`：不依赖基础设施的领域模型；
- `packages/rule-engine`：权威规则 AST、校验和求值；
- `packages/contracts`：跨进程 DTO 的 .NET 表达；
- `contracts`：语言无关的 OpenAPI、JSON Schema 和示例。

## P0-001 技术状态

- Web 只有无业务基线测试，没有 Vue 页面；
- API 只有无敏感配置的 `/health` 技术端点；
- Supervisor 和 Runner 只有可编译入口，不包含 COM 实现；
- .NET P0 骨架暂以 `net8.0` 为目标框架；P0-002 已确认进入 P1 前升级到 .NET 10 LTS；
- 基线恢复使用无外部源的仓库级 `NuGet.Config`；引入第三方包前必须在后续工作包明确来源和版本；
- 没有数据库、对象存储、消息队列或外部登录依赖。

## 不可突破的边界

- 浏览器不能提交任意 COM 命令；
- Worker 不接受公网入站控制；
- 原始 CAD 模板不可被任务直接修改；
- 规则求值、CAD 执行和制品发布是三个独立阶段；
- 失败或未回读验证的制品不能进入成功缓存。
