# M3 审查记录

审查者：z-master。当前结论：M3 经两轮代码、独立目录构建与本机隔离 UI 审查通过（23c34350）。继续 M4，不等用户；真实在线服务与多环境验证缺口仍保留。

## 已实际核对

- 候选由1d7d30b8交付；后续0507485d增加服务检查期间的busy锁定，作为本轮版本。
- reviewer复跑 `dotnet build GhostEdit.sln -c Debug --no-restore`：0警告0错误。
- reviewer复跑核心测试（--no-build --no-restore）：45/45通过，包含真实生成的FakeAiCli子进程；未访问在线provider、未使用用户凭据。
- 已检查13类catalog/factory、Gemini与CLI prompt override、CLI显式路径、统一正文validator、SettingsStore、SettingsWindow服务编辑流程和能力矩阵。
- 前期6aaf9a5d指出的完整endpoint、shared正文校验、Codex显式path均已落实。禁止把rootURL原样POST的问题已由协议路径测试覆盖。
- vendored相对源项目已替代兄弟checkout，EncryptedSecrets资源被移除，无模型权重/worker依赖。

## 第一轮阻塞（b14fad05）

1. P1：新增不同provider会改旧profile。ProviderChanged改写当前编辑内容；AddServiceProfile先FlushSelectedProfile，导致选择新provider再新增时旧配置被转为新provider且旧Key被清除。必须分离新增类型选择与当前编辑，添加不得改变已有服务和凭据。
2. P2：默认选择未持有工作状态。ShowServiceProfile每次取持久化DefaultServiceId，切换profile前勾选的默认值会丢。须独立working default ID，直到Save/Cancel。
3. P1：RefreshModelsAsync未catch OperationCanceledException，HttpClient20秒超时可沿async UI事件抛出；窗口关闭未取消请求。须显式处理超时/取消、关闭后不更新UI。busy锁定缓解切换串写，但不替代异常/关闭管理。
4. P2：vendored csproj保留9.*，未见对应lock。固定依赖并在新目录用locked restore/build验证可复现。
5. 验证补齐：当前品牌route测试大量401，只证明URL/header；默认OpenAI Responses要有成功样例及prompt/解析断言。配置编辑状态要有回归验证。

## CLI清理证据补强（c33d4234）

FakeAiCli在任何进程启动时都写fake.pid，Codex features/help也会写；固定300ms后取消可能只取消探测，对已退出探测PID的断言产生假阳性。应由hang模式专用ready握手确认真正请求子进程已启动，再触发取消/断言清理。

## 余下限制

无真实账号/厂商模型目录在线验证，不宣称账号权益/线上兼容全通过。Mac运行/其他DPI与真实指针限制延续M2记录。最终包由M4检查；这些限制不等于线上能力已经验证。

## 第二轮复核与换目录构建

- reviewer将源码清单（170文件，不含git/既有bin/obj）复制到工作区独立含空格目录 `reviews/M3 relocated 5b6c481c`。
- 该新目录 `dotnet restore GhostEdit.sln --locked-mode` 成功，`dotnet build GhostEdit.sln --no-restore` 0警告0错误，48/48测试通过。依赖不靠原目录或兄弟EasyDict源树；NuGet全局包缓存仍属正常工具链缓存，未宣称断网全新机器验证。
- 新增provider选择器与当前编辑选择器已分离，默认ID独立草稿、刷新/连接操作具备窗口生命周期取消、厂商完整请求地址、公共有效正文校验及Codex自定义路径已核对。
- Responses成功流与prompt测试有效；Fake CLI取消在hang-ready握手后触发并核真正hang pid退出，避免探测pid假阳性。
- reviewer实际隔离UI添加DeepSeek，再切回原Custom，原名称/Endpoint/Model仍保留。未读取用户Key或发网络请求。

## 第二轮实际UI发现与修复（bf887dde / b8c51808）

- 服务页长卡片原无ScrollViewer，API Key/Connection/Default在默认窗体下不可达；Add service横排被裁，new provider初始空白。已要求加入ScrollViewer、分行按钮和默认选项。
- 首次ScrollViewer修复使用CanContentScroll=true，StackPanel按标题/描述/整卡片逻辑滚动，offset2即到底、整卡片底部仍不可见。实际两次滚轮均无法到关键配置，已要求CanContentScroll=false像素滚动，等待最终实测。
- 原裁切证据：evidence/m3-service-clipped-review.png（隔离合成配置）。当前唯一剩余M3放行条件为长卡片底部真正可达；其余前轮项目代码/离线复核已通过。

## M4排队稳定性问题（不扩大M3）

独立SettingsStore合成JSON实测：TargetLanguage=null/TonePreset=null抛ArgumentNullException，AiServices=[null]抛NullReferenceException。已33ce4851要求M4归一化/回退及配置迁移持久化测试，最终交付前修复。

## 最终 UI 复核及放行（23c34350）

- 最后候选将 AI 页 ScrollViewer 改为 CanContentScroll=false。reviewer 实际滚轮观察到像素 offset 48，再拖动滚动条至底部（offset 299.59）；API Key、Connection/Test 按钮、Default 复选框均完整显示，导航和底部操作区仍固定。
- 截图归档 evidence/m3-service-scroll-review.png，均为隔离预览的合成配置，无真实凭据、无网络请求。预览随后关闭。此验证证明配置可达，不宣称真实连接成功。
- 前述源码修复、独立目录 locked restore/build、48/48 测试及本次 UI 证据满足 M3 阶段审查；M4 已放行，继续检查最终配置健壮性、运行依赖、单实例与分发包。
- M4 另需使 previewOnly 禁止连接测试/模型刷新，以符合开发预览入口的无 provider 请求说明。
