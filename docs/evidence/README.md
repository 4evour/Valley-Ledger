# 0.2.2 OCR 增量审查收尾（2027-01-01）

- [`ui-audit-0.2.2.json`](ui-audit-0.2.2.json)：OCR 对 0.2.0 → 0.2.1 的增量审查返回 19 条意见后，重新在隔离静音真实游戏捕获 30 个状态（1440×900 标准、1280×720 紧凑、1148×728 最小标准窗口及高缩放试探），验证标题统一、选箱卡片适配结果与间距、来源条计数与窄宽度保护、空箱面板布局等修复。原始 30 张截图保存在 ignored 的 `work/runtime-ui-audit-20270101/screenshots/`；README 六张预览图由本轮 0.2.2 捕获重新裁剪压平。
- 0.2.2 重新执行：Core **133/133**（新增空箱面板几何测试：64–166px 全高度、窄宽度、紧凑最小视口与最小标准窗口列表几何）、安装程序集 18/18、原生根 33/33、知识 85 项、桥接 4/4；隔离单人实机 78 项（来源条断言已包含每箱计数）、双进程 localhost 主机 8 项/客机 26 项，全部通过。`box-workspace-runtime.json`、`box-workspace-localhost.json`、`ui-audit-0.2.2.json` 记录同一 0.2.2 DLL `43453809…` 与 23 文件规范化源码哈希；`core-tests*.json`、`game-adapter-tests*.json`、`native-sync-tests*.json`、`knowledge-bridge*.json`、`verification.json`、`documentation-checks.json` 与 `source-state.json` 已按本轮源码刷新。
- [`distribution-0.2.2.json`](distribution-0.2.2.json)：从干净提交 `1aa5d33` 构建的 `ValleyLedger-0.2.2-zh-CN.zip` 为 **1,502,422 字节**，SHA-256 `61041ff0534e38dd59809acdeefe537af6d5737b7d1b082702c79c43138a1821`；15 个白名单条目、逐文件哈希、BUILD-INFO、生产 reader 校验通过；`sourceTreeDirty=false`、`localMultiplayerSourcesMatch=true`，包内 DLL `43453809…` 与实机测试 DLL 相同；ZIP 自身未另行解压安装/启动。该记录还保留 OCR 增量审查 run `53156552982` 的结果与处理说明。
- 历史 [`ui-audit-0.2.1.json`](ui-audit-0.2.1.json) 仅规范化元数据：游戏版本补全为 `1.6.15.24356`，`sourceSha256` 补齐为同 DLL 23 文件清单，`screenshotsLocal` 更名为 `screenshotsLocalIgnored` 并注明路径不入库，高 UI 缩放 1707×1067 试探写入 `doesNotProve`；没有改动 0.2.1 的测试结果、计数或截图。0.2.1 的 `distribution-0.2.1.json` 保留原样。
- 边界：程序化原生菜单回调，未验收物理键鼠、输入法、不同电脑、并发、断线重连；800×480 最小逻辑窗口只有 Core 几何测试，没有实机截图。

# 0.2.1 界面审查与排版修复（2027-01-01）

- [`ui-audit-0.2.1.json`](ui-audit-0.2.1.json)：在隔离静音真实游戏中检查 1440×900 标准、1280×720 紧凑与 1148×728 最小标准窗口，共 30 个捕获状态：汇总/来源条、分类、百科、展开阅读、逐箱空态、多标签与溢出、选箱默认/选中/只看放得下/翻页、空箱、无匹配、设置/帮助、紧凑列表/详情/选箱、最小窗口汇总/逐箱/选箱。发现并修复标签关闭按钮压字、来源条数量截断、选箱卡片三行拥挤、紧凑按钮和输入框裁切、空状态按钮压字、无匹配提示不准确、最小窗口文章区无线等问题。原始截图保留在 ignored 的 `work/runtime-ui-audit-20270101/screenshots/`；README 预览图取自最终 0.2.1 实机捕获。
- 0.2.1 重新执行：Core 132/132、安装程序集 18/18、原生根 33/33、知识 85 项、桥接 4/4；隔离单人实机 78 项；本机双进程 localhost 主机 8 项、客机 26 项，全部通过。`box-workspace-runtime.json`、`box-workspace-localhost.json`、`core-tests*.json`、`game-adapter-tests*.json`、`native-sync-tests*.json`、`knowledge-bridge*.json`、`verification.json`、`documentation-checks.json` 与 `source-state.json` 已按本轮源码刷新。
- `box-workspace-runtime.json` 与 `box-workspace-localhost.json` 记录当前源码的规范化哈希以及实机测试 DLL `f5dc17ee…`；[`distribution-0.2.1.json`](distribution-0.2.1.json) 记录从干净提交 `455ffe3` 构建的 ZIP（1,500,128 字节，SHA-256 `5f816962a473b995d06926475db3cbe2fdaec3877a6bfa65bd603dcf2a7053fa`）及白名单/逐文件哈希/生产 reader/测试 DLL 一致性检查。界面截图仅含原创合成测试箱和游戏原生 UI，不含真实存档或个人路径。
- 边界：程序化原生菜单回调，未验收物理键鼠、输入法或双人不同电脑、并发、断线重连；800×480 最小逻辑窗口只有 Core 几何回归，没有实机截图（高 UI 缩放试探得到 1707×1067 画布，不当作最小窗口证据）。

# 0.2.0 跨箱汇总与逐箱工作区（2027-01-01）

- [`box-workspace-runtime.json`](box-workspace-runtime.json)：隔离静音单人实机（新建世界 + 原创合成箱）78 项程序化检查。覆盖默认跨箱汇总、来源条、逐箱部分存入 49/120、剩余 71 只进第二箱、逐箱取出 50、三标签/关闭、选箱搜索/原版地图/只看放得下、紧凑布局、重开回汇总和总数守恒。不证明物理键鼠、输入法、房间级地图或双人并发。
- [`box-workspace-localhost.json`](box-workspace-localhost.json)：隔离静音本机双进程 localhost（原版 LAN 客户端，1.6.15／SMAPI 4.5.2）。客机目标存入 5 只进森林箱、目标取出 7 只减该箱、跨箱自动取出 35（蓝 30 + 森林 5）、自动存入 10 进空蓝箱；双方总数 85，主机 8 项、客机 26 项检查通过。该文件同时记录当前源码与运行 DLL 指纹，供分发包引用。不证明不同电脑、并发、断线重连或物理键鼠。
- 2027-01-01 完整自动回归：Core **132** / 安装程序集 **18** / 原生根 **33** / Python 知识 **85** / 知识桥接 **4**，均 0 失败；`core-tests*.json`、`game-adapter-tests*.json`、`native-sync-tests*.json`、`knowledge-bridge*.json`、`verification.json`、`documentation-checks.json` 与 `source-state.json` 已按本轮源码刷新。`docs/evidence/distribution-0.2.0.json` 记录从干净提交 `71c2c42` 构建的 ZIP（1,498,810 字节，SHA-256 `cc74c16819150698afdc63e141e5f271c2737ac724945d9e8770c2e3ccfb5eb1`）；白名单、逐文件哈希、BUILD-INFO 哈希、生产 reader 通过，包内 DLL 与上述实机测试 DLL 相同，ZIP 本身未另行安装启动。

# 0.1.3 联机取放修复与验证（2026-12-28）

- `native-transfer-baseline-fix.json`：非房主双向取放 `baseline-changed` 的最小修复。旧指纹包含本机独有字段（如工具 `swingTicker`、物品 `scale`）和列表底层容量；现只比对逻辑槽位与真正同步字段。NativeSync 33/33；隔离静音本机双进程 localhost 中，带 6 件真实工具的客机取 7／存 3，木总 85，工具保留。未验证不同电脑、并发、断线与物理键鼠。
- 2026-12-28 0.1.3 版本再次完整自动回归：Core 128 / 安装程序集 18 / 原生根 33 / Python 知识 85 / 知识桥接 4 全部通过；`core-tests*.json`、`game-adapter-tests*.json`、`native-sync-tests*.json`、`knowledge-bridge*.json`、`verification.json` 与 `source-state.json` 已按本轮源码刷新。
- [`distribution-0.1.3.json`](distribution-0.1.3.json)：从干净提交 `6a2bcb0` 构建的中文成品 ZIP 为 1,472,373 字节，SHA-256 `55238db99c6461831b4570987ef8daa62d76dc7257991bab6dac49b519ff968c`；白名单、逐文件哈希、BUILD-INFO 哈希和生产 reader 检查通过。0.1.3 ZIP 本身未重新安装或启动，实机结论边界见该证据的 runtime 字段。安装包位于 `downloads/ValleyLedger-0.1.3-zh-CN.zip`。

# 0.1.2 原生日历入口与验证（2026-12-28）

- `native-calendar-0.1.2.json`：3 项接线检查与隔离静音真实游戏 37 项程序化检查通过；覆盖从标准万物簿打开原版日历、28 个日期格、当前季节生日与活动由游戏加载、渲染、关闭后回到同一万物簿、公告板首次提醒标记不变，以及原有标准／紧凑布局与取 7 存 3 快速流程。未验收物理键鼠、输入法或联机。
- 2026-12-28 重新执行完整自动回归：Core 128 / 安装程序集 18 / 原生根 30 / Python 知识 85 / 知识桥接 4，全部通过；`core-tests*.json`、`game-adapter-tests*.json`、`native-sync-tests*.json`、`knowledge-bridge*.json`、`verification.json` 与 `source-state.json` 已按本轮源码刷新。这些检查不启动游戏或网络，不替代上方实机证据。
- [`distribution-0.1.2.json`](distribution-0.1.2.json)：从干净提交 `dcb5f6f` 构建的中文成品 ZIP 为 1,472,285 字节，SHA-256 `8e6069b0de14ac2e9bf8f6c888360d8396305a7a4c68ba2b20c7467c506fcbd0`；白名单、逐文件哈希和生产 reader 检查通过。包内 DLL 的 SHA-256 与上述隔离实机测试一致；ZIP 本身未解压安装或重新启动。安装包位于 `downloads/ValleyLedger-0.1.2-zh-CN.zip`。

# 0.1.1 发布证据校正（2026-12-17）

- `release-0.1.1.json` 是 0.1.1 发布验证摘要：Windows 上游回归记录 Core 125、installedAssembly 18、nativeRoot 30、Python 85、bridge 4、failures 0；成品 ZIP 在隔离单人游戏中的 26 项程序化冒烟通过。未重测本版联机，物理键鼠/IME 未验收。本次文档校正没有修改 Release 资产或 tag。
- 2026-12-17 在当前 `main` 源码（与 `v0.1.1` tag 的代码相同，tag 后只有文档/证据提交）实际重跑了无需游戏程序集的 Core（125/125）与知识桥接（4/4）测试；已刷新 `core-tests.json`、`knowledge-bridge-provenance.json` 与 `core-tests-provenance.json`，并把 CoreTests 实际链接的 `src/ValleyLedger/Catalog/ItemCategories.cs` 纳入 `Test-All.ps1` 的 core/bridge 溯源路径。本机没有 Stardew Valley/SMAPI 程序集，没有重跑 GameAdapter/NativeSync，也没有重跑原生游戏。
- `game-adapter-tests.json`、`native-sync-tests.json`、`verification.json`、`source-state.json` 及其 provenance 仍是 2026-12-05 的历史报告，不应当作 0.1.1 的当前重验结果；0.1.1 的 Windows 回归见 `release-0.1.1.json`。本次校正后 `Check-Docs.ps1` 只剩 1 条错误：`native-sync-tests-provenance.json` 的 `src/ValleyLedger/Core/PeerTransferClient.cs` 历史指纹过期；需在有游戏程序集的环境重跑 NativeSync 后刷新。

alpha.7新增 `distribution-alpha7.json`：干净b7462b4源码的Release构建/生产reader读取1,824条/白名单与哈希，ZIP 1,161,384字节；两项针对性身份/共用表格回归与相关Python Ruff通过。未启动本版游戏，不冒充双人实测或完整百科。`knowledge-coverage.json`与随包book版本和SHA256一致。

alpha.6新增 `native-settings-alpha6.json`：隔离静音真实游戏中原生设置/帮助及配置保存快速冒烟；`knowledge-coverage.json`更新为1,490条，仍未完成全部栏目覆盖。报告不包含存档或完整原始日志。

# 已执行验证的有限证据

alpha.5新增 `knowledge-coverage.json`（1,486个随包物品条目，完整覆盖仍未完成）与 `official-zh-text-review.json`（本次中文文字声明、来源与精确快照哈希审查）。最新单人实际游戏冒烟在本地work/runtime-solo-alpha4；旧表中的gameProcessTested=false只对应旧自动报告，不覆盖后来真实运行。双人未测。

2026-12-05更新。所有报告只证明其标注的范围，**不证明运行中的游戏、SMAPI消息传输、双人取放或百科完整**。

| 文件 | 证据边界 |
| --- | --- |
| core-tests.json | 133项通过（2027-01-01在当前源码重跑）；含目标协议/版本拒绝、逐箱目录分页与畸形数据、结果文案、原生日历接线、空箱面板64–166px高度与窄宽度几何；640,000次固定种子搬运；纯核心状态机、UI布局/选择/打开键策略与快照原子发布；不证明游戏、SMAPI或联机 |
| game-adapter-tests.json | 18项通过（2026-12-28重跑）；本机合法游戏DLL+原创合成内容/最小身份夹具；实际Inventory、getOne品质/modData/preserve/颜色、成对Inventory根内存增量、原版箱锁与真实箱子适配；不启动游戏或打开真实存档 |
| native-sync-tests.json | 33项通过（2026-12-28重跑）：实际Farmer/NetFarmerRoot、原版箱批次到远端镜像、显式原生回包、正常插值收据及冻结补丁、同一份生产协议/原生后端联动检查；新增带工具与逻辑槽位指纹回归；四项夹具初始化被跳过；无真实传输、保存或断线 |
| *-provenance.json | 对应测试的源文件SHA-256，用于发现过期证据，不是数字签名或正确性证明 |
| verification.json | 2027-01-01综合验证快照：Core 133、安装程序集18、原生根33、知识桥接4、失败0；不证明游戏、双人或百科完整；当前界面/联机实机摘要见`ui-audit-0.2.2.json`、`box-workspace-runtime.json` 与 `box-workspace-localhost.json` |
| source-state.json | 2027-01-01源码指纹汇总；不含游戏资源、存档或Wiki缓存 |
| package-filecheck.json | 干净提交17ff4c2的alpha.4包，101+18+30及桥接4项检查、六文件白名单/哈希/独立目录解压与manifest/DLL核对；不是游戏内安装/升级/卸载实测 |
| wiki-license-review.json | 英文Wiki通用版权页/许可的核对记录；不等于所有页面/图像或BWIKI获得分发许可，当前未附百科数据 |
| knowledge-bridge.json | 4项Python编译产物到实际C# reader的原创合成桥接检查（2026-12-17在当前源码重跑并通过）；不证明Wiki事实、授权或UI渲染 |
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
