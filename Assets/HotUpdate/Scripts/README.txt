热更新脚本目录约定

Architecture/   QFramework 架构入口及 Model / System 注册。
Game/           Entry 热更新入口、GameRoot 生命周期与单场景面板流程。
Model/          BattleModel、RunProgressModel、GameAudioModel；对应 IModel 接口与实现同文件。
System/         BattleSystem、RunProgressSystem、GameAudioSystem；对应 ISystem 接口与实现同文件。
Command/        战斗与强化命令，只负责把请求交给 System。
Event/          战斗表现、结算、波次、升级候选等事件。
Gameplay/       纯运行时状态：敌人、弹丸、战斗状态与本局属性加成。
Battle/         战斗配置、敌人/刷怪/技能参数和经验/强化配置。
Audio/          音频库配置与 AudioKit 播放调度组件；音频的 QF Model / System 在对应分层目录。
UI/面板名/      面板脚本与同名 Designer 保持一起，使用 QF Bind。
Utility/        IUtility 持久化工具：PlayerPrefsStorage、BestScoreStore；由 GameArchitecture 注册，Model / Controller 通过 GetUtility 使用。
VFX/            可复用技能表现、Shader Graphic、配置与演示组件。

HotUpdate.asmdef 位于本目录，保持原有名称、引用与热更边界。
VFX/CardboardSkill.Runtime.asmdef 为独立可复用表现程序集，保留原位置，避免改变程序集归属。
脚本按职责拆分，保持现有程序集边界、战斗规则和参数数值。
存储命名空间统一为 HotUpdate.Utility，Services 已移除；存档键及存取行为保持不变。
移动脚本及其 .meta 一起保留，场景、Prefab 和 ScriptableObject 继续使用原 GUID。

UI 代码生成：
现有面板由 MonoScript 的实际路径决定 Designer 输出位置；自定义 UI Builder 同步使用 UI/面板名。
不要将面板逻辑和 Designer 分散到不同目录，也不要在旧 UI 根目录手工新建同名类。
运行菜单“纸箱堡垒/构建……”会按新路径生成。

移动对照与校验：Assets/Art/Documentation/ScriptOrganization.json
验证记录：Assets/Art/Documentation/ScriptOrganizationValidation.json
