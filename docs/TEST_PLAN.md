# Test plan

## 唯一完整验证命令

```powershell
npm.cmd run verify
```

该命令失败时，工作包不得标记完成。

## 测试层

| 层 | 当前工具 | 当前用途 |
|---|---|---|
| 仓库基线 | Node.js `node:test` | 控制文件、安全忽略、工作包唯一性 |
| Web 基线 | Node.js `node:test` | 保证 P0 没有提前实现业务 UI |
| JavaScript 语法 | `node --check` | 验证无依赖脚本 |
| 格式 | `scripts/check-format.mjs` | 结尾换行、尾随空格和非法字节 |
| .NET 恢复 | 仓库级无外部源 `NuGet.Config` | P0 基线不读取用户配置、不下载第三方包 |
| .NET 构建 | `dotnet build -c Release --no-restore` | API、Worker 与共享类库严格构建 |

## 后续测试入口

- LF-P0-002 使用 `npm.cmd run preflight` 生成只读机器依赖证据；
- P1 引入 Web 单元和端到端测试；
- P1 引入 .NET 单元、契约和 PostgreSQL 集成测试；
- P3 引入 Fake CAD Adapter 与真实 `.SLDPRT` 集成测试；
- P4 引入真实 Pack and Go 装配体集成测试；
- 真实 CAD 测试必须标记运行机器、SolidWorks 版本、样本散列和制品。

## TDD 顺序

1. 写出能够发现缺失行为的测试或验收夹具；
2. 运行并保留失败原因；
3. 做最小实现；
4. 重新运行失败测试；
5. 运行相关回归和统一验证命令；
6. 更新 `docs/PROGRESS.md` 中的真实证据。
