本目录由 HybridCLR 生成工具维护，不手工补写泛型引用或桥接声明。

复制工程带来的 AOTGenericReferences.cs / link.xml 不代表当前游戏已完成生成。
在最终发布平台执行：热更工具/4a. 生成目标平台 AOT 与桥接并同步。
成功后会写入 CardboardBuildState.json，记录平台、源码/插件/依赖内容指纹及 AOT 清单。
构建工具用此记录防止误打包旧项目或其它平台产物；切换平台或修改运行时代码后重新执行4a。

本轮已验证微信目标的C#脚本编译，尚未执行该目标的完整AOT/桥接和播放器构建。
操作说明：Assets/Art/Documentation/HotUpdateEditor_Integration.txt
