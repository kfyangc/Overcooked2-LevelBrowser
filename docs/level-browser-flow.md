# LevelBrowser 选档与返回流程可行性

本文记录目标行为和源码核验结果。旧版体验优化相关描述仅供对照。自 LevelBrowser 0.1.0.53 测试版起，联机测试使用新协议，客户端单独声明选档能力。核验范围包括本机游戏程序集、LevelBrowser 0.1.0.17、DIYLevel 0.11.1 和体验优化 2.0.6。未启动游戏。下列入口均为本地符号，便于对照对应版本。HTML 只模拟交互。

## 核心判断

可以让房主和装有 LevelBrowser 的客机在同一页面完成选档。应当分开管理用户看到的页面、原版加载的场景和已经写入的存档。尤其要区分“直接进入目标厨房”和“完全不加载 StartScreen”。前者有现成入口，后者尚未证实。

| 目标 | 依据 | 实现边界 |
|---|---|---|
| 右栏选档、提前确认 | `SaveSlotElement.LoadSaveRoutine / SaveNewGame / OnSaveGameReady` 分别处理加载、新建和联机确认 | 预览阶段只读。开始时复用原版加载及成功回调，保留取消、损坏提示、断线与倒计时。禁止把点击预览当作已写入 |
| 客机空档进后期关卡 | 新建和读取均为非房主设置 `UseSlaveSlot`。房主的 `SetupCoopSession` 传入房主进度 | 锁关、星星门槛与强制首关看房主。客机可以用空档加入。创建须由本人明确确认，提交前再次确认该槽仍为空 |
| 跨 DLC 直接进厨房 | `SelectSaveDialog.CreateFreshGameSessionForSlot` 依赖 `T17FrontendFlow.Instance.StartEmptySession`。现有 `Campaign.cs` 接管 `ServerLoadCampaign` 后可按索引载入 | 首选经 StartScreen 重建会话，恢复目标关卡和右栏、遮住原版选档，跳过目标地图。未装插件者仍走原版选档。不能在地图上直接调用缺少前端的建档方法 |
| 无原版客机时跳地图 | `ClientFlowControllerBase.UpdateSynchronising` 推进结算后发送 `RanLevelOutro`。服务器在 `ServerFlowControllerBase` 收齐后选下一场景并广播进度。原版在 `ClientWorldMapFlowController.Start` 保存 | 需要验证成绩何时合入每台机器的存档。当前 `RoundReturn.cs` 在原版结算迭代器完成后尝试提前写入，已有日志显示本地确认缺失。不能只改下一场景便宣称已保存 |
| 混装餐车同步 | `ServerMapAvatarControls.FindNodeForLevel / MoveToStartingLocation / Update_Selection`，`ClientMapAvatarControls` 的 `CurrentSelectableEntityId` 处理 | 原版已支持节点查找、落地和广播焦点。跨高差、多个关卡共用入口、暂停状态下能否准确展示仍需实机核验 |
| DIY 复用选档 | `DIYLevelEntryUI.OnLevelSelected` 写入场景名并打开选档。DIYLevel 的 `Patch` 接管 DLC 15 的建会话、存档和 `ServerLoadCampaign` | 共用一套三槽，由 `DIYLevelSaveManager.GetFileAddress(slot)` 决定。保留 DIYLevel 的场景名和读写逻辑。开局前重查关卡集及版本，不按目录序号跨机器匹配 |
| DIY 结算与退出 | DIYLevel 在 `CoopStarRatingUIController.SetScoreData` 后保存，另有返回 StartScreen 和 `GameUtils.QuitLevel` 补丁。LevelBrowser 与体验优化互斥 | 从本入口发起的局只恢复一次 LevelBrowser，避免与体验优化争夺焦点和重复保存。未装 LevelBrowser 的客户端由本机 DIYLevel 及体验优化设置决定返回页面，无法强制弹出指定列表 |

## 一局的顺序

1. 进入房间。按本机、房间和内容包维护预览槽、已确认槽、实际加载槽。官方每个 DLC 独立，DIY 共用 DLC 15。同机玩家共用一份。退出选关保留房间，离房清空确认，保留上次选择。
2. 房主广播来源、稳定关卡标识、模式和房主卡片进度。客机只能切换本机槽位。切槽只使该机器在该内容包的确认失效。未装插件者只展示已上报的当前分数，不猜测档号。
3. 房主请求开始，冻结本次目标。装插件的设备在右栏确认，允许提前准备。全员准备期间仍可取消。给请求附带房间和本轮标识，避免过期确认被用于下次。预确认只表明意愿，不能替代原版 `LoadedCampaignMapSave`。
4. 执行原版加载。先等插件侧选择，再触发原版选档倒计时，混装客机使用原版窗口。同一会话复用已加载存档前还需核对客机是否换槽。任何存档变更均需保证各机的新选择生效。只有房主触发进关。
5. 完整结算需确认存档成功并刷新分数。中途退出保留位置，不生成通关成绩。单机和全装目标为直接回选关。缺少必要保存确认时显式显示失败或等待，保留当前版本的原版地图保存路径直到完成实测。重试、强制剧情和特殊结局分别处理。
6. 混装官方局保留原版地图，只有安装者显示选关。首次进入前原版玩家停留在餐车。跨 DLC 浏览不切换地图，确认后经选档直接进目标关。主动退出需确认，所有人回餐车并保留房间。

## 高低差与预览

仅由房主在当前官方地图已展开、无对话框且可操作时处理。连续停留一秒后重新核对场景、会话及选中项。方向键连续移动、切包、打开准备面板、退出时取消旧计时。使用目标节点的世界坐标，在目标地面定位，避免直线穿过中间关卡。不能为预览改写存档中的 `LastLevelEntered`。

原版 `MapAvatarGroundCast.GetClosestPointOnGround(Vector3)` 在未命中时返回输入点上方 20 个单位。必须验证落地命中及目标网格，未命中、未展开或无法唯一定位时保留原位。处理刚体速度和接地刷新，交给原版选择检测发送节点变化。不得调用会开局的 `OnSelected`。多关卡共用节点时，实体 ID 可能不变，需单验分支预览。

## 实机验收优先级

- 首先用本机连续两次正常结算，分别记录回合标识、结果写入、保存回调、退出场景顺序。重开游戏确认星级与分数落盘。比较自然结束和街机 Mod 结束，不把两者等同。
- 全装房间验证客机空档加入后期关、首次确认、换槽、切回原 DLC、断线重连，确保各机各档互不覆盖。
- 混装房间验证首次原版选档、同包 1-6 到 2-1、高低差、快速扫过、跨包确认、取消准备与中退。双方录像核对原版客机是否看到正确预览。
- DIY 验证全装、仅缺 LevelBrowser、缺目标包、版本不一致、客机重进房间、同包缺单关和目录超限。核验只弹一层界面、只保存一次，原版入口不受影响。
