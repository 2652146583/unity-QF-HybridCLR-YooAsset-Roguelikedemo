# 手机微信性能证据

目标设备由用户确认为 iQOO 13。当前采样开发包资源版本 `20261129.221402`，导出构建成功，0 Error、2 Warning，构建设置和源码哈希见 `SamplingBuild.json`。

**手机采样已完成**：2026-11-29 22:18（北京时间），session `20261129T141822839Z`。SDK 返回 vivo V2408A / Android 17，微信 8.0.80，基础库 3.18.0；用户确认未充电、未开省电，温度未记录。6 对有效，600 个状态检查点及前后负载全部一致。

压力档完整规则平均 `2.318 → 1.420 ms/步`（降低 38.7%），10 步块 P95 `23.823 → 14.769 ms`（降低 38.0%）。详见同目录 `PerformanceReport.md` 与工程 `output/pdf/PerformanceReport_Device.pdf`。

## 运行

1. 上传对应 YooAsset 资源，最后更新 `.version`；开发者工具重新编译并扫码运行手机版本。
2. 主界面“真机性能测试 → 自动对比”；保持前台，勿切后台或锁屏。工具自动跑完正常、压力各 3 对，显示“采样完成”后结束。
3. “正常演示／压力演示”用于查看对应负载的实际战场画面，与自动规则基准分开使用。演示不记录最高分。
4. 保持远程 Player 日志连接。保存带 `[DEVICEPERF_META]`、6 个 `[DEVICEPERF_PAIR]`、`[DEVICEPERF_DONE]` 的完整日志。

## 比较方法与限制

- 同一个手机包包含优化前完整规则和生产规则，基线只由隔离测试架构注册。两版均使用 QF 对象池，比较差异为敌人 ID／在途伤害索引及维护成本。
- 正常／压力使用 `Assets/Performance/Configs` 的参数快照，固定 seed 42。每档先分别完整预热两版，再交替前后执行 3 对回放。每次从头预热到第 10 秒，测模拟区间 [10,30) 秒的 100 个块，每块 10 个固定 20ms 规则步。
- 每档每版 300 个块（3000 步）。平均每步耗时 = 总计时 / 总步数；P95 使用 10 步块原始耗时的 R-7 分位数。P95 不代表单步或游戏帧 P95。哈希检查、负载记录、日志输出和菜单刷新均在计时之外。
- 每对在块末检查状态摘要、敌人数和弹丸数，共 600 个配对检查点。任一不一致或切后台会令本轮无效。检查点间的每一步未逐一保存摘要；Editor 独立逐步验证记录另存。
- 测量包含规则、池、索引维护和事件发送；不注册游戏 UI／音频监听，不执行战场渲染。未改变同档前后内容数、分辨率和画质；不能由本基准推导整场 FPS、GPU 或内存改善。正式发布版收益可能与开发版不同。
- Stopwatch 精度由 META 记录；若耗时接近时钟量化单位，尤其正常档，结论需保守。手机温度／省电状态未自动采集，应记录人工条件；交替顺序减少单方向热漂移，不保证消除。
- 独立诊断字库为 512×512 Alpha SDF，源 TTF 不进入运行依赖。两版共用同一 UI 和字库，额外约 256 KiB 原始图集数据。诊断脚本不包含逐帧 FPS／内存探针。

## 证据文件

- `InitialRemoteCapture.data`、`InitialRemoteSummary.json`：最初远程 300 帧，窗口主要为菜单／等待，不能当作正常、压力或优化前后对比。
- `HarnessEditorValidation.json`：Editor 验证采样流程，6 对、600 个状态检查点一致，不能当作手机证据。
- `SamplingBuild.json`：本次采样包条件及 SHA-256。
- `DeviceCapture.log`：保留远程 Player 前缀的 8 条原始手机记录，包含设备与两档完整配置。
- `DeviceRawRecords.json`、`DeviceBlockSamples.csv`、`DeviceComparison.json`：从上述固定日志生成，包含 6 对记录、1200 个计时块和聚合结果。
- `DeviceConditions.json`：用户确认的手机型号与供电／省电条件。

分析命令（工程根目录执行，`--log` 指向采样时实际的团结 Editor 日志或微信导出日志）：

```powershell
python Tools/Performance/analyze_device.py --log "$env:LOCALAPPDATA\Tuanjie\Editor\Editor.log" --output Assets/Art/Documentation/Performance/Device
```

复算本次已保存的证据时，将 `--log` 改为 `Assets/Art/Documentation/Performance/Device/DeviceCapture.log`；PDF 通过 `python Tools/Performance/render_device_report.py` 重建。

脚本默认拒绝 `wechatPlatform` 非 android／ios 的数据，也会拒绝缺失、取消或状态不一致的记录。`--allow-editor` 只供分析工具验证，输出必须与手机证据分开保存。
