#!/usr/bin/env python3
"""
PaiLung NTC Pattern Studio — Native Import Dialog
Built for LibreSprite & Aseprite Extension.
"""
import sys
import subprocess
from pathlib import Path
import tkinter as tk
from tkinter import messagebox, filedialog

SCRIPT_DIR = Path(__file__).resolve().parent
CORE_DIR = SCRIPT_DIR.parent / "core"
CLI_PATH = CORE_DIR / "ntc_cli.js"

def main():
    root = tk.Tk()
    root.withdraw()

    md_file = filedialog.askopenfilename(
        title="Select PaiLung NTC Pattern File (.MD / .WAC)",
        filetypes=[
            ("PaiLung NTC Pattern", "*.MD;*.md;*.WAC;*.wac"),
            ("All Files", "*.*")
        ]
    )
    if not md_file:
        return

    md_path = Path(md_file).resolve()
    out_bmp = md_path.with_name(f"{md_path.stem}_logical.bmp")
    sidecar_json = md_path.with_suffix(".ntc.json")

    cmd = [
        "node",
        str(CLI_PATH),
        "import",
        str(md_path),
        str(out_bmp),
        "--view", "logical",
        "--sidecar", str(sidecar_json)
    ]

    try:
        subprocess.run(cmd, capture_output=True, text=True, check=True)
        # Launch LibreSprite with the converted BMP
        ls_exe = Path(r"C:\Program Files\LibreSprite\libresprite.exe")
        if ls_exe.is_file():
            subprocess.Popen([str(ls_exe), str(out_bmp)])
        else:
            messagebox.showinfo("Import Success", f"Pattern converted to BMP:\n{out_bmp}")
    except subprocess.CalledProcessError as err:
        err_msg = err.stderr or err.stdout or str(err)
        messagebox.showerror("Import Error", f"Failed to import:\n\n{err_msg}")
    except Exception as ex:
        messagebox.showerror("Import Error", f"Unexpected error: {str(ex)}")

if __name__ == "__main__":
    main()
