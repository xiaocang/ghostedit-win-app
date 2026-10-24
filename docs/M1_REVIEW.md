# M1 候选版审查记录

审查者：z-master。日期：2026-10-24。
审查基线：z-coding 4e87c076 交付的未提交工作树（起始 Git HEAD 为 dcd8869），修复后的代码需复审。
当前结论（第三轮）：四项代码阻塞已修复，构建与15项离线测试通过，可以交用户手动体验。M1 的实际 UI/焦点/复制和在线 AI 验收仍待完成，M2 未开放。以下保留前两轮问题历史。

## 实际复跑

- `dotnet build src/GhostEdit.App/GhostEdit.App.csproj --no-restore --artifacts-path .artifacts`：成功，0 warning / 0 error。
- `dotnet test tests/GhostEdit.Core.Tests/GhostEdit.Core.Tests.csproj --no-restore --artifacts-path .artifacts`：9/9 通过。
- 独立离线复现（reviewer 工作区 reviews/m1/Review.csproj，无网络）：自定义 HttpMessageHandler 返回 HTTP 200，Content-Type=text/event-stream，正文 `data: [DONE]\n\n`。调用实际 EasyDictCustomOpenAiProvider + CorrectionWorkflow，得到 `unchanged=True, corrected=She go to school.`。这是错误结果：未收到纠错内容，不应报告原文正确。
- Windows UI 自动化未运行；遵守用户此前物理 Escape 停止 computer-use。没有真实端点凭据，未发在线请求。

## 修复清单

### R1 空响应误报无需修改（P1）

位置：src/GhostEdit.Core/Corrections/EasyDictCustomOpenAiProvider.cs，原审查第37行。
原始累积输出为空时，EasyDict GrammarCorrectionParser 将其恢复成输入文本，导致成功/无修改状态。适配层必须在解析前拒绝空或纯空白输出，结构化解析后也不得把无有效内容当成功。加入实际 HTTP handler 级测试，覆盖仅 DONE/空白、正常返回及错误，不得仅 mock ICorrectionProvider 绕过适配器。

### R2 非结果状态仍显示 Copy（P2）

位置：src/GhostEdit.App/Views/CorrectionFloater.cs，原269/275行。
作者样式 `.copy{display:grid}` 覆盖浏览器默认 hidden 隐藏规则；仅赋值 `copy.hidden` 无法确保隐藏。显式定义 `.copy[hidden]{display:none}`，使 loading/unchanged/failed 不显示 Copy，edited 才显示。此项为CSS规则检查，尚未真实UI验证。

### R3 选区坐标不可用错误拒绝文本（P2）

位置：src/GhostEdit.App/Platform/SelectionReader.cs，原32-34行。
已经成功读取选区文本，仅 bounding rectangles 为空时却返回 Unavailable 并丢弃文本。与已定坐标失败靠近鼠标降级冲突。分离文本读取成功与可选 anchor，缺坐标仍可纠错；无选中文字或读取失败才提示错误。不要新增专项应用策略。

### R4 保存失败未回滚运行快捷键（P2）

位置：src/GhostEdit.App/Views/SettingsWindow.cs，原124/140行。
先 TrySet 切换绑定，后 DPAPI 与磁盘持久化；后者失败时只有未保存提示，实际快捷键仍为新值、配置仍为旧值。应在失败时恢复旧运行绑定，并确保已保存/内存配置一致；对失败路径做针对性验证。

## 可保留到后续阶段或手测

- 实际指针 Copy、复制全文/剪贴板、点击与关闭的焦点、真实选区热键链路、真实端点均未验证，不可写成已通过。离线测试验证的取消/迟到结果不等于已验证外部点击到取消的整条链路。
- 背景透明证据仅来自先前 WPF probe，不代表当前最终浮窗行为全部通过。
- 当前固定450x74窗口、自绘幽灵与Mac的细节、长文自适应、不同显示器缩放、可调透明度与完整Magpie设置按 M2/M4 继续；不得宣称当前视觉已完全复刻。
- M1 依赖兄弟 EasyDict 源码为明确的临时依赖；M3前解决可复现独立构建，当前不可作为独立分发包。

## 交接

已在 #ghostedit-app:b745064c 消息 aae9cd1b 发给 z-coding。修复后重新提交准确的变更、测试与已知限制，z-master 复审后再交用户手测。M1仍停留当前阶段。

## 第二轮复审（afe270c3 交付后）

- 整方案构建成功0警告0错误；10/10离线测试通过。
- R2：已加 `.copy[hidden]{display:none}`；R3：已分离 SelectedText.Text 与 nullable SelectionAnchor，空矩形成功读取并按鼠标位置；R4：候选热键注册保留旧绑定，persist失败注销候选，提交后才释放旧绑定。三项代码修复已核对；UI实际行为仍待手测。
- R1原始空流已拒绝，新增实际HttpHandler测试有效。但仍需修正“无有效正文”的同类路径。
- reviewer独立离线HTTP复现：SSE delta.content为 `---` 随后DONE，仍得到 `unchanged=True, corrected='She go to school.'`；delta.content为 `[CORRECTED][/CORRECTED]`，得到 `unchanged=False, corrected='[CORRECTED][/CORRECTED]'`。都是无有效正文响应，不能当成纠错结果。
- 已发0bfa7eb2要求补拒绝仅分隔符/空结构标签的无正文结果，并确保正常正文和原文原样返回依然成功。当前仅剩R1同类路径阻塞，M1仍未交用户，M2未开。


## 第三轮复审结论（89b9e3df 交付后，2026-10-24）

- R1：适配层在解析前拒绝空/纯空白、仅分隔符、缺失/空CORRECTED块，并校验解析结果非空；实际HttpMessageHandler测试覆盖空流/空正文和有效结构正文/原文原样返回。代码复核通过。
- R2/R3/R4：沿用第二轮核对结果，未见回退。
- 复跑 `dotnet build GhostEdit.sln --no-restore --artifacts-path .artifacts -p:Platform=x64`：0警告0错误。
- 复跑核心测试：15/15通过。无需在无变更时反复扩大测试。
- 本轮代码与离线审查通过，允许交用户M1候选版手动体验。不等于完整M1验收通过。
- 待用户验证：托盘设置与快捷键选区链路、真实Copy点击/复制全文/剪贴板与焦点、无选区提示、外部关闭/取消与迟到结果、授权端点在线纠错。先前物理Escape停止后，未恢复Windows UI自动化。
- 运行入口：.artifacts/bin/GhostEdit.App/debug/GhostEdit.App.exe，配置通过托盘Settings，默认Ctrl+Shift+G。README有五分钟检查步骤。
- 当前临时兄弟EasyDict源码依赖、单OpenAI兼容服务、完整设置与透明度调节后续完成等限制保留。用户手测反馈前停止M2。

## 用户手动验收（2026-10-24）

- wukra 在 Raft 消息 `809d8516` 确认：“还行，我 M1 验证通过了”。据此 M1 验收完成。
- 用户未提供逐项手测记录，不推断具体点击、焦点、服务或窗口边界用例的独立结果。
- M2 尚未开始，等待用户明确继续指示。
