using System.Runtime.CompilerServices;

// 仅向 Editor 性能工具开放内部弹丸字段，避免基准中的反射成本污染真实查询耗时。
// 工具程序集不进入播放器、资源包或热更 DLL 清单。
[assembly: InternalsVisibleTo("CardboardPerformance.Editor")]
