"""从已验证的手机原始记录聚合结果生成一页中文说明，不接受 Editor 结果。"""
import json
from pathlib import Path
from xml.sax.saxutils import escape

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle, KeepTogether

ROOT = Path(__file__).resolve().parents[2]
EVIDENCE = ROOT / "Assets/Art/Documentation/Performance/Device"
OUT = ROOT / "output/pdf/PerformanceReport_Device.pdf"


def create():
    data = json.loads((EVIDENCE / "DeviceComparison.json").read_text(encoding="utf-8"))
    receipt = json.loads((EVIDENCE / "SamplingBuild.json").read_text(encoding="utf-8"))
    conditions = json.loads((EVIDENCE / "DeviceConditions.json").read_text(encoding="utf-8"))
    assert data["is_phone"] and data["meta"]["wechatPlatform"] in ("android", "ios")
    assert conditions["session"] == data["session"]
    meta, results = data["meta"], data["results"]
    pdfmetrics.registerFont(TTFont("CJK", "C:/Windows/Fonts/simhei.ttf"))
    navy, muted, teal = colors.HexColor("#182F43"), colors.HexColor("#536578"), colors.HexColor("#087B70")
    styles = {
        "body": ParagraphStyle("body", fontName="CJK", fontSize=9.3, leading=14, textColor=navy, wordWrap="CJK", spaceAfter=5),
        "small": ParagraphStyle("small", fontName="CJK", fontSize=8, leading=11.5, textColor=muted, wordWrap="CJK", spaceAfter=4),
        "heading": ParagraphStyle("heading", fontName="CJK", fontSize=11, leading=15, textColor=teal, spaceBefore=9, spaceAfter=5),
        "title": ParagraphStyle("title", fontName="CJK", fontSize=20, leading=27, textColor=navy, spaceAfter=5),
        "cell": ParagraphStyle("cell", fontName="CJK", fontSize=9, leading=13, textColor=navy, wordWrap="CJK"),
        "number": ParagraphStyle("number", fontName="CJK", fontSize=9, leading=13, alignment=TA_CENTER, textColor=navy),
    }
    story = []
    def para(text, kind="body"):
        story.append(Paragraph(escape(text), styles[kind]))
    para("纸箱涂鸦堡垒 - 真机性能优化", "title")
    para("微信小游戏 / iQOO 13 / 2026-11-29 22:18（北京时间）", "small")
    para(f"压力档完整规则 CPU 平均耗时降低 {-results['Stress']['mean_change_percent']:.1f}%；三组独立配对均降低 38.6%～38.9%。")
    para("01  问题与原因", "heading")
    para("密集敌人与慢速弹丸并存时，原规则在选敌时为每个敌人扫描在途友弹，再为每枚友弹线性查找目标，重复查询随两类对象数量共同放大。真机压力窗口保持 100 个敌人、242～256 枚弹丸，优化前完整 Tick 平均耗时 2.318 ms/步。本项定位规则热点。")
    para("02  修改与对比条件", "heading")
    para("增加敌人 ID 索引与在途直击伤害索引，在生成、发射、移除及死亡时维护，替代重复扫描。前后均保留 QF 对象池、同一选敌与伤害规则；完整 Tick 计时包含索引维护成本。")
    para(f"设备：用户确认 iQOO 13，SDK 返回 vivo V2408A / {meta['os']} / {meta['gpu']}；微信 {meta['wechatVersion']}，基础库 {meta['wechatSDKVersion']}。用户确认未充电、未开省电；温度未采集。")
    para(f"同包资源版本 {receipt['resourceVersion']}，团结 {meta['unity']}；Development、自动 Profiler 连接、WebGL2 开启，脚本调试与 Deep Profiling 关闭。前后共用 {meta['screenWidth']}×{meta['screenHeight']}、Quality={meta['quality']}；未降分辨率、画质或同档内容数。")
    para("主界面“真机性能测试”提供正常／压力演示及自动对比。两档固定 seed 42、关闭成长和主动技能；压力为 0.05 秒尝试刷 8 个，上限 100 敌人／256 弹丸。正常实测 2～6 敌人、0～2 弹丸。每档先预热两版，再交替测 3 对；固定 20 ms 模拟步，均比较模拟 [10,30) 秒。")
    para("03  手机实测结果", "heading")
    rows = [["负载 / 指标", "优化前", "优化后", "降幅"]]
    for name, chinese in (("Normal", "正常"), ("Stress", "压力")):
        result = results[name]
        rows.append([f"{chinese} / 平均每步 CPU", f"{result['before']['mean_us_per_step']/1000:.3f} ms", f"{result['after']['mean_us_per_step']/1000:.3f} ms", f"{-result['mean_change_percent']:.1f}%"])
        rows.append([f"{chinese} / 10步块 CPU P95", f"{result['before']['p95_us_per_10_step_block']/1000:.3f} ms", f"{result['after']['p95_us_per_10_step_block']/1000:.3f} ms", f"{-result['p95_block_change_percent']:.1f}%"])
    cells = [[Paragraph(escape(x), styles["cell" if c == 0 else "number"]) for c, x in enumerate(row)] for row in rows]
    table = Table(cells, colWidths=[222, 89, 89, 87], hAlign="LEFT")
    table.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, 0), colors.HexColor("#DDECE8")),
        ("BACKGROUND", (0, 1), (-1, -1), colors.HexColor("#F4F7FA")),
        ("LINEBELOW", (0, 0), (-1, 0), .6, teal),
        ("LINEBELOW", (0, 2), (-1, 2), .5, colors.HexColor("#CBD7DF")),
        ("LEFTPADDING", (0, 0), (-1, -1), 9), ("RIGHTPADDING", (0, 0), (-1, -1), 9),
        ("TOPPADDING", (0, 0), (-1, -1), 7), ("BOTTOMPADDING", (0, 0), (-1, -1), 7),
        ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
    ]))
    story.append(table)
    story.append(Spacer(1, 6))
    para("每档每版 300 个计时块、3000 步；平均值按总计时／总步数计算，P95 对 10 步块采用 R-7 插值，不是单步或游戏帧 P95。600 个配对检查点的状态摘要与负载全部一致；检查与日志在计时外。Stopwatch 观测最小正增量 0.9 μs。", "small")
    para("04  代价、限制与证据", "heading")
    para("代价是两份有容量界限的字典及维护分支，内存增量未实测。诊断入口共用约 256 KiB 原始 SDF 图集；两版相同。基准隔离 UI／音频监听及渲染，不代表整场 FPS、GPU 或 GC 改善；正常档绝对节省仅约 0.010 ms/步。开发版、单台高性能安卓及未记录温度是外推限制。")
    para("原始手机日志、1200 行块样本、参数快照、汇总及构建哈希：Assets/Art/Documentation/Performance/Device/。分析命令见该目录 README；生产修改：BattleSystem.cs。Editor 旧报告另存，不混入本表。", "small")
    para(f"采样 ID：{data['session']}  |  原始日志 SHA-256：{data['source_sha256'][:24]}…", "small")
    OUT.parent.mkdir(parents=True, exist_ok=True)
    def footer(canvas, doc):
        canvas.setStrokeColor(colors.HexColor("#D4DFE7"))
        canvas.line(54, 37, 541, 37)
        canvas.setFont("CJK", 8)
        canvas.setFillColor(muted)
        canvas.drawString(54, 24, "同一手机 / 同一构建 / 同档负载 / 同一模拟时段")
        canvas.drawRightString(541, 24, str(doc.page))
    doc = SimpleDocTemplate(str(OUT), pagesize=A4, leftMargin=54, rightMargin=54,
                            topMargin=39, bottomMargin=49, title="纸箱涂鸦堡垒：真机性能优化说明", author="项目性能记录")
    doc.build(story, onFirstPage=footer, onLaterPages=footer)
    print(OUT)


if __name__ == "__main__":
    create()
