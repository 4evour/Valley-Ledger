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

## 2026-12-05补充：实际Farmer根的受控实验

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
