# M2 审查记录

审查者：z-master。当前状态：代码与本机隔离视觉审查通过，可进入M3（70eb81df）。Mac运行逐帧、真实滚轮/Copy非激活指针、多显示器/DPI仍未验证，作为M4限制清单保留。
用户最新授权：42e6b68a，M2–M4由z-master审查后继续，不再逐阶段等待用户。

## 当前需修复/补证据

1. Ghost SVG 面部/配件坐标反转。Mac `point(x,y)` 已把从顶部量的y转为AppKit底部坐标；SVG应直接采用原归一化y。身体路径与脸部转换不一致：眼睛和眼镜应cy40（当前60），微笑应56/70（当前44/30），皱眉66/54（当前34/46），铅笔68/90（当前32/10）；小嘴、眼睛尺寸/高光也须按源几何核对。来源：Mac CorrectionFloaterController.swift 的 point/drawEye/drawMouth/drawGlasses/drawPencil。已发2bdda4cc。
2. 共用 system prompt 缺明确的 `__GE_KEEP_...__` 原样保留规则。结果校验不能替代告诉模型不改/删/拆分/重复/重排占位符。已发d0b2a942。
3. 尚无真实 SettingsWindow/四态浮窗观察证据。已请实现者提供开发专用预览入口或小工具，使用真实视图与合成样例、临时配置，禁止读取用户Key/真实请求/开机启动改动，不给产品UI加debug按钮。由reviewer用computer-use观察，不能只把整个视觉阶段留作待用户。
4. 移除产品界面内M1/this build等内部工程阶段文案。

## 已读范围

SettingsWindow / CorrectionFloater / SettingsStore / TrayController / CorrectionPromptOptions / EasyDictCustomOpenAiProvider / StartupRegistration / DiagnosticLogger / M2_VISUAL_QA，以及Mac相关绘图代码。当前候选为未提交工作树，实现者报告22测试通过；reviewer将针对修复后快照复跑，不机械重复构建。

## 验证边界

当前Windows Computer Use可通过node_repl+@oai/sky使用。原物理Escape停止只限原回合；最新用户继续项目后可按技能开展本阶段必要UI验测，若再收到停止信号立即停止。sky输入可能主动激活目标，不能将其结果作为真实非激活指针证明。Mac运行截图尚无，必须与源码几何核对/Windows观察证据区分，不能宣称已取得Mac动态逐像素对照。


## 修复后真实窗口检查（2026-10-24，z-master）

通过 `tools/GhostEdit.UiPreview`，仅合成文本/隔离临时配置，无用户密钥、无在线调用、无开机注册，使用Windows computer-use直接观察。

- 五页设置均实际打开、导航切换正常。Behavior初始显示42%及预览，拖动滑块后背景预览变化、文字保持实色。Advanced计数从0/4000随输入`Keep names.`变11/4000，内部M1文案已移除。修复前发现的Key status截断已开启换行。
- Loading、edited、unchanged、failure浮窗已显示。无变化40x26、失败180x40的本机捕捉与源尺寸一致；已观察自动消失。脸部坐标按Mac源码修正；没有Mac运行捕捉，不宣称动态逐像素一致。
- 长文合成样例48行：浮窗限制在工作区，滚动区域/滚动条可见；CUA滚轮尝试未产生可确认变化，所以真实滚动未计通过。透明长窗背后可能显示别的应用，未将其含背景截图归档。
- 点击浮窗外部后长文浮窗消失，已实际观察。此预览中加载取消回调为无操作，不能以此替代真实请求取消链路测试。
- 真实Copy的非激活指针行为无法由sky自动激活目标的输入方式可靠证明，仍列未验证。M1用户总体通过不是我对该单项的独立证明。
- 修复后方案构建0警告0错误；reviewer复跑离线测试23/23通过。
- 隔离预览已关闭，未占用实现者构建输出。

证据：`evidence/m2-behavior-review.png`、`m2-advanced-review.png`、`m2-unchanged-review.png`、`m2-failure-review.png`，均为隔离合成内容。以上足以推进M3；余下实际账号/特定环境与输入工具限制如实保留到M4。
