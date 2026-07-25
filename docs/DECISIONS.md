# Decisions

已接受决策只有通过新的编号决策才能修改，不能静默覆盖。

| ID | 状态 | 决策 | 原因 |
|---|---|---|---|
| ADR-001 | Accepted | 使用一个仓库管理 Web、API、Worker、契约和文档 | 保持跨层版本和验证一致 |
| ADR-002 | Accepted | 同一时间只有一个主要实施工作包 | 避免契约和共享文件并发漂移 |
| ADR-003 | Accepted | `contracts/` 是跨进程契约事实来源 | 防止 Web、API 和 Worker 各自定义字段 |
| ADR-004 | Accepted | Worker 主动出站领任务 | 不向公网暴露 SolidWorks 电脑 |
| ADR-005 | Accepted | Supervisor 与单任务 STA Runner 分离 | 隔离 COM 卡死、崩溃和资源泄漏 |
| ADR-006 | Accepted | 先写测试，再实现，再真实验证 | 保留可复现反馈并控制幻觉 |
| ADR-007 | Accepted | 本地秘密使用 `.env`，仓库只保留空值 `.env.example` | 防止凭据进入源码 |
| ADR-008 | Accepted for P0 only | P0 骨架暂时使用 `net8.0` | 当前机器能稳定构建，但不能作为最终交付基线 |
| ADR-009 | Accepted | 进入 P1 前安装 .NET 10 LTS，并统一升级到 `net10.0` | .NET 8/9 将在项目周期内结束支持，.NET 10 支持到 2028 |
| ADR-010 | Provisional | 本地开发使用 Docker PostgreSQL，生产使用大陆云托管 PostgreSQL | 当前 Docker CLI 存在但引擎未运行，P1 冻结数据库版本 |
| ADR-011 | Accepted | SolidWorks Runner 必须发布和运行成 `win-x64` | 本机 SolidWorks 2025 PE 位数为 x64 |
| ADR-012 | Deferred | STEP→GLB 转换器在 LF-P0-008 通过真实样本选择 | 当前未检测到候选转换器，不能假定 SolidWorks 原生支持 |
| ADR-013 | Accepted | JSON Schema Draft 2020-12 是跨语言契约事实来源，.NET DTO 是严格镜像 | 防止 Web、API 和 Worker 各自定义字段 |
| ADR-014 | Accepted | 零件和装配体共用 GenerationJob/WorkerReceipt，通过 documentType 和组件身份区分 | 保持一条生成主流程并支持双场景 |
| ADR-015 | Accepted | 组件模型目标使用相对源路径和引用配置，组件树另存实例路径 | 正确处理重复零件、共享源与配置 |
| ADR-016 | Accepted | C# 枚举使用 PascalCase，JSON 使用显式 wire-name | 同时满足代码分析器和稳定协议枚举 |
| ADR-017 | Accepted | 垫圈验收包必须记录数据来源、真实源文件哈希和业务签认；synthetic 数据只能验证夹具 | 防止把示例参数或猜测的方程式名称误当成真实工程验收证据 |
| ADR-018 | Accepted | LF-P0-004 允许把未知配置和方程式记录为 `PENDING_DISCOVERY`，由 LF-P0-005 首个只读阶段补齐 | 用户不知道 CAD 内部名称时仍可冻结业务期望，同时禁止提前猜测或写入模型 |
| ADR-019 | Accepted | 垫圈真实绑定固定为配置 `默认` 下的全局变量 `"内径"`、`"外径"`、`"高度"` | LF-P0-005 只读发现证明三者存在且唯一，禁止继续使用 synthetic 名称 |
| ADR-020 | Accepted | STEP 双运行比较使用规范化 DATA 实体指纹，同时保留原文件 SHA-256 | SolidWorks AP203 每次重排实体编号并写入导出时间，原始哈希不确定；规范化仍检查实体类型与数值 |
| ADR-021 | Accepted | 独立 Runner 检测到已有 SolidWorks 会话时拒绝启动，并在成功退出前等待自有进程消失 | 避免附着或关闭用户会话，并消除连续任务间的异步退出竞态 |

## 变更格式

新增决策时记录：

- 编号与日期；
- 背景和可选方案；
- 最终选择；
- 对已有契约、代码、测试和部署的影响；
- 是否需要迁移或回滚方案。
