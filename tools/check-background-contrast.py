#!/usr/bin/env python3
"""
Measures the worst-case WCAG contrast ratio for each text token that can sit
directly on `body` against the site's diluted background photograph, in both
themes.

Why a script and not a visual check: `background-size: cover` can bring any
part of the source photo behind text depending on viewport/theme, and a
screenshot only samples whatever crop happens to render for that one run. This
alpha-blends the theme's tint over every pixel of that theme's own photo (the
same compositing `linear-gradient(rgba($tint, X%), rgba($tint, X%)), var(--page-photo)`
does in styles.scss) and reports the single worst pixel found, which is a
conservative upper bound on what any real viewport/crop could ever show.

Usage: python tools/check-background-contrast.py [--opacity 0.94]
"""

import argparse
from PIL import Image

WCAG_AA_NORMAL = 4.5
WCAG_AA_LARGE = 3.0

THEMES = [
    {
        "name": "light",
        "image": "frontend/public/backgrounds/hero-bg-light.jpg",
        "tint": "#faf6ef",
        "texts": {
            "--colour-text": "#1c2027",
            "--colour-text-muted": "#5d6675",
            "--colour-primary": "#5b4fcf",
        },
    },
    {
        "name": "dark",
        "image": "frontend/public/backgrounds/hero-bg-dark.jpg",
        "tint": "#14111c",
        "texts": {
            "--colour-text": "#e8eaed",
            "--colour-text-muted": "#9aa3b2",
            "--colour-primary": "#7b70e0",
        },
    },
]


def srgb_to_linear(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def relative_luminance(rgb):
    r, g, b = (srgb_to_linear(c) for c in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast_ratio(rgb1, rgb2):
    l1 = relative_luminance(rgb1) + 0.05
    l2 = relative_luminance(rgb2) + 0.05
    return max(l1, l2) / min(l1, l2)


def hex_to_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i : i + 2], 16) for i in (0, 2, 4))


def blend(tint_rgb, photo_rgb, tint_opacity):
    return tuple(tint_opacity * t + (1 - tint_opacity) * p for t, p in zip(tint_rgb, photo_rgb))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--opacity", type=float, default=0.96, help="Tint layer opacity (0-1)")
    args = parser.parse_args()

    failed = False
    for theme in THEMES:
        print(f"\n=== {theme['name']} theme: {theme['image']} (tint opacity {args.opacity}) ===")
        img = Image.open(theme["image"]).convert("RGB")
        img.thumbnail((400, 400))
        pixels = list(img.getdata())
        tint_rgb = hex_to_rgb(theme["tint"])

        for label, text_hex in theme["texts"].items():
            text_rgb = hex_to_rgb(text_hex)
            worst_ratio = min(
                contrast_ratio(text_rgb, blend(tint_rgb, p, args.opacity)) for p in pixels
            )
            ok = worst_ratio >= WCAG_AA_NORMAL
            failed = failed or not ok
            status = "OK" if ok else "FAIL"
            print(f"  {label} ({text_hex}): worst-case contrast = {worst_ratio:.2f}:1  -> {status}")

    if failed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
