# 上下文恢复与接续入口

基线 v0.2，2026-12-05。每次恢复后读取当前代码及fresh验证，不把此文件当测试。

## 1. 目标与不可改要求

在 `D:/StardewItemAssistant` 开发星谷万物簿 / Valley Ledger；GitHub `4evour/Valley-Ledger`，代码 ValleyLedger，SMAPI ID ValleyLedger.Core。用户要求持续做到完整版本，不等逐阶段Alpha审批，不需要Docker。

普通共享木/石箱与大号变体全部默认共享，全图真实取放、完整客观百科、原生UI、正常合作联机；独立生成模式默认关。无私人箱/排除、定位、任务/献祭缺口判断、卖留建议。百科批量Wiki复用优先，不逐物品手写、不缩成链接/三样本。持久化中转未批准也未启用。首发Windows Steam、中文、键鼠、不同电脑联机，不以其他平台/任意Mod兼容阻塞。

不动正式存档，不覆盖现有Mods，不上传SDK/游戏DLL/贴图/存档/账号/反编译代码/未经许可Wiki缓存。原创代码MIT不改变第三方许可。不强推、不自动发Release。编译、纯核心、真实程序集夹具、游戏、真实联机证据分开。

## 2. 恢复顺序与命令

1. 根AGENTS、docs/README、baseline、07-decisions-status、09-multiplayer-notes末节。
2. git status/log与src/tests/scripts，不重复安装SDK或已有根同步实验。
3. 检查报告来源指纹；改源码就重新跑测试，不能只改哈希/数字。

本机游戏 `D:/Steam/steamapps/common/Stardew Valley`；已记录1.6.15/SMAPI4.5.2，实际启动前复核。SDK `work/sdk/dotnet.exe` 6.0.428；Python `C:/Users/Lenovo/AppData/Local/Programs/Python/Python311/python.exe`。

```powershell
& scripts/Test-All.ps1 -Python C:/Users/Lenovo/AppData/Local/Programs/Python/Python311/python.exe -OutputDirectory docs/evidence
& scripts/Build-TestPackage.ps1 -Python C:/Users/Lenovo/AppData/Local/Programs/Python/Python311/python.exe -OutputDirectory artifacts/alpha4-clean
```

## 3. 当前实现（alpha.4 开发，不是成品）

- 原生ModEntry、ItemCatalog、LedgerSession、LedgerMenu，房主真实箱子批次已接；动态背包分页、品质、生成开关，客机房主全图128行/页展示快照。
- 新增 `Core/PeerTransferProtocol.cs` / `PeerTransferClient.cs`，`Runtime/PeerTransferRuntime.cs`，`Storage/NativePeerTransfer.cs`。**已接SMAPI和原生菜单**，不是仅构建块。默认关闭；房主和使用者均需 `EnableExperimentalMultiplayerTransfers=true`、同构建才能启用实验客机写入。
- 入口安装SMAPI自带Harmony的PeerInventoryGuard，失败则禁实验写入。无隐藏箱/中转/新增存档字段，旧StorageService仍不启用。
- 链路：客机原版UpdateLate(forceSync:true)刷队列→冻结→prepare/基线核对→commit→房主真实箱锁/实物到正常远端Farmer镜像→缓存原生根delta→16KiB分页/4MiB上限/整包哈希→Read→正常插值后指纹receipt→解冻/ACK→ACK确认。
- 固定主机会话/连接nonce/单调序号/票据，执行前设executing；重复commit不重搬；ACK前不超时驱逐结果，ACK后保留最新序号墓碑。prepare10秒过期、可安全取消；commit未知只能查询；明确未执行才释放保护。
- NativeInventorySync.WriteDelta消耗dirty，不可拿来预览。Read不代表立即更新，NativeInventoryReceipt.Poll只观察正常游戏更新，不自行Tick/睡眠/重读。原生Read非原子，异常必须uncertain保留保护。
- 菜单未决时模态，禁止关闭和事务重入；若菜单被替换，世界可用时重建。控制台 `valleyledger_disconnect` 走Game1.ExitToTitle退出再重连，不生成补偿。
- Reset/ReturnedToTitle不能Dispose已提交保护：原版Disconnect会sendFarmhand+强制UpdateLate，旧整根广播需继续阻止，实际Game1.client=null后postfix清理。
- observer走原生Farmer队列，真实排序未测。展示刷新/observer queue失败记录日志，不丢弃已经序列化的实物收据。

## 4. 已有自动验证与边界

- Core 101项；640,000次固定种子移动。新增23项真实运行同份协议的故障模型：重放、丢包、丢ACK、分包/哈希、异常、超时/放弃、nonce、执行前去重。假物品不是游戏验证。
- GameAdapter 18项，实际Inventory/getOne/NetRoot增量/NativeChestContainer，原创合成数据和最小身份夹具。
- NativeSync 30项，实际Farmer/NetFarmerRoot/Chest/原生序列化及保护；新增7项同份生产协议+NativePeerTransfer后端联动（真实取/存、重复、现有堆叠15tick等待、部分容量、丢回包、零空间）。
- 真实Farmer夹具跳过4项初始化/外观：PlayerStatusList.AddSpriteDefinition、Farmer.farmerInit、Farmer.UpdateClothing、AnimatedSprite.LoadTexture；没有修改库存/NetField/序列化算法。测试不是运行的游戏。
- 新断言失败已诊断：空槽新增引用可立即落地，既有堆叠可能15tick；分别验证实际指纹确认与延迟，不规定固定等待。
- Knowledge 26项合成回归及Ruff。Mod Release fresh构建0警告/0错误；已运行全套与打包脚本。测试证据/打包结果看docs/evidence，修改关联源码后必须重跑。
- **PeerTransferRuntime/SMAPI适配器、模态UI、真实传输、旁观者、Disconnect/磁盘保存/睡觉/重连、两台电脑全部未实测。** 不把同份后端实验等同于适配器运行。
- 保护不沙箱任意Mod直接写Items/Stack；原生Farmer delta也可能含背包外字段，真实队列排序和不吞正常字段仍需核对。

## 5. 下一步，不要重复研究根同步

**alpha.4接续优先事项**：当前已有通用Wiki HTML/表格编译和严格C#离线reader，已接八栏目；见10-knowledge-pipeline。fresh Test-All已得Core101 / GameAdapter18 / NativeSync30 / Knowledge60 / Bridge4，仍无游戏/双人实测。更新后必须按源码指纹重跑，不直接信此段。alpha.4源码已提交17ff4c2，干净检出打包、独立解压/hash/程序集名已核对并复制outputs；下一步核对文档记录提交与正常推送。包仍六文件，不附百科数据。

3页缓存研究（土豆140334、河豚134108、铁锭139413）仅留work：铁锭数量冲突/土豆脚本日历缺口保留；完整与可分发条目均0。1892只是候选标题，不是抓取数。BWIKI许可未确认，帮助页无CC证据，rightsinfo空非授权；英文Wiki CC不得套用。HTTP567两次请求已停止，不能换代理/参数绕过。合成许可夹具不是实际授权。

下面alpha.3历史状态可保留作为证据，不能覆盖本段：

1. alpha.3已从干净6d56511源码完成fresh验证/ZIP白名单/哈希/独立目录解压验证，sourceTreeDirty=false。下一步优先隔离游戏与百科，不再重新做协议/根实验或反复打同一包。旧alpha.2不含当前功能，不可混淆。
2. 在隔离环境验证原生UI/基本取放/生成；后续真实双端验证SMAPI原生队列顺序、拾取保护、最后一堆并发、回包前断线/退出、保存/睡觉/重连。保持默认实验关闭直到证据齐全，不把这个默认开关当永久缩小目标。
3. 并行方向（单个agent可顺序推进）：继续百科批量全栏目语义、版本条件/出处与许可及原生展示。不能只做库存就结束。
4. 实验未决锁交互目前连阅读点击也禁用，这是保守实现的UI缺口；需求仍允许阅读，真实游戏验证后可优化。失败日志保留在work，不覆盖失败用例。

## 6. 百科与包/Git

知识管线 scripts/knowledge/lua_literal.py、normalize_snapshot.py：研究索引2150目录/486变体/642送礼/36鱼塘源记录、572诊断。completeEncyclopediaItems=0、releaseEligible=false。不是完整百科。

英文Wiki通用许可CC BY-NC-SA3.0及revision139502证据在docs/evidence/wiki-license-review.json和THIRD-PARTY-NOTICES。不自动涵盖BWIKI缓存/游戏图像；BWIKI分发许可未厘清。普通英文API请求曾403，已停，无绕过；不能把缓存可读当许可。

Git main/origin正确，SHA-256对象格式（远端实际通告），不要重建SHA-1。接续本轮前HEAD为0b67716；alpha.3生产提交6d56511。后续提交/推送状态以实际git log与ls-remote为准。旧元数据备份、反编译片段、研究缓存都在ignored work/research。

alpha.2历史包来自干净5a4d610，不含后续NativeSync/协议。alpha.3包严格六文件白名单，不带游戏/Harmony依赖或Wiki原文，不自动Release。最终用户下载物复制到 `C:/Users/Lenovo/Documents/Codex/2026-12-05/w-m/outputs`，聊天只链接此outputs交付物；源码始终在D盘。目标仍active，不因包/编译通过标完成。

alpha.3测试包：artifacts/alpha3-clean/ValleyLedger-0.1.0-alpha.3-test.zip；SHA-256 `18bea444ae6d8dd6dc67d72e85fbd1a99283f593f28d7c256270524cf4614011`。已复制同名ZIP与.sha256到Codex outputs；包里默认关闭实验客机写入，仍无完整百科。

alpha.4新增源码：scripts/knowledge/{capture_mediawiki,wiki_document,compile_book}.py、source_reviews.json、Core/Knowledge.cs；桥接脚本Test-KnowledgeBridge.ps1。未许可研究book仅work，C#拒绝；最新管线说明见docs/10-knowledge-pipeline.md。

最新alpha.4包：artifacts/alpha4-clean/ValleyLedger-0.1.0-alpha.4-test.zip；SHA-256 `ff94c5bb5e6173ebad5df1c07f1c6d391fd8bec050b82f38a74d07fa17438a55`；干净源码17ff4c2，BUILD-INFO.sourceTreeDirty=false；已复制outputs。包与游戏实际验证严格分开，未测边界不变。
