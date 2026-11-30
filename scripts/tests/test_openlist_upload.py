"""Exercise the real shell uploader with a fake curl; never contacts a real OpenList."""
import base64
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

UPLOADER = Path(__file__).resolve().parents[1] / "upload-openlist-artifact.sh"
REMOTE = "/yidongpan/构建产物/dysync.net/dy.net/1.2.3/fnos-amd64"

FAKE_CURL = r"""#!/usr/bin/env python3
import base64,json,os,pathlib,sys,urllib.parse
args=sys.argv[1:]
path=pathlib.Path(os.environ["FAKE_OPENLIST"])
state=json.loads(path.read_text())
urls=[a for a in args if a.startswith("https://")]
url=urls[-1]
def arg(name, default=None):
 return args[args.index(name)+1] if name in args else default
def reply(code=200,data=None):
 path.write_text(json.dumps(state))
 print(json.dumps({"code":code,"data":data,"message":"mock"}))
if url.startswith("https://download.test/"):
 assert not any("Authorization:" in a for a in args), "Token leaked to download host"
 key=urllib.parse.unquote(url.split("https://download.test/",1)[1])
 sys.stdout.buffer.write(base64.b64decode(state["files"][key]))
 sys.exit(0)
endpoint=urllib.parse.urlparse(url).path
payload=json.loads(arg("--data-raw","{}"))
state["calls"].append(endpoint)
if endpoint=="/api/auth/login":
 assert payload["username"]=="user" and payload["password"]=="secret-with-@"
 reply(data={"token":"fake-token"})
elif endpoint=="/api/fs/list":
 reply(200 if payload["path"] in state["dirs"] else 500)
elif endpoint=="/api/fs/mkdir":
 state["dirs"].append(payload["path"]); reply()
elif endpoint=="/api/fs/get":
 key=payload["path"]
 if key not in state["files"]: reply(404)
 else:
  reply(data={"size":len(base64.b64decode(state["files"][key])),
              "raw_url":"https://download.test/"+urllib.parse.quote(key,safe="")})
elif endpoint=="/api/fs/put":
 if state.get("fail_put"):
  state["fail_put"]-=1; reply(500)
 else:
  header=next(a for a in args if a.startswith("File-Path: "))
  key=urllib.parse.unquote(header[len("File-Path: "):])
  state["files"][key]=base64.b64encode(pathlib.Path(arg("--data-binary")[1:]).read_bytes()).decode()
  reply()
elif endpoint=="/api/fs/rename":
 old=payload["path"]; key=old.rsplit("/",1)[0]+"/"+payload["name"]
 state["files"][key]=state["files"].pop(old); reply()
elif endpoint=="/api/fs/remove":
 for name in payload["names"]: state["files"].pop(payload["dir"]+"/"+name,None)
 reply()
else: raise AssertionError(endpoint)
"""


class OpenListUploadTests(unittest.TestCase):
    def exercise(self, existing=None, fail_put=0):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name)
        (root / "curl").write_text(FAKE_CURL)
        (root / "curl").chmod(0o755)
        (root / "sleep").write_text("#!/bin/sh\nexit 0\n")
        (root / "sleep").chmod(0o755)
        file = root / "作品.fpk"
        file.write_bytes(b"new complete package")
        state_path = root / "state.json"
        state_path.write_text(json.dumps({
            "files": {REMOTE + "/" + file.name: base64.b64encode(existing).decode()} if existing is not None else {},
            "dirs": [], "calls": [], "fail_put": fail_put,
        }))
        env = {**os.environ, "PATH": str(root) + os.pathsep + os.environ["PATH"],
               "FAKE_OPENLIST": str(state_path), "OPENLIST_USERNAME": "user",
               "OPENLIST_PASSWORD": "secret-with-@", "OPENLIST_VERIFY_HASH": "1",
               "OPENLIST_NO_OVERWRITE": "1", "OPENLIST_UPLOAD_ATTEMPTS": "2", "BUILD_TAG": "test"}
        result = subprocess.run(["bash", str(UPLOADER), str(file), REMOTE],
                                text=True, capture_output=True, env=env)
        self.assertNotIn("secret-with-@", result.stdout + result.stderr)
        self.assertNotIn("fake-token", result.stdout + result.stderr)
        return result, json.loads(state_path.read_text()), file.name

    def test_unicode_directory_and_atomic_upload_retry(self):
        result, state, name = self.exercise(fail_put=1)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(b"new complete package", base64.b64decode(state["files"][REMOTE + "/" + name]))
        self.assertEqual(2, state["calls"].count("/api/fs/put"))
        self.assertFalse(any(".uploading-" in path for path in state["files"]))
        self.assertIn(REMOTE, state["dirs"])

    def test_matching_existing_content_is_reused(self):
        result, state, _ = self.exercise(existing=b"new complete package")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertNotIn("/api/fs/put", state["calls"])

    def test_same_size_but_different_content_is_not_overwritten(self):
        original = b"old complete package"
        result, state, name = self.exercise(existing=original)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("Refusing to overwrite", result.stderr)
        self.assertEqual(original, base64.b64decode(state["files"][REMOTE + "/" + name]))
        self.assertNotIn("/api/fs/put", state["calls"])

    def test_missing_credentials_fail_before_upload(self):
        env = dict(os.environ)
        env.pop("OPENLIST_USERNAME", None)
        env.pop("OPENLIST_PASSWORD", None)
        result = subprocess.run(["bash", str(UPLOADER), "/nonexistent", REMOTE], capture_output=True, text=True, env=env)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("OPENLIST_USERNAME is required", result.stderr)


if __name__ == "__main__":
    unittest.main()
