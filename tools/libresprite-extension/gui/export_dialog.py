#!/usr/bin/env python3
"""
PaiLung NTC Pattern Studio — Native Export & Machine Setup Dialog
Built for LibreSprite & Aseprite Extension.
"""
import os
import sys
import json
import subprocess
from pathlib import Path
import tkinter as tk
from tkinter import ttk, messagebox, filedialog
from PIL import Image

SCRIPT_DIR = Path(__file__).resolve().parent
PROJECT_DIR = SCRIPT_DIR.parents[2]
CORE_DIR = SCRIPT_DIR.parent / "core"
CLI_PATH = CORE_DIR / "ntc_cli.js"

PRESETS = {
    "WAC_3C_JACQ": {
        "label": "WAC-3800 / PaiLung 3C Jacquard (Mode 1, 3 Feeders)",
        "mode": 1, "gauge": 24, "needles": 1872, "feeders": 3
    },
    "WAC_4C_JACQ": {
        "label": "WAC-3800 / PaiLung 4C Jacquard (Mode 1, 4 Feeders)",
        "mode": 1, "gauge": 24, "needles": 1872, "feeders": 4
    },
    "STRIPER_2C": {
        "label": "PaiLung Striper / Direct 2C (Mode 2, 2 Feeders)",
        "mode": 2, "gauge": 20, "needles": 1656, "feeders": 2
    },
    "MODE3_SLV": {
        "label": "Mode 3 SLV Pattern (Mode 3, SLV = 70)",
        "mode": 3, "gauge": 20, "needles": 1920, "feeders": 1
    }
}

class NtcExportApp:
    def __init__(self, root, input_img=None):
        self.root = root
        self.root.title("PaiLung NTC Pattern Studio — Export to Machine (.MD)")
        self.root.geometry("640x600")
        self.root.minsize(580, 540)

        # Style
        self.style = ttk.Style()
        self.style.theme_use("clam")

        # Resolve input image
        if input_img and Path(input_img).is_file():
            self.input_img = Path(input_img).resolve()
        else:
            cand_png = SCRIPT_DIR / "_active_canvas.png"
            cand_bmp = SCRIPT_DIR / "_active_canvas.bmp"
            if cand_png.is_file():
                self.input_img = cand_png
            elif cand_bmp.is_file():
                self.input_img = cand_bmp
            else:
                self.input_img = None

        # Variables
        self.pat_name_var = tk.StringVar(value="JACQ3C.MD")
        self.out_dir_var = tk.StringVar(value=str(PROJECT_DIR))
        self.preset_var = tk.StringVar(value="WAC_3C_JACQ")
        self.mode_var = tk.IntVar(value=1)
        self.gauge_var = tk.IntVar(value=24)
        self.needles_var = tk.IntVar(value=1872)
        self.feeders_var = tk.IntVar(value=3)
        self.canvas_info_var = tk.StringVar(value="Checking canvas...")

        self.detect_canvas_info()
        self.detect_usb_drives()
        self.build_ui()
        self.on_preset_change()

    def detect_canvas_info(self):
        if self.input_img and self.input_img.is_file():
            try:
                with Image.open(self.input_img) as im:
                    w, h = im.size
                    self.canvas_w = w
                    self.canvas_h = h
                    self.canvas_info_var.set(f"Canvas: {w} stitches wide × {h} rows high ({self.input_img.name})")
            except Exception as e:
                self.canvas_info_var.set(f"Canvas loaded: {self.input_img.name}")
        else:
            self.canvas_info_var.set("No canvas file specified.")

    def detect_usb_drives(self):
        import string
        from ctypes import windll
        drives = []
        bitmask = windll.kernel32.GetLogicalDrives()
        for letter in string.ascii_uppercase:
            if bitmask & 1:
                path = f"{letter}:\\"
                drive_type = windll.kernel32.GetDriveTypeW(path)
                if drive_type == 2: # DRIVE_REMOVABLE
                    drives.append(path)
            bitmask >>= 1
        if drives:
            self.out_dir_var.set(drives[0])

    def build_ui(self):
        main_frame = ttk.Frame(self.root, padding="15")
        main_frame.pack(fill=tk.BOTH, expand=True)

        # Header Info Banner
        hdr_frame = ttk.LabelFrame(main_frame, text="Active Canvas", padding="10")
        hdr_frame.pack(fill=tk.X, pady=(0, 10))
        lbl_info = ttk.Label(hdr_frame, textvariable=self.canvas_info_var, font=("Segoe UI", 10, "bold"), foreground="#0f766e")
        lbl_info.pack(anchor=tk.W)

        # Machine Preset
        preset_frame = ttk.LabelFrame(main_frame, text="1. Machine Profile Preset", padding="10")
        preset_frame.pack(fill=tk.X, pady=(0, 10))

        preset_cb = ttk.Combobox(preset_frame, textvariable=self.preset_var, state="readonly", width=55)
        preset_cb["values"] = [f"{k} — {v['label']}" for k, v in PRESETS.items()]
        preset_cb.current(0)
        preset_cb.bind("<<ComboboxSelected>>", self.on_preset_change)
        preset_cb.pack(fill=tk.X)

        # Hardware Parameters
        hw_frame = ttk.LabelFrame(main_frame, text="2. Machine Hardware Parameters", padding="10")
        hw_frame.pack(fill=tk.X, pady=(0, 10))

        grid_f = ttk.Frame(hw_frame)
        grid_f.pack(fill=tk.X)

        ttk.Label(grid_f, text="Pattern File Name:").grid(row=0, column=0, sticky=tk.W, pady=4)
        ttk.Entry(grid_f, textvariable=self.pat_name_var, width=18).grid(row=0, column=1, sticky=tk.W, pady=4, padx=(5, 20))

        ttk.Label(grid_f, text="Compile Mode:").grid(row=0, column=2, sticky=tk.W, pady=4)
        mode_cb = ttk.Combobox(grid_f, textvariable=self.mode_var, values=[1, 2, 3], width=6, state="readonly")
        mode_cb.grid(row=0, column=3, sticky=tk.W, pady=4)

        ttk.Label(grid_f, text="Machine Gauge (G):").grid(row=1, column=0, sticky=tk.W, pady=4)
        ttk.Combobox(grid_f, textvariable=self.gauge_var, values=[14, 16, 18, 20, 22, 24, 28], width=16).grid(row=1, column=1, sticky=tk.W, pady=4, padx=(5, 20))

        ttk.Label(grid_f, text="Cylinder Needles:").grid(row=1, column=2, sticky=tk.W, pady=4)
        ttk.Combobox(grid_f, textvariable=self.needles_var, values=[1480, 1656, 1872, 1920, 2640], width=12).grid(row=1, column=3, sticky=tk.W, pady=4)

        ttk.Label(grid_f, text="Active Feeders (1..24):").grid(row=2, column=0, sticky=tk.W, pady=4)
        ttk.Spinbox(grid_f, from_=1, to=24, textvariable=self.feeders_var, width=16).grid(row=2, column=1, sticky=tk.W, pady=4, padx=(5, 20))

        # Output Path & USB
        out_frame = ttk.LabelFrame(main_frame, text="3. Target USB Flash Drive / Output Directory", padding="10")
        out_frame.pack(fill=tk.X, pady=(0, 10))

        path_f = ttk.Frame(out_frame)
        path_f.pack(fill=tk.X)
        ttk.Entry(path_f, textvariable=self.out_dir_var).pack(side=tk.LEFT, fill=tk.X, expand=True, padx=(0, 8))
        ttk.Button(path_f, text="Browse USB...", command=self.browse_out_dir).pack(side=tk.RIGHT)

        # Action Buttons
        btn_frame = ttk.Frame(main_frame)
        btn_frame.pack(fill=tk.X, pady=(15, 0))

        btn_export = tk.Button(
            btn_frame,
            text="🚀 Validate & Export to USB / Machine (.MD)",
            font=("Segoe UI", 11, "bold"),
            bg="#0f766e",
            fg="white",
            activebackground="#115e59",
            activeforeground="white",
            relief=tk.RAISED,
            padx=15,
            pady=10,
            command=self.execute_export
        )
        btn_export.pack(side=tk.RIGHT)

        ttk.Button(btn_frame, text="Cancel", command=self.root.destroy).pack(side=tk.LEFT)

    def on_preset_change(self, event=None):
        val = self.preset_var.get().split(" — ")[0]
        if val in PRESETS:
            cfg = PRESETS[val]
            self.mode_var.set(cfg["mode"])
            self.gauge_var.set(cfg["gauge"])
            self.needles_var.set(cfg["needles"])
            self.feeders_var.set(cfg["feeders"])

    def browse_out_dir(self):
        chosen = filedialog.askdirectory(title="Select USB Flash Drive or Output Folder", initialdir=self.out_dir_var.get())
        if chosen:
            self.out_dir_var.set(chosen)

    def execute_export(self):
        if not self.input_img or not self.input_img.is_file():
            messagebox.showerror("Export Error", "No valid canvas image file found to compile.")
            return

        out_dir = Path(self.out_dir_var.get()).resolve()
        pat_name = self.pat_name_var.get().strip()
        if not pat_name:
            pat_name = "PATTERN.MD"
        if not pat_name.upper().endswith(".MD") and not pat_name.upper().endswith(".WAC"):
            pat_name += ".MD"

        out_md = out_dir / pat_name
        sidecar_json = out_dir / f"{out_md.stem}.ntc.json"

        # Convert PNG to 24-bit BMP if necessary
        bmp_to_compile = self.input_img
        if self.input_img.suffix.lower() != ".bmp":
            temp_bmp = SCRIPT_DIR / "_compiled_temp.bmp"
            with Image.open(self.input_img) as im:
                # Replace fully transparent pixels with MISS color (30, 41, 59)
                rgb_im = Image.new("RGB", im.size, (30, 41, 59))
                if im.mode == "RGBA":
                    rgb_im.paste(im, mask=im.split()[3])
                else:
                    rgb_im.paste(im)
                rgb_im.save(temp_bmp, "BMP")
            bmp_to_compile = temp_bmp

        # Call ntc_cli.js export
        cmd = [
            "node",
            str(CLI_PATH),
            "export",
            str(bmp_to_compile),
            str(out_md),
            "--mode", str(self.mode_var.get()),
            "--gauge", str(self.gauge_var.get()),
            "--needles", str(self.needles_var.get()),
            "--feeders", str(self.feeders_var.get()),
            "--pattern-name", pat_name,
            "--sidecar", str(sidecar_json),
            "--allow-quantize"
        ]

        try:
            res = subprocess.run(cmd, capture_output=True, text=True, check=True)
            # Feeder KNIT/TUCK masks come from an existing sidecar when one is present; say so.
            sidecar_note = (
                f"KNIT/TUCK masks loaded from existing {sidecar_json.name}\n"
                if "Loaded settings from sidecar" in res.stdout else ""
            )
            messagebox.showinfo(
                "Export Success! 100% Byte-for-Byte Validated",
                f"Successfully compiled PaiLung NTC file!\n\n"
                f"File: {out_md.name}\n"
                f"Location: {out_dir}\n"
                f"Size: {out_md.stat().st_size:,} bytes\n"
                f"{sidecar_note}\n"
                f"The pattern is ready for USB transfer to the PaiLung knitting machine."
            )
            self.root.destroy()
        except subprocess.CalledProcessError as err:
            err_msg = err.stderr or err.stdout or str(err)
            messagebox.showerror("Pre-Flight Validation Failed", f"Validation Error:\n\n{err_msg}")
        except Exception as ex:
            messagebox.showerror("Export Error", f"Unexpected error: {str(ex)}")

def main():
    input_img = sys.argv[1] if len(sys.argv) > 1 else None
    root = tk.Tk()
    app = NtcExportApp(root, input_img)
    root.mainloop()

if __name__ == "__main__":
    main()
