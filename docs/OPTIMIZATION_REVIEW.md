# 新优化阶段审查

审查者z-master；计划docs/OPTIMIZATION_PLAN.md；基线8c51eca。

## O1首轮 cfba48af

- reviewer重建隔离preview0警告0错误，复跑Release测试60/60通过。变更diff仅调整浮窗宽度/CSS折行、下拉鼠标路由、10%alpha和请求合同测试，未改真实用户配置。
- 实际指针打开Provider type并点击Custom、OpenRouter、Codex条目；名称、品牌图标、HTTP endpoint/API key与CLI path字段同步变化，不再只键盘可选。未发网络请求、预览禁保存，默认真实profile未被改变。
- Behavior初始slider0.1、显示10%；UserSettings/Normalize/floater/CSS/slider保存值均已改10%。CSS word-break normal、overflow-wrap normal、hyphens none，长串允许局部横向滚动。
- HTTP auto/French/English与真实FakeClaude/Codex接收prompt测试已检查，明确目标语言翻译/同语纠错，无底层never translate抵消。Mac ConfigManager当前语言合同已对照。本轮未重复真实模型调用；测试不证明实际模型译文质量。

## 当前补齐项 af51dd5f

1. 原生冷loading overlay仍硬编码alpha236，须跟随背景透明度，保持与10%约定一致。
2. 现有预览短句和48行重复spelling示例不能观察英文词边界压力；需补跨行英文/词内红绿diff、超长连续串，reviewer再实际查看，不只看CSS。
3. 新增opacity测试只有Normalize，需用合成SettingsStore路径保存重读10%及原42%，证明持久化并保留显式旧值。

已实际关闭全部隔离预览；39a03ef7实现者接下补齐，完成后复核并决定O2放行。未将O1首轮记为通过。

## O1第二轮 1a7fd237

- reviewer重建preview0/0并复跑Release62/62；原生loading/fallback alpha已随配置，10%/42%临时路径保存重读断言通过。
- 新word/token样例实测发现阻塞：有180字符连续token时，普通英文第二行向右裁切，Copy被挤出可见窗口；未出现可用内部横向滚动条。preview最大化并在自身背景上触发，证据 evidence/o1-word-overflow-review.png，无真实用户数据。
- 怀疑body grid隐式auto track最小内容宽被token撑开；需约束track/card到viewport，仅diff内部可横向滚动。普通词不拆且在空格换行，Copy始终可见后再放行。预览已关闭，已发agent修。

## O1放行 783b69d4

- 最新候选为Release预览；reviewer核对构建时间后选取Release目录（Debug是上一候选，短暂误开后已关闭，未据旧帧给结论）。
- 实际渲染确认grid/card不再被长token撑开：普通英文在空格处折行，词内correction红绿diff保持同词；Copy可见且位于卡片固定右侧，diff内部出现横/纵滚动条。截图evidence/o1-word-layout-fixed-review.png。自动化横向wheel未确认位移，故滚轮/真实非激活Copy仍留最终手测，不伪记通过。
- 结合前轮62/62、实际指针服务选择、10%值显示/临时路径保存重读和旧42%保持，O1本阶段放行，进入O2。阶段放行不是全环境或用户最终验收。
- 全部预览已关闭，下一阶段实现者可重建。

## O2阶段审查 843c41d5 / 17c75a57

- 发现原SaveSettings空Model一律拒绝，违反此前Codex沿CLI默认合同；a74b9564要求修，现RequiresExplicitModel对Codex放行，HTTP保留必填。此保存层漏验独立于已通过adapter连接，不把二者混为同一证明。
- reviewer实际展开/收起侧栏，收起保留五页图标，逐一点击General/AI/Shortcut/Behavior/Advanced正常，辅助名称仍含各页名；Tab有可见焦点，展开恢复文字。未宣称完整屏幕阅读器或tooltip悬停实测。
- 固定目录点OpenRouter创建草稿，名称改Review HTTP并输入非凭据的review-synthetic-key，仅在隔离内存草稿DPAPI保护。切到Codex显示无key且原名称不变；返回HTTP名称/endpoint/model保留，key输入被清空但状态为已配置。Add profile新建OpenRouter 2，默认字段/无key，原草稿保持独立。没有真实请求/凭据或用户配置读写。
- Screenshot evidence/o2-collapsed-profile-review.png显示收起侧栏和独立新profile。
- preview为只读，未实际Save/修改启动注册或快捷键。保存关系检查为源码+临时路径持久化测试，不能声称真实用户UI Save/restart通过。
- 全预览关闭后reviewer复跑完整Release solution build0警告0错误，63/63测试通过；Codex空模型保存校验及HTTP必填回归在内。
- O2通过本阶段，进入O3动效/i18n；最终包和用户体验仍待整轮完成。

## O3首轮 ec9a5e48

- reviewer复跑Release 65/65通过；InterfaceLanguage独立于TargetLanguage且持久化，系统语言/英文fallback资源实现已核；更换语言保存后提示重开设置生效，托盘文案重新构建。
- 77f0729c退回固定错误消息遗漏：SelectionReader两类固定错误不在AppText，Core超时/服务失败/保护文本丢弃由CorrectionException直接英文展示。需在显示边界本地化已知产品消息，未知第三方消息fallback，不能改用户文本。
- 要求preview提供仅临时配置的中英切换/重开入口，方便实际看两种语言与截图，不改真实默认。当前reviewer未启动O3预览，修复不会冲突。
- 仍需实际控件动效/中文布局，再做用户指定Codex CLI/gpt-6-luna真实合成测试结果两图与最终核包。

## O3第二轮 c00f37eb

- 已知产品SelectionReader/Core错误资源补齐，未知provider错误保留；reviewer复跑Release67/67通过。
- 实际System在本机呈中文，General与AI服务页中文标签/说明完整，CLI品牌与模型ID保持原样。隔离预览选择English并Apply/reopen后整页英文，目标语言仍Auto。evidence/o3-english-general-review.png。
- 阻塞20996936：新增侧栏动画点击收起后只移除文字，稳态宽度仍约154而非64，内容区未相应移动；截图evidence/o3-collapse-width-review.png。GridLengthAnimation普通CLR From/To/EasingFunction在WPF timeline克隆时可能丢值，须修复并保证最终base宽度设置正确。
- 全预览已关闭释放重建；O3尚未放行。下一轮需实际动画收展到正确宽度，随后真实gpt-6-luna测试结果与两张图、最终包。

## O3放行 1973e110

- 修复GridLengthAnimation端点/缓动参数为DependencyProperty并完成时清理时钟/写基值、版本忽略旧回调。实际sidebar收起达到64图标栏，展开154恢复文字；捕获到展开中间布局再到稳态，内容区同步移动。evidence/o3-sidebar-restored-review.png。
- 中文Behavior页面标签无遗漏，实际勾选与space取消工作且无Storyboard运行异常。前轮已实际英文重开和目标语言独立，已复跑67/67；最后只修动画，未重复整套测试。
- 系统reduced-motion只核代码未修改系统开关，未宣称精细动效完全等同Magpie。O3本阶段通过。
- 预览全关闭；继续用户指定gpt-6-luna一次合成真实请求结果和两张图，之后最终分发包核验。截图展示已验证结果文件，不反复产生模型调用，不改变用户profile/default。

## 最终截图、真实模型与分发包

- 用户指定模型gpt-6-luna：实现者在本机Codex目录确认模型存在，使用生产EasyDictProviderFactory+CorrectionWorkflow、固定合成句子真实请求。UTC 2026-10-24T22:53:32Z结果记录在evidence/final-codex-gpt-6-luna-run.json。reviewer已读测试harness源码和结果文件，不重复付费调用。
- 输入：I has recieve the report yesterday, and it don't include the final number.
- 实际返回：I received the report yesterday, and it doesn't include the final number.
- reviewer使用隔离临时配置（Codex CLI/gpt-6-luna，中文界面），拍摄evidence/final-settings-codex-gpt-6-luna.png；加载这次真实结果后，在生产CorrectionFloater中显示diff，拍摄evidence/final-correction-gpt-6-luna.png。结果图是已验证响应的隔离回放，不是本机用户选区或新一次全局热键请求。
- 两图已逐一目视检查，无凭据/私聊/桌面私有内容；浮窗后方仅为自己的空白预览背景。没有改用户配置、默认服务或登录；截图后全部预览关闭。
- 最终包reviewer独立核：`.artifacts/GhostEdit-win-x64.zip`，80,277,702字节，SHA256 `6A2CFEE46FD4F804165D839D2AC733A8CA313FC66A049D9EE31386EBEF0EE710`。630项、vendor源111项、PDB0；禁用命名（preview/tests/settings/secret/cert）0，两份GPL/MIT许可证齐。
- zip App DLL和publish一致：`112472E1D3DDFD642D5FA22617C66E51D0B23B18C9A262A3E4F0EC8793E66038`。未因文档更新重建已审包。
- O1/O2/O3本轮审查完成；仍保留真实非激活Copy、滚轮位移、全DPI/多屏/Mac运行对照和用户最终体验的实际限制，不把隔离截图记成这些项目通过。最终交用户体验，不公开发布。

## 用户追加视觉对齐（1aaed5fd）

用户明确要求sidebar左对齐、更窄更紧凑；dropdown文字上下居中、箭头不违和，字体对齐Magpie。task13恢复in_progress，task12由实现者恢复。

- reviewer发现RoundedButtonTemplate的ContentPresenter水平Center硬编码，导航按钮自身HorizontalContentAlignment无法落实。bf09661b已交实现者修模板对齐。
- Magpie app.css Windows font栈 Segoe UI Variable Text / Segoe UI / Microsoft YaHei UI，默认13px/1.4。侧栏行30px、padding0 8、gap9、justifyflexstart；field25px/12.5px、align-items:center。app.js arrow用svg(CHEV,10,1.8)，非文本字符。
- 本轮要求按实际对齐/宽度/字体/几何箭头做视觉复核并提供与Magpie的参考对照；功能测试通过不能替代这些验收。已审包先保持，修复通过后再重打。

### 本轮样式复核结果（2026-10-25）
- 通过源代码与Magpie原尺寸对照图检查；Release隔离预览实际检查中文常规下拉、服务图标菜单、gpt-6-luna可编辑模型。选中值和菜单项文字垂直居中，几何chevron大小/位置正常。
- 实际收起再展开，侧栏136/56 DIP与布局同步，五项左对齐，30 DIP行高；点击AI服务页仍正常。
- 证据：docs/evidence/o4-magpie-ghostedit-settings-compare.png、docs/evidence/o4-review-settings-codex-gpt-6-luna.png。仅临时配置，不请求AI、不修改用户配置；预览已退出并核实无残留进程。
- 本轮样式审查通过；需重打包和核对后交用户确认。未声称Magpie逐像素相同、全DPI或真实热键焦点路径均通过。中文界面包含英文品牌/模型的混排已检查；未重跑英文整页。
