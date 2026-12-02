"""Build the public Monica source pin into a local NuGet feed for this archive."""
from __future__ import annotations

from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
MONICA_URL = "https://github.com/Tairitsua/Monica.git"


def run(*args: str, cwd: Path) -> None:
    subprocess.run(args, cwd=cwd, check=True)


def collect_projects(repo: Path, package_ids: set[str]) -> set[Path]:
    pending = [repo / package / f"{package}.csproj" for package in package_ids]
    projects = set()
    while pending:
        path = pending.pop().resolve(strict=True)
        if not path.is_relative_to(repo):
            raise ValueError(f"Project reference escapes the Monica source pin: {path}")
        if path in projects:
            continue
        projects.add(path)
        project = ET.parse(path)
        for reference in project.findall(".//ProjectReference"):
            include = reference.attrib["Include"].replace("\\", "/")
            pending.append(path.parent / include)
    return projects


def main() -> None:
    props = ET.parse(ROOT / "Directory.Build.props")
    revision = props.findtext(".//MonicaRevision")
    version = props.findtext(".//MonicaVersion")
    if revision is None or not re.fullmatch(r"[0-9a-f]{40}", revision) \
            or version != f"1.0.0-dapr-archive.r{revision[:12]}":
        raise ValueError("The archive's source revision and local dependency version must match.")

    output = ROOT / "artifacts" / "monica-feed"
    roots = {
        ref.attrib["Include"]
        for project in [*ROOT.glob("src/*/*.csproj"), *ROOT.glob("tests/*/*.csproj")]
        for ref in ET.parse(project).findall(".//PackageReference")
        if ref.attrib["Include"].startswith("Monica.")
    }
    with tempfile.TemporaryDirectory(prefix="monica-dapr-source-") as directory:
        working = Path(directory).resolve()
        repo = working / "Monica"
        feed = working / "feed"
        run("git", "init", str(repo), cwd=working)
        run("git", "remote", "add", "origin", MONICA_URL, cwd=repo)
        run("git", "fetch", "--no-tags", "--depth=1", "origin", revision, cwd=repo)
        run("git", "checkout", "--detach", revision, cwd=repo)
        solution = ET.Element("Solution")
        for project in sorted(collect_projects(repo, roots)):
            ET.SubElement(solution, "Project", Path=project.relative_to(repo).as_posix())
        path = repo / "ArchiveDependencies.slnx"
        ET.ElementTree(solution).write(path, encoding="utf-8")
        run("dotnet", "pack", path.name, "-c", "Release", "-m",
            "--output", str(feed), f"-p:Version={version}", f"-p:PackageVersion={version}",
            "-p:IncludeSymbols=false", cwd=repo)
        output.mkdir(parents=True, exist_ok=True)
        for package in feed.glob(f"*.{version}.nupkg"):
            shutil.copy2(package, output / package.name)
    if not all((output / f"{package}.{version}.nupkg").exists() for package in roots):
        raise RuntimeError("The local feed is missing one or more required Monica packages.")
    print(f"Monica dependency feed: {output}")


if __name__ == "__main__":
    main()
