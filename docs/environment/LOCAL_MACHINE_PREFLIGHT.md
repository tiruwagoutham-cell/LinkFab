# LF-P0-002 本机依赖预检

检查日期：2026-07-25

检查方式：只读自动采集 + 明确延期的人工项

总体结论：`READY_WITH_GAPS`

本机可以继续执行 LF-P0-003 契约工作。当前没有自动检查失败，但在进入数据库、SolidWorks 真实自动化和 GLB 转换工作前，仍有明确缺口。

## 1. 结果摘要

| 状态 | 数量 |
|---|---:|
| `PASS` | 11 |
| `WARN` | 2 |
| `MANUAL` | 3 |
| `FAIL` | 0 |

自动采集没有启动 SolidWorks、没有占用许可证、没有安装或升级软件，也没有修改系统注册表或服务。

## 2. 机器信息

| 项目 | 检测值 |
|---|---|
| 操作系统 | Windows 11 Home China |
| 系统版本 | `10.0.26200` |
| 系统架构 | `x64` |
| Node 进程架构 | `x64` |
| 机器标识 | `rainko` |
| 当前交互会话 | Explorer Session `5` |
| 项目目录 | `C:\Users\a1331\Desktop\CODEX\LinkFab` |
| 临时目录 | `C:\Users\a1331\AppData\Local\Temp` |

## 3. 依赖清单

| 依赖 | 状态 | 版本或检测值 | 路径 | 检查类型 |
|---|---|---|---|---|
| Node.js | `PASS` | `26.2.0`、x64 | `D:\Program Files\nodejs\node.exe` | 自动 |
| npm | `PASS` | `11.13.0` | `D:\Program Files\nodejs\npm.cmd` | 自动 |
| .NET SDK | `PASS`，存在生命周期风险 | `9.0.314` | `C:\Program Files\dotnet\dotnet.exe` | 自动 |
| .NET 8 Runtime | `PASS`，仅过渡 | Core/ASP.NET/WindowsDesktop `8.0.27` | `C:\Program Files\dotnet\shared` | 自动 |
| .NET 8 Target Pack | `PASS`，仅过渡 | `8.0.27` | `C:\Program Files\dotnet\packs` | 自动 |
| Windows PowerShell | `PASS` | `5.1.26100.8875` Desktop | `C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe` | 自动 |
| PostgreSQL | `WARN` | 未检测到 `psql`、服务或 `5432` 监听 | 未安装/未运行 | 自动 |
| Docker CLI | 可作为后续方案 | `29.5.2`，引擎未运行 | `C:\Program Files\Docker\Docker\resources\bin\docker.exe` | 自动 |
| SolidWorks | `PASS` | SOLIDWORKS 2025，`33.5.0.0053` | `D:\Program Files\SW2025\SOLIDWORKS\sldworks.exe` | 自动 |
| SolidWorks COM | `PASS` | ProgID `SldWorks.Application` | 同上 | 自动，只读注册表 |
| SolidWorks COM CLSID | `PASS` | `{6AF263BB-EB9F-4176-89E9-4F892EB0CA3D}` | `HKCR\CLSID` | 自动，只读注册表 |
| COM Interop | `PASS` | `33.5.0.53` | `D:\Program Files\SW2025\SOLIDWORKS\api\redist` | 自动 |
| SolidWorks 位数 | `PASS` | PE `x64` | `sldworks.exe` | 自动 |
| COM 激活与许可证 | `PASS` | 2026-07-25，6 次独立真实运行通过 | LF-P0-005 证据 | 人工/受控运行 |
| Worker Runner 位数 | `PASS` | `net8.0-windows`、`win-x64`、STA | `services/sw-worker-runner` | 自动构建+真实运行 |
| STEP→GLB 转换器 | `WARN` | 未检测到候选工具 | 无 | LF-P0-008 |
| 项目目录权限 | `PASS` | 当前进程可读写 | 项目目录 | 自动 |
| 临时目录权限 | `PASS` | 当前进程可读写 | `%TEMP%` | 自动 |
| 无人值守 Worker 账号 | `MANUAL` | 尚未选择独立账号和许可证策略 | 无 | 部署前人工验证 |

### 3.1 SolidWorks Interop 文件

已确认以下两个核心程序集存在：

- `D:\Program Files\SW2025\SOLIDWORKS\api\redist\SolidWorks.Interop.sldworks.dll`
- `D:\Program Files\SW2025\SOLIDWORKS\api\redist\SolidWorks.Interop.swconst.dll`

两者文件版本均为 `33.5.0.53`。后续工程引用这些本机安装文件，但不把 SolidWorks 厂商 DLL 直接提交到仓库。

## 4. 技术决策

### 4.1 .NET 正式基线

当前机器能够用 SDK `9.0.314` 构建仓库的 `net8.0` 骨架，但这只能证明技术兼容，不能作为 7–9 个月项目的正式交付基线。

微软当前支持策略显示：

- .NET 8 和 .NET 9 均在 2026-11-10 结束支持；
- .NET 10 是当前 LTS，支持到 2028-11-14。

因此确定：

1. LF-P0-003 可以继续使用当前可构建骨架；
2. 进入 P1 前增加一个独立环境工作包，安装并验证 .NET 10 LTS；
3. 安装成功后统一升级 `Directory.Build.props` 和全部工程到 `net10.0`；
4. 不在 LF-P0-002 自动安装或升级任何 SDK。

官方依据：[Microsoft .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy)。

### 4.2 PostgreSQL 方案

当前没有本地 PostgreSQL：

- `psql` 不在 PATH；
- 没有 `postgresql*` Windows 服务；
- 本机 `5432` 没有监听；
- Docker CLI 已安装，但 Docker Engine 当前不可用。

推荐唯一主流程：

- 本地开发：P1 使用 Docker Desktop 运行版本固定的 PostgreSQL 容器；
- 中国大陆生产：使用与 API 同云、同地域/VPC 的托管 PostgreSQL；
- LF-P0-003 先完成语言无关契约，不依赖数据库安装；
- 正式 PostgreSQL 大版本在 P1 数据库工作包内冻结，不在本次预检中猜测。

### 4.3 SolidWorks Worker

已确认 SolidWorks 2025、COM 注册、Interop 和 x64 位数满足后续技术尖峰的静态前提。

后续必须：

1. Worker Runner 固定为 `win-x64`；
2. COM 线程使用 STA；
3. 每个 Runner 同时只处理一个任务和一个 SolidWorks 实例；
4. LF-P0-005 已完成受监督 COM 激活、写入、重建、回读和 STEP 导出；
5. 当前交互账号验证成功不代表未来无人值守账号可以启动 SolidWorks。

### 4.4 GLB 转换

本机未检测到：

- `gltfpack`;
- `assimp`;
- `blender`;
- `FreeCADCmd`;
- `FBX2glTF`。

SolidWorks 安装本身不能证明 GLB 能力。LF-P0-008 必须使用一个真实零件和一个真实装配体选择、安装并验证独立转换管线。

## 5. 延期人工项

| 项目 | 延期原因 | 最迟完成时间 |
|---|---|---|
| STEP→GLB 真实转换 | 当前没有转换器和验收样本 | LF-P0-008 |
| 无人值守 Worker 身份 | 尚未确定服务账号和许可政策 | P6 部署前 |
| PostgreSQL 连接与凭据 | 当前没有实例，且本阶段禁止安装 | P1 数据库工作包 |

## 6. 可复现命令

执行完整只读预检：

```powershell
npm.cmd run preflight
```

执行已经构建的零件 COM 技术尖峰：

```powershell
npm.cmd run washer:com-spike -- --package samples\part-washer\acceptance-package.json --work-root work\lf-p0-005\<new-run-id>
```

执行仓库完整验证：

```powershell
npm.cmd run verify
```

分项复核：

```powershell
node --version
npm.cmd --version
dotnet --list-sdks
dotnet --list-runtimes
where.exe psql
Get-Service -Name 'postgresql*' -ErrorAction SilentlyContinue
Get-NetTCPConnection -LocalPort 5432 -State Listen -ErrorAction SilentlyContinue
reg.exe query "HKLM\SOFTWARE\SolidWorks\SOLIDWORKS 2025\Setup"
reg.exe query "HKCR\SldWorks.Application\CLSID" /ve
Get-Command gltfpack,assimp,blender,FreeCADCmd,FBX2glTF -ErrorAction SilentlyContinue
```

## 7. 门禁结论

LF-P0-002 的目标是发现并记录环境状态，不是要求所有后续依赖立即安装。

门禁结论：

- Node.js、npm、.NET 当前构建能力、PowerShell和工作目录权限满足 LF-P0-003；
- SolidWorks 2025 静态安装、COM 注册、Interop 和 x64 位数通过；
- PostgreSQL、.NET 10、GLB 转换器和无人值守 Worker 仍有明确后续工作包；
- 可以进入 LF-P0-003：领域与契约第一版。
