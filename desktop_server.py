#!/usr/bin/env python3
"""
NTC Pattern Studio — Hybrid Desktop Host & Native File System Bridge (DIRLOAD / DIRSAVE).
Provides a standalone Desktop App window (via Edge WebView / App mode) plus direct native
Windows drive & directory access for .MD, .WAC, .BMP, and .PCX files.
"""

from __future__ import annotations

import http.server
import json
import os
import pathlib
import subprocess
import sys
import urllib.parse
from typing import List

ROOT_DIR = pathlib.Path(__file__).resolve().parent
WEBAPP_DIR = ROOT_DIR / "webapp"
PORT = 8765
ALLOWED_HOSTS = {f"127.0.0.1:{PORT}", f"localhost:{PORT}"}
ALLOWED_ORIGINS = {f"http://{host}" for host in ALLOWED_HOSTS}
READ_EXTS = {".md", ".wac", ".bmp", ".pcx"}
SAVE_EXTS = {".md", ".wac"}
MAX_SAVE_BYTES = 16 * 1024 * 1024


def list_windows_drives() -> List[str]:
    drives = []
    if os.name == "nt":
        import ctypes
        bitmask = ctypes.windll.kernel32.GetLogicalDrives()
        for i in range(26):
            if bitmask & (1 << i):
                drives.append(f"{chr(65 + i)}:\\")
    else:
        drives.append("/")
    return drives


class DesktopHandler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(WEBAPP_DIR), **kwargs)

    def log_message(self, format: str, *args) -> None:
        pass

    def _send_json(self, data: dict, status: int = 200) -> None:
        raw = json.dumps(data, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def _is_trusted_request(self) -> bool:
        # Reject other websites (CSRF) and DNS-rebinding hosts from reaching the file bridge.
        if self.headers.get("Host", "") not in ALLOWED_HOSTS:
            return False
        origin = self.headers.get("Origin")
        if origin is not None and origin not in ALLOWED_ORIGINS:
            return False
        fetch_site = self.headers.get("Sec-Fetch-Site")
        if fetch_site is not None and fetch_site not in ("same-origin", "none"):
            return False
        return True

    def do_GET(self) -> None:
        parsed = urllib.parse.urlparse(self.path)
        if parsed.path.startswith("/api/") and not self._is_trusted_request():
            self._send_json({"error": "Forbidden"}, 403)
            return
        if parsed.path == "/api/status":
            default_dirs = []
            for sub in ["PaiLung NtcWT/USER", "PaiLung NtcWT/WAC", "PaiLung NtcWT/PCX"]:
                cand = ROOT_DIR / sub
                if cand.is_dir():
                    default_dirs.append(str(cand))
            self._send_json({
                "mode": "hybrid-desktop",
                "drives": list_windows_drives(),
                "defaultDirs": default_dirs,
                "cwd": str(ROOT_DIR),
            })
            return

        if parsed.path == "/api/dirload":
            qs = urllib.parse.parse_qs(parsed.query)
            folder = qs.get("dir", [""])[0]
            target = pathlib.Path(folder) if folder else ROOT_DIR
            if not target.exists() or not target.is_dir():
                self._send_json({"error": f"Directory not found: {target}"}, 400)
                return
            files = []
            try:
                for entry in sorted(target.iterdir(), key=lambda e: e.name.lower()):
                    if entry.is_file() and entry.suffix.lower() in READ_EXTS:
                        files.append({
                            "name": entry.name,
                            "path": str(entry),
                            "size": entry.stat().st_size,
                            "ext": entry.suffix.upper().lstrip("."),
                        })
            except PermissionError as exc:
                self._send_json({"error": str(exc)}, 403)
                return
            self._send_json({"dir": str(target), "files": files})
            return

        if parsed.path == "/api/readfile":
            qs = urllib.parse.parse_qs(parsed.query)
            fpath = pathlib.Path(qs.get("path", [""])[0])
            if fpath.suffix.lower() not in READ_EXTS:
                self._send_json({"error": f"Unsupported file type: {fpath.suffix}"}, 400)
                return
            if not fpath.is_file():
                self._send_json({"error": f"File not found: {fpath}"}, 404)
                return
            data = fpath.read_bytes()
            self.send_response(200)
            self.send_header("Content-Type", "application/octet-stream")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return

        super().do_GET()

    def do_POST(self) -> None:
        parsed = urllib.parse.urlparse(self.path)
        if not self._is_trusted_request():
            self._send_json({"error": "Forbidden"}, 403)
            return
        if parsed.path == "/api/dirsave":
            qs = urllib.parse.parse_qs(parsed.query)
            folder = pathlib.Path(qs.get("dir", [str(ROOT_DIR)])[0])
            filename = pathlib.Path(qs.get("name", ["CUSTOM.MD"])[0]).name
            if pathlib.Path(filename).suffix.lower() not in SAVE_EXTS:
                self._send_json({"error": "Only .MD and .WAC files can be saved"}, 400)
                return
            try:
                length = int(self.headers.get("Content-Length", "0"))
            except ValueError:
                length = -1
            if length < 0 or length > MAX_SAVE_BYTES:
                self._send_json({"error": "Invalid Content-Length"}, 400)
                return
            payload = self.rfile.read(length)
            try:
                folder.mkdir(parents=True, exist_ok=True)
                out_path = folder / filename
                out_path.write_bytes(payload)
                self._send_json({
                    "ok": True,
                    "path": str(out_path),
                    "bytes": len(payload),
                })
            except Exception as exc:
                self._send_json({"error": str(exc)}, 500)
            return
        self._send_json({"error": "Unknown endpoint"}, 404)


def launch_desktop_window(url: str) -> None:
    if os.name == "nt":
        edge_paths = [
            r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
            r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
        ]
        for ep in edge_paths:
            if os.path.exists(ep):
                subprocess.Popen([ep, f"--app={url}", "--window-size=1440,900"])
                return
        os.startfile(url)


def main() -> None:
    server = http.server.ThreadingHTTPServer(("127.0.0.1", PORT), DesktopHandler)
    url = f"http://127.0.0.1:{PORT}/index.html"
    print(f"NTC Pattern Studio Hybrid Desktop running at {url}")
    if "--no-window" not in sys.argv:
        launch_desktop_window(url)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nShutting down NTC Pattern Studio Desktop.")
        server.server_close()


if __name__ == "__main__":
    main()
