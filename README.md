# GhostEdit for Windows

写邮件、回消息时，选中拿不准的一句话，按 **Ctrl + Shift + G**。GhostEdit 会在原应用旁弹出校对结果，标出改了哪些词。看完再决定要不要换掉原文。

![三步校对示意：选中文字、按快捷键、检查修改并复制](docs/media/correction-walkthrough.gif)

*动图使用示例句和结果浮窗截图演示操作顺序。*

## 第一次校对

1. 启动 GhostEdit，在 Windows 任务栏的通知区域右键单击 GhostEdit 图标，打开**设置**。
2. 打开 **AI 服务**，选一个你已有权限使用的服务，例如 OpenAI、兼容 OpenAI 的服务或 Codex CLI。按页面提示填写所需信息，把这份配置设为默认并保存。以后按快捷键就会使用它。
3. 回到编辑器，选中一句话，按 **Ctrl + Shift + G**。GhostEdit 会把选中的文字发给你设置的默认服务进行校对。
4. 在浮窗里核对修改。红色删除线表示删掉的内容，绿色表示新增的内容。满意就点**复制**，回到原处按 **Ctrl + V** 粘贴。原文何时替换，由你决定。

![示例结果中，拼错的 recieve 和不合语法的 don't 都标出了修改](docs/evidence/final-correction-gpt-6-luna.png)

## 换服务，或换一种写法

**一个快捷键，多种 AI 服务。** 可以保存多份服务配置。在设置里换一个默认服务，下一次校对就会使用它，操作方式相同。

![中文 AI 服务设置，可选择服务、切换已保存的配置和选择模型](docs/evidence/o4-review-settings-codex-gpt-6-luna.png)

**保留你的语气。** 只想改拼写和语法，可以保留原文语言和语气。经常写英文邮件，也可以提前选好目标语言、语气，或加一句自定义要求，例如“保留产品名称”。界面语言可以单独选择。

![常规设置中的界面语言、目标语言和语气选项](docs/evidence/o3-english-general-review.png)

## 获取 GhostEdit

适用于 64 位 Windows 10（2004 版及以上）和 Windows 11。目前仓库尚未发布安装包。已经拿到安装包的用户，运行安装程序后即可从开始菜单打开 GhostEdit。
