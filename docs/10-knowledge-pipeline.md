# 10 百科资料管线与证据边界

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



更新：2026-12-05；关联 ENC-01/02/03/04、UI-01、REL-01。产品栏目与完整交付要求仍按 [03](03-encyclopedia.md)，没有因研究困难而缩小范围。

## alpha.7 当前实际资料与分发

- 已导入现成离线快照中的 2,301 个官方中文 Wiki 页面，批量编译为 **1,824 个物品条目**。随包文件是 `src/ValleyLedger/assets/knowledge/ledger.json`，不再是0条资料。
- 以本地游戏注册目录的准确且唯一中文名称绑定 ID；木材/石头的重名通过两条有依据的身份例外处理。47项名字歧义保持未收录，不模糊猜配；86项相同原文/修订/内容的重定向副本去重。非物品建筑等类别被过滤。同名候选进一步用原文明确的“古物/帽子/家具”等分类限定物品类型，补入锚古物/家具、鸡雕像古物、???帽子；不把所有家具误当成只会使用F前缀（原版还使用BC及O）。每条记录保留identityBinding，包括游戏版本、准确名称、文章分类与少量例外依据。
- 裁缝共用页按上衣/下装/帽子章节的具体表格行收录293件；类型内唯一名称匹配，重名上衣以页面明确Shirt编号和本地spriteIndex交叉约束。保留任选一种线轴用料、五彩随机与染色实例限制，省略游戏描述列/图片/邻行配方。名称精确优先，仅无候选时归一化NFKC和紧邻汉字的排版空白，英文单词之间的空格与所有颜色词保持；不采用模糊相似度。共补入334条且旧1490全保留。
- 本机有效目录2446项；新增识别M/WP/FL前缀纠正覆盖分母，不代表这些类别均已收录。开发用fingerprint_decor.py只读已校验快照的明确引用图片、内存算hash，不保存图片；当前款式与游戏纹理不匹配，生产编译不使用该结果、不按编号猜配。该独立诊断额外需要Pillow，不是普通编译或玩家依赖。
- 每页许可使用其 `footer-info-copyright` 的明确中文“文字内容”CC BY-SA 3.0声明，全部2,301页已核对。仓库通用NC-SA声明及图标与文字声明的差异已记录；不套用英文Wiki或BWIKI许可。见 `evidence/official-zh-text-review.json` 与 `KNOWLEDGE-LICENSE.md`。
- 去除图片、网页执行内容、游戏风味描述及配方表游戏描述列；保留事实数量/条件、原始修订和贡献历史。只提取文本，不安装/运行第三方阅读器。原始675MB快照与约201MB文本输入只在ignored work。
- 实际使用原页面原始来源页脚修订，避免冒用可能过时的搜索索引修订；快照发布日期单独标识，不假装是原站逐页抓取时间。
- 全部栏目存在，但缺少的栏目仍not_covered；`completeItems=0`表示没有穷尽/核验全部栏目，不代表条目没有可读内容。当前覆盖矩阵见 `evidence/knowledge-coverage.json`。
- 用户明确开发/资料覆盖优先，只做必要构建、实际book读取和打包检查，不反复全矩阵测试。无法进行的双人实测不阻塞预览包。

## 现成快照的批量复现

开发期 Python 需 `zstandard`；玩家不需要 Python。`import_offline_snapshot.py`先核对公布内容包SHA-256，再只取中文HTML、搜索索引和元数据，不提取图片/程序。输出目录必须全新；失败没有IMPORT成功标记。输入工作目录示例：

```powershell
python scripts/knowledge/import_offline_snapshot.py <content.tar.zst> work/wiki/official-snapshot-v2 --sha256 9b7a965819651aa78639c4c8c3b83e0136ea0c976add9dea834b959ae277313f --language zh
python scripts/knowledge/compile_offline_snapshot.py work/wiki/official-snapshot-v2 <local-game-catalog.json> src/ValleyLedger/assets/knowledge/ledger.json --review docs/evidence/official-zh-text-review.json --identities scripts/knowledge/official_zh_identities.json
```

本机catalog包含游戏版本、语言及`items: [{itemId, name, internalName, spriteIndex, textureName}]`；仅开发用可附WP/FL iconFingerprint哈希，从已安装游戏ItemRegistry只读导出，不上传完整游戏内容或导出工具产生的私人日志。新快照必须更新相应哈希/许可证据，不能沿用旧快照审查号冒充新数据审查。

以下关于BWIKI捕获的章节保留为旧管线/研究输入，不能覆盖以上alpha.7当前分发状态。

## 数据路径

```text
公开、只读 MediaWiki API（遵守站点政策及访问限制）
  → work/wiki/ 中原始捕获 + 时间/请求/响应哈希（不提交）
  → 通用 HTMLParser DOM / data-only Lua 字面量解析
  → 按明确物品ID、栏目归类 + 诊断/冲突/逐块来源
  → work/ 中研究 book + 覆盖报告（不提交、不装包）
  → 来源许可审查、事实/版本/覆盖检查（当前未通过）
  → 审计后的可分发离线 book（当前不存在）
  → assets/knowledge/ledger.json 严格读取 → 原生八栏目
```

批量复用不是逐物品手写介绍。通用解析也不是事实正确性证明：来源可能错，表格可能缺条件，脚本可能没有展开，模板可能更新。只有明确表达或结构证据才形成事实；缺口不能转成“没有用途”。

## 1. 捕获与缓存

`scripts/knowledge/capture_mediawiki.py` 目前面向 BWIKI 只读入口：

- parse 一页一请求；revisions 最多 20 标题一批；单并发，间隔至少 1.5 秒。
- 采集前限制输出到 `work/`、核验参数；去重标题，保存请求URL/采集时间/canonical JSON SHA-256及传输响应哈希。
- 已存在缓存必须通过身份和哈希检查，不拿任意JSON冒充已抓取结果。
- 401/403/429/567 等 HTTP 错误立即停止、记录 `_capture-stop.json`，不自动重试。没有更换 UA/代理/域名绕过控制。
- maxlag/错误响应不当成“页面没有内容”；缺页单独诊断。
- 捕获 HTML 只作为输入，不执行 JS/Lua，不下载图像，不在游戏里临时联网。

本轮成功缓存之后发生 HTTP567，已停止；`docs/evidence/wiki-rendered-research.json` 保留有限元数据。`captures-v1` 是对已有缓存重编码，不是新的网络获取，保留原时间/URL/hash。

## 2. 通用提取与编译

`wiki_document.py` 使用 stdlib HTMLParser：

- 限定正文节点，移除脚本、样式、图片地址、导航、编辑/历史/建议和独立游戏风味描述。
- 保留普通信息框值、表格行列、rowspan/colspan 上下文、嵌套表格、品质/职业/条件/数值文本。
- 不只凭 `infoboxdetail` 类删除内容：正常数值也使用该类。
- NPC 图标和文字链接去重，但不合并不同NPC或删掉限定条件。
- 脚本日历、Lua错误、异常表格产生诊断；不编造缺失结果。未识别标题保留到专属信息，不擅自推导配方/任务关系。

`compile_book.py`：

- 校验捕获的站点、内容哈希、明确 page/revision；使用信息框里的明确物品编号绑定 QualifiedItemId，不靠显示名猜测。
- 同物品多文章、同页不同修订/模板结果冲突不随意选择第一条。
- 八栏目：`overview/acquisition/uses/processing/gifts/requirements/specific/sources`。
- 六状态：`value/verified_none/not_applicable/not_covered/parse_error/conflict`。当前渲染文本归类只是 `source_only`，**不自动标完整或交叉核验**。
- 每块有 `sourceRefs`；列保留诊断、是否完整及验证方式。复杂条件先精确保留文本，不冒充已完成结构化条件引擎。
- 每个来源保留站点、标题、pageId、revisionId、采集时间、渲染SHA、历史链接、依赖标题。
- `dependencyStatus=rendered_at_capture_unpinned`：依赖只是采集时的展开结果，未锁定全部模板/模块修订；oldid不等于模板原子快照。

`source_reviews.json` 是少量可核对冲突锚点及原创诊断，不是逐条攻略库。铁锭 revision139413 信息框和正文的铜锭数量不同；两侧证据保留，overview/acquisition 标冲突。锚点变化须重审，不能自动当作已解决。

## 3. 许可、结构、覆盖三道独立门

| 门 | 作用 | 不能证明 |
| --- | --- | --- |
| 人工来源许可审查 | 来源声明/适用文本/署名/衍生要求及政策证据 | 事实正确、覆盖完整 |
| 编译/reader 元数据与结构检查 | ID/列/引用/长度/哈希格式/政策URL一致性 | 声明真实、法律授权、事实正确 |
| 语义/版本/覆盖验收 | 目标物品全集、条件、数值冲突、适用版本及遗漏 | 第三方许可 |

目前原型只接受有完整审查元数据的 `CC-BY-NC-SA-3.0` 配置，**这是候选实现约束，不是对 BWIKI 许可的结论**。若最终来源采用别的许可，要先审查政策并修改契约/测试，不能硬填CC标签。程序无法确认审查文件是真的授权证明；合成测试内的政策字段全部原创，不可用于真实发布。

BWIKI `rightsinfo` 为空并非公有领域；帮助页及缓存正文未提供可确认的CC声明。英文Wiki通用许可记录见既有 `wiki-license-review.json`；它不涵盖BWIKI、每张图片或每段第三方内容。当前没有实际审查通过的数据，**不运行带编造政策的 `--distributable` 来制造通过**。

- `distributionEligible` 是元数据门结果，不是法律或事实保证；当前真实研究为 false。
- `releaseEligible` 维持 false，不能用导入少数页面通过来宣称成品。
- `--distributable` 还拒绝空结果，不覆盖旧文件；未分发研究输出必须在 `work/`。
- 当前打包器保持六文件白名单，没有把 `assets` 自动复制进包。日后附数据必须独立增加授权/完整度/内容审计和包测试。

## 4. 原生离线读取

`Core/Knowledge.cs`：64 MiB输入上限、JSON深度、重复键（含大小写）拒绝；严格检查八栏目、六状态、ID、来源引用、元数据、文本预算。政策/来源URL中的title/oldid/action须精确对应，不采用子串匹配。采集时间必须有时区。不接受虚假稳定声明或未通过分发元数据的数据。

`LedgerSession.Begin` 读取 `assets/knowledge/ledger.json`；缺文件明确显示未附资料，加载失败保留上一份通过结构校验的数据并记日志。这里“通过”仅指结构/元数据，不是事实或授权重新鉴定。

`LedgerMenu` 的运行时名称/描述/品质/实际库存与原版离线知识分层。来源页显示贡献声明、改动声明、许可证/政策、修订/哈希/模板边界。冲突/未覆盖/解析失败都可见；不判断当前存档有没有还没完成的需求。

## 5. 复现（不联网）

从仓库根执行：

```powershell
./scripts/Test-Knowledge.ps1 -Python python
./scripts/Test-KnowledgeBridge.ps1 -Python python
./scripts/Test-Core.ps1
```

Python测试使用原创短文本/HTML/Lua；桥接实时调用同一Python编译器，C#同一reader检查正常、冲突、未审授权、缺栏目四例。不是两个分别手写的近似模型。输出夹具只留 `work/knowledge-bridge-*`。

已核对来源许可且确认访问允许后才可采集，示例命令只是用法，并不表示当前允许继续请求：

```powershell
python scripts/knowledge/capture_mediawiki.py work/wiki/titles.json work/wiki/captures --kind parse --delay 2
python scripts/knowledge/compile_book.py work/wiki/captures work/wiki/research-book.json --license-review work/wiki/unresolved-license-review.json --source-reviews scripts/knowledge/source_reviews.json
```

不把上述研究产物装进游戏/ZIP。当前3页研究证据只覆盖有限提取行为；后续仍需合法可批量复用的数据来源、版本/全物品覆盖、条件/数值验收及游戏内阅读实测。既不能退回逐物品手写，也不能以只有链接、三个样例或未覆盖占位当作完整百科。

## 运行方式澄清：开发时处理，游戏内只读

用户确认不需要真实网页跳转。“链路”指开发期的数据处理流程，不是玩家浏览器导航。开发时批量采集、整理、核验，授权与分发审查通过后随Mod附离线资料；房主和队友各自读取同包的本地资料，在原生菜单直接展示。游戏运行时不抓Wiki、不建百科服务器、不要求房主实时转发百科、不允许客机修改资料源；来源URL是可追溯元数据，不是查看介绍的前置跳转。库存与取放的联机消息另行处理，不和百科混为一谈。目前可分发资料仍为0，这一安排是明确目标而非数据已齐全。


## alpha.8：同名物品主体身份补齐

新增37条，生产总1,861，之前1,824条逐条不变。开发期`fingerprint_subjects.py`从合法本机游戏导出sprite指纹，对精确归档中的信息框主体图像做内存解码、透明边裁剪和无损最近邻整数缩放反转，仅唯一精确匹配可绑定。配方/售价/风味/正文图像不能作为主体，文件编号与近似图像不作为证据。`official_zh_subject_bindings.json`记录35页/37物品的页面hash、主体标签、图片内容hash、像素hash、游戏身份/尺寸；不保存或分发图像。编译器再核对快照、游戏版本、页面与主体行、当前sprite以及整个目录唯一性，只补缺不覆盖；共用页保留变体条件和来源标题。两项针对性身份检查通过，额外并发/网络测试不属于资料管线。


## alpha.9：栏目归类与机器表复用

总1,863条，原1,861条原文全部保留；78条原物品新增184块，656块重新归类。用途/使用、加工产品/制品、获取途径按原题目归类；生长属性归专属，鱼塘子节保留专属继承，笔记/注释原文保留。机器表需要明确原料、产物/名称、时间列；不把机器制作配方当运行配方，描述/图片列不复制，模糊/合并行不强配。依据原链接页唯一物品或共用页唯一可见名称绑定，原文辅料/概率/时间/数量与脚注同行保留，不推算数量、不展开通用类别。8机器页29行关联24种原料与26种产物。

共用产物页通过明确产物链接+标题完整名称分项+唯一游戏目录名绑定，新增果酱/腌菜并保留共用页各变体条件。新模块machine_articles.py、shared_output_articles.py；身份和范围写入条目与来源，不以通用信息冒充款式规则。4项针对性检查、12项相关HTML检查、Ruff及生产reader通过；仅资料构建，无新游戏/网络测试。详见evidence/knowledge-relations-v2.json。字段有值仍不是该字段完整，正式全覆盖尚未完成。
