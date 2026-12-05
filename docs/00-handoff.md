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

- `ModEntry`、`Catalog/ItemCatalog`、`Runtime/LedgerSession`、`UI/LedgerMenu` 与 `Core/CreativeGate` 已有原生路径。入口**不启用旧 StorageService**，无中转库存或新增存档字段。
- 房主真实取放已接入：`Core/TransferBatch.cs` + `Storage/NativeChestContainer.cs`；真实物品引用/原版 NetMutex，分箱同步移动、等锁重查、取消/超时隔离迟到回调。取消保留之前已完成的移动，不承诺整批回滚。
- 客机全地图库存只读快照已接入：`Core/StockSnapshot.cs`，由房主扫描，128行/页，连接 nonce/序号、完整后原子替换显示、10秒超时、上限32,768组。**尚未实际传输验证，客机真实取放仍明确禁用。**
- 核心测试61项通过，640,000次种子移动。新增真实游戏程序集测试18项：合成内容/最小身份夹具，验证实际 Inventory/getOne/属性/NetRoot内存增量/箱锁；无游戏进程、存档、SMAPI事件或网络传输。报告见 docs/evidence；不能冒充游戏实测。
- 新增`Storage/NativeInventorySync.cs`、`Runtime/PeerInventoryGuard.cs`与NativeSyncTests **23项通过**：实际Farmer/NetFarmerRoot原生包、房主真实箱子/批次到客机镜像、原生回包、正常插值收据和六项冻结补丁。夹具跳过四项非库存初始化，完整边界见09笔记。**尚未接入实际联机事务，ModEntry未安装这些运行时补丁，客机取放仍禁用。**
- `scripts/Test-All.ps1` 汇总核心61、真实程序集适配18、新增NativeSync23、26项知识回归/Ruff、Mod编译和文档检查，写源码指纹；`Build-TestPackage.ps1` 调用新验证再按严格白名单打技术alpha包。不自动Release，不把技术包当完成。
- 知识管线仍有受限Lua读取/离线研究规范化与26项回归。研究索引2,150目录/486变体/642送礼源/36鱼塘源、572诊断，**完整百科条目=0，releaseEligible=false**。完整语义与分发数据仍缺。英文Wiki通用许可已于本轮实际核对为CC BY-NC-SA 3.0（版权页revision139502），具体页面例外/署名仍需管线保留；BWIKI缓存不可借用这个许可。
- work/sdk/dotnet.exe 6.0.428、work/tools/ilspycmd.exe 8.2；不重装SDK。参考源码 work/reference/StardewMods 固定 f804f7135d3f7c3aa663be9f78187cee0fe2f997；反编译仅留 work，不提交。
- HTML原型仍在Codex输出目录，不是正式界面实现。

## 4. 立即继续的工作

1. 查看git diff与最新自动化报告；任何源码变化重新验证，不只改报告数字。当前工作不得被旧25项报告或旧alpha.2包覆盖。已有alpha.2二进制仍对应5a4d610，当前新源码尚未重新打包。
2. 下一步立即实现客机**真实全地图取放**的prepare/commit/receipt/ACK与消息去重/结果查询，优先房主处理真实箱子+正常Farmer镜像+显式原生增量回传候选；不是重做已有23项原生实验。需要先确认原生队列flush和SMAPI直发顺序、客户端匹配房主已知背包基线后才冻结提交、丢ACK不重搬、断线前不广播旧整根。未确定结果不得靠超时/关菜单解冻。
   - NativeInventoryReceipt只观察由正常原生更新落地后的背包指纹；15tick插值已实证不能把Read返回当完成。
   - PeerInventoryGuard不可在ReturnedToTitle回调里无条件释放；真实Disconnect会强制广播旧整根，且Context可能已非WorldReady。保护要持续到确认结果或实际连接关闭。
   - Guard未覆盖任意其他Mod直接写Items/Item.Stack，第一目标仍正常原版路径；不能用该限制删掉基本拾取/菜单/并发验证。
   - 远程地点订阅保留备选，不继续无边界研究所有地图。持久化中转仍未批准，也不需要因这条原生候选创建隐藏库存。
3. 在隔离测试环境验证原生渲染、输入、房主取放与生成；不得启动正式存档或覆盖既有Mod。游戏和双人验证仍未执行。
4. 继续批量百科全栏目、版本条件与资料许可，不能逐物品手写、只留链接、把源码研究索引当完整百科。
5. 审计后仅提交原创源码/测试/脚本/文档，正常推送。测试包明确alpha/缺口，完整目标仍active。

## 5. 本轮问题与关键边界

- 曾有一项真实程序集测试失败，已先复现再修复：headless Farmer 无构造夹具缺 `currentLocationRef`，而 NetLocationRef 又读 Game1 当前实例。夹具补充空位置引用与未构造的最小 Game1 getter 容器后18/18通过；没有删/跳过失败检查。它不是完整游戏模拟。
- NetMutex按地点过滤会释放不在该地图的owner；全在线农民集合可保持远程锁。当前房主每次本线程取锁/移动/释放已验证合成路径，不能据此声称客机远程锁可用。
- 两个 Inventory NetRoot 的内存增量往返已验证属性/守恒；**没有证明完整 Farmer/GameLocation 组合、保存或断网的原子性**。房主修改客机背包不会自动成为客机本地权威根更新，不能贸然放开。
- 新增NativeSync初次出现11/12失败，原因是原生正常插值延迟。已修真实等待逻辑并增加收据/身份/前置状态检查，不删失败要求；23/23已通过。
- 游戏记录版本Windows Steam1.6.15/SMAPI4.5.2，运行时net6.0；实际启动前复核。真实物品不得按展示ID重建。

## 6. 安全与仓库

没有修改正式存档、没有覆盖现有 Mod。没有可用成品可宣称。GitHub 只提交经过审计的原创源码/测试/文档；work、research、游戏 DLL/贴图、存档、账号信息、未经许可 Wiki 数据不推送。当前公开仓库名已确定为带连字符的 Valley-Ledger，不再提拟用 ValleyLedger。

本地 main 已配置 origin。2026-12-05 网络重试已恢复，远端初始为空且 receive-pack 通告 SHA-256；本地旧 SHA-1 初推被拒。已保留 work/git-sha1-metadata-20261205 与 bundle，字节核验后转换为 SHA-256，43 个工作文件未改；原始基线的转换后提交为 2a6bff7。2026-12-05 已正常推送到 origin/main，原生开发路径提交 198d13e 的完整本地/远端 SHA 已核对一致，未强推。之后更新以 git log、upstream 和 ls-remote 为准。

### 最新网络与包状态（2026-12-05）

- 本轮新增房主真实取放、客机分页只读快照与61+18项自动检查；技术测试包脚本已实际生成并验证ZIP（仅工程包，不是游戏内验收）。当前包版本0.1.0-alpha.2。
- 本轮起初GitHub连接重置/超时，后续正常push成功；`5a4d6105e635f721ee9a12e1c153efe75c2a33f80407bb011c41069ac03d1202`已推送且用ls-remote回读核对本地/远端main一致，未强推。后续文档提交仍以实际git状态为准。
- 已从该干净提交重新构建alpha.2测试ZIP（sourceTreeDirty=false），六文件白名单/内容哈希和干净目录解压manifest验证均通过，见docs/evidence/package-filecheck.json。包在artifacts/alpha2-clean，最终复制到Codex outputs供下载；无游戏运行验证。
- 英文Wiki版权页与CC许可已通过公开网页核对；同轮普通API三页批量请求返回403，已停止且未绕过。不要把BWIKI缓存直接改成可分发数据，也不要把API访问失败说成一般许可未知。
