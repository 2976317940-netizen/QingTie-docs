"""Export the selected 双空格软胶 master icon into QingTie app assets.

Source of truth: design/icon-candidates/01_double_space_soft3d.png (1024 RGBA)
Run tools/make_icon_candidates.py first if the master artwork is missing.
"""

from pathlib import Path

from PIL import Image


ROOT = Path(__file__).resolve().parents[1]
MASTER = ROOT / "design" / "icon-candidates" / "01_double_space_soft3d.png"
ASSETS = ROOT / "src" / "QingTie" / "Assets"
CANDIDATES = ROOT / "design" / "icon-candidates"

ICO_SIZES = [(256, 256), (128, 128), (64, 64), (48, 48), (40, 40), (32, 32), (24, 24), (20, 20), (16, 16)]


def main() -> None:
    if not MASTER.exists():
        raise SystemExit(f"Master icon not found: {MASTER}. Run tools/make_icon_candidates.py first.")

    ASSETS.mkdir(parents=True, exist_ok=True)
    source = Image.open(MASTER).convert("RGBA")
    if source.size != (1024, 1024):
        raise SystemExit(f"Unexpected master size: {source.size}")

    # WPF sidebar Logo and high-resolution source for documentation.
    source.resize((256, 256), Image.Resampling.LANCZOS).save(ASSETS / "logo.png", optimize=True)
    source.resize((512, 512), Image.Resampling.LANCZOS).save(ASSETS / "logo-large.png", optimize=True)

    # Multi-resolution Windows icon used by the EXE, window and notification tray.
    source.save(ASSETS / "app.ico", format="ICO", sizes=ICO_SIZES)
    # Keep a copy beside the proposals so it can be handed over independently.
    (CANDIDATES / "app.ico").write_bytes((ASSETS / "app.ico").read_bytes())

    print(f"Exported {ASSETS / 'app.ico'} ({len(ICO_SIZES)} sizes)")
    print(f"Exported {ASSETS / 'logo.png'} and {ASSETS / 'logo-large.png'}")


if __name__ == "__main__":
    main()
