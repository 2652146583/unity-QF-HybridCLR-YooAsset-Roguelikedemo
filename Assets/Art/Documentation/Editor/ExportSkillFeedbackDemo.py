from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parent
frames_dir = root / "SkillFeedbackFrames"
normal = sorted(frames_dir.glob("Normal_*.png"))
simple = sorted(frames_dir.glob("Simple_*.png"))
assert len(normal) == len(simple) == 48, (len(normal), len(simple))
durations = [50 if i % 6 == 5 else 40 for i in range(48)]
palette_source = Image.new("RGB", (120 * 12, 214 * 8))
for i, path in enumerate(normal + simple):
    with Image.open(path) as source:
        palette_source.paste(source.convert("RGB").resize((120, 214), Image.Resampling.LANCZOS), ((i % 12) * 120, (i // 12) * 214))
palette = palette_source.quantize(colors=256, method=Image.Quantize.MEDIANCUT)
comparison = []
for left_path, right_path in zip(normal, simple):
    with Image.open(left_path) as left, Image.open(right_path) as right:
        canvas = Image.new("RGB", (810, 720), "#fcf4df")
        canvas.paste(left.convert("RGB").resize((405, 720), Image.Resampling.LANCZOS), (0, 0))
        canvas.paste(right.convert("RGB").resize((405, 720), Image.Resampling.LANCZOS), (405, 0))
        comparison.append(canvas.quantize(palette=palette, dither=Image.Dither.NONE))
comparison[0].save(root / "TA_Comparison.gif", save_all=True, append_images=comparison[1:], duration=durations, loop=0, optimize=True, disposal=1)
comparison[0].save(root / "TA_PaperBurst_Chinese.gif", save_all=True, append_images=comparison[1:], duration=durations, loop=0, optimize=True, disposal=1)
for quality, paths in (("Normal", normal), ("Simple", simple)):
    frames = []
    for path in paths:
        with Image.open(path) as source:
            frames.append(source.convert("RGB").resize((405, 720), Image.Resampling.LANCZOS).quantize(palette=palette, dither=Image.Dither.NONE))
    frames[0].save(root / ("TA_" + quality + ".gif"), save_all=True, append_images=frames[1:], duration=durations, loop=0, optimize=True, disposal=1)
print("Exported Unity capture: TA_Comparison.gif / TA_Normal.gif / TA_Simple.gif")
