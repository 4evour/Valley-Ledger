# 08 本地开发与复现

## 前置

- Windows PowerShell / PowerShell，Git。
- .NET 6 SDK；本机便携 SDK 在被忽略的 `work/sdk` 中，不随仓库分发。
- Python 3.11 与 Ruff，仅用于知识管线开发测试。
- Mod 草架编译需要合法本地 Stardew Valley 与 SMAPI 安装。不能把游戏 DLL 推到 GitHub 解决依赖。

## 从仓库根目录执行

```powershell
./scripts/Check-Docs.ps1
./scripts/Test-Core.ps1
./scripts/Test-Knowledge.ps1 -Python python
./scripts/Test-KnowledgeBridge.ps1 -Python python
```

Mod 草架构建（替换成自己的安装路径）：

```powershell
dotnet build ./src/ValleyLedger/ValleyLedger.csproj -c Release '-p:GamePath=C:\Games\Stardew Valley' '-p:TreatWarningsAsErrors=true'
```

当前输出已有 Mod 入口、原生菜单、目录和独立生成代码，**仍不能安装到正式存档当作成品**。编译成功只说明当前草架引用和类型检查通过，不证明联机。

## 测试各自证明什么

- Check-Docs：当前基线、需求映射、局部链接及已记录核心报告源码指纹一致。
- Test-Core：133 项，含 640,000 次固定种子操作；验证假物品适配器下搬运、批次锁生命周期、请求序号、分页快照、生成策略/边界、客机 prepare/commit/receipt/ACK 故障状态机、0.2.0 的目标令牌/协议版本拒绝、逐箱目录分页校验和结果文案，以及 0.2.2 的空箱面板几何（64–166px 全高度、窄宽度、紧凑最小视口与最小标准窗口）；不证明实际生成、菜单渲染或联机传输。
- Test-GameAdapter：18 项，加载本机合法游戏程序集与原创合成内容，不启动游戏；验证实际物品/库存/箱锁以及两个 Inventory 原生根的内存增量，不证明SMAPI或网络传输。
- Test-NativeSync：33项，实际Farmer/NetFarmerRoot+四项明确的夹具初始化跳过；原生箱批次、镜像回包、原生插值收据、冻结拾取和整根广播保护；同一份生产协议和 NativePeerTransfer 后端的实际取出/存入、重复消息、部分容量和插值检查。没有运行游戏或 SMAPI 传输；SMAPI 适配器与 0.2.0 目标路径的实际传输证据来自隔离实机记录，不由本套件冒充。
- Test-Knowledge：Ruff + 60 项合成夹具；只验证受限字面量读取、离线研究规范化、诊断、来源保留及输出护栏。
- Test-KnowledgeBridge：4 项，实际 Python 编译器输出交给同一份生产 C# reader；接受正常/显式冲突，拒绝未审授权/缺栏目。夹具完全原创，不证明真实来源的事实或授权。
- 游戏与双人实测：本机隔离单人实机、30 状态界面审查与本机双进程 localhost 已执行并通过（见 `docs/evidence/box-workspace-runtime.json`、`ui-audit-0.2.2.json`、`box-workspace-localhost.json`）；不同电脑、公网、并发、断线重连、存读档中取放与物理键鼠/输入法仍未验证。

知识测试完全离线，不需要下载 Wiki 或读取存档。原始研究缓存、游戏反编译片段、SDK、构建结果都必须留在 Git 忽略范围内。不得将百科原文和游戏资源装进测试夹具或公开包。

## 更新证据

改动核心后重新执行 Test-Core，并刷新 docs/evidence 下的报告及关联源码哈希；不要只改测试数量。知识管线增加语义能力时同步增加回归和覆盖报告，不把源记录条数当百科完成条数。发布动作遵循 05-verification 的全套门槛。

## 原生开发构建（仅隔离测试）

- 默认 B 打开菜单，可配置 OpenKey；或载入隔离测试档后执行 `valleyledger_open`。
- `valleyledger_creative on|off` 仅房主可执行；默认 off，客户端本地开关不能替代房主策略。显式生成只写使用者本人的背包，不操作队友背包或扣箱子库存。
- 房主真实取放已接入；客机向房主获取全地图库存展示快照，真实取放在双方显式开启 EnableExperimentalMultiplayerTransfers 后可走实验路径，默认关闭。消息传输未实测，不能把核心协议测试宣称为联机通过。
- 百科八栏目已有 UI 容器，但仅运行时基础信息和来源说明有内容，其他栏目明确未导入。
- 尚未启动游戏验证这些行为。不要在正式存档试用，不覆盖已装 Mod。完整包仍按既定门槛后再交。

仓库对象格式为 SHA-256，以 origin 实际 Git 协议通告为依据；旧 SHA-1 元数据与转换审计只留本地 work，不随源码发布。

## 一次执行全部自动检查

```powershell
./scripts/Test-All.ps1 -Python python -GamePath 'C:\Games\Stardew Valley'
# 有意识更新仓库内证据时指定：-OutputDirectory ./docs/evidence
./scripts/Build-TestPackage.ps1 -Python python -GamePath 'C:\Games\Stardew Valley'
```

Test-All先记录源代码指纹，全部完成后确认没有并发源码变化，再写有限通过结果。旧成功标记在运行前失效。纯核心、程序集适配、NativeSync分别记录provenance；Check-Docs会检查三者不是失败/过期报告。默认证据在work，打包输出在忽略的artifacts，不复制现有Mods或存档。

Build-TestPackage只产出明确的alpha测试包，拒绝覆盖同名ZIP；严格白名单并逐条校验压缩后内容哈希。详见测试包说明。**此命令不代表通过T-RELEASE-01的游戏内安装/升级/卸载验证**，也不自动发布GitHub Release。


## alpha.3 联机实验与排障

仅用于隔离存档：房主和使用者安装同一构建，在各自配置将 `EnableExperimentalMultiplayerTransfers` 设为 `true`，重新启动并联机。缺任一端同协议支持或未开启时不开放客机写入。创造模式开关独立。

客机开始前强制调用原版 `Game1.Multiplayer.UpdateLate(forceSync: true)` 刷出已有原生队列，再冻结拾取及 Farmer 广播；房主 prepare 和 commit 均核对正常远端 Farmer 镜像指纹。原生队列与 SMAPI 直发跨路径的真实顺序仍需运行游戏记录，不能从内存测试推断。

提交前等待超时可取消；提交后只查询原票据。原生包完整且校验成功才交给 Read，等待正常更新后的指纹确认；丢 ACK 只重发 ACK。结果不确定或原生解析失败保留保护，控制台 `valleyledger_disconnect` 走原版退出标题流程后再重连。它不生成补偿，不保证未实测的断线恢复已安全。

`PeerTransferRuntime`、联机策略接线、菜单模态保护目前只有编译/静态复核；生产纯协议和原生后端有自动测试，两种证据不可互换。整个 Farmer root 的增量可能包含背包外的原生字段，也必须在游戏矩阵中核对；不是自定义“仅物品 JSON”。
