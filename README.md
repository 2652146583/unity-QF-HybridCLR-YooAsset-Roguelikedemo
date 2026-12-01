# 纸箱涂鸦堡垒

微信竖屏守点小游戏：炮塔自动攻击，守住基地 90 秒获胜，生命归零失败。包含两种敌人、范围技能、升级三选一、结算重开和最高分保存；切后台暂停，返回后确认继续。

## 运行步骤

1. **本地试玩**：使用团结引擎 **2022.3.62t16（1.10.4）**，打开 `Assets/Scenes/Main.scene`。在 `Assets/Launcher/Config/LaunchConfig.asset` 设置 `EditorPlayMode=EditorSimulateMode`，关闭 `LoadDllFromBundleInEditor`，Play 后点击“开始游戏”。
2. **正式构建**：选择 `Assets/Settings/Build Profiles/WeChat Release.asset`，全局 Development 关闭。首次、切换正式／采样配置或 AOT 检查过期时，执行“热更工具/4a”，再执行“6. 一键：编译 DLL 并构建资源包”，最后通过 Profile 构建。正式版关闭调试、Profiler 和性能面板，保留 WebGL2。
3. **微信运行**：将 `Bundles/MiniGame/DefaultPackage/UOCCDN/MiniGame/1.0.0` 上传 UOS，最后更新 `.version`；开发者工具导入 `D:/UnityProject/竖屏守点正式包/minigame`，配置合法域名后扫码。当前正式资源版本为 **20261129.223317**，须与包体配套更新。

## 工程结构与选型

- `Assets/Launcher/`：AOT 启动、资源更新、热更 DLL 加载。
- `Assets/HotUpdate/Scripts/`：Architecture 注册；Model 保存状态；System 执行规则；Command／Event 传递操作与通知；Game／UI 管理流程及显示；Utility 封装存储和平台适配。
- `Assets/HotUpdate/Configs/`、`Prefabs/`：参数与预制体。`BattleConfig.asset` 配置时长、刷怪、敌人、技能、经验与强化；`SkillFeedbackConfig.asset` 配置表现；`Audio/CardboardAudioBank.asset` 配置音频。
- `Assets/Art/`：素材、材质、Shader 和验证资料；`Assets/Editor/`：构建、TA、性能工具；`Assets/Performance/Configs/`：正常／压力预设；`Assets/Tests/`：自动测试。

选型理由：**QFramework** 分离状态、规则和表现，复用数据监听、UI 绑定、对象池及音频管理；**HybridCLR＋YooAsset** 分别更新业务 DLL 与资源；**UniTask** 组织可取消的异步加载；**DOTween** 实现并统一管理卡牌、界面及受击动画；**微信 SDK** 对接目标平台能力。热更的维护成本主要是 AOT、泛型桥接、裁剪和版本一致性。

## TA 实现

技能反馈分为“铅笔虚线范围提示 → 纸板印章下砸 → 冲击波、闪星及碎纸命中”。自定义 `Assets/Art/VFX/Shaders/GraffitiStamp.shader` 实现距离场轮廓、手绘扰动与溶解，颜色、范围、时长和强度可配置。

普通档保留纸感、放射线、碎纸和漫画字；简化档减少 Shader 计算及装饰，保留印章、冲击波与有限命中反馈，代价是视觉层次降低，伤害规则相同。中文演示场景为 `Assets/Scenes/SkillFeedbackDemo.unity`。详见 [TA 说明与演示记录](Assets/Art/Documentation/SkillFeedback_PaperBurst_Chinese.txt)。

## 优化记录

瓶颈是选敌时反复统计在途子弹伤害，以及子弹追踪时反复遍历敌人列表。改为维护“敌人 ID → 对象”和“敌人 ID → 在途直击伤害”两张字典；炮塔仍遍历候选敌人选最近目标。代价是额外字典与维护分支，内存增量未测。

**iQOO 13 手机微信实测**（2026-11-29，Android 17、微信 8.0.80，未充电、未开省电）：同一开发包、画质、分辨率、负载和模拟 10～30 秒窗口，正常／压力各 3 对，600 个状态检查点及负载一致。

| 规则 CPU 指标 | 优化前 | 优化后 |
| --- | ---: | ---: |
| 正常平均每步 | 0.064 ms | 0.054 ms |
| 正常 10 步块 P95 | 1.035 ms | 0.908 ms |
| 压力平均每步 | 2.318 ms | 1.420 ms |
| 压力 10 步块 P95 | 23.823 ms | 14.769 ms |

压力平均降低 **38.7%**。P95 为 **10 步计时块**，不是游戏帧 P95；测量隔离 UI／音频监听及渲染，不能推断整体 FPS。采样版 `20261129.221402` 使用 `New WeChat Profile 1.asset`，主界面“真机性能测试”提供两档演示和自动对比；正式版排除该入口。

材料：[一页性能报告](output/pdf/PerformanceReport_Device.pdf) · [原始数据与复现说明](Assets/Art/Documentation/Performance/Device/README.md)。

## 已知问题

- 两档 TA 的平台演示录屏，以及胶囊适配、后台恢复、关闭重进存档的完整真机回归仍待补；正式包已构建，尚未完成该包的真机回归。
- 开发者工具 worker `not support` 异常来源待定位；微信存储在突然终止进程前的写入完成情况待实测。
- TMP 采样配对问题已做嵌入包修复，升级时需核对 [补丁记录](Packages/com.unity.textmeshpro/LOCAL_PATCH.txt)。Windows 编辑器直接加载 MiniGame 资源存在字体／音频兼容问题，本地试玩使用模拟模式。

## 素材、插件与 AI 工具说明

- **美术素材**：角色、背景、加载页和 UI 图像使用 **Codex imagegen** 生成，并进行裁切、压缩和 Unity 导入适配。
- **主要插件**：QFramework、HybridCLR、YooAsset、UniTask、DOTween、微信小游戏 SDK；UI 使用 UGUI 和 TextMeshPro。开发辅助使用 Codex 与 Unity MCP。
