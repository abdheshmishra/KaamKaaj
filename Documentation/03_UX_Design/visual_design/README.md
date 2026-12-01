# Visual design — key screens (v0.1, 2026-11-30) — APPROVED by owner (D-038)

Live design canvas (private until shared from its Share menu): https://claude.ai/artifact/85KLYoQ2UsyaUiyPg64gHk

Pages: **Customer app** (C-02, C-04/C-05, C-06, C-07, C-08, C-15, C-16) · **Provider app** (P-10, P-13/P-14, P-12, P-17)
· **Admin portal** (AD-01, AD-03). 13 artboards; phone frames 390 × 844, admin pages 1280 wide (fluid).

## How to look at the designs offline
- **Double-click `static/index.html`** — a gallery of all 13 screens; click a screen to open it full size
  (buttons and links between screens work).
- **`static/png/`** — one high-resolution PNG per screen, for sharing by email/chat or adding to documents.
- The `.dc.html` files in this folder are the canvas's source format. They only render inside the design canvas,
  so opening them directly shows raw `{{...}}` placeholders. Use `static/` instead.

To refresh `static/` after the canvas changes: update this folder's `.dc.html` files and `canvas.json`, then run
`node Documentation/03_UX_Design/visual_design/export_static.js` from the repo root (uses the installed Edge or
Chrome for the PNGs; nothing is installed).

## Source
This folder is a backup copy of the canvas source (`canvas.json` + one `.dc.html` per artboard). The canvas is the
working copy: edit there, then refresh this folder. All names, prices and numbers are sample data.

Why not Figma: no Figma connection was available in the session (D-030). To move a design into Figma later, open
an artboard full-screen and import it with a Figma plugin such as html.to.design, or rebuild it from these specs.
