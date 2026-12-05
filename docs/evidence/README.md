# 已执行验证的有限证据

2026-12-05更新。所有报告只证明其标注的范围，**不证明运行中的游戏、SMAPI消息传输、双人取放或百科完整**。

| 文件 | 证据边界 |
| --- | --- |
| core-tests.json | 61项通过；640,000次固定种子搬运；假物品适配器、批次协调/取消/锁、RequestFence、CreativeGate、分页快照模型 |
| game-adapter-tests.json | 18项通过；本机合法游戏DLL+原创合成内容/最小身份夹具；实际Inventory、getOne品质/modData/preserve/颜色、成对Inventory根内存增量、原版箱锁与真实箱子适配 |
| *-provenance.json | 对应测试的源文件SHA-256，用于发现过期证据，不是数字签名或正确性证明 |
| verification.json | 整体构建、知识回归/Ruff和文档检查的有限自动验证结果；gameProcessTested/twoComputerTested/completeEncyclopedia均false |
| source-state.json | 汇总执行时的源码指纹；不含游戏资源、存档或Wiki缓存 |
| package-filecheck.json | 干净提交alpha.2包的独立目录解压、manifest/DLL/六文件与哈希核对；不是游戏内安装/卸载实测 |
| wiki-license-review.json | 英文Wiki通用版权页/许可的核对记录；不等于所有页面/图像或BWIKI获得分发许可，当前未附百科数据 |
| documentation-checks.json | 基线、映射、局部链接和报告源码一致性，不证明功能正确 |

复现：

```powershell
./scripts/Test-Core.ps1
./scripts/Test-GameAdapter.ps1 -GamePath 'C:\Games\Stardew Valley'
./scripts/Test-Knowledge.ps1 -Python python
./scripts/Test-All.ps1 -GamePath 'C:\Games\Stardew Valley' -Python python
./scripts/Check-Docs.ps1
```

指纹使用UTF-8无BOM文本、CRLF归一到LF。修改代码须重新执行，不可只更新数量/哈希来沿用旧报告。程序集测试没有启动图形、打开磁盘存档、Steam或网络；两个Inventory根内存序列化不等于完整Farmer/GameLocation在线提交。

知识管线26项离线原创合成夹具/Ruff已执行，不复制Wiki原文。它只保护数据读取/规范化/诊断护栏，完整百科条目仍0，不能声称资料正确性与许可已解决。
