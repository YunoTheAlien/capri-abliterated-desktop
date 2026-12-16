#!/usr/bin/env python3
"""Slice Neoni's generated pane-icon sheets into transparent runtime PNGs."""

from pathlib import Path
import sys

from PIL import Image


ROOT = Path(__file__).resolve().parents[1]
SOURCES = ROOT / "mods" / "neoni-icon-sources" / "generated"
OUTPUT = ROOT / "mods" / "neoni-art"

SHEETS = {
    "house-pane-icons.png": (4, 2, [
        "ui-house-fridge.png",
        "ui-house-computer.png",
        "ui-house-ink-ember.png",
        "ui-house-craft-corner.png",
        "ui-house-coop.png",
        "ui-house-garden.png",
        "ui-house-upgrades.png",
    ]),
    "house-drawer-icons.png": (4, 3, [
        "ui-computer-groceries.png",
        "ui-computer-jobs.png",
        "ui-computer-workbook.png",
        "ui-computer-odd-jobs.png",
        "ui-computer-circuits.png",
        "ui-computer-budget.png",
        "ui-ink-cookbooks.png",
        "ui-ink-writing.png",
        "ui-ink-journal.png",
        "ui-ink-dreams.png",
        "ui-craft-crafts.png",
        "ui-craft-block-placer.png",
    ]),
    "coop-garden-pane-icons.png": (4, 3, [
        "ui-coop-hens.png",
        "ui-coop-feed.png",
        "ui-coop-eggs.png",
        "ui-coop-treats.png",
        "ui-hen-brown.png",
        "ui-hen-cream.png",
        "ui-hen-speckled.png",
        "ui-hen-charcoal.png",
        "ui-garden-empty.png",
        "ui-garden-workshop.png",
        "ui-wants.png",
        "ui-wants-shelf.png",
    ]),
}

ICON_SIZE = 128
DRAW_SIZE = 116
ALPHA_FLOOR = 32


def clean_alpha(image: Image.Image) -> Image.Image:
    """Remove near-invisible generated fringe and normalise fully clear pixels."""
    image = image.convert("RGBA")
    pixels = []
    source_pixels = image.get_flattened_data() if hasattr(image, "get_flattened_data") else image.getdata()
    for red, green, blue, alpha in source_pixels:
        if alpha < ALPHA_FLOOR:
            pixels.append((0, 0, 0, 0))
        else:
            pixels.append((red, green, blue, alpha))
    image.putdata(pixels)
    return image


def slice_cell(sheet: Image.Image, columns: int, rows: int, index: int) -> Image.Image:
    column, row = index % columns, index // columns
    left = round(column * sheet.width / columns)
    top = round(row * sheet.height / rows)
    right = round((column + 1) * sheet.width / columns)
    bottom = round((row + 1) * sheet.height / rows)
    cell = clean_alpha(sheet.crop((left, top, right, bottom)))
    bounds = cell.getchannel("A").getbbox()
    if bounds is None:
        raise ValueError(f"cell {index + 1} is empty")
    icon = cell.crop(bounds)
    scale = min(DRAW_SIZE / icon.width, DRAW_SIZE / icon.height)
    size = (max(1, round(icon.width * scale)), max(1, round(icon.height * scale)))
    icon = icon.resize(size, Image.Resampling.LANCZOS)
    icon = clean_alpha(icon)
    result = Image.new("RGBA", (ICON_SIZE, ICON_SIZE), (0, 0, 0, 0))
    result.alpha_composite(icon, ((ICON_SIZE - icon.width) // 2, (ICON_SIZE - icon.height) // 2))
    return result


def transparent_border(image: Image.Image) -> bool:
    alpha = image.getchannel("A")
    return (
        alpha.crop((0, 0, image.width, 1)).getbbox() is None
        and alpha.crop((0, image.height - 1, image.width, image.height)).getbbox() is None
        and alpha.crop((0, 0, 1, image.height)).getbbox() is None
        and alpha.crop((image.width - 1, 0, image.width, image.height)).getbbox() is None
    )


def main() -> int:
    OUTPUT.mkdir(parents=True, exist_ok=True)
    written = []
    for source_name, (columns, rows, names) in SHEETS.items():
        source = SOURCES / source_name
        if not source.is_file():
            raise FileNotFoundError(source)
        with Image.open(source) as opened:
            sheet = clean_alpha(opened)
        if not transparent_border(sheet):
            raise ValueError(f"{source_name}: source sheet has an opaque edge")
        # Keep the checked project source clean as well as its sliced runtime files. The image generator can leave
        # alpha-1 colour at the canvas edge even though it looks clear; alpha zero is the actual contract here.
        sheet.save(source, "PNG", optimize=True)
        if len(names) > columns * rows:
            raise ValueError(f"{source_name}: too many output names")
        for index, name in enumerate(names):
            icon = slice_cell(sheet, columns, rows, index)
            alpha = icon.getchannel("A")
            clear = alpha.histogram()[0]
            if not transparent_border(icon) or clear < icon.width * icon.height // 10:
                raise ValueError(f"{name}: transparent background audit failed")
            target = OUTPUT / name
            icon.save(target, "PNG", optimize=True)
            written.append(target)
    print(f"Wrote {len(written)} transparent Neoni pane icons to {OUTPUT}")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as error:
        print(f"Neoni pane icon slice failed: {error}", file=sys.stderr)
        raise SystemExit(1)
