# 09 联机实现调查与尚未证明的边界

日期2026-12-05；本机Stardew Valley 1.6.15程序集。这里只记录原创调查结论和本仓库实验，不分发游戏代码。**不是最终架构决定，不把客机只读当需求完成。**

## 已落地的两条路径

1. 房主：WorldStorage持有箱子与真实Item引用，TransferBatch对每箱申请单次lease，取得锁后重查来源/容量，调用Transfer.Move同步移动并释放。整堆保留对象，拆堆使用真实实例getOne。关闭菜单/保存/退出取消后续移动，无隐藏库存、无新增存档字段。
2. 客机：只读StockSnapshot请求由可信消息发送者标识；房主扫描全图普通箱。128行/页，32,768组上限，连接nonce/单调序号、10秒超时、不完整不替换、冲突拒绝。上一份展示可能过期；它不保留物品，也不是取放凭证。SMAPI真实传输尚未测试。

## 原版机制调查

- 房主的地点增量广播遍历地点root；客机更新/广播只涉及activeLocations。仅扫描客机已有地点不是全图同步方案。
- NetMutex.Update(GameLocation)按站在地图中的农民过滤owner；全在线农民集合没有这个地图限制。真实程序集夹具验证了两者差异。
- 默认Farmer增量只主动广播本机玩家的root。不能把房主写客机背包视为客机已接受、也不能按ID另行造一份。
- 原生完整地点读取流程会参考当前locationRequest；随意向客机推完整地点可能触发意外warp。force_current=false不是充分保护。

## 已有原生实验的确切范围

18项GameAdapter检查在合法本地DLL中运行，原创合成ObjectData IDs 900001/900002，不使用游戏素材。最小无构造Farmer/Game1夹具仅满足身份、在线列表、空位置getter，不能模拟运行中的游戏。

- 实际Inventory整组移动保留CLR引用；NetFields的root归属随新容器改变。
- 实际getOne拆分保留品质、modData、preserve基底；不同颜色/品质/附加属性不能合并。
- 两对NetRoot<Inventory>通过完整连接包建镜像，内存delta写入再读回，验证取出、部分合并、反向存入和属性。
- NativeChestContainer + TransferBatch验证真实箱锁的取得/释放、已有锁不借用、迟到/失效回调不搬运。

**以上未涉及完整Farmer/GameLocation联合提交、SMAPI消息队列、真实transport、保存重载、真实断线或两台电脑。**

## 2026-12-05早期构建块实验（历史，后续接线见末节）

新增`NativeInventorySync`与`PeerInventoryGuard`，23项NativeSyncTests已通过。它们目前是**尚未接入SMAPI联机事务的构建块**；入口没有安装运行时保护补丁，也没有开放客机取放按钮。

- 不再只测两个独立Inventory根：使用实际Farmer构造函数、NetFarmerRoot完整连接包和原生增量。测试夹具明确跳过四项内容/外观/默认初始化：PlayerStatusList.AddSpriteDefinition、Farmer.farmerInit、Farmer.UpdateClothing、AnimatedSprite.LoadTexture；没有修改库存、序列化、NetField或移动算法。
- 实验验证：客机原生增量先更新房主的Farmer镜像；房主真实箱子/原版箱锁/TransferBatch可把实物移到该镜像；显式写出该Farmer根增量再在客机根读取，可保留数量、品质、modData、加工基底、颜色、72格容量。随后客机普通原生增量仍能正常往返；重复包不增加物品。
- **原先“读完增量即可解锁”假设已被失败测试推翻**：正常15 tick插值时物品仍可能是旧值。已改为Read只排入原生更新，NativeInventoryReceipt逐次核对实际背包指纹后才完成，不篡改全局插值、不靠固定睡眠，也不自动重读包。
- 冻结保护的六项实际补丁检查验证：阻止原版拾取/容量预检、单次且按玩家身份持有、幂等释放、不释放新请求的保护、原生回包可照常排入并待确认。保护期间不会序列化正常Farmer广播，因此也能阻止sendFarmhand标记的旧背包整根包被广播。
- 源码调查另发现Multiplayer.Disconnect会sendFarmhand+强制UpdateLate，Game1退出标题前已切换gameMode。因此保护不能依赖Context.IsWorldReady，也不能在仅关菜单或单纯超时时释放。**真实Disconnect保存/传输路径尚未实验**，不能把录制广播的夹具当作断线验证。
- 指纹直接对真实Inventory原版XML与MaxItems计算哈希，不含物品展示ID重造步骤。解析恶意/损坏原生包不具备原子回滚；只有经会话/发送者/完整性验证的房主包才可送入Read，出错必须保留不确定状态并停止操作。

证据：`docs/evidence/native-sync-tests.json`及对应源码指纹；复现`scripts/Test-NativeSync.ps1`。无图形、磁盘存档、Steam或SMAPI实际传输。已有alpha.2二进制仍对应5a4d610，不包含这些新构建块。

## 下一步需要的小范围实证

- 优先推进更窄的房主处理候选：房主读真实箱子、写正常Farmer镜像，显式回传其原生增量，不必给客机安装全世界地点root。先做prepare/commit/receipt/ACK、客机输入与原生广播隔离、会话去重与不确定结果查询。若失败，再回到地点订阅备选，不重复已经通过的Farmer根实验。
- 验证远程箱锁不会被地图过滤误释放，不抢占其他菜单/玩家的锁。
- 若由客机移动，研究Farmer与地点两端增量的交付/去重/断线窗口；若由房主移动，必须证明本机权威Farmer根的受控提交与反馈。任何路径先保护已有物品，不用额外生成补偿。
- 不为方便实验直接接回旧StorageService。持久化中转未选定/批准；真正必要时才说明新增存档/恢复/卸载影响。

房主权威Farmer回传与地点订阅仍是需验证的联机候选。当前保护补丁只在测试进程安装，未对游戏入口启用；未开放客机写入。不得只增加模型/内存实验便宣称SMAPI时序、断线保存已经安全。


## alpha.3 当前接线与仍需实证的边界

生产纯协议位于 `Core/PeerTransferProtocol.cs` 和 `Core/PeerTransferClient.cs`；SMAPI适配器位于 `Runtime/PeerTransferRuntime.cs`；同一份原生移动/回包后端位于 `Storage/NativePeerTransfer.cs`。入口已安装保护补丁，实验客机写入默认关闭；双方同构建显式开启配置才接通。此改变不是宣称联机安全已验证。

链路：客户端强制原版 UpdateLate 刷队列 → 冻结 → prepare/比较房主正常镜像基线 → commit → 房主同步原版箱锁/实物移动 → 缓存原生 Farmer delta → 分页接收与校验 → 原生 Read → 正常插值后的指纹 receipt → 解冻/ACK → ACK确认。客户端冻结前刷队列而不是序列化第二套物品；房主prepare/commit二次核对指纹，顺序不满足时拒绝。

- 每连接只保留一个请求槽；执行前设 executing，异常后 uncertain，不重跑。ACK后保留最新序号墓碑，旧commit不得变成新操作。新nonce只能在真实断线后重新注册。
- 准备票据10秒过期。尚未提交可取消；提交后只查询，不把超时当没发生。若commit根本未抵达，过期prepared由主机明确转为未执行拒绝，客户端才能解冻。
- 原生分片16KiB，最多4MiB；全包哈希/会话/发送者/nonce/票据/元数据校验后才调用 Read。原生解析异常不尝试回滚、重读或生成补偿。
- 客机未决时菜单模态，并阻止原版拾取和Farmer广播。ReturnedToTitle不无条件释放提交保护；真实Disconnect之后清理。控制台退出命令走 Game1.ExitToTitle，不伪造恢复成功。
- 其他观察者由房主排入原生Farmer delta队列；该真实网络路径未测。显式根Write会消耗dirty，可能包含背包以外字段，必须核对正常原生同步不会被吞或覆盖。

自动证据：84项纯核心；30项真实根/保护/同份生产后端联动（其中7项新增）；18项程序集适配。夹具跳过四项初始化，无游戏/传输/磁盘存档/真实断开。一次新增断言失败已诊断为“空槽新增引用可立即落地”，不是所有字段都有15tick延迟；现分别检查新引用的实际确认与现有堆叠的真实15tick等待，不靠固定延迟。

下一步优先真实运行：SMAPI双路径顺序、原生UI/拾取、两人最后一堆竞争、三人旁观者、回包前断线/退出、保存/睡觉/重连。普通首发双人是硬门槛，三人是本广播实现的附加风险检查，不为广泛Mod兼容拖延。不要重做已通过的根序列化实验；百科数据管线也仍需推进。


## 本机双进程 LAN 快速验证

用户明确要求加速完成、联机取放直接默认开启。新安装双方同版即可；升级保留旧配置显式 false，独立生成仍默认关闭、由房主开启。设置修改仍在下次进入农场生效，不改变正在执行的事务。

已在本机启动两个独立的星露谷 1.6.15 / SMAPI 4.5.2 进程，通过原版 Lidgren LAN 客户端加入 localhost，非分屏、非纯内存模拟。均使用隔离 Mods/新测试存档并强制本进程静音，无 Docker。初始 Farm/Forest 箱内80木材，客机背包5；客机通过生产原生菜单取7后73+12，存3后76+9，总量85且房主与客机一致。房主显式开启生成后，客机生成4，箱内仍76、背包13。SMAPI日志确认两次 prepare/commit/receipt/ack，客机菜单实际绘制243次，测试进程均已退出。

证据见 evidence/local-multiplayer-alpha8.json，含当时DLL及源码指纹；测试时为alpha.7开发程序集，后续alpha.8仅更新版本/资料/文档时，不冒充alpha.8成品ZIP已重新启动。首次同时启动触发SMAPI日志命名竞争，错开启动后成功，失败日志本地保留。不同电脑/Steam转发、并发、断线保存重连、物理键鼠目视验收均未测，不据此扩大验证。原始存档、完整日志和辅助Mod仅在ignored work，不推送。

## 2026-12-28：非房主双向取放 `baseline-changed`（INV-03、MP-01）

用户录像显示，非房主点击“箱子→背包”和“背包→箱子”都会得到“未提交实物移动或已明确拒绝：baseline-changed”。这条错误来自房主在 prepare/commit 前比较镜像背包与客机 `Before` 指纹；不是箱子权限、按钮或消息路由问题。

根因是指纹算法使用了存档序列化 XML。XML 包含只存在于本机、不会被原版联机同步的字段（例如 `Tool.swingTicker`、`Object.scale`），所以只要客机带回工具，房主镜像的 XML 就必然与客机本地不同。只改成整组 `NetFields.WriteFull` 也不行：`NetArray.WriteFull` 会写未使用的底层容量，客机扩容背包后该容量可与房主镜像不同。最终 `NativeInventorySync.Fingerprint` 只序列化最大背包格、逻辑槽数、每槽是否为空、物品类型及该物品的 `NetFields.WriteFull`，从而排除本机字段和底层容量，同时继续校验真正同步的数量、品质、modData、保存基底、工具升级与槽位顺序。只改该指纹实现；传输协议、权限、消息、UI、持久化与取放逻辑不变。

## 2027-01-01：0.2.0 逐箱目录与目标协议 v2（INV-07、MP-01/02）

- `PeerTransferMessage.Protocol` 与 `PeerTransferWire.ProtocolVersion` 升至 2，新增 `Target`（空表示原有跨箱自动路径；非空为房主箱目录令牌）。`Operation` 要求目标为 GUID N 或空；`Target` 加入 `SameIntent`、客户端请求/响应核对与房主回包。`PeerTransferRuntime.MessageType` 改为 `native-transfer-v2`，策略的 `NativeTransferVersion` 也要求 2；新客机/旧房主或旧客机/新房主都会停在“等待房主确认”而不会用旧协议执行。旧消息在版本检查处被丢弃。
- 客机目录：`BoxDirectoryRequest/Page`（16 箱/页，最多 32 页，`box-directory-request-v1` / `box-directory-page-v1`）带会话 nonce/序号、逐页完整性、重复页幂等、冲突页/重复令牌/字段越界拒绝、10 秒超时；只读展示，不能作为取放凭证。目录与聚合库存快照分别请求，但均来自房主当前扫描。
- 房主令牌：每次扫描以箱子对象引用 + 地点 `NameOrUniqueName` + 坐标锚点复用/生成令牌。箱子移动、替换、删除、不再受支持或目标中没有该物品组时，操作返回零移动；不会重新按坐标找箱，也不会回退到自动候选集。目标箱子忙碌/锁等待超时同样不换箱；跨箱自动路径保持原多候选行为。
- 逐箱执行：目标取出只在目标箱的该物品组堆叠上构造一个 `TransferCandidate`；目标存入只对目标箱构造一个容器。房主在提交时重新扫描目录/库存并核对目标；`TransferNarrative` 用真实前后差计算经过箱数与件数。结果 Detail 上限提高到 512 字符并截断保留省略箱数；客户端校验上限一致。
- 刷新限流：房主对按连接快照/目录请求保留 1 秒限流；客机收到 `rate-limited` 时在约 1.2 秒后自动重试（最多 5 次），期间保留旧完整视图和最近操作结果。此修复来自 0.2.0 双进程实测：快速连续逐箱操作时目录一度停在旧值，修复后自动刷新通过。
- 2.0 实测：隔离静音、本机双进程 localhost、原版 LAN 客户端；客机目标存入 5 只进森林箱、目标取出 7 只减该箱、随后跨箱取 35 = 蓝 30 + 森林 5、自动存 10 进空蓝箱；双方总数 85、逐箱与提示一致，主机/客机通过。真实不同电脑、并发、断线重连/存读档、物理键鼠仍未测；`local-multiplayer-alpha8.json` 与工具背包测试保留为历史证据。

验证：NativeSync 33/33（新增三项：本机字段不影响指纹但工具升级仍影响；扩容后底层容量不影响指纹；共享协议接受带真实工具和不同 `swingTicker` 的客机）。干净检出 Release 0 警告 0 错误。隔离静音本机双进程 localhost 中，客机带 5 木材和 6 件真实工具（Axe、Pickaxe、Hoe、WateringCan、FishingRod、Shears），取 7 后箱 73／背包 12，存 3 后箱 76／背包 9，木总 85；房主镜像和客机均保留工具，双方结果 passed，客机原生菜单绘制 119 次。详见 [修复证据](evidence/native-transfer-baseline-fix.json)。不同电脑、并发、断线重连、存读档中取放及物理键鼠仍未测；本次没有重测生成。
