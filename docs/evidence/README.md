alpha.7新增 `distribution-alpha7.json`：干净b7462b4源码的Release构建/生产reader读取1,824条/白名单与哈希，ZIP 1,161,384字节；两项针对性身份/共用表格回归与相关Python Ruff通过。未启动本版游戏，不冒充双人实测或完整百科。`knowledge-coverage.json`与随包book版本和SHA256一致。

alpha.6新增 `native-settings-alpha6.json`：隔离静音真实游戏中原生设置/帮助及配置保存快速冒烟；`knowledge-coverage.json`更新为1,490条，仍未完成全部栏目覆盖。报告不包含存档或完整原始日志。

# 已执行验证的有限证据

alpha.5新增 `knowledge-coverage.json`（1,486个随包物品条目，完整覆盖仍未完成）与 `official-zh-text-review.json`（本次中文文字声明、来源与精确快照哈希审查）。最新单人实际游戏冒烟在本地work/runtime-solo-alpha4；旧表中的gameProcessTested=false只对应旧自动报告，不覆盖后来真实运行。双人未测。

2026-12-05更新。所有报告只证明其标注的范围，**不证明运行中的游戏、SMAPI消息传输、双人取放或百科完整**。

| 文件 | 证据边界 |
| --- | --- |
| core-tests.json | 84项通过；640,000次固定种子搬运；假物品适配器、批次协调/取消/锁、RequestFence、CreativeGate、分页快照模型和客机事务故障状态机 |
| game-adapter-tests.json | 18项通过；本机合法游戏DLL+原创合成内容/最小身份夹具；实际Inventory、getOne品质/modData/preserve/颜色、成对Inventory根内存增量、原版箱锁与真实箱子适配 |
| native-sync-tests.json | 30项实际Farmer/NetFarmerRoot、原版箱批次到远端镜像、显式原生回包、正常插值收据及冻结补丁、同一份生产协议/原生后端联动检查；四项夹具初始化被跳过；无真实传输/保存/断线 |
| *-provenance.json | 对应测试的源文件SHA-256，用于发现过期证据，不是数字签名或正确性证明 |
| verification.json | 整体构建、知识回归/Ruff和文档检查的有限自动验证结果；gameProcessTested/twoComputerTested/completeEncyclopedia均false |
| source-state.json | 汇总执行时的源码指纹；不含游戏资源、存档或Wiki缓存 |
| package-filecheck.json | 干净提交17ff4c2的alpha.4包，101+18+30及桥接4项检查、六文件白名单/哈希/独立目录解压与manifest/DLL核对；不是游戏内安装/升级/卸载实测 |
| wiki-license-review.json | 英文Wiki通用版权页/许可的核对记录；不等于所有页面/图像或BWIKI获得分发许可，当前未附百科数据 |
| knowledge-bridge.json | 4项Python编译产物到实际C# reader的原创合成桥接检查；不证明Wiki事实、授权或UI渲染 |
| knowledge-bridge-provenance.json | 桥接生产模块/测试/脚本指纹，发现过期证据 |
| wiki-rendered-research.json | 3页本地真实缓存提取的8项有限检查和来源元数据；无正文；可分发/完整条目均0；HTTP567停止记录 |
| documentation-checks.json | 基线、映射、局部链接和报告源码一致性，不证明功能正确 |

复现：

```powershell
./scripts/Test-Core.ps1
./scripts/Test-GameAdapter.ps1 -GamePath 'C:\Games\Stardew Valley'
./scripts/Test-NativeSync.ps1 -GamePath 'C:\Games\Stardew Valley'
./scripts/Test-Knowledge.ps1 -Python python
./scripts/Test-KnowledgeBridge.ps1 -Python python
./scripts/Test-All.ps1 -GamePath 'C:\Games\Stardew Valley' -Python python
./scripts/Check-Docs.ps1
```

指纹使用UTF-8无BOM文本、CRLF归一到LF。修改代码须重新执行，不可只更新数量/哈希来沿用旧报告。程序集测试没有启动图形、打开磁盘存档、Steam或网络；两个Inventory根内存序列化不等于完整Farmer/GameLocation在线提交。新增NativeSync虽使用实际Farmer根，也没有证明真实SMAPI消息队列/网络/断线保存。

知识管线60项离线原创合成夹具/Ruff已执行，不复制Wiki原文。它只保护数据读取/规范化/诊断护栏，完整百科条目仍0，不能声称资料正确性与许可已解决。
