# 用户体验反馈修复审查

审查者 z-master。当前结论：用户反馈修复经两轮实际隔离 UI 与代码/离线验证通过，最终 fc0f1e65 测试包已核对，交用户重新体验；实际热键/全环境观感仍由用户验收。

## 用户范围

来源 8f301aec、a144fd48、2879e403、7e45b0b6、a2c6025a：浮窗文字更大；应用和托盘图标；实际触发/加载动画；设置紧凑度；整套按钮/输入框/复选框/下拉样式及状态参考 Magpie；Codex CLI 未接通；设置中的幽灵；托盘右键菜单参考 Magpie；各 provider 对应图标。

## 第一轮实际复核

- reviewer 独立 dotnet test --no-restore 通过 54/54，构建无警告/错误。未发真实 Codex 请求，未读取用户密钥或修改用户配置。
- 隔离 UiPreview 的 General/AI/Behavior 实际查看：更紧凑行距、圆角字段/按钮、幽灵页头与窗口图标、Codex品牌图标均出现。
- 语言下拉使用 Alt+Down 展开，实际选择 English，显示随之更新。
- 模型框实际点击输入 review-model，框内显示正确；按 Tab 到 Executable path，编辑未被模板禁止。UIA focused_element 字段有滞后，以截图光标和可见文本确认，未把它当作真实用户数据。
- Completion sound 复选框实际点选后呈紫色勾选，按空格取消，焦点边框可见。预览未保存，未改变系统启动/声音设置。
- Loading 按钮后立即看到原生幽灵，再切到 WebView 幽灵；多帧未确认明显 bob 位移。此项不记动效通过，也不是实际全局热键路径。
- 本机只读 SystemParameters.ClientAreaAnimation 返回 true，未修改系统动画设置。预览已关闭以免占用重建文件。

## 当前修复项

1. fad6d124：下拉 Popup 约110px宽而字段约240px，须绑定至少父字段宽度，保证provider长名称可读；普通非编辑字段正文点击应展开，目前只有箭头/Alt+Down。
2. 681ab035：state迁至card本身，CSS仍用 .loading .card / .edited .card 等祖先选择器，状态卡片样式不命中，应改 .card.loading 等。持续loading及快响应演示待复核，不能仅凭CSS存在记动效通过。
3. Codex删除 --ignore-user-config 并空模型沿用CLI默认是合理改动，但用户的实际失败原因/接通尚未由真实请求验证。分层错误提示和本机安全元数据只证明诊断改善，不等于用户问题已解决。

## 下一轮交付

修复后重建预览，复核 popup宽度/正文点开与provider显示、loading持续/快响应、正文长文边界和新的托盘菜单。代码/离线检查通过后再重建最终测试包并更新hash。线上Codex如未测必须明确交用户重新Test connection，不宣称已接通。

## 候选更新（2026-10-25）

- Popup 最小宽度跟随父 ComboBox，普通字段整块点击展开；Model 仍走编辑模式。
- 状态 CSS 已改为匹配状态 class 位于 `.card` 本身；loading WPF/CSS 动画幅度提高到 5 px。
- UiPreview 新增持续 loading、750 ms 合成快响应转 diff、托盘菜单预览入口。托盘菜单来自生产 `TrayController.CreateContextMenu`，但 preview 不创建 NotifyIcon、不调用启动注册，也不加载用户设置；Settings 菜单动作打开 preview-only 设置，Exit 关闭预览进程。
- 完整方案构建通过后，需要 z-master 再实际复核新下拉交互、长 provider 文本、持续/快响应浮窗和托盘菜单。最终分发包尚未针对本轮改动重建。

## 第二轮实际复核（6cab9a73）

- 预览启动后实际点普通语言字段正文，弹层立即展开且宽度与字段一致；selected/focus样式可见。截图 evidence/feedback-dropdown-review.png。
- 实际展开添加provider列表，Codex/Claude/Gemini/OpenRouter/Ollama等品牌图标与长名完整显示；OrcaRouter和自定义使用O/API badge。截图 evidence/feedback-provider-icons-review.png。
- Loading持续演示立即显示原生ghost，随后替换为WebView ghost；750ms合成快响应演示实际依次看到loading和较大正文diff，不再全段空白。CSS状态匹配已修，bob幅度增强；多帧对细微运动的观察仍有限，不宣称录像级动效一致或真实热键在线链路已验证。
- 生产共享CreateContextMenu的隔离演示实际显示圆角Settings/Exit菜单，点击Settings成功打开设置。没有创建真实NotifyIcon/注册快捷键或更改用户启动配置。
- 预览全部关闭释放构建文件。UI本轮无新增阻塞；a31a07cd/f8095129授权用固定合成句子经生产 adapter 做有时限的连接诊断，不读/输出凭据、不改登录或用户模型、不发真实选区。
- 当前 `%APPDATA%\\GhostEdit\\settings.json` 只有启用的 `custom-openai` 默认 profile（模型 `gpt-4o-mini`），没有保存 Codex profile，因此这里没有需要清掉的 `gpt-5.6-luna` override。临时 Codex profile 用空模型与空 executable path 测试，保留 Codex CLI 的本机默认模型与 PATH 自动发现。
- 一次有时限的生产 adapter 请求已成功返回非空结果，耗时 14.8 秒；只记录状态/耗时，丢弃响应正文。它证明当前机器的 Codex CLI 登录、默认模型路径与 GhostEdit adapter 可以完成请求，但不证明未创建的 GhostEdit Codex profile 已被用户选为默认。
- 用户若要在 GhostEdit 使用 Codex：添加 Codex CLI 服务，把 Model 留空并将该 profile 设为默认。若其他机器/Windows账户中的既有 Codex profile 显式保存旧模型，只有在用户希望沿用 Codex CLI 默认时才清空 Model 并保存；代码不会静默覆盖已有自选模型。
- Codex 诊断后已重建 Release 包并复跑离线验收：Release build 0/0、54/54；新 hash `DCE78122608CE23CFEA48446F5221AFFA3B25C26D244E04EA05428DA4A02A626`。新包仍待 z-master 最终检查；用户真实选区和其他线上服务账户未用于测试。

## Codex 本机合成请求诊断（0bb3c0b4）

z-coding 只检查 profile 元数据：此机已保存的 GhostEdit 只有 custom-openai 默认profile，没有Codex profile。使用不保存的临时Codex profile，空Model/ExecutablePath沿CLI现有默认，经生产EasyDictProviderFactory对固定合成句子做20秒上限请求，14.8秒得到非空结果；未打印响应或凭据，未改用户配置/登录。此项为实现者实际验证，reviewer未重复消耗请求。

这证明本机默认CLI路径/现有登录/adapter能完成一次请求，不等于所有模型/用户账户都可用。新包步骤必须是：添加Codex CLI、模型留空、设为默认、保存。只在编辑器切换服务类型并不改变已保存的热键默认profile；不静默覆盖用户模型或默认服务。

## 最终包核对（2b45480b）

- reviewer 独立复跑 Release build 0/0、54/54 tests passed。
- zip SHA256 DCE78122608CE23CFEA48446F5221AFFA3B25C26D244E04EA05428DA4A02A626 与实现者一致；633项/vendor111/禁止命名0；包内AppDLL与publish一致（25F6B43995CEAFD212B5FDB7844CD3A29621F771FD2C8DCB2A86561CFA45329A）。
- PACKAGE_README明确Codex添加、空模型、默认、Save步骤。
- 唯一打包缺项已修：`scripts/Build-TestPackage.ps1` 现在复制完整 `docs/third_party/licenses` 目录。新 zip 共 634 项，包含 EasyDict GPL 与 Magpie MIT 文本，未增加 UiPreview/test/config/key/cert 文件；DLL hash 仍与已审 Release publish 输出一致。只改打包脚本，无生产代码变化，按 reviewer 指示没有重跑代码测试。
- 当前许可证完整包 SHA256 `2DCFA46C2A19B7A359E9C89EC49BFCAA72B90FF5E8505DD96148A4EA51D05F63`（80,382,148 bytes）已由 z-master 核对通过并交 wukra 重验。建议先退出旧版本，再解压到新目录运行。task #11 保持 in_review 等用户验收。

## 最终放行

- fc0f1e65 重打包只改许可证复制逻辑，生产App DLL保持 25F6B43995CEAFD212B5FDB7844CD3A29621F771FD2C8DCB2A86561CFA45329A，与已验证版本和publish一致；未机械重复同一代码测试。
- reviewer 实际检查634项，两个许可证分别35,851/1,063字节，禁止命名0。最终zip SHA256 `2DCFA46C2A19B7A359E9C89EC49BFCAA72B90FF5E8505DD96148A4EA51D05F63`，80,382,148字节。
- 输出仍为 `.artifacts/GhostEdit-win-x64.zip`。本轮可交用户体验字号、冷加载/快响应、整套设置控件、服务图标及托盘菜单；不等于用户已验收，也不宣称多屏/全DPI/Mac运行完全一致。
- Codex步骤：添加独立Codex CLI profile，Model留空，设默认，Save；本机一次生产adapter合成请求成功是实际诊断证据。保持原用户默认和显式模型不变，用户可自行决定配置。
