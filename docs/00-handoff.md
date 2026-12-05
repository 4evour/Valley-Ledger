# 上下文恢复与接续入口

基线 v0.2，2026-12-05。**本文件是接续索引，不替代读取当前代码和重新验证。**

## 1. 不得跑偏的目标

在 `D:/StardewItemAssistant` 持续开发星谷万物簿 / Valley Ledger，GitHub `4evour/Valley-Ledger`。目标是完整原生 SMAPI Mod：普通共享箱子全局查询/真实取放、详细客观百科、正常合作联机，另有独立物品生成模式。

用户不要求中间 Alpha 逐阶段验收，不需要准备 Docker，不让广泛兼容性阻塞。普通技术细节自行处理；内部测试与真实联机验证仍要做。不是只做三样本、只给 Wiki 链接、只支持客机当前地图或只完成浏览器界面。

百科全部栏目保留，批量复用 Wiki 优先；不判断当前任务/献祭进度、不做卖留建议。所有支持箱子默认共享，不加权限/排除。持久化中转未定，优先原版/开源，不因已有草架就默认采用。

## 2. 按这个顺序恢复

1. 读根目录 AGENTS.md、docs/README.md、docs/baseline.json 与最新 decisions。
2. 看 git status、src/tests/scripts 实际文件，再读 docs/07-decisions-status.md。
3. 查看 work 中现有测试/数据诊断，不把旧报告当最新代码的通过证据。
4. 普通开发继续推进；不重新让用户核定已经解决的交付/环境事项。

## 3. 已有工作（不等于目标完成）

- `src/ValleyLedger/`：csproj、manifest、Protocol、Core/Transfer、GameStacks、WorldStorage、旧 StorageService；可编译草架。
- 已新增 ModEntry、Catalog/ItemCatalog、Runtime/LedgerSession、UI/LedgerMenu 与 Core/CreativeGate；原生界面/目录/生成路径已通过编译，**尚未游戏内验证，更不是完整成品**。新入口不创建旧 StorageService，不保存中转库存。
- `tests/ValleyLedger.CoreTests/` + `scripts/Test-Core.ps1`：25 项，含 8 项创造策略/数量/品质边界检查与 640,000 次种子随机移动；仅无游戏核心证据；可随仓库查看的报告为 docs/evidence/core-tests.json。
- `scripts/knowledge/lua_literal.py`：不执行 Lua 的受限字面量读取；`normalize_snapshot.py`：离线研究规范化，输出强制留 work、releaseEligible=false。已有 26 项纯合成夹具回归；仍缺完整语义适配。
- `work/wiki/normalized-research.json`：一次输出 2,150 目录项/486 变体/642 送礼源记录/36 鱼塘源记录，572 诊断；completeEncyclopediaItems=0，不等于完成百科。
- work/sdk/dotnet.exe：SDK 6.0.428 已下载并校验；work/tools/ilspycmd.exe：8.2.0.7535；不用重装全局 SDK 或要求 Docker。
- work/reference/StardewMods：固定 commit f804f7135d3f7c3aa663be9f78187cee0fe2f997。work/decompiled 仅本地游戏只读调查，不提交。
- 原型在 Codex 输出目录，文件名 stardew-item-assistant-preview.html；布局已讨论，正式必须原生实现。

## 4. 立即可继续的工作

- 用现有 26 项知识管线回归保护后续语义适配；已修正重复模块第三次重新接受和非法送礼名称崩溃。仍需更多真实来源结构/冲突验证；研究输出不进分发数据。
- 原生菜单/目录/生成已有第一条代码链路；先在隔离测试环境验证渲染、输入、容量与 host/peer 策略。当前只读房主库存，取放按钮明确未接入、没有用生成替代；客机全图仍未接入。
- 核查原版地点完整/增量同步与远程锁，优先简化机制。旧 StorageService 不直接启用；先做受控验证，不宣称全局客机已支持。
- 批量百科全栏目与授权核验继续，不从零逆向全部关系，不手填所有物品。
- 完成后更新证据和状态，最后才打可用包；编译/核心通过不等于已游戏验证。

## 5. 已知关键边界

ChestsAnywhere/ChestContainer 直接对真实库存与原版回调操作；RangeHandler 的客机范围为 GetActiveLocations，不能原样复制成我们的全地图承诺。NetMutex 与地点同步机制已读过部分本机实现，但没有双人测试。任何新同步/补丁方案仍是候选。

游戏基线记录：Windows Steam 1.6.15，SMAPI 4.5.2，运行时 net6.0；后续运行测试前核对实装版本。真实箱子/背包实例不能按展示 ID 重建；生成仅属于显式创造操作。

## 6. 安全与仓库

没有修改正式存档、没有覆盖现有 Mod。没有可用成品可宣称。GitHub 只提交经过审计的原创源码/测试/文档；work、research、游戏 DLL/贴图、存档、账号信息、未经许可 Wiki 数据不推送。当前公开仓库名已确定为带连字符的 Valley-Ledger，不再提拟用 ValleyLedger。

本地 main 已配置 origin。2026-12-05 网络重试已恢复，远端初始为空且 receive-pack 通告 SHA-256；本地旧 SHA-1 初推被拒。已保留 work/git-sha1-metadata-20261205 与 bundle，字节核验后转换为 SHA-256，43 个工作文件未改；原始基线的转换后提交为 2a6bff7。2026-12-05 已正常推送到 origin/main，原生开发路径提交 198d13e 的完整本地/远端 SHA 已核对一致，未强推。之后更新以 git log、upstream 和 ls-remote 为准。
