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
```

Mod 草架构建（替换成自己的安装路径）：

```powershell
dotnet build ./src/ValleyLedger/ValleyLedger.csproj -c Release '-p:GamePath=C:\Games\Stardew Valley' '-p:TreatWarningsAsErrors=true'
```

当前输出已有 Mod 入口、原生菜单、目录和独立生成代码，**仍不能安装到正式存档当作成品**。编译成功只说明当前草架引用和类型检查通过，不证明联机。

## 测试各自证明什么

- Check-Docs：当前基线、需求映射、局部链接及已记录核心报告源码指纹一致。
- Test-Core：25 项，含 640,000 次固定种子操作；只验证假物品适配器下搬运、请求序号和生成策略/边界，不证明实际生成或菜单渲染。
- Test-Knowledge：Ruff + 26 项合成夹具；只验证受限字面量读取、离线研究规范化、诊断、来源保留及输出护栏。
- 游戏与双人实测：尚未执行，仍是发布前必过门槛。

知识测试完全离线，不需要下载 Wiki 或读取存档。原始研究缓存、游戏反编译片段、SDK、构建结果都必须留在 Git 忽略范围内。不得将百科原文和游戏资源装进测试夹具或公开包。

## 更新证据

改动核心后重新执行 Test-Core，并刷新 docs/evidence 下的报告及关联源码哈希；不要只改测试数量。知识管线增加语义能力时同步增加回归和覆盖报告，不把源记录条数当百科完成条数。发布动作遵循 05-verification 的全套门槛。

## 原生开发构建（仅隔离测试）

- 默认 B 打开菜单，可配置 OpenKey；或载入隔离测试档后执行 `valleyledger_open`。
- `valleyledger_creative on|off` 仅房主可执行；默认 off，客户端本地开关不能替代房主策略。显式生成只写使用者本人的背包，不操作队友背包或扣箱子库存。
- 当前房主库存只读，客机全地图库存与真实取放尚未接入；按钮明确说明缺口，不能把此阶段宣称实现联机库存。
- 百科八栏目已有 UI 容器，但仅运行时基础信息和来源说明有内容，其他栏目明确未导入。
- 尚未启动游戏验证这些行为。不要在正式存档试用，不覆盖已装 Mod。完整包仍按既定门槛后再交。

仓库对象格式为 SHA-256，以 origin 实际 Git 协议通告为依据；旧 SHA-1 元数据与转换审计只留本地 work，不随源码发布。
