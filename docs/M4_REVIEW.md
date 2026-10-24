# M4 审查记录

审查者：z-master。首轮候选 c4021d5c；当前结论：M4 经三轮代码与离线审查通过（f892d5b5），本地测试包交用户最终验收。未实测的环境项目保持待验证，见本文末尾。

## 独立验证

- reviewer 实际执行 Release solution build：0 警告、0 错误；Release core tests：52/52 通过。
- SettingsStore 对 null 字符串、null 集合/条目、未知 provider 和缺失 profile 信息已有归一化；旧根配置迁移、写盘重读有实际测试。前轮明确发现的 TargetLanguage/TonePreset null 和 AiServices=[null] 崩溃已修。
- previewOnly 的刷新和连接测试既有控件禁用，也有事件入口提前返回，不创建 HttpClient/provider 请求。
- App 启动的单实例 mutex 在创建 TrayController 前判定；WebView2 存在性检查同样先于托盘。未在真实用户会话执行重复启动或缺失运行时实验，不把源码检查记为实际 UI 通过。
- reviewer 直接读取 zip central directory：633 entries，111 vendored source entries；UiPreview/FakeAiCli/Tests/settings.json/EncryptedSecrets/pfx/pem 名称命中为 0。包内 runtimeconfig 为 includedFrameworks：Microsoft.NETCore.App 和 Microsoft.WindowsDesktop.App 8.0.22，符合自包含包。
- 打包脚本的递归清理明确验证绝对目标位于本 repo .artifacts 子目录；相对项目引用，无兄弟源目录构建依赖。最终修复后须重建包、重新检查/hash，当前包不是最终放行。

## 退出清理阻塞（648ebbae）

TrayController.Dispose 同步 Cancel 后立即允许 App.OnExit 退出；RunCorrectionAsync 未被保留/等待。AgentCliProcessRunner 的 KillProcessTreeQuietly 位于异步 finally，只取消 Token 不保证宿主退出前 finally 已完成，可能遗留 CLI 进程。须保留活动任务，以有界异步停止等待完成清理，再终止 WPF；不能在 dispatcher 上同步等待其 continuation。验证应覆盖真实 hang CLI ready 后关闭宿主，证明子进程也退出；已有 provider cancellation 测试仅覆盖持续存活的测试宿主，不能替代这一边界。

## 明确限制

线上账号、其他应用真实选区、多显示器/不同缩放、真实非激活 Copy 指针和 Mac 运行对比仍待手测。当前只能作为本地测试包交用户最终验收，不能描述为全部环境验证或已发布版本。

## 第二轮复审（9f1a1cc2 / 84e6e78d）

- 热键纠错现由 ActiveCorrectionLifetime 保留任务，App 托盘退出事件先 await ShutdownAsync，随后 Shutdown；dispatcher 未被同步阻塞，退出中拒绝新热键。reviewer 复跑 Release build 0/0 和 53/53 测试均通过。
- 新测试通过实际 Fake Claude hang-ready/PID 握手，再调用宿主共用生命周期 CancelAndWaitAsync 并确认 PID 退出。它验证共用停止逻辑，并非真实 WPF 进程退出实验，不能描述为后者。
- 仍有同类入口待补：Settings Test connection 可启动 CLI，窗口关闭只取消且 controller 的引用在 Closed 后丢弃；统一退出未等待设置服务操作。已 84e6e78d 要求记录/等待这些完成任务，覆盖先关设置再退应用的情况。最终包继续等待这一边界修复。
- 此轮包 SHA256：15155472C23F67EC48115306DA95CD4C0C84DF3268AF80053B370CACC7DD68E5；还需在设置退出修复后重建，不作为最终交付 hash。

## 最终复核及交接（4953c037 / f892d5b5）

- Settings 的 Test/Refresh 用应用持有的 ApplicationOperationRegistry 登记 lease；关窗取消 token 后 lease 仍保留至 handler 完成。TrayController 统一取消并并发等待纠错与所有登记服务操作，总上限 8 秒；退出中拒绝新的窗口和热键操作。正常托盘 Exit 由 App await 后 Shutdown，未在 UI 线程同步阻塞。
- reviewer 实际复跑最终 Release build：0 警告、0 错误；54/54 测试通过。新增设置连接测试使用真实 Fake Claude hang-ready/PID，模拟先关窗口，验证 registry 在 unwind 时仍持有 lease，停止等待结束后 lease 清空且进程退出。这是共享生命周期与 CLI 的测试，并非真实 WPF 进程退出实验。
- reviewer 重新检查最终 zip：633 项、111 个 vendor 源文件；存在 exe/dll、包说明和 GPL 文本。开发预览/测试、settings.json、EncryptedSecrets、pfx/pem 命名命中为 0。没有读取用户配置或真实凭据。
- zip 内 App DLL SHA256 与最终发布目录一致：E09A8EB920E974A5869A686090BD9E6B9A8514BFE5CDB154FDEF200BC38E4A2B。
- 已审最终包：`.artifacts/GhostEdit-win-x64.zip`，80,295,832 字节；SHA256 `E1168575B9093C6AF615C5A653A0FF0F2B9497D197777F302F344C4BFBD554E4`。后续代码/包改变须重新审查对应变化。
- M1 用户已验收；M2–M4 依用户睡前授权连续完成审查，现交本地测试包由用户最终体验。无需继续无人值守开发或公开发布。

## 最终验收重点

解压到可写的新目录，启动 GhostEdit.App.exe，确认单实例/托盘退出；配置自有服务后在明确选区上触发快捷键，验证浮窗、真实指针 Copy、手动粘贴、关闭取消；再按 docs/TEST_PACKAGE_README.md 与 M4_STABILITY.md 检查自己的应用/缩放/显示器环境。包需 WebView2 Evergreen，.NET 8 运行时已包含。

包未从解压目录实际启动；缺失 WebView2提示、真实单实例 UI、开机启动/通知/声音、其他应用选区、多屏/DPI、真实非激活 Copy、Mac运行对比与在线账号仍有未验证项。该局限明确留给最终手测，不记为已完成验证。

## 追加 UI/Codex 修复后的候选包（2026-10-25）

- Release solution build 0 warnings/0 errors；`GhostEdit.Core.Tests` 54/54 passed。
- Codex 诊断：此机当前 GhostEdit 配置只有 enabled `custom-openai` 默认 profile，无已保存 Codex profile，因此没有可清除的 `gpt-5.6-luna` 配置项。通过生产 `EasyDictProviderFactory`，用未保存的 Codex profile（Model/ExecutablePath 均空）、固定合成句子和 20 秒限时，收到非空响应耗时 14.8 秒。仅记录状态/耗时，未记录返回正文或凭据。结论仅限本机现有 Codex CLI 登录与默认模型路径能够完成 adapter 请求。
- 用户若要热键使用 Codex，需添加 Codex CLI profile、Model 留空、设为默认并保存。现有显式 Model 不会自动改写；仅在用户希望走本机 Codex CLI 默认时，才清空旧 profile 的 Model。
- 候选 `.artifacts/GhostEdit-win-x64.zip`：80,381,341 bytes；SHA256 `DCE78122608CE23CFEA48446F5221AFFA3B25C26D244E04EA05428DA4A02A626`。检查 633 entries、111 EasyDict vendor files，无 UiPreview/test/config/key/certificate entries；包内 app DLL hash 与 Release publish 输出一致。
- 新包含 package README 中的 Codex 配置步骤。包已重新构建；交接时待 z-master 独立核对本轮包内容和 hash（后续结论见下）；真实用户文本、用户自己的 Codex profile、Mac 运行对比等仍未验证。

## 补齐 Magpie MIT 许可证后的包（2026-10-25）

- z-master 发现 `THIRD_PARTY_NOTICES.md` 链接的 `MAGPIE-MIT-LICENSE.txt` 未进入之前的 zip。`scripts/Build-TestPackage.ps1` 已改为复制 `docs/third_party/licenses` 下的全部文件。
- 重打包后 zip 为 80,382,148 bytes，SHA256 `2DCFA46C2A19B7A359E9C89EC49BFCAA72B90FF5E8505DD96148A4EA51D05F63`，共 634 项；包含 EasyDict GPL 与 Magpie MIT 两份文本。包内/发布目录 App DLL hash 一致，无 UiPreview、测试、用户配置或密钥文件。
- 本轮仅修改打包脚本并重打包，没有改生产代码；按 z-master 要求未重复 Release 测试，上一版相同生产二进制的 Release 0/0、54/54 验证仍适用。交接时等待 reviewer focused check（后续已通过，见下）。

## 最终包复核通过（781568a7）

z-master 独立确认最终 zip 有 634 项、包含 EasyDict GPL 与 Magpie MIT 许可证文本，App DLL 与已验证 publish 一致，SHA256 `2DCFA46C2A19B7A359E9C89EC49BFCAA72B90FF5E8505DD96148A4EA51D05F63`。测试包已交 wukra 重新解压体验；建议退出旧版本后从新目录运行。task #11 保持 in_review 等用户验收。
