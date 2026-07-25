# LinkFab repository instructions

本文件是 LinkFab 仓库内 Codex 与开发人员共同遵守的执行规则。规则与用户明确指令冲突时，以用户当前明确指令为准。

## 1. 当前产品边界

- 项目目标是建设机械产品参数化选型、三维预览与 SolidWorks 自动生成平台。
- V1 必须同时验收零件和装配体。
- 首个零件样本是一个参数化垫圈 `.SLDPRT`，约 20–50 个型号。
- 装配体样本必须使用完整 Pack and Go 依赖包。
- 浏览器只提交业务参数；任何 SolidWorks 操作必须经过版本化白名单命令。
- 当前阶段和唯一工作包以 `docs/PROGRESS.md` 为准。
- 未通过当前阶段门禁，不得提前开发下一阶段。

## 2. 工作方式

- 先写测试或验收夹具，确认测试能发现缺失行为，再实现。
- 只做当前工作包要求的最小改动，禁止顺手重构无关模块。
- 遇到错误必须保留原始错误信息并修复根因。
- 禁止删除测试、吞掉异常、降低断言或使用 `TODO`、`FIXME` 绕过失败。
- 完成修改后运行统一验证命令，复查改动，再更新 `docs/PROGRESS.md`。
- 需求、设计、验证和交付说明使用中文；API、标识符、错误和日志保持英文原文。

## 3. 唯一验证入口

Windows PowerShell：

```powershell
npm.cmd run verify
```

分项命令：

```powershell
npm.cmd run test
npm.cmd run lint
npm.cmd run format:check
npm.cmd run build:dotnet
npm.cmd run preflight
```

没有运行成功的命令不得写成“已通过”。真实 SolidWorks 测试必须单独标注运行机器、版本、样本和制品。

## 4. 代码与契约

- Web、API、Worker 不得分别发明相同字段。
- `contracts/` 中的 OpenAPI、JSON Schema 和示例是跨进程契约的事实来源。
- 规则公式和积木编辑器必须共享统一、版本化 AST。
- Worker 使用主动出站领取任务，不开放公网入站控制接口。
- 每个 CAD 任务使用独立工作目录和模板副本，不得修改原始 SolidWorks 文件。
- SolidWorks COM 自动化必须运行在受监督的独立 STA 进程中；一个 Runner 同时只执行一个任务。
- 任务失败、重建错误或回读不一致时，不得发布制品或写入成功缓存。

## 5. 安全

- 密码、Token、API key、连接串和证书不得硬编码。
- 本地敏感配置只写入 `.env` 或安全配置服务；`.env` 不得提交。
- `.env.example` 只保留变量名和空值，不得包含真实凭据。
- 日志不得记录密码、Token、短信验证码、完整手机号或私有下载签名。
- 未经用户授权，不执行生产部署、外部发送、付费开通或破坏性操作。

## 6. Git 限制

- 禁止执行 `git reset`、`git revert`、`git rebase`、`git restore`。
- 禁止修改或删除 `.git`。
- 如需检查差异，只使用安全的只读命令。
- 提交前必须通过测试、lint、format 和构建检查。

## 7. 完成定义

工作包只有在以下条件全部满足后才能标记 `ACCEPTED`：

1. 验收标准逐条有证据；
2. 相关自动化测试、lint、format 和构建检查通过；
3. 无硬编码敏感信息、无占位绕过、无无关改动；
4. 契约、决策和进度文档与实现一致；
5. 涉及 CAD 时已完成真实 SolidWorks 验证；
6. 涉及工程尺寸时已由业务负责人验收。
