# 上下文恢复与接续入口

## 2027-01-01：0.2.2 OCR 增量审查收尾（UI-01、INV-07、REL-01）

- **OCR 状态**：用户更新 `OCR_LLM_AUTH_TOKEN` Secret（2027-01-01T14:57:07Z）后，以 `review-base-0.2.0`（`f5cd723`）与 `review/0.2.1-incremental`（`455ffe3`）建立 PR #21；run `53156552982` 完成于 15:22:59Z，历时 13m38s，`10/10 selected files covered`，返回 **19 findings**（18 条 inline + 1 条 summary）。此前 0.2.0 PR #20 的 run `53131664944` 因旧环境模型调用 30 分钟未返回被取消，0 字节 artifact，不代表审查通过。PR #21 只用于审查、不可合并。
- **逐条处理**：`docs/baseline.json` 对 0.2.1 ZIP 的引用已在发布提交 `3b9159b` 解决；`PreviewContents` 口径与 `BoxTabTitle` 缓存/统一见下；其余代码与证据修改如下。findings 中 0.2.1 的历史 `ui-audit-0.2.1.json` 已规范化元数据（完整游戏版本 `1.6.15.24356`、与运行时证据相同的 23 文件源码哈希、`screenshotsLocalIgnored`、把 1707×1067 高缩放试探写入 `doesNotProve`），没有改结果或截图。
- **标题与性能**：`BoxTabTitle` 按 `session.Revision`/箱子数缓存描述符计数与同地点计数；`BoxByToken` 改用同步重建的令牌字典；`PruneBoxes` 不再每 tick 建 HashSet；来源条按修订号缓存源列表与展示名称，重复描述符只在刷新时统计一次；标签页、选箱卡片、页脚、地图标题、详情/列表标题全部改用 `BoxTabTitle`。
- **选箱卡片**：去掉 96px 适配结果硬上限，按 `Fit` 后实际字宽绘制并留 10px 间距，元数据先省略；预览以“种类：”开头，地图详情写“箱内 N 种 · 占 X 格（品质合并预览）”，区分种类与槽位口径。
- **来源条与空箱面板**：来源条剩余宽度 <140px 不绘制，`chipW` 按可用宽度钳制，箭头保持在信息区内；实机检查明确断言每箱计数（初始 `×950/×30/×40`，调整后 `×999/×51/×40`）。空箱面板几何提取为 `Core/BoxEmptyGeometry`：全高布局条件为面板高 ≥150px 且宽 ≥300px，面板始终在列表矩形内（修复 800×480 逻辑几何下 64px 高列表里的越界面板），按钮先收缩而标题保留可达宽度；Core 新增 64–166px 全高度、窄宽度、紧凑最小视口与最小标准窗口的几何检查。无匹配文案改用 `Fit`；标准布局逐箱/汇总偏移常量集中；提示气泡保持原 560px 换行与视口夹取。
- **重新验证**：Core 133/133（新增 1 项空箱面板几何测试，含大量高度/宽度断言）、GameAdapter 18/18、NativeSync 33/33、知识 85 项、桥接 4/4；隔离单人实机 78 项、双进程 localhost 主机 8 项/客机 26 项、UI 审查 30 个状态全部通过；新 DLL 哈希 `43453809…`。README 六张预览图已用 0.2.2 实机捕获重新生成；`ui-audit-0.2.2.json`、新的 `box-workspace-runtime.json`/`box-workspace-localhost.json` 记录同一 DLL 与 23 文件源码哈希。800×480 仍只有 Core 几何测试、无实机截图；不同电脑、并发、断线重连、存读档中取放、物理键鼠/输入法仍未测。
- **分发**：从干净提交 `1aa5d33` 构建 `ValleyLedger-0.2.2-zh-CN.zip`：**1,502,422 字节**，SHA-256 `61041ff0534e38dd59809acdeefe537af6d5737b7d1b082702c79c43138a1821`。ZIP 白名单 15 个条目、逐文件哈希、BUILD-INFO 与生产 reader 通过；`sourceTreeDirty=false`、`localMultiplayerSourcesMatch=true`，包内 DLL `43453809…` 与单人 78 项、双进程 8/26 项、30 状态 UI 审查及 README 截图所用 DLL 相同；ZIP 自身未另行解压安装/启动。离线百科仍为 1,901 条，知识数据 SHA-256 `14f75f93…`。见 [分发证据](evidence/distribution-0.2.2.json) 与 `downloads/ValleyLedger-0.2.2-zh-CN.zip`；Release `v0.2.2` 见 https://github.com/4evour/Valley-Ledger/releases/tag/v0.2.2。

## 2027-01-01：0.2.1 全界面实机审查与排版修复（UI-01、INV-07、REL-01）

- 用户查看 0.2.0 实机截图后指出文字挤压/紧凑问题，并要求不是只修三处而是全部检查，UI 要与原版类型一致、美观。据此在隔离静音真实游戏中审查 1440×900 标准、1280×720 紧凑、1148×728 最小标准窗口共 30 个状态，原始截图保存在 ignored 的 `work/runtime-ui-audit-20270101/screenshots/`。
- 修复：逐箱标签关闭 X 不再压字（标签预留关闭按钮宽度、短描述区分）；来源条名称与逐箱数量分开绘制，数量不再被省略号截断，箭头加大；选箱卡片改为标题/容量与适配/内容三行并按物品种类聚合，搜索占位和地图说明重新对齐不截断，标题/副标题/搜索行不再遮挡，增加“已选”标识；紧凑工具栏使用短标签/窄内边距，数量框 86×44、金额按钮加宽、操作按钮高 44，修复“1/全部/数字”裁切；空箱面板按钮不再压说明，极窄紧凑列表用横向空态；无匹配与空箱文案区分；最小标准窗口在逐箱模式与汇总来源条下都保留文章首行；禁用按钮提高文字对比度。
- README 预览图全部替换为 0.2.1 实机截图（从实机 UI 层渲染目标裁剪/压平，不包含个人路径或真实存档）：`docs/images/box-summary-preview.png`、`box-partial-preview.png`、`box-picker-preview.png`、`box-tabs-preview.png`、`box-compact-preview.png`、`encyclopedia-preview.png`。实测环境 1.6.15 / SMAPI 4.5.2，测试 DLL `f5dc17ee…`。完整审查记录 [ui-audit-0.2.1.json](evidence/ui-audit-0.2.1.json)。
- 回归：Core 132/132（补紧凑控件最小尺寸断言）、GameAdapter 18/18、NativeSync 33/33、知识 85、桥接 4；官方单人实机 78 项通过；本机双进程 localhost 主机 8 项/客机 26 项通过（目标存入/取出、跨箱自动 30+5 与自动存入，守恒）。0.2.1 功能与协议较 0.2.0 未变。800×480 逻辑窗口只有 Core 几何测试，没有实机截图；不同电脑、并发、断线重连、存读档中取放、物理键鼠/输入法仍未测。OCR runner 在 0.2.0 PR 因模型调用 30 分钟超时被取消；0.2.1 的增量审查后来在 0.2.2 补跑成功，见上方 0.2.2 节。
- 分发：从干净提交 `455ffe3` 构建 `ValleyLedger-0.2.1-zh-CN.zip`：1,500,128 字节，SHA-256 `5f816962a473b995d06926475db3cbe2fdaec3877a6bfa65bd603dcf2a7053fa`。ZIP 白名单 15 个条目、逐文件哈希、BUILD-INFO 哈希、生产 reader 均通过；`sourceTreeDirty=false`、`localMultiplayerSourcesMatch=true`，包内 DLL 哈希 `f5dc17ee…` 与 30 个 UI 审查状态、官方单人 78 项及双进程测试 DLL 一致；ZIP 自身未另行解压安装/启动。线上标签 `v0.2.1` 与 Release 发布见 [分发证据](evidence/distribution-0.2.1.json)、`downloads/` 与 https://github.com/4evour/Valley-Ledger/releases/tag/v0.2.1。

## 2027-01-01：0.2.0 跨箱汇总与逐箱工作区（INV-07、UI-01、MP-01/02、REL-01）

- 已按用户确认逻辑直接实现正式 C#：默认“跨箱汇总”保留全部支持箱子共享和跨箱自动取放，选中物品显示可点击的“所在箱子”逐箱数量条，自动操作结果逐箱列明实际箱子和件数；“逐个箱子”可多开标签、切换/关闭/添加，每箱只显示并操作自己的物品，取出不补数、存入不转存，重开菜单回到汇总。原生选箱面板含地点、搜索、只看放得下、箱内预览和原版世界地图区域小图；地图不是房间平面图。
- 协议升至 v2：`PeerTransferMessage.Target`、`BoxDirectory.cs` 分页目录、`TransferNarrative.cs` 结果文案；`Target` 纳入 `Operation`/`SameIntent`/客户端响应校验，策略握手要求版本 2，旧版被明确拒绝。目标令牌绑定房主活箱子引用及地点/坐标锚点；移动/替换/删除/忙碌/无该物品时零移动，不进入自动候选集。客机对限流后的库存/目录刷新做最多 5 次、间隔约 1.2 秒的自动重试（由双进程实测暴露并修复）。
- 无新存档字段、modData、持久中转、设置、WebView 或游戏素材分发。核心新文件：`Core/BoxDirectory.cs`、`Core/TransferNarrative.cs`、`Runtime/LedgerSession.Boxes.cs`、`UI/LedgerMenu.Boxes.cs`；测试新增 `BoxWorkspaceChecks.cs`。
- 验证：Core 132/132；GameAdapter 18/18；NativeSync 33/33；知识 85 项与桥接 4 项通过。隔离静音单人实机 78 项（新世界、合成箱）：来源条、逐箱 49/120 部分存入、余 71 只进第二箱、逐箱取 50、三箱标签/关闭、选箱搜索/原版地图、紧凑布局与重开回汇总，总数守恒。本机双进程 localhost：客机目标存入只进森林箱、目标取出只减该箱、跨箱取出 30+5 与自动存入均守恒且提示列明；主机/客机结果 passed。详见 [单人实机证据](evidence/box-workspace-runtime.json) 与 [双进程证据](evidence/box-workspace-localhost.json)。
- 边界：不同电脑、并发操作、断线重连、存读档中取放、物理键鼠/输入法、房间级地图、手柄/分屏/其他平台、任意 Mod 兼容仍未测；`twoComputerTested=false`，离线百科仍为 1,901 条且完整栏目未完成。当前需求状态见 [traceability](traceability.json) 与 [设计/实现文档](12-chest-container-selection.md)。
- 分发：从干净提交 `71c2c42`（PR #20 合并提交 `a38edf6` + 测试告警清理）构建 `ValleyLedger-0.2.0-zh-CN.zip`：1,498,810 字节，SHA-256 `cc74c16819150698afdc63e141e5f271c2737ac724945d9e8770c2e3ccfb5eb1`。ZIP 白名单 15 个条目、逐文件哈希、BUILD-INFO 哈希、生产 reader 均通过；`sourceTreeDirty=false`、`localMultiplayerSourcesMatch=true`，包内 DLL 哈希 `87b83d65...` 与隔离实机及双进程测试 DLL 相同；ZIP 自身未另行解压安装/启动。线上标签 `v0.2.0` 与 Release 发布记录见 [分发证据](evidence/distribution-0.2.0.json) 和 `downloads/`。
- OCR：PR #20 的 OpenCodeReview workflow（run `53131664944`）已触发，但模型调用长时间未返回，job 在 30 分钟上限被取消（`code-review` = CANCELLED/timeout）；未产出审查结论或发现项。用户告知 OCR 模型/工作流正在另一对话调整；本轮发布不把超时冒充审查通过，后续工作流恢复后可重新运行。

## 2027-01-01：跨箱汇总 + 逐箱标签页需求确认与原版素材原型（历史原型记录）

- 用户确认的产品逻辑：**跨箱汇总是主要、默认入口**，全部箱子默认共享，保留原有跨箱自动存入/取出；**逐个箱子是次要功能**，支持同时打开多个箱子，每个箱子只对自身执行存入与取出，不跨箱凑数/转存。位置小图保留并复用原版地图；HTML 只用原版素材且仅本机预览。决策已写入 [设计文档](12-chest-container-selection.md)。
- 本机原型位于 ignored 的 `work/chest-picker-prototype/prototype.html`（截图在 `work/chest-picker-prototype/final/`），从本机 1.6.15 游戏资源解包原版物品图标、箱子贴图、菜单 9-slice、关闭按钮和世界地图；不再使用自绘物品/箱子图标。原版素材不提交、不随包分发。原有的 docs/prototypes 合成素材原型已删除。
- 原型实现：默认跨箱汇总含搜索/品质/来源条，120 木材自动存入分成 49+71、1200 木材自动取出跨 3 箱且守恒；逐箱模式支持多标签页，单箱存入 49/120 部分成功、其余 71 留在背包且不转存，随后在第二箱只存入该 71；单箱取出只减该箱；选箱面板有搜索/只看放得下/空箱、原版地图农场区域小图；百科模式和 1440×900 布局已检查。仅浏览器原型，不是 C# 或游戏/联机验证。
- 未改任何 Mod 源码、协议、存档或现有安装包；未提交/推送。下一步：用户先确认本机原型观感，再把两套操作路径、逐箱目录/目标令牌与协议改动落到原生 UI 和联机实现。位置小图当前只到原版世界地图的区域级，未做房间内部图。

## 2026-12-28：0.1.3 联机取放基线修复（INV-03、MP-01、REL-01）

- 用户录像中，非房主点击“箱子→背包”和“背包→箱子”都停在 `baseline-changed`。根因是基线指纹把 `Tool.swingTicker`、`Object.scale` 等不会得到原版同步的本机字段、以及列表未使用的底层容量算入，带工具的客机与房主镜像必然不一致；不是权限或按钮问题。
- 最小修复只改 `NativeInventorySync.Fingerprint`：覆盖最大格数、逻辑槽位数、每个槽位是否为空、物品类型和该物品的同步字段，忽略本机显示／动画字段与底层容量。传输协议、权限、消息、UI、持久化与物品移动均未改。
- 验证：NativeSync 33/33（新增 3 项）；完整自动回归 Core 128 / 安装程序集 18 / 原生根 33 / Python 知识 85 / 桥接 4 通过；隔离静音、本机双进程 localhost 中，带 6 件真实工具的客机取 7／存 3 成功，木材总数保持 85、工具保留，双方结果 `passed`。详见 [联机基线修复证据](evidence/native-transfer-baseline-fix.json)。
- 边界：仅验证本机双进程 localhost 与程序化菜单回调；不同电脑、并发、断线重连、存读档中取放、物理键鼠和生成模式未测。0.1.3 保留 0.1.2 的游戏原生日历入口和 1,901 条离线百科。
- 0.1.3 中文安装包由干净提交 `6a2bcb0` 构建：1,472,373 字节，SHA-256 `55238db99c6461831b4570987ef8daa62d76dc7257991bab6dac49b519ff968c`，白名单、逐文件哈希、BUILD-INFO 哈希与生产 reader 检查通过；ZIP 本身未重新安装到游戏启动。见 [分发证据](evidence/distribution-0.1.3.json) 与 `downloads/ValleyLedger-0.1.3-zh-CN.zip`。

## 2026-12-28：0.1.2 原生日历入口（UI-01）

- 原生万物簿右上角新增“日历”按钮，标准布局与紧凑列表／详情都可直接点击。它打开游戏自带的原版日历，而不是复制生日、节日或活动逻辑；玩家不用再前往商店。关闭或按 Esc 后回到原来状态下的万物簿。
- 外层仅使用游戏原版菜单并做了两处保护：打开时临时保护公告板首次提示标记，避免只查看日历就消耗该提醒；关闭、窗口缩放、保存和离开世界时正确退出并返回。无新配置项、持久化结构、存档字段或网络消息，也未改原版日历内容或添加跨季节视图。
- 验证：Release 构建 0 警告 0 错误；3 项接线检查；完整自动回归 Core 128 / 安装程序集 18 / 原生根 30 / Python 知识 85 / 桥接 4，均 0 失败；独立后台桌面、静音、隔离存档中星露谷 1.6.15／SMAPI 4.5.2 的 37 项程序化检查通过（含打开日历、28 天格、当前季生日与活动、渲染、关闭回到同一万物簿，以及原有取7/存3流程）。详见 [原生日历入口证据](evidence/native-calendar-0.1.2.json)。
- 0.1.2 中文安装包由干净提交 `dcb5f6f` 构建：1,472,285 字节，SHA-256 `8e6069b0de14ac2e9bf8f6c888360d8396305a7a4c68ba2b20c7467c506fcbd0`，白名单、逐文件哈希与生产 reader 检查通过；包内 DLL 与隔离实机测试 DLL 一致，ZIP 本身未重新启动。见 [分发证据](evidence/distribution-0.1.2.json)。
- 边界：日历为游戏原生当前年份／季节视图；程序化回调验收不等于物理键鼠、输入法或本版联机实测。0.1.2 沿用 1,901 条离线百科与既有联机结论，未重测联机。

## 2026-12-21：面向新玩家的文档补强（REL-01、UI-01）

- README 的两张界面预览图更新为 0.1.1 隔离测试存档的实机截图（库存/取放选木材，物品百科搜索果酒并查看加工栏目）；图注和截图说明同步，不再展示旧版“开发构建”界面。
- [中文安装说明](INSTALL.zh-CN.md)增加“第 0 步：先安装 SMAPI”的首次使用步骤，覆盖首次启动、下载解压、Windows 安装脚本和 Steam 启动项；README 的前提处加了指引。
- 仅改文档和截图：未改 Mod／百科内容，未重新打包或重发 Release；未进行新游戏或联机验证。已同步到远端 `d1edf02` 后在此基础上修改。
- Check-Docs 的 71 条本地链接和 15 项需求引用通过；同时报出既有 `native-sync-tests-provenance.json` 对 `PeerTransferClient.cs` 的哈希失配（上游已存在，本提交未改源码／证据，需另行重跑并刷新，不能只改哈希）。

## 2026-12-16：0.1.1 修复版（UI-01、INV-01/03、MP-01、ENC-01、REL-01）

- 快进同步上游 `448786e` 的 24 个提交。包括小窗口原生布局、筛选选择恢复、打开键回退、客机未知结果处理、房主库存快照一致性，以及 Lua、PowerShell 5.1 编码和 CI 修复。离线百科仍为 1,901 条。
- Windows 自动回归、成品包构建、生产资料读取及 ZIP 白名单／哈希校验通过。中文成品 ZIP 和 SHA-256 校验文件作为 `v0.1.1` Release 附件分发。
- 成品 ZIP 在 Windows 独立后台桌面、静音、隔离存档中完成星露谷 1.6.15／SMAPI 4.5.2 单人实机冒烟：标准→紧凑→标准布局、百科搜索／展开、取 7 存 3，木材始终共 85。见 [0.1.1 验证证据](evidence/release-0.1.1.json)。使用原生渲染及程序化回调，未验收物理键鼠、输入法或本版联机；不同电脑、并发和断线重连仍未验证。

## 2026-12-06：0.1.0 正式版与仓库同步（REL-01、UI-01、ENC-01/02/03/04）

用户明确将当前版本作为正式版，对外使用0.1.0，不再称测试版或开发预览版。保持历史版本、原始证据和实际未验证边界；正式命名不是增加了新的联机通过证据。

- manifest、程序集版本、SMAPI启动提示、安装文档和中文入门统一为0.1.0；百科仍1,901条。
- README改为下载、三步安装、功能操作、两张用户授权截图、百科内容、更新与反馈。正式ZIP及SHA256放downloads，提供直接下载，玩家无需自行构建。
- 0.1.0已通过Release构建、实际资料reader及ZIP白名单／逐文件哈希检查。隔离启动器已更新并启动，SMAPI日志确认加载0.1.0、隔离路径与本进程静音。旧进程在执行更新前已退出；已有存档文件先备份，未声称保留未保存的当天操作。
- Git历史按alpha.10、alpha.11、alpha.12与正式0.1.0分开补录；使用真实当前提交时间。历史安装包和证据保持原值，补录源码按功能组织，不冒充旧包逐字匹配的原始源树。详见VERSION-HISTORY.md。
- 不自动发布GitHub Release；用户授权上传代码、截图及已审计正式ZIP到既有4evour/Valley-Ledger仓库，不强推、不覆盖远端工作。已推送main并核对远端：alpha.10 `68bb3fa`、alpha.11 `d15c673`、alpha.12 `105817d`、正式0.1.0 `e60a84f`。下载直链HTTP200，两张截图及1,462,321字节ZIP在远端存在，仓库About简介已更新；见evidence/github-sync-0.1.0.json。


## 2026-12-06：alpha.12 重点百科补充（ENC-01/02/03/04、REL-01）

按用户批准顺序完成本批工艺制品、工具升级、实际运行机器、材料反向关系与常用遗漏条目接入；复用本地已审查中文Wiki快照，运行时仍本地只读。

- 正文1,863 → 1,901条，新增38条，旧条目全部保留。27个工艺制品基础ID全部有文章；果干、蘑菇干与针对性鱼饵使用已核对中文名称供目录检索，不更改实物名称或实例属性。
- 六类工具共用表接入28行等级资料，保留各等级价格／材料／能力及两天升级、逐级要求；23处材料反向关联。37个工具ID中36个有文章，灯笼没有已审查正文。
- 39个原版实际运行机器ID全部有文章，182个“机器与设施”注册项不等于182台生产设备。木桶来自本身文章，蘑菇盒子来自山洞的蘑菇章节；132行机器表、53处原文操作关联，涉及221种输入物品、106种输出物品；36个机器的99块原文移到用途／加工。2行未可靠解析关联，保留缺口，不伪造配方。
- 通用机器原料按有限已审查产物组合及原版类别／标签展开279处；烘干机排除葡萄和红蘑菇。修正旧版3块错误正向关系，葡萄→葡萄干保留。被动生产设备不伪造投入物，陈酿按成品酒／奶酪作为输入，不把其制作材料当木桶输入。
- 打造／烹饪接入226行（原222行），159种原料（原109种），新增402块材料配方用途（原288块）；254处任意鱼／蛋／奶关联经过原版烹饪配方核对。保留数量、解锁、例外及原脚注，0行配方跳过。
- 两种药品仅提取哈维诊所对应商品行，避免把整个诊所页当物品文章；购买价格、效果、开放购买条件随行保留。

用途有内容595 → 659条、加工246 → 313条、获取1,855 → 1,892条。文章数与栏目有值数均不代表百科完全覆盖；其他未审查资料、未覆盖栏继续保留“暂无资料”，来源解释仅在来源。原始游戏导出和Wiki缓存仅在ignored work，随包只有经过现有许可审查的加工资料。

证据：evidence/knowledge-priority-alpha12.json、knowledge-coverage.json、item-category-audit.json；范围是离线内容、原版数据约束及旧事实保留，未进行新游戏或双人联机实测。历史alpha.11及alpha.8证据保留。分发结果以evidence/distribution-alpha12.json和实际ZIP为准。


alpha.12成品已构建：Mod与生产reader均0警告0错误，reader接受1,901条；5项补充／4项机器／3项配方检查、17项C#reader/渲染检查及8文件Ruff通过。最终ZIP含15个白名单文件，1,462,529字节，SHA256 `cb2bd53265bc2688ebe02f8e2855bc5194bc8eba017c3d026b72a5ca8668b232`，逐文件hash、数据／覆盖／优先级审计哈希一致。见evidence/distribution-alpha12.json。

隔离测试启动器已指向最终alpha.12包并通过语法与CheckOnly检查；检查时旧alpha.10游戏仍在运行，因此没有替换正在使用的Mod、没有重启游戏或改存档。用户保存退出后点击同一个“启动测试农场.cmd”即可校验并更新隔离Mod。没有新游戏／联机实测，不覆盖正式Mods，未提交／未推送／未发Release。

## 2026-12-06：alpha.11 体验修正（INV-01/03、UI-01、ENC-01/02/03、MP-01、REL-01）

用户实机反馈：取放是重点，箱内数量与方向不清；拒绝真实取放开关；字号放大并增加边距；版本／快照／覆盖说明只留来源，空栏目只写“暂无资料”；整理全部物品分类，果酒与矿物必须能检索；不能仅修南瓜。

源码已实现：库存／百科独立明确入口，按原版数据核对全注册目录2,446条，25个展示分类（另有全部物品），分类面板分两页、暗底数量角标、选中来源与数量、1／全部、方向按钮。百科中的在库物品能跳转真实库存记录；取放从原箱实例执行。真实取放固定启用，删除配置开关和设置入口，旧关闭值不再生效；生成仍独立默认关闭，原版保护与握手保留。原生字体统一放大15%，换行／行距／滚动／按钮／输入框留白同步，展开阅读隐藏背包和操作。

分类依据、全类数量和真实正文缺口见[物品目录与分类依据](11-item-categories.md)及evidence/item-category-audit.json；不是按用户举例逐类追加，也不把注册条目数冒充可获得物品数。

百科仍1,863条，69种种子树苗等重排311块，559个物品重排815块购买／获取／来源说明；按明确字段和原文搬移，未推导种植日期或新关系。原有事实经已知商人／季节图标、网页排序属性和空白规范化后全部保留；用途有内容595条（此前548），获取1,855条（此前1,833），不是全百科已完成。见evidence/knowledge-planting-v1.json与knowledge-coverage.json。

必要验证：3项种植／通用归类／显示清理检查、17项reader/渲染状态检查、相关Python Ruff通过。一次独立静音游戏进程原生draw与回调完成取7存3守恒、果酒搜索、果酒／钻石分类、全目录分类非空、正文与取放区域间距；游戏进程已自动退出。该检查不是物理鼠标或双人联网证据。本轮最终分类细化和两页入口发生于该冒烟之后，另有4组分类回归及2,446条目录离线核对，以最终构建验证接线，不声称新分类面板已实机目视验收。见evidence/ui-transfer-alpha11.json。

用户正在体验的进程仍使用alpha.10；本轮没有结束该进程或修改其存档。alpha.11新包已构建，ZIP白名单和逐文件hash通过：artifacts/distribution-alpha11，1245651字节，SHA256 `2f4ec3dfe6cf55d817ffaa371864a76716487c420a07e322502974ed965d767f`；见evidence/distribution-alpha11.json。同一个测试档的“启动测试农场.cmd”已改为先检查游戏退出，再核对新包hash并更新隔离Mod、可见启动；未改正式Mods或用户存档。源码未提交／未推送。历史alpha.8联机证据不等于alpha.11已测。


## 2026-12-06：alpha.10 百科配方与武器栏目（ENC-01/02/03/04、REL-01）

alpha.10成品已构建并核对：Mod／reader均0警告0错误，reader接受1,863条，ZIP白名单与逐文件hash通过。包在artifacts/distribution-alpha10，大小1236040字节，SHA256 `15a58ead3cb331369a6733c65ecb2217a1d4eca0aa8421f42c204c4f3b8692fc`。本轮基于当前工作树构建，BUILD-INFO如实记录sourceTreeDirty=true；未提交／未推送、未发布Release、未重启游戏。见evidence/distribution-alpha10.json。

用户要求开始开发，优先作物、材料、武器、鱼类和机器；沿用本地已审查Wiki快照，不逐物品手写或重新搜索。新增recipe_articles.py：从“打造／烹饪”共用页接入222条明确配方，给109种材料新增288块用途说明、222种产物补配方获取；239处原表已有的相同配方不重复追加。完整保留材料与数量、产物原文数量、解锁、同行条件和实际引用的脚注，不复制风味描述／图片；通用类别不展开，合并行／不明产物／缺脚注按页和行留诊断（本轮10行跳过）。

68段武器总览原文按获取或锻造移入获取／加工，属性保留概览；已知技能／职业图标杂字移除，彩色加工品图标文字转中文，品质与价格保留，未知物品图标名称保留。1,863条原条目全保留，866块仅作显示文字调整；旧块经所列显示规范化全部可匹配，不声称原始文本逐字不变。完整百科仍为false；本轮没有增加服装／家具条目。

3项配方针对性检查、4项相关机器检查、12项HTML解析检查及4文件Ruff通过；生产C#reader接受新数据。详见evidence/knowledge-recipes-v3.json与knowledge-coverage.json。本轮不启动游戏、不重测联机；已有本机联机记录保持历史证据。新包状态以evidence/distribution-alpha10.json和实际ZIP为准，记录不存在时不得宣称已完成分发。源码未提交／未推送时按真实Git状态说明。


## 2026-12-06：恢复需求核对与百科重点

用户已明确恢复项目，并要求先核对需求、查看典型百科样例，再按需求开发；减少过多测试，只保留改动相关的必要验证。百科优先面向作物、材料（用户表述“物质”）、武器等使用场景多、信息量大的物品；服装家具不再作为扩充条目数的优先方向。既有条目保留，不把优先级调整自行解释为取消原有栏目或最终范围。

本轮从alpha.9随包ledger.json选取南瓜、上古水果、铁锭、小桶、河豚及银河剑供用户审阅；整理显示与当前游戏实际界面改动区分，现有资料与待补内容区分。样例审阅前不自行确定新的最终百科完成门槛。

基线 v0.2，2026-12-05。每次恢复后先读当前代码与已有证据，不机械重复全套验证。

## 2026-12-06：项目目录与 Codex 工作区

用户确认正式英文名为 Valley Ledger，并要求文件夹同名。项目已从 `D:/StardewItemAssistant` 更名为 `D:/Valley Ledger`；后续从新路径继续。代码标识仍为 ValleyLedger，GitHub 仍为 4evour/Valley-Ledger。当前功能版本仍为 alpha.9；本轮处理目录与工作区，并接续功能梳理讨论。

## 2026-12-05：用户要求存档暂停（优先于后文）

用户准备关机重启，并明确要求如果只剩补充内容就先存档停止；认为现有1,800多条可先使用。当前停在0.1.0-alpha.9，不继续自动开发、采集、构建或启动游戏，等待用户明确恢复。此决定覆盖此前“持续开发不要停止”的执行安排，但不把完整原需求标记完成。

现有1,863条是已有百科条目数量，不代表所有物品或所有栏目完整。覆盖报告中获取有内容1,833条、用途548条、加工240条；栏目空缺既可能不适用，也可能尚未采集，不能一概当作没有用途。仍保留completeEncyclopedia=false、completeItems=0。当前包可先体验，完整百科仍有后续工作。

暂停前源码与分发记录已推送至GitHub main（896eb3e）；现有alpha.9成品包和中文说明保留于聊天outputs及项目artifacts/distribution-alpha9，不重新打包。暂停前检查无星露谷/SMAPI游戏进程；剩余项目Roslyn编译缓存进程已关闭。没有启用Docker、虚拟机或更改BIOS；用户所述其他游戏踢出原因未调查，不能认定与测试有因果关系。

恢复时从本节和alpha.9证据继续，不重复此前本机联机测试。上次仅只读研究工具共用升级表，尚无实现修改；下一步如需继续则按等级精确匹配材料、费用与能力，不以条目总数冒充完整性。
## alpha.9 当前接续（优先于后文历史）

GitHub同步已恢复：本轮普通push成功把main从0a0c331推进到d87dc05，包含此前待推送的alpha.8与本轮alpha.9全部源码和分发记录。旧低速超时已解除，不要继续把它当当前阻塞；不强推、不自动Release。

alpha.9已从干净源码0b2a4f8构建：生产reader接受1,863条，Mod/reader均0警告0错误，ZIP白名单/逐文件hash与覆盖报告一致性通过。包1,220,531字节，SHA256 `0a5224a9cfc30e1d466ec22b41964cd573fc824589c9dcfd5e1c59cd6d0c8b23`，在artifacts/distribution-alpha9；ZIP/sha256/中文先读我/安装与更新说明已复制聊天outputs。见evidence/distribution-alpha9.json，不自动Release；GitHub同步状态以实际push结果为准。

本轮继续百科实际内容，没有重启游戏/扩测试平台。生产 **1,863条**，新增果酱(O344)和腌菜(O342)，通过机器明确产物链接+共用页标题完整名称分项+游戏目录唯一名称绑定，标为shared_named_output_article并保留两种制品各自条件；没有猜编号、近似图像或类别展开。

`wiki_document.py`补齐“用途/使用/用法”“获取途径”“加工产品/制品”等栏目路由，作物生长属性进专属，鱼塘子节仍继承专属。笔记/注释不再整体丢弃。`machine_articles.py`从8个机器页29条明确表行补充24种原料的加工与26种产物的获取，机器说明、辅料、概率、原表数量、脚注均保留；合并/模糊行不强配，任意水果/蔬菜不展开。原1,861条全部保留且原文字块零丢失；78条已有物品增加184块，656块仅调整栏目。加工有内容191→240、用途538→548、专属905→961；这些不等于完整覆盖。完整物品计数仍0，不标goal完成。

4项本轮身份/条件检查、12项相关HTML解析检查、5文件Ruff检查及格式、实际生产C#reader读取1,863条已通过。证据`evidence/knowledge-relations-v2.json`，覆盖报告同步。没有重跑全矩阵，不把原alpha.8本机联机结果冒充新游戏测试；本轮生产C#源码不变。

alpha.9包与GitHub同步状态以`evidence/distribution-alpha9.json`和实际ZIP/push结果为准；文件尚不存在时不可声称已完成打包。本地源代码仍D盘，原始Wiki、SDK、辅助Mod、存档不推送。下一步优先工具/通用页与未覆盖栏目，保留源条件和缺口，不逐物品手写、不用条目计数冒充全部字段完成。

## alpha.8 当前接续（优先于后文历史）

GitHub同步待重试：本轮两次普通push均因20秒低速超时失败；本地alpha.8源码634656c和分发记录1d3c2cd已提交，不声称远端已有alpha.8，不更改代理、不强推。包及报告在聊天outputs可直接使用。

alpha.8已从干净源码634656c构建完成：百科reader接受1,861条，Mod/reader均0警告0错误，ZIP白名单与逐文件hash通过；1,188,802字节，SHA256 `99544669c38123f520def955898da4975661bcc56671cd8bc8f2bc4fe5a1eea8`。文件在artifacts/distribution-alpha8，已复制ZIP/sha256/中文入门/安装说明/本地联机报告到聊天outputs。详见evidence/distribution-alpha8.json。当前不自动Release；推送状态以实际结果为准。

用户最新要求已落地：联机真实取放新安装默认开启；旧配置显式关闭保留，生成仍默认关闭、房主开启。已更新基线、设置提示与安装说明，不再要求新安装双方手动开实验选项。

**本机双进程正常联机已经通过**：两个独立游戏/SMAPI进程，原版LAN localhost加入，静音、隔离Mods与新档，无Docker、不动正式存档。箱内80木材+客机5，取7后73+12，存3后76+9，两端一致、总量85；房主明确开生成后客机新增4，箱内仍76。生产原生菜单回调和真实SMAPI prepare/commit/ack，客机绘制243次。测试进程均已退出。证据`evidence/local-multiplayer-alpha8.json`保留全部生产C#源码与测试DLL指纹。测试时是alpha.7开发程序集；alpha.8仅后续版本元数据/百科/文档变化，不能说成品ZIP重启过。不同电脑/Steam转发、并发、断线保存重连仍未测，不扩测试平台。

生产百科 **1,861条**，原1,824条逐条保持不变，新增37条。`subject_images.py`仅取信息框主体图像；`fingerprint_subjects.py`在本地归档内存解码，精确唯一匹配游戏sprite；提交的证据只含hash/文字/尺寸，不含图像。`subject_articles.py`固定快照、页面hash、当前游戏版本/名字/索引/纹理/尺寸及唯一像素绑定，共用页保留变体条件，不猜编号、不做近似匹配。常见蛋/大鸡蛋、两种诡异玩偶、部分史莱姆蛋等新增有来源资料。完整栏目仍未完成，不能标goal完成。

只做相关两项主体身份回归、Ruff、Mod构建/实际book reader与ZIP核对，不重跑全矩阵。alpha.8分发最终状态以`evidence/distribution-alpha8.json`及实际ZIP为准，尚无该文件就不能声称已打包/推送。

## alpha.7 当前接续（优先于后文历史）

生产离线百科已更新为 **1,824 条**，旧1,490条全部保留。新增334条：上衣278、下装14、家具39、普通物品2、帽子1。`collection_articles.py`从裁缝共用页逐表格行提取，重名上衣再核对本机游戏spriteIndex；不复制描述列/图像/邻行内容。配方保留“每次一布料+一种线轴材料”、五彩随机和创建角色上衣染色限制。名称先精确匹配，仅无候选时做NFKC与紧邻汉字排版空白归一化，不模糊/同义词/序号猜配。

本机目录扩为2,446条（WP/FL/M此前未计入）；这里是分母修正，不表示所有这些类别已有百科。壁纸/地板的原站图标哈希已在内存计算，但与游戏原纹理裁剪不一致，**零款式通过绑定，不能按编号强配**。`fingerprint_decor.py`仅为开发诊断工具，图片不保存、不打包；当前源码编译器不使用此诊断结果。

安装包新增Windows记事本可读的`先读我.txt`，保留完整中文说明和游戏内设置/帮助。分发入口增加随包百科与覆盖报告的版本/数量/SHA256一致性检查。房主与队友同一包；百科本地只读，玩家不用开发环境；GitHub Code Download ZIP仍为源码，不能冒充成品包。

版本0.1.0-alpha.7已从干净b7462b4源码构建：Mod和reader均0警告0错误，生产reader读取1824条成功，ZIP白名单/逐文件哈希及覆盖报告一致性检查通过；Ruff和两项针对性身份/表格条件检查通过。包为artifacts/distribution-alpha7/ValleyLedger-0.1.0-alpha.7-zh-CN.zip，1,161,384字节，SHA256 0122936f715fb03737648b03d021d47e892af0124f0af6bd879e60c12689656c。ZIP/校验文件/两份说明已复制到聊天outputs。证据见evidence/distribution-alpha7.json。不重新跑全套矩阵/启动游戏。最新隔离目录导出进程已自动退出，未加载农场。此前alpha.6两次push失败已恢复：本轮普通push成功，远端main从a4fc4c9更新到0749d2f，含alpha.6及alpha.7全部源码和分发证据。不自动发布GitHub Release，成品ZIP在聊天outputs；GitHub Code Download ZIP仍只是源码。

下一步仍是百科实际覆盖/缺少栏目和可用性，完整百科未完成、双人实测未做；不要因交出预览包标goal完成，不要求用户为未测场景搭环境。

## alpha.6 最新变更（优先于后文alpha.5历史）

原生菜单已加“设置 / 帮助”：生成开关（房主）、快捷键捕获（立即保存/生效）、联机实验取放选项（保存后重新进农场生效）、内置滚动帮助。LedgerSession.Preferences.cs分离已保存偏好和活动会话，不重置进行中的事务；改其他设置不覆盖待生效联机偏好。仍默认关闭、双方显式开启、不宣称双人验证。

百科现为1,490条，原1,486条全部保留；以原文分类消歧新增锚古物/家具、鸡雕像古物、???帽子，逐物品保存identityBinding。47项名称歧义留缺口，86份重定向去重。资料版本identity-v2；原版家具可以是F/BC/O，不能以分类一律当F删除条目。本轮失败的首次分类尝试仅在work中被后续结果替换，未分发缩水结果。

本轮设置界面静音隔离快速冒烟已通过：实际游戏/SMAPI共16项相关检查、原生菜单draw94次，进程已自动退出。验证新菜单打开/帮助绘制/房主生成开关/键位捕获/偏好保存互不覆盖，活动联机设置没有被立即改动。不是物理键鼠/IME/目视布局验收，也没有双人、保存重载实测；见evidence/native-settings-alpha6.json。只做本轮必要检查和新版本包，不重跑旧全矩阵。

## 当前最高优先级（覆盖下文历史接续顺序）

用户明确：首先解决随包离线百科从0到实际覆盖，随后做好一体化分发包，方便他人解压到Mods使用。只做必要构建/快速冒烟；测不了的双人场景不阻塞、不要求用户搭环境，简要保留未测说明即可。所有游戏辅助进程仅本进程静音。已发现官方中文Wiki的现成离线快照，正在适配批量正文，不再逐页手写。

alpha.4 后续真实隔离运行：第二次19项单人快速冒烟通过（work/runtime-solo-alpha4/runtime-report-attempt2.json），包括原生菜单实际绘制、四类箱子扫描、真实取7存3及独立生成4；测试进程已退出。没有双人实测/物理键鼠目视验收，不能把单人结果当联机验证。第一次是夹具构箱错误，仍留原失败日志；不覆盖历史包生成时记录。


## alpha.5 当前百科与分发接续

**最高优先级已取得实质结果**：`src/ValleyLedger/assets/knowledge/ledger.json`现含1,486个可离线阅读的物品条目（不是0）。原始现成快照v2.0.0已完整下载并SHA256验证，2,301页中文文本输入只在work/wiki/official-snapshot-v2；不再抓限制访问的BWIKI，不安装第三方阅读器。快照归档SHA256为9b7a965819651aa78639c4c8c3b83e0136ea0c976add9dea834b959ae277313f，之前摘要中另一个hash有误，不沿用。

- import_offline_snapshot.py流式只取文字/元数据；compile_offline_snapshot.py用本机游戏注册目录的唯一准确中文名绑定，木材/石头两条例外避免废弃ID；52项名字歧义未猜配；85项真正相同的重定向文章去重；建筑类非物品过滤。不可把完整列覆盖当作已完成。
- 授权依据是**官方中文每页footer-info-copyright明确的文字专属CC BY-SA3.0声明**；2,301页均匹配。仓库通用NC-SA声明及图标冲突明确记录，不套用它覆盖原文文字声明，不套英文Wiki许可给BWIKI；范围仅事实文字/表格，移除图像/风味描述/脚本/游戏描述列。
- docs/evidence/official-zh-text-review.json、knowledge-coverage.json及docs/KNOWLEDGE-LICENSE.md记录来源、哈希、署名、修改与边界；代码MIT和百科BY-SA分开。实际reader已接对应站点/许可，快照发布不再冒充采集时间。
- 分发入口scripts/Build-Distribution.ps1；旧Build-TestPackage入口改为兼容转调。只构建、读取实际book、ZIP白名单/hash，不重跑旧全套矩阵。包内ValleyLedger文件夹、DLL/manifest、百科、中文安装/更新/联机配置说明与必要许可。无需玩家Python/Docker/编译器。
- 原始catalog仅本地work/runtime-solo-alpha4/catalog.json（游戏1.6.15、2446目录项，只含ID/名称/内部名）；只读导出使用隔离静音进程，已自动退出，没有加载/创建存档。生产生成/取放不依赖该导出工具。
- 当前仍开发预览，双人真实取放默认实验关闭；用户说测不了就不测，不以此阻塞。下步优先补齐同名/共用页和栏目缺口、改善阅读；不要重建测试平台或反复打包同一版本。alpha.5 ZIP仅打一次，有源码改动再换版。

## 1. 目标与不可改要求

在 `D:/Valley Ledger` 开发星谷万物簿 / Valley Ledger；GitHub `4evour/Valley-Ledger`，代码 ValleyLedger，SMAPI ID ValleyLedger.Core。用户要求持续做到完整版本，不等逐阶段Alpha审批，不需要Docker。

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

用户新增明确要求：可以启动游戏测试，但必须静音，仅影响星露谷测试；不改系统或其他游戏音量。当前work/runtime-solo-alpha4是隔离运行夹具：第一次已成功启动真实1.6.15/SMAPI4.5.2并在隔离路径创建新档，但箱子夹具错误（ItemRegistry.Create<Chest>返回Object）使测试未通过；已保存attempt1报告/日志并退出。现修夹具为原生Chest构造，新增测试进程音频强制零与隔离偏好零音量；需编译再测，绝不能把这次失败写成游戏通过。

百科交互已再次澄清：用户说本地处理好、远端只读；当前执行为开发期整理，随包各端本地只读，原生菜单直接展示，无网页跳转前置、无实时Wiki抓取/额外百科服务器。未授权数据仍不分发。源码无需改动，已写baseline与03/10。GitHub最近push与ls-remote都Connection reset，本地8844466尚未核实推送，不声称远端已更新。


alpha.5一体化分发包已完成：`artifacts/distribution-alpha5/ValleyLedger-0.1.0-alpha.5-zh-CN.zip`，1,088,144字节，SHA256 `c1790ef5184ae9005a0f580b5c0fffccf859b352b4f10273910f6581c75b1001`；来自干净af06b03源码，sourceTreeDirty=false。包内1,486百科条目、DLL/manifest、中文使用说明与署名许可，ZIP十个文件。必要Release构建0警告0错误、实际book被生产reader接受、ZIP白名单/逐项hash检查通过；不重复全矩阵、不声称双人实测。已复制ZIP/sha256/中文说明至Codex outputs。普通git push已成功将main从0b67716推进到af06b03；无需再处理旧Connection reset阻塞，也没有自动Release。详见evidence/distribution-alpha5.json。


alpha.6一体化包已完成并保留alpha.5历史包：`artifacts/distribution-alpha6/ValleyLedger-0.1.0-alpha.6-zh-CN.zip`；SHA256 `1677336c1916ec7a60954418c9a28e9c9bcbd61e3d8843aaa5280f89e4d6678e`，源码a336929，sourceTreeDirty=false。包内DLL和百科hash均与本轮设置界面静音冒烟相同；只做必要构建/实际book读取/ZIP白名单hash。见evidence/distribution-alpha6.json；分发文件复制到Codex outputs。接续优先百科共用页/变体与栏目缺口，不重做设置、命名、SDK或重跑已通过的快速检查。双人未测不阻塞开发，Goal仍未因预览包完成而结束。


alpha.6推送状态：4f6df3e（分发记录）及其源码a336929均本地已提交；本轮两次普通push分别低速超时、无法连接github.com:443，没有成功证据，不声称GitHub已有alpha.6。不改用户代理、不强推。alpha.5的a4fc4c9曾明确核对已在远端。下一次有新进展时再有限重试，不以网络阻塞本地开发。

下一步百科线索（只读清点，不是新覆盖）：未映射150个O目录项中很多是世界石块/废弃ID；真正常用品缺口有“Joja 可乐”“破损的 CD”等排版空格差异，以及蛋/大鸡蛋共用页。优先增加有唯一性约束的中文与拉丁文本之间排版空格规范化、来源分类消歧及明确共用页身份依据，禁止模糊猜配；不必为补几条反复打包。另有S301、WP138、FL97等共用目录页/外观变体缺口，后续应复用共用页内容而非逐个手写。
