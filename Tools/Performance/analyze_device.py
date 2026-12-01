"""从 Unity/微信连接日志提取配对规则基准；默认拒绝 Editor 和开发者工具样本。"""
import argparse
import csv
import hashlib
import json
import math
import statistics
from pathlib import Path


def records(path):
    decoder = json.JSONDecoder()
    found = []
    for line in path.read_text(encoding="utf-8-sig", errors="replace").splitlines():
        for tag in ("META", "PAIR", "DONE"):
            marker = f"[DEVICEPERF_{tag}] "
            if marker not in line:
                continue
            try:
                value, _ = decoder.raw_decode(line.split(marker, 1)[1].lstrip())
            except (ValueError, json.JSONDecodeError):
                continue  # 代码回显或截断行不能作为证据。
            if isinstance(value, dict) and value.get("session"):
                found.append((tag, value))
    return found


def percentile(values, p):
    """线性插值，等价于常用的 R-7 定义。"""
    values = sorted(values)
    pos = (len(values) - 1) * p
    lo = math.floor(pos)
    hi = math.ceil(pos)
    return values[lo] + (values[hi] - values[lo]) * (pos - lo)


def analyze(source, output, session=None, allow_editor=False):
    all_records = records(source)
    complete = [v["session"] for tag, v in all_records
                if tag == "DONE" and v.get("valid") is True and v.get("pairs") == 6]
    if session is None:
        if not complete:
            raise ValueError("尚无完成的有效采样：需 META、6 个 PAIR 和 valid=true 的 DONE。")
        session = complete[-1]
    selected = [(tag, v) for tag, v in all_records if v["session"] == session]
    metas = [v for tag, v in selected if tag == "META"]
    if not metas:
        raise ValueError("META 缺失。")
    meta = metas[-1]
    platform = str(meta.get("wechatPlatform", "")).lower()
    if not allow_editor and platform not in ("android", "ios"):
        raise ValueError(f"拒绝非手机数据：wechatPlatform={platform!r}。")
    if session not in complete:
        raise ValueError("本轮未完整结束或已取消。")
    # 远程日志可能重复转发；相同键只接受内容完全相同的记录。
    pairs = {}
    for tag, value in selected:
        if tag != "PAIR":
            continue
        key = (value["scenario"], value["pair"])
        if key in pairs and value != pairs[key]:
            raise ValueError(f"重复记录冲突：{key}")
        pairs[key] = value
    if set(pairs) != {(s, i) for s in ("Normal", "Stress") for i in range(3)}:
        raise ValueError("必须有正常、压力各 3 对。")
    rows, result = [], {}
    for scenario in ("Normal", "Stress"):
        loads, pooled = [], {"before": [], "after": []}
        per_pair = []
        for pair in range(3):
            item = pairs[scenario, pair]
            if item.get("stateIdentical") is not True or item["stepsPerBlock"] != 10 or item["blocks"] != 100:
                raise ValueError("状态不一致或采样窗口改变，不能接受。")
            for load in ("enemies", "projectiles"):
                if item["before"][load] != item["after"][load]:
                    raise ValueError(f"前后负载不同：{scenario}/{pair}/{load}")
            means = {}
            for side in ("before", "after"):
                replay = item[side]
                if any(len(replay[k]) != 100 for k in ("blockMicroseconds", "enemies", "projectiles")):
                    raise ValueError("原始数组长度不足。")
                times = replay["blockMicroseconds"]
                if any(not math.isfinite(t) or t < 0 for t in times):
                    raise ValueError("无效计时。")
                if not any(times):
                    raise ValueError("计时全部为零，需增大计时块。")
                pooled[side].extend(times)
                means[side] = statistics.mean(times) / 10
                for block, us in enumerate(times):
                    rows.append([session, scenario, pair, side, block, 10 + block * .2,
                                 us, replay["enemies"][block], replay["projectiles"][block]])
            loads.extend(zip(item["before"]["enemies"], item["before"]["projectiles"]))
            per_pair.append({"pair": pair, "mean_us_per_step": means,
                             "mean_change_percent": (means["after"] / means["before"] - 1) * 100})
        stats = {}
        for side, times in pooled.items():
            stats[side] = {
                "blocks": len(times), "steps": len(times) * 10,
                "mean_us_per_step": statistics.mean(times) / 10,
                "p95_us_per_10_step_block": percentile(times, .95),
                "total_timed_cpu_ms": sum(times) / 1000,
                "zero_blocks": times.count(0),
            }
        result[scenario] = {
            **stats, "pairs": per_pair, "state_checkpoints_identical": 300,
            "enemies_range": [min(x[0] for x in loads), max(x[0] for x in loads)],
            "projectiles_range": [min(x[1] for x in loads), max(x[1] for x in loads)],
            "mean_change_percent": (stats["after"]["mean_us_per_step"] / stats["before"]["mean_us_per_step"] - 1) * 100,
            "p95_block_change_percent": (stats["after"]["p95_us_per_10_step_block"] / stats["before"]["p95_us_per_10_step_block"] - 1) * 100,
        }
    output.mkdir(parents=True, exist_ok=True)
    summary = {"source": str(source.resolve()), "source_sha256": hashlib.sha256(source.read_bytes()).hexdigest(),
               "session": session, "is_phone": platform in ("android", "ios"), "meta": meta,
               "method": "R-7 percentile; three pairs pooled; P95 measures 10-step CPU blocks, not game frames or single steps",
               "results": result}
    (output / "DeviceComparison.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
    (output / "DeviceRawRecords.json").write_text(json.dumps(selected, ensure_ascii=False, indent=2), encoding="utf-8")
    with (output / "DeviceBlockSamples.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["session", "scenario", "pair", "version", "block", "simulation_start_seconds", "cpu_us_per_10_steps", "enemies_at_block_end", "projectiles_at_block_end"])
        writer.writerows(rows)
    return summary


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--log", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--session")
    parser.add_argument("--allow-editor", action="store_true", help="仅验证分析工具，结果不得作为真机结论")
    args = parser.parse_args()
    try:
        report = analyze(args.log, args.output, args.session, args.allow_editor)
        print(json.dumps({"session": report["session"], "is_phone": report["is_phone"], "results": report["results"]}, ensure_ascii=False, indent=2))
    except ValueError as error:
        parser.exit(2, str(error) + "\n")
