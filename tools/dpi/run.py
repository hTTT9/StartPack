"""WinForms на рабочем столе 96 DPI. В изолированных копиях масштабируем
размеры и шрифты. Системные рамки и панель задач остаются исходными.
Запуск из корня проекта после build.ps1: python tools/dpi/run.py
"""
from pathlib import Path
import os
import subprocess
import sys

OUTPUT = Path("out/dpi")
CSC = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
REFS = ("System System.Core System.Drawing System.Windows.Forms System.Web.Extensions "
        "System.IO.Compression System.IO.Compression.FileSystem Microsoft.CSharp "
        "Microsoft.VisualBasic System.ServiceProcess").split()


def probe(percent):
    if not 100 <= percent <= 200:
        raise ValueError(percent)
    target = OUTPUT / str(percent)
    target.mkdir(parents=True, exist_ok=True)
    scale = f"{percent / 100}f"
    sources = []
    for path in Path("src").glob("*.cs"):
        text = path.read_text(encoding="utf-8-sig")
        text = text.replace("g.DpiX / 96f", scale)
        text = text.replace("new Font(family, size, style)", f"new Font(family, size * {scale}, style)")
        text = text.replace("12f * (96f / 96f)", f"12f * {scale}")
        for size in ("9.5f", "11f"):
            text = text.replace(f'new Font("Consolas", {size})', f'new Font("Consolas", {size} * {scale})')
        dest = target / path.name
        dest.write_text(text, encoding="utf-8-sig")
        sources.append(dest)

    exe = target / "Probe.exe"
    subprocess.run([CSC, "/nologo", "/target:winexe", "/main:Probe", "/codepage:65001",
                    f"/out:{exe}", "/win32manifest:src/app.manifest",
                    "/resource:assets/app-256.png,StartPack.app-256.png",
                    *[f"/r:{ref}.dll" for ref in REFS], *sources, Path("tools/dpi/Probe.cs")], check=True)
    report = target / "report.txt"
    with report.open("w") as log:
        result = subprocess.run([exe, target], stdout=log, stderr=subprocess.STDOUT, timeout=90)
    lines = report.read_text(errors="replace").splitlines()
    print(percent, *[line for line in lines if not line.startswith("OK ")], sep="\n", flush=True)
    return result.returncode == 0 and "errors=0" in lines


if __name__ == "__main__":
    scales = [int(x) for x in sys.argv[1:]] or [100, 125, 150, 175, 200]
    results = [probe(scale) for scale in scales]
    sys.exit(0 if all(results) else 1)
