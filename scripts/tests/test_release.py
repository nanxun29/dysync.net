import importlib.util
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

SCRIPT = Path(__file__).resolve().parents[1] / "release.py"
SPEC = importlib.util.spec_from_file_location("release", SCRIPT)
release = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(release)
COMMIT = "a" * 40


class ReleaseTests(unittest.TestCase):
    def meta(self, version="1.2.3"):
        return release.metadata(version, COMMIT, "nanxun29/dysync.net", 1795900000)

    def test_invalid_versions_and_assembly_overflow_are_rejected(self):
        for version in ("v1.2.3", "01.2.3", "1.2", "1.2.3-beta", "1.2.3.4", "1.2.65535", "1.2.3\n", "$(id)"):
            with self.subTest(version=version), self.assertRaises(ValueError):
                self.meta(version)

    def test_paths_and_tag_use_one_version(self):
        meta = self.meta()
        self.assertEqual("v1.2.3", meta["tag"])
        self.assertEqual("/yidongpan/构建产物/dysync.net/dy.net/1.2.3/fnos-amd64", meta["openlist_dir"])
        self.assertEqual("dy.net-1.2.3-x86_64.fpk", meta["fpk"])

    def test_annotated_tag_is_resolved_and_other_commit_rejected(self):
        github = release.GitHub("nanxun29/dysync.net")
        with patch.object(github, "api", side_effect=[
            {"object": {"type": "tag", "sha": "b" * 40}},
            {"object": {"type": "commit", "sha": COMMIT}},
        ]):
            self.assertEqual(COMMIT, github.tag_commit("v1.2.3"))
        with patch.object(github, "tag_commit", return_value="c" * 40):
            with self.assertRaisesRegex(RuntimeError, "another commit"):
                github.check_source(self.meta())

    def test_manual_draft_for_other_source_is_rejected(self):
        github = release.GitHub("nanxun29/dysync.net")
        with patch.object(github, "tag_commit", return_value=None), patch.object(
                github, "release", return_value={"target_commitish": "master"}), patch.object(
                github, "api", return_value={"sha": "b" * 40}):
            with self.assertRaisesRegex(RuntimeError, "another commit"):
                github.check_source(self.meta())

    def test_draft_is_found_when_tag_endpoint_returns_404(self):
        github = release.GitHub("nanxun29/dysync.net")
        draft = {"tag_name": "v1.2.3", "draft": True, "assets": []}
        with patch.object(github, "api", side_effect=[None, [draft]]) as api:
            self.assertEqual(draft, github.release("v1.2.3"))
            self.assertEqual("releases?per_page=100&page=1", api.call_args.args[0])

    def test_draft_lookup_paginates_and_missing_release_returns_none(self):
        github = release.GitHub("nanxun29/dysync.net")
        first_page = [{"tag_name": "v9.9.9"}] * 100
        draft = {"tag_name": "v1.2.3", "draft": True}
        with patch.object(github, "api", side_effect=[None, first_page, [draft]]):
            self.assertEqual(draft, github.release("v1.2.3"))
        with patch.object(github, "api", side_effect=[None, []]):
            self.assertIsNone(github.release("v1.2.3"))

    def test_latest_compares_versions_numerically_and_never_regresses(self):
        self.assertFalse(release.should_update_latest("1.2.3", ["v1.10.0", "v1.2.2"]))
        self.assertTrue(release.should_update_latest("1.10.0", ["v1.9.9", "v1.10.0"]))
        self.assertTrue(release.should_update_latest("1.2.3", ["v1.2.3-beta", "unrelated"]))

    def test_only_missing_http_404_is_ignored(self):
        github = release.GitHub("nanxun29/dysync.net")
        with patch.object(subprocess, "run", return_value=subprocess.CompletedProcess([], 1, "", "gh: Not Found (HTTP 404)")):
            self.assertIsNone(github.api("releases/tags/v1.2.3", missing=True))
        with patch.object(subprocess, "run", return_value=subprocess.CompletedProcess([], 1, "", "gh: HTTP 403")):
            with self.assertRaises(RuntimeError):
                github.api("releases/tags/v1.2.3", missing=True)

    def artifacts(self, directory):
        meta = self.meta()
        for arch, digest in (("amd64", "1" * 64), ("arm64", "2" * 64)):
            release.record_image(meta, arch, "sha256:" + digest, directory)
        package = directory / meta["fpk"]
        package.write_bytes(b"immutable fpk")
        (directory / (meta["fpk"] + ".sha256")).write_text(release.sha256(package) + "  " + package.name + "\n")
        return meta

    def test_wrong_source_and_corrupt_package_are_rejected(self):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary)
            meta = self.artifacts(directory)
            image = directory / "image-arm64.json"
            value = json.loads(image.read_text())
            value["commit"] = "f" * 40
            image.write_text(json.dumps(value))
            with self.assertRaisesRegex(RuntimeError, "metadata"):
                release.build_info(meta, directory)
            value["commit"] = COMMIT
            image.write_text(json.dumps(value))
            (directory / meta["fpk"]).write_bytes(b"corrupt")
            with self.assertRaisesRegex(RuntimeError, "checksum"):
                release.build_info(meta, directory)

    def test_index_must_include_exactly_both_expected_digests(self):
        expected = {"amd64": "sha256:" + "1" * 64, "arm64": "sha256:" + "2" * 64}
        manifest = {"manifests": [{"platform": {"os": "linux", "architecture": arch}, "digest": digest}
                                  for arch, digest in expected.items()]}
        with patch.object(subprocess, "check_output", return_value=json.dumps(manifest)):
            release.verify_index("image:1.2.3", expected)
        manifest["manifests"].pop()
        with patch.object(subprocess, "check_output", return_value=json.dumps(manifest)):
            with self.assertRaises(RuntimeError):
                release.verify_index("image:1.2.3", expected)

    def test_failed_upload_keeps_draft_and_retry_reuses_identical_assets(self):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary)
            meta = self.artifacts(directory)
            github = FakeGitHub()
            calls = []
            fail_upload = True

            def command(*args, **kwargs):
                nonlocal fail_upload
                calls.append(args)
                if args[:3] == ("gh", "release", "upload"):
                    path = Path(args[4])
                    github.assets[path.name] = path.read_bytes()
                    github.rel["assets"] = [{"name": name} for name in github.assets]
                if args[:3] == ("gh", "release", "edit"):
                    github.rel["draft"] = False
                if args[0] == "bash" and fail_upload:
                    raise RuntimeError("simulated OpenList failure")

            with patch.object(release, "GitHub", return_value=github), patch.object(
                    release, "run", side_effect=command), patch.object(release, "verify_index"), patch.object(
                    subprocess, "check_output", return_value='[[]]'):
                with self.assertRaisesRegex(RuntimeError, "OpenList"):
                    release.publish(meta, directory)
                self.assertTrue(github.rel["draft"])
                self.assertFalse(any(c[0] == "docker" for c in calls))
                saved = json.loads(github.assets["build-info.json"])
                self.assertEqual(COMMIT, saved["commit"])
                with patch.object(release, "output") as output:
                    release.reuse(meta, "image", "arm64", directory)
                    output.assert_any_call("digest", saved["images"]["arm64"]["digest"])
                    release.reuse(meta, "fpk", None, directory)
                    output.assert_any_call("reused", "true")
                calls.clear()
                fail_upload = False
                release.publish(meta, directory)
                self.assertFalse(github.rel["draft"])
                self.assertFalse(any(c[:3] == ("gh", "release", "upload") for c in calls))
                latest = next(i for i, c in enumerate(calls) if c[0] == "docker" and release.IMAGE + ":latest" in c)
                visible = next(i for i, c in enumerate(calls) if c[:3] == ("gh", "release", "edit"))
                self.assertGreater(latest, visible)

    def test_backport_publication_does_not_update_latest(self):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary)
            meta = self.artifacts(directory)
            github = FakeGitHub()
            calls = []
            with patch.object(release, "GitHub", return_value=github), patch.object(
                    release, "run", side_effect=lambda *a, **k: calls.append(a)), patch.object(
                    release, "verify_index"), patch.object(subprocess, "check_output", return_value=json.dumps([
                        [{"tag_name": "v2.0.0", "draft": False, "prerelease": False}]
                    ])):
                release.publish(meta, directory)
            self.assertFalse(any(release.IMAGE + ":latest" in c for c in calls))
            self.assertTrue(any("--latest=false" in c for c in calls))


class FakeGitHub:
    saved_build = release.GitHub.saved_build

    def __init__(self):
        self.repository = "nanxun29/dysync.net"
        self.assets = {}
        self.rel = {"draft": True, "assets": []}

    def check_source(self, meta):
        return self.rel

    def tag_commit(self, tag):
        return COMMIT

    def release(self, tag):
        return self.rel

    def download(self, tag, name, directory):
        (Path(directory) / name).write_bytes(self.assets[name])


if __name__ == "__main__":
    unittest.main()
