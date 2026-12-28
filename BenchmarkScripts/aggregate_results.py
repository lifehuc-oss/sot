import csv
import glob
import os
import statistics
import sys


def parse_float(val):
    if val is None or val == "" or val == "N/A":
        return None
    try:
        return float(val)
    except ValueError:
        return None


def load_tag_summaries(bench_dir, tag):
    pattern = os.path.join(bench_dir, f"{tag}_run*", f"summary_{tag}_run*.csv")
    files = sorted(glob.glob(pattern))
    rows = []
    for f in files:
        with open(f, "r", encoding="utf-8") as fh:
            reader = csv.DictReader(fh)
            for row in reader:
                rows.append(row)
    return rows


def load_segment_means(bench_dir, tag):
    pattern = os.path.join(bench_dir, f"{tag}_run*", f"frames_{tag}_run*.csv")
    files = sorted(glob.glob(pattern))
    seg_vals = {s: [] for s in range(1, 7)}
    for f in files:
        with open(f, "r", encoding="utf-8") as fh:
            reader = csv.DictReader(fh)
            for row in reader:
                s = int(row["segment"])
                ms = parse_float(row["frame_ms"])
                if ms is not None:
                    seg_vals[s].append(ms)
    return {s: (statistics.mean(v) if v else None) for s, v in seg_vals.items()}


def avg_metric(rows, key):
    vals = [parse_float(r.get(key)) for r in rows]
    vals = [v for v in vals if v is not None]
    if not vals:
        return None
    return statistics.mean(vals)


def fmt(v, unit="", dec=2):
    if v is None:
        return "N/A"
    return f"{v:.{dec}f}{unit}"


def delta_pct(before, after, lower_is_better=True):
    if before is None or after is None or before == 0:
        return "N/A"
    pct = (after - before) / before * 100.0
    sign = "+" if pct > 0 else ""
    return f"{sign}{pct:.1f}%"


def main():
    bench_dir = sys.argv[1] if len(sys.argv) > 1 else r"G:\UnityProjects\MOIP_Coursework\BenchResults"
    before_tag = sys.argv[2] if len(sys.argv) > 2 else "before_release"
    after_tag = sys.argv[3] if len(sys.argv) > 3 else "after_release"

    b_rows = load_tag_summaries(bench_dir, before_tag)
    a_rows = load_tag_summaries(bench_dir, after_tag)

    print(f"# Benchmark Comparison: `{before_tag}` ({len(b_rows)} runs) vs `{after_tag}` ({len(a_rows)} runs)\n")

    metrics = [
        ("Mean FPS", "mean_fps", "", 2, False),
        ("Mean Frame Time (ms)", "mean_frame_ms", " ms", 3, True),
        ("Median Frame Time (ms)", "median_frame_ms", " ms", 3, True),
        ("P95 Frame Time (ms)", "p95_frame_ms", " ms", 3, True),
        ("P99 Frame Time (ms)", "p99_frame_ms", " ms", 3, True),
        ("Frames > 16.67 ms", "frames_over_16_67ms", "", 1, True),
        ("Frames > 33.33 ms", "frames_over_33_33ms", "", 1, True),
        ("Time to First Frame (ms)", "time_to_first_frame_ms", " ms", 1, True),
        ("GC Gen0 Collections", "gc_gen0_collections", "", 1, True),
        ("Mean Draw Calls", "mean_draw_calls", "", 1, True),
        ("Mean SetPass Calls", "mean_setpass_calls", "", 1, True),
        ("Mean Batches", "mean_batches", "", 1, True),
        ("Mean Triangles", "mean_triangles", "", 0, True),
        ("Mean GC Alloc / Frame (B)", "mean_gc_alloc_bytes", " B", 0, True),
        ("Peak Working Set RAM (MB)", "peak_working_set_mb", " MB", 2, True),
        ("Peak Unity Alloc (MB)", "peak_unity_alloc_mb", " MB", 2, True),
        ("Peak Texture Memory (MB)", "peak_texture_mem_mb", " MB", 2, True),
        ("Peak Audio Memory (MB)", "peak_audio_mem_mb", " MB", 2, True),
    ]

    print("| Metric | Before (mean of runs) | After (mean of runs) | Delta |")
    print("|---|---:|---:|---:|")
    for label, key, unit, dec, lower_better in metrics:
        bv = avg_metric(b_rows, key)
        av = avg_metric(a_rows, key)
        print(f"| {label} | {fmt(bv, unit, dec)} | {fmt(av, unit, dec)} | {delta_pct(bv, av, lower_better)} |")

    b_seg = load_segment_means(bench_dir, before_tag)
    a_seg = load_segment_means(bench_dir, after_tag)
    print("\n## Route Segment Breakdown (Mean Frame Time, ms)\n")
    print("| Segment | Before (ms) | After (ms) | Delta |")
    print("|---|---:|---:|---:|")
    for s in range(1, 7):
        print(f"| Segment {s} | {fmt(b_seg[s], ' ms', 3)} | {fmt(a_seg[s], ' ms', 3)} | {delta_pct(b_seg[s], a_seg[s], True)} |")


if __name__ == "__main__":
    main()
