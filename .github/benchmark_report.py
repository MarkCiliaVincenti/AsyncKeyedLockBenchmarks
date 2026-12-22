import json
import os
import subprocess
from datetime import datetime, timezone
from html import escape
from pathlib import Path
from urllib.parse import parse_qs

reports = Path("reports")
groups = {}
featured = {"AsyncKeyedLock": 0, "AsyncKeyedLockNoPooling": 1, "StripedAsyncKeyedLock": 2}
packages = {
    "AsyncDuplicateLock": None,
    "TheodorZoulias": None,
    "AsyncKeyedLock": "AsyncKeyedLock",
    "AsyncKeyedLockNoPooling": "AsyncKeyedLock",
    "AsyncKeyLock": "AsyncKeyLock",
    "AsyncKeyLockFromImageSharpWeb": "SixLabors.ImageSharp.Web",
    "DaoIndividualLock": "Dao.IndividualLock",
    "KeyedSemaphores": "KeyedSemaphores",
    "KeyedSemaphoresDictionary": "KeyedSemaphores",
    "NeoSmart": "NeoSmart.Synchronization",
    "StlFusionAsyncLockSet": "Stl.Fusion",
    "StripedAsyncKeyedLock": "AsyncKeyedLock",
    "StripedAsyncLock": "AsyncUtilities",
}

for path in reports.glob("*/*-report-full-compressed.json"):
    manifest = json.loads(path.with_name("packages.json").read_bytes())
    framework, = manifest["projects"][0]["frameworks"]
    versions = {p["id"]: p["resolvedVersion"] for p in framework["topLevelPackages"]}
    rows = json.loads(path.read_bytes())["Benchmarks"]
    if len({row["Parameters"] for row in rows}) != 2:
        raise SystemExit(f"Expected both key modes in {path}")
    for mode in ("False", "True"):
        results = [r for r in rows if parse_qs(r["Parameters"])["NewStringPerLock"] == [mode]]
        if len(results) != len(packages) or {r["Method"] for r in results} != packages.keys():
            raise SystemExit(f"Missing or duplicate benchmarks in {path} for NewStringPerLock={mode}")
        params = parse_qs(results[0]["Parameters"])
        keys, workers = map(int, params["Setting"][0].strip("()").split(","))
        workload = (keys, workers, int(params["GuidReversals"][0]), mode == "True")
        if workload in groups:
            raise SystemExit(f"Duplicate workload in {path}")
        for row in results:
            if not row.get("Statistics") or row["Statistics"]["Mean"] <= 0:
                raise SystemExit(f"Missing timing for {row['FullName']}")
            # BenchmarkDotNet quotes display names containing spaces.
            row["MethodTitle"] = row["MethodTitle"].strip("'")
        groups[workload] = results, versions

expected = {(keys, workers, n, fresh) for keys, workers in [(200, 100), (200, 10000), (10000, 100)]
            for n in [0, 1, 5] for fresh in [False, True]}
if groups.keys() != expected:
    raise SystemExit(f"Unexpected or missing workloads: {groups.keys() ^ expected}")

site = Path("pages")
history = site / "history"
latest = site / "index.html"
repo = f"https://github.com/{os.environ['GITHUB_REPOSITORY']}"
sha = os.environ["GITHUB_SHA"]
run = os.environ["GITHUB_RUN_ID"]
attempt = os.environ["GITHUB_RUN_ATTEMPT"]

header = """<!doctype html>
<html lang="en">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Async keyed lock benchmarks</title>
<style>
body { font: .875rem/1.45 system-ui, sans-serif; color: #17283e; background: #f3f6fa;
       max-width: 70rem; margin: auto; padding: 1rem; }
a { color: #075dab; }
h1 { font-size: 1.5rem; margin-bottom: .3rem; }
h2 { font-size: 1rem; margin: 0; }
section { margin: 1rem 0; padding: 1rem; background: white; border-radius: .6rem; }
div { overflow-x: auto; }
table { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums; }
th, td { text-align: right; padding: .4rem; white-space: nowrap; border-bottom: 1px solid #dae2eb; }
th:first-child { text-align: left; }
.featured { background: #e0efff; }
.best { color: #08613b; font-weight: 700; }
</style>
<h1>Async keyed lock benchmarks</h1>"""

page = [header, f"""
<a href="{repo}/commit/{sha}">{sha[:8]}</a> &middot;
<a href="{repo}/actions/runs/{run}/attempts/{attempt}">Run and reports</a> &middot;
<a href="./history/">History</a> &middot; <a href="{repo}">Source</a>
<p>Mean time and managed allocations cover the entire workload across all keys.
Ratios compare each implementation with AsyncKeyedLocker with pooling (1.00).
Blue rows identify the three AsyncKeyedLock implementations.
Lower is better. Green marks the lowest time and allocations.</p>
"""]

for (keys, workers, reversals, fresh), (rows, versions) in sorted(groups.items()):
    page.append(f"""<section>
<h2>{workers:,} workers &times; {keys:,} keys &middot; <code>NewStringPerLock = {str(fresh).lower()}</code> ({'new string per acquisition' if fresh else 'reused key strings'})</h2>
<p>{workers * keys:,} total acquisitions &middot; {reversals} GUID reversal{'s' if reversals != 1 else ''} per acquisition</p>
<div><table>
<thead><tr><th>Implementation</th><th>Version</th><th>Mean (ms)</th><th>Time ratio</th>
<th>Allocated (MiB)</th><th>Allocation ratio</th></tr></thead>
<tbody>""")
    baseline = next(row for row in rows if row["Method"] == "AsyncKeyedLock")
    base_time = baseline["Statistics"]["Mean"]
    base_bytes = baseline["Memory"]["BytesAllocatedPerOperation"]
    fastest = min(row["Statistics"]["Mean"] for row in rows)
    smallest = min(row["Memory"]["BytesAllocatedPerOperation"] for row in rows)
    for row in sorted(rows, key=lambda r: (featured.get(r["Method"], len(featured)), r["MethodTitle"].casefold())):
        package = packages[row["Method"]]
        version_cell = "Local source"
        if package:
            version = escape(versions[package])
            version_cell = f'<a href="https://www.nuget.org/packages/{package}/{version}">{version}</a>'
        mean = row["Statistics"]["Mean"]
        allocated = row["Memory"]["BytesAllocatedPerOperation"]
        row_class = ' class="featured"' if row["Method"] in featured else ''
        time_class = ' class="best"' if mean == fastest else ''
        alloc_class = ' class="best"' if allocated == smallest else ''
        alloc_ratio = f"{allocated / base_bytes:.2f}" if base_bytes else "&mdash;"
        page.append(f"""<tr{row_class}><th scope="row">{escape(row["MethodTitle"])}</th>
<td>{version_cell}</td>
<td{time_class}>{mean / 1e6:,.2f}</td><td>{mean / base_time:.2f}</td>
<td{alloc_class}>{allocated / 2**20:,.2f}</td><td>{alloc_ratio}</td></tr>""")
    page.append("</tbody></table></div></section>")

# Use the previous Pages commit to distinguish publications, including reruns.
history.mkdir(exist_ok=True)
if latest.exists():
    timestamp, revision = subprocess.check_output(
        ["git", "-C", str(site), "log", "-1", "--format=%ct %h", "--", "index.html"],
        text=True,
    ).split()
    previous = latest.read_text(encoding="utf-8")
    previous = previous.replace('<a href="./history/">History</a>',
                                '<a href="../">Latest</a> &middot; <a href="./">History</a>')
    (history / f"{timestamp}-{revision}.html").write_text(previous, encoding="utf-8")

archive = [header, '<a href="../">Latest results</a>', '<section><h2>Previous runs</h2><ul>']
for path in sorted(history.glob("[0-9]*-*.html"), reverse=True):
    published = datetime.fromtimestamp(int(path.stem.split("-")[0]), timezone.utc)
    archive.append(f'<li><a href="{path.name}">{published:%Y-%m-%d %H:%M:%S} UTC</a></li>')
if not latest.exists():
    archive.append("<li>The first report is still the latest run.</li>")
archive.append("</ul></section></html>")
(history / "index.html").write_text("\n".join(archive), encoding="utf-8")
latest.write_text("\n".join(page + ["</html>"]), encoding="utf-8")
