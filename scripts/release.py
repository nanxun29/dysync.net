#!/usr/bin/env python3
"""Release metadata, immutable retries and publication. Requires gh and Docker CLI."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

IMAGE = "ccr.ccs.tencentyun.com/nanxun111/dy"
OPENLIST = "https://openlist.nxsir.cn"
VERSION_RE = re.compile(r"(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)")
DIGEST_RE = re.compile(r"sha256:[0-9a-f]{64}")


def version_tuple(version):
    if not VERSION_RE.fullmatch(version):
        raise ValueError("Version must be three numeric components, e.g. 1.2.3 (no prerelease suffix).")
    parts = tuple(map(int, version.split(".")))
    if max(parts) > 65534:
        raise ValueError("Each version component must be <= 65534 for .NET assembly versions.")
    return parts


def metadata(version, commit, repository, epoch):
    version_tuple(version)
    if not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise ValueError("Expected the full source commit SHA.")
    if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repository):
        raise ValueError("Invalid GitHub repository.")
    if int(epoch) <= 0:
        raise ValueError("Invalid source timestamp.")
    repo_name = repository.split("/")[1]
    return {
        "version": version, "tag": "v" + version, "commit": commit,
        "repository": repository, "epoch": str(epoch), "image": IMAGE,
        "fpk": f"dy.net-{version}-x86_64.fpk",
        "openlist_dir": f"/yidongpan/构建产物/{repo_name}/dy.net/{version}/fnos-amd64",
    }


def run(*args, **kwargs):
    return subprocess.run(args, check=True, text=True, **kwargs)


def output(name, value):
    if path := os.environ.get("GITHUB_OUTPUT"):
        with open(path, "a", encoding="utf-8") as stream:
            stream.write(f"{name}={value}\n")


def sha256(path):
    with open(path, "rb") as stream:
        hasher = hashlib.sha256()
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            hasher.update(block)
        return hasher.hexdigest()


class GitHub:
    def __init__(self, repository):
        self.repository = repository

    def api(self, endpoint, missing=False, **fields):
        args = ["gh", "api", f"repos/{self.repository}/{endpoint}"]
        if fields:
            args += ["--method", "POST"]
            for key, value in fields.items():
                args += ["-f", f"{key}={value}"]
        response = subprocess.run(args, text=True, capture_output=True)
        if response.returncode:
            if missing and "(HTTP 404)" in response.stderr:
                return None
            raise RuntimeError(f"GitHub request failed for {endpoint}: {response.stderr.strip()}")
        return json.loads(response.stdout) if response.stdout else None

    def release(self, tag):
        release = self.api(f"releases/tags/{tag}", missing=True)
        if release is not None:
            return release
        # The tag endpoint only returns published releases. Authenticated listing
        # also includes drafts, which must be reused when publication is retried.
        page = 1
        while True:
            releases = self.api(f"releases?per_page=100&page={page}")
            for candidate in releases:
                if candidate["tag_name"] == tag:
                    return candidate
            if len(releases) < 100:
                return None
            page += 1

    def tag_commit(self, tag):
        ref = self.api(f"git/ref/tags/{tag}", missing=True)
        if ref is None:
            return None
        obj = ref["object"]
        for _ in range(10):
            if obj["type"] == "commit":
                return obj["sha"]
            if obj["type"] != "tag":
                break
            obj = self.api(f"git/tags/{obj['sha']}")["object"]
        raise RuntimeError(f"Cannot resolve release tag {tag} to a commit.")

    def check_source(self, meta):
        tag_commit = self.tag_commit(meta["tag"])
        if tag_commit is not None and tag_commit != meta["commit"]:
            raise RuntimeError("This version tag points to another commit; choose a new version.")
        release = self.release(meta["tag"])
        if release and tag_commit is None:
            target = self.api(f"commits/{release['target_commitish']}")["sha"]
            if target != meta["commit"]:
                raise RuntimeError("Existing draft release belongs to another commit.")
        return release

    def download(self, tag, name, directory):
        run("gh", "release", "download", tag, "--repo", self.repository,
            "--pattern", name, "--dir", str(directory), "--clobber")

    def saved_build(self, meta, release, directory):
        if release and any(a["name"] == "build-info.json" for a in release["assets"]):
            self.download(meta["tag"], "build-info.json", directory)
            saved = json.loads((Path(directory) / "build-info.json").read_text())
            if saved["commit"] != meta["commit"] or saved["version"] != meta["version"]:
                raise RuntimeError("Existing build record does not match the requested source.")
            return saved
        return None


def current_metadata():
    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
    epoch = subprocess.check_output(["git", "show", "-s", "--format=%ct", "HEAD"], text=True).strip()
    event = os.environ.get("GITHUB_EVENT_NAME", "workflow_dispatch")
    if event == "push":
        if os.environ.get("GITHUB_REF_TYPE") != "tag":
            raise ValueError("Automatic publication only accepts version tags.")
        tag = os.environ["GITHUB_REF_NAME"]
        if not tag.startswith("v"):
            raise ValueError("Release tags must start with v.")
        version = tag[1:]
    else:
        version = os.environ["RELEASE_VERSION"]
    return metadata(version, commit, os.environ["GITHUB_REPOSITORY"], epoch)


def prepare():
    missing = [name for name in ("CCC_USERNAME", "CCC_PASSWORD", "OPENLIST_USERNAME", "OPENLIST_PASSWORD")
               if not os.environ.get(name)]
    if missing:
        raise RuntimeError("Missing repository secrets: " + ", ".join(missing))
    meta = current_metadata()
    GitHub(meta["repository"]).check_source(meta)
    for key, value in meta.items():
        output(key, value)
    print(f"Release {meta['tag']} from {meta['commit']}")


def reuse(meta, kind, arch, directory):
    directory.mkdir(parents=True, exist_ok=True)
    github = GitHub(meta["repository"])
    release = github.check_source(meta)
    with tempfile.TemporaryDirectory() as temporary:
        saved = github.saved_build(meta, release, temporary)
        if kind == "image":
            if saved:
                digest = saved["images"][arch]["digest"]
                if not DIGEST_RE.fullmatch(digest):
                    raise RuntimeError("Invalid saved image digest.")
                output("reused", "true")
                output("image_ref", f"{IMAGE}@{digest}")
                output("digest", digest)
                return
        elif release and any(a["name"] == meta["fpk"] for a in release["assets"]):
            github.download(meta["tag"], meta["fpk"], directory)
            package = directory / meta["fpk"]
            actual = sha256(package)
            expected = saved["fpk"]["sha256"] if saved else None
            if any(a["name"] == meta["fpk"] + ".sha256" for a in release["assets"]):
                github.download(meta["tag"], meta["fpk"] + ".sha256", directory)
                checksum = (directory / (meta["fpk"] + ".sha256")).read_text().split()[0]
                if checksum != actual:
                    raise RuntimeError("Existing FPK checksum mismatch.")
            if expected and expected != actual:
                raise RuntimeError("Existing FPK differs from the saved build record.")
            (directory / (meta["fpk"] + ".sha256")).write_text(f"{actual}  {meta['fpk']}\n")
            output("reused", "true")
            return
    output("reused", "false")


def record_image(meta, arch, digest, directory):
    if not DIGEST_RE.fullmatch(digest):
        raise ValueError("Invalid registry digest.")
    directory.mkdir(parents=True, exist_ok=True)
    (directory / f"image-{arch}.json").write_text(json.dumps({
        "commit": meta["commit"], "version": meta["version"], "platform": f"linux/{arch}",
        "digest": digest,
    }, indent=2) + "\n")


def build_info(meta, directory):
    images = {}
    for arch in ("amd64", "arm64"):
        item = json.loads((directory / f"image-{arch}.json").read_text())
        if (item["commit"], item["version"], item["platform"]) != (
                meta["commit"], meta["version"], f"linux/{arch}"):
            raise RuntimeError("Image artifact metadata mismatch.")
        if not DIGEST_RE.fullmatch(item["digest"]):
            raise RuntimeError("Invalid image artifact digest.")
        images[arch] = {"platform": item["platform"], "digest": item["digest"]}
    package = directory / meta["fpk"]
    checksum = (directory / (meta["fpk"] + ".sha256")).read_text().split()[0]
    if sha256(package) != checksum:
        raise RuntimeError("Local FPK checksum mismatch.")
    return {
        "version": meta["version"], "commit": meta["commit"], "repository": meta["repository"],
        "source_date_epoch": int(meta["epoch"]), "image": IMAGE, "images": images,
        "fpk": {"name": meta["fpk"], "sha256": checksum, "platform": "fnos-amd64"},
        "openlist_directory": meta["openlist_dir"],
    }


def should_update_latest(version, tags):
    """Only strict stable release tags affect latest; drafts are excluded by the caller."""
    versions = []
    for tag in tags:
        try:
            versions.append(version_tuple(tag.removeprefix("v")))
        except ValueError:
            continue
    return not versions or version_tuple(version) >= max(versions)


def verify_index(reference, expected):
    manifest = json.loads(subprocess.check_output(
        ["docker", "buildx", "imagetools", "inspect", "--raw", reference], text=True))
    actual = {(item["platform"]["os"], item["platform"]["architecture"]): item["digest"]
              for item in manifest.get("manifests", [])}
    wanted = {("linux", arch): digest for arch, digest in expected.items()}
    if actual != wanted or len(manifest.get("manifests", [])) != 2:
        raise RuntimeError(f"Published manifest does not contain the expected architectures: {reference}")


def publish(meta, directory):
    github = GitHub(meta["repository"])
    release = github.check_source(meta)
    info = build_info(meta, directory)
    with tempfile.TemporaryDirectory() as temporary:
        saved = github.saved_build(meta, release, temporary)
        if saved and saved != info:
            raise RuntimeError("Same-version artifacts differ from the recorded release; refusing overwrite.")
    info_path = directory / "build-info.json"
    info_path.write_text(json.dumps(info, ensure_ascii=False, indent=2) + "\n")
    if github.tag_commit(meta["tag"]) is None:
        github.api("git/refs", ref=f"refs/tags/{meta['tag']}", sha=meta["commit"])
    if release is None:
        notes = directory / "release-notes.txt"
        notes.write_text(
            f"Source: {meta['repository']}@{meta['commit']}\n\n"
            f"Docker (amd64 / arm64): {IMAGE}:{meta['version']}\n"
            f"Separate tags: {meta['version']}-amd64, {meta['version']}-arm64\n\n"
            f"FPK (amd64): {meta['fpk']}\n"
            f"SHA256: {info['fpk']['sha256']}\n"
            f"OpenList directory: {OPENLIST}{meta['openlist_dir']}\n",
            encoding="utf-8")
        run("gh", "release", "create", meta["tag"], "--repo", meta["repository"],
            "--verify-tag", "--target", meta["commit"], "--draft", "--title", meta["tag"], "--notes-file", str(notes))
        release = github.release(meta["tag"])
        if release is None:
            raise RuntimeError("Created draft release is not visible yet; retry publication with the same source.")
    # Record immutable digests before any external publication. Reruns reuse these exact builds.
    assets = {asset["name"] for asset in release["assets"]}
    for path in (info_path, directory / meta["fpk"], directory / (meta["fpk"] + ".sha256")):
        if path.name in assets:
            with tempfile.TemporaryDirectory() as temporary:
                github.download(meta["tag"], path.name, temporary)
                if sha256(Path(temporary) / path.name) != sha256(path):
                    raise RuntimeError(f"Existing Release asset differs: {path.name}")
        else:
            run("gh", "release", "upload", meta["tag"], str(path), "--repo", meta["repository"])
    for path in (directory / meta["fpk"], directory / (meta["fpk"] + ".sha256"), info_path):
        run("bash", "scripts/upload-openlist-artifact.sh", str(path), meta["openlist_dir"],
            env={**os.environ, "OPENLIST_BASE_URL": OPENLIST,
                 "OPENLIST_VERIFY_HASH": "1", "OPENLIST_NO_OVERWRITE": "1"})

    digests = {arch: item["digest"] for arch, item in info["images"].items()}
    for arch, digest in digests.items():
        run("docker", "buildx", "imagetools", "create", "--prefer-index=false",
            "--tag", f"{IMAGE}:{meta['version']}-{arch}", f"{IMAGE}@{digest}")
    run("docker", "buildx", "imagetools", "create", "--tag", f"{IMAGE}:{meta['version']}",
        *(f"{IMAGE}@{digest}" for digest in digests.values()))
    verify_index(f"{IMAGE}:{meta['version']}", digests)
    # Latest is promoted last. Backport releases must never move it backwards.
    releases = json.loads(subprocess.check_output(
        ["gh", "api", "--paginate", "--slurp", f"repos/{meta['repository']}/releases?per_page=100"], text=True))
    stable_tags = [r["tag_name"] for page in releases for r in page if not r["draft"] and not r["prerelease"]]
    promote = should_update_latest(meta["version"], stable_tags)
    if release["draft"]:
        run("gh", "release", "edit", meta["tag"], "--repo", meta["repository"],
            "--draft=false", "--latest=" + str(promote).lower())
    if promote:
        run("docker", "buildx", "imagetools", "create", "--tag", f"{IMAGE}:latest",
            *(f"{IMAGE}@{digest}" for digest in digests.values()))
        verify_index(f"{IMAGE}:latest", digests)
    summary = (f"Published {meta['tag']} ({meta['commit']})\n\n"
               f"Docker: {IMAGE}:{meta['version']}\n\n"
               f"Release: https://github.com/{meta['repository']}/releases/tag/{meta['tag']}\n\n"
               f"OpenList: {OPENLIST}{meta['openlist_dir']}\n")
    if summary_path := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(summary_path, "a", encoding="utf-8") as stream:
            stream.write(summary)
    print(summary)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=("prepare", "reuse-image", "reuse-fpk", "record-image", "publish"))
    parser.add_argument("--arch", choices=("amd64", "arm64"))
    parser.add_argument("--digest")
    parser.add_argument("--directory", type=Path, default=Path("artifacts"))
    args = parser.parse_args()
    if args.command == "prepare":
        prepare()
        return
    meta = current_metadata()
    if args.command.startswith("reuse-"):
        reuse(meta, args.command.removeprefix("reuse-"), args.arch, args.directory)
    elif args.command == "record-image":
        if not args.arch or not args.digest:
            parser.error("record-image requires --arch and --digest")
        record_image(meta, args.arch, args.digest, args.directory)
    else:
        publish(meta, args.directory)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, RuntimeError, subprocess.CalledProcessError, KeyError) as error:
        print(f"Release failed: {error}", file=sys.stderr)
        sys.exit(1)
